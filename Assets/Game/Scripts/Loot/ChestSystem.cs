using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Progression;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Loot
{
    /// <summary>
    /// Chests in the arena: stage.initialChests at the start, then stage.chestsPerInterval every
    /// stage.chestInterval seconds (simulation time), placed chestMinDistance..chestMaxDistance from
    /// the player away from other chests. The player opens a chest by walking into it. Treasure
    /// chests pop their rolled loot out; ability chests queue an ability choice on the level-up
    /// panel and fall back to their loot when nothing is eligible. A slain boss leaves its reward
    /// chest and reward loot where it fell.
    /// </summary>
    public sealed class ChestSystem : IRunSystem, IRunView, IRunDisposable
    {
        public const float AppearSeconds = 0.45f;
        /// <summary>Delay between touching the chest and the lid opening (contents appear then).</summary>
        public const float OpenDelay = 0.16f;
        public const float LingerSeconds = 1.1f;
        public const float VanishSeconds = 0.4f;
        public const float MinSeparation = 1.8f;
        const int PlacementAttempts = 30;
        const string FallbackChestId = "fallback_chest";
        static readonly Color GoldBurst = new Color32(244, 213, 126, 255);
        static readonly Color AbilityBurst = new Color32(110, 200, 218, 255);

        enum ChestState { Appearing, Closed, Opening, Open, Vanishing }

        sealed class Chest
        {
            public ChestDefinition Def;
            public Vector2 Position;
            public ChestState State;
            public float Timer;
            public bool ContentsResolved;
            public GameObject Go;
            public SpriteRenderer Renderer;
            public Transform Shadow;
            public float BaseScale = 1f;
        }

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ArtCatalog _art;
        readonly List<Chest> _chests = new List<Chest>(32);
        readonly Stack<Chest> _free = new Stack<Chest>();
        bool _started;
        float _intervalTimer;

        public int Order => SystemOrder.Chests;
        /// <summary>Chests that can still be opened (appearing or closed).</summary>
        public int ClosedCount
        {
            get
            {
                int n = 0;
                foreach (var c in _chests) if (c.State == ChestState.Appearing || c.State == ChestState.Closed) n++;
                return n;
            }
        }

        /// <summary>Raised when the player opens a chest (definition, position).</summary>
        public event Action<ChestDefinition, Vector2> Opened;

        public ChestSystem(RunContext ctx)
        {
            _ctx = ctx;
            _art = ctx.Config != null ? ctx.Config.art : null;
            var go = new GameObject("Chests");
            _root = go.transform;
            if (ctx.WorldRoot != null) _root.SetParent(ctx.WorldRoot, false);
            ctx.BossKilled += OnBossKilled;
        }

        // ------------------------------------------------------------------------------------
        // Spawning

        /// <summary>The chest used for the start and the timed waves.</summary>
        ChestDefinition TimedChestDefinition()
        {
            var stage = _ctx.Stage;
            if (stage != null && stage.treasureChest != null) return stage.treasureChest;
            var chests = _ctx.Config != null ? _ctx.Config.chests : null;
            if (chests == null) return stage != null ? stage.abilityChest : null;
            foreach (var c in chests) if (c != null && c.id == FallbackChestId) return c;
            foreach (var c in chests) if (c != null && c.kind == ChestKind.Treasure) return c;
            return stage != null ? stage.abilityChest : null;
        }

        ChestDefinition FallbackDefinition()
        {
            var chests = _ctx.Config != null ? _ctx.Config.chests : null;
            if (chests == null) return null;
            foreach (var c in chests) if (c != null && c.id == FallbackChestId) return c;
            return null;
        }

        /// <summary>Spawns a chest around the player at the stage's chest distance, away from other chests.</summary>
        public void SpawnChestNearPlayer(ChestDefinition def)
        {
            if (def == null) return;
            SpawnChestAt(def, FindPlacement());
        }

        /// <summary>Spawns a chest exactly at a point (boss rewards, loot tables).</summary>
        public void SpawnChestAt(ChestDefinition def, Vector2 position)
        {
            if (def == null) return;
            var c = _free.Count > 0 ? _free.Pop() : CreateView();
            c.Def = def;
            c.Position = position;
            c.State = ChestState.Appearing;
            c.Timer = 0f;
            c.ContentsResolved = false;
            c.Go.SetActive(true);
            c.Shadow.gameObject.SetActive(true);
            SetSprite(c, open: false);
            _chests.Add(c);
            UpdateView(c);
        }

        Vector2 FindPlacement()
        {
            var stage = _ctx.Stage;
            float min = stage != null ? Mathf.Max(0f, stage.chestMinDistance) : 5f;
            float max = stage != null ? Mathf.Max(min, stage.chestMaxDistance) : 11f;
            Vector2 center = _ctx.Player != null ? _ctx.Player.Position : Vector2.zero;
            Vector2 best = center + _ctx.Rng.OnUnitCircle() * min;
            float bestClearance = -1f;
            for (int attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                Vector2 p = center + _ctx.Rng.OnUnitCircle() * _ctx.Rng.Range(min, max);
                float clearance = NearestChestDistance(p);
                if (clearance >= MinSeparation) return p;
                if (clearance > bestClearance) { bestClearance = clearance; best = p; }
            }
            return best;
        }

        float NearestChestDistance(Vector2 p)
        {
            float best = float.PositiveInfinity;
            foreach (var c in _chests)
            {
                if (c.State == ChestState.Vanishing) continue;
                float d = (c.Position - p).magnitude;
                if (d < best) best = d;
            }
            return best;
        }

        Chest CreateView()
        {
            var c = new Chest();
            c.Go = new GameObject("Chest");
            c.Go.transform.SetParent(_root, false);
            c.Renderer = c.Go.AddComponent<SpriteRenderer>();
            c.Renderer.sortingLayerName = SortingLayers.Pickups;
            if (_art != null && _art.spriteMaterial != null) c.Renderer.sharedMaterial = _art.spriteMaterial;
            var shadowGo = new GameObject("ChestShadow");
            shadowGo.transform.SetParent(_root, false);
            c.Shadow = shadowGo.transform;
            var sr = shadowGo.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = SortingLayers.Shadow;
            sr.sprite = _art != null ? _art.shadow : null;
            sr.color = new Color(1f, 1f, 1f, 0.8f);
            if (_art != null && _art.spriteMaterial != null) sr.sharedMaterial = _art.spriteMaterial;
            return c;
        }

        void SetSprite(Chest c, bool open)
        {
            Sprite s = open ? c.Def.openSprite : c.Def.closedSprite;
            if (s == null) s = open ? c.Def.closedSprite : c.Def.openSprite;
            bool fallback = s == null;
            if (fallback) s = open ? FallbackSprites.ChestOpen : FallbackSprites.ChestClosed;
            c.Renderer.sprite = s;
            c.Renderer.color = fallback && c.Def.kind == ChestKind.Ability ? new Color(0.75f, 0.85f, 1f) : Color.white;
            // Keep any export size readable: between 0.7 and 1.6 units wide.
            float width = s.bounds.size.x;
            c.BaseScale = width > 0.01f ? Mathf.Clamp(width, 0.7f, 1.6f) / width : 1f;
        }

        // ------------------------------------------------------------------------------------
        // Simulation

        public void Tick(float dt)
        {
            var stage = _ctx.Stage;
            if (!_started)
            {
                _started = true;
                int initial = stage != null ? stage.initialChests : 0;
                var def = TimedChestDefinition();
                for (int i = 0; i < initial; i++) SpawnChestNearPlayer(def);
            }
            if (stage != null && stage.chestInterval > 0f && stage.chestsPerInterval > 0)
            {
                _intervalTimer += dt;
                while (_intervalTimer >= stage.chestInterval)
                {
                    _intervalTimer -= stage.chestInterval;
                    var def = TimedChestDefinition();
                    for (int i = 0; i < stage.chestsPerInterval; i++) SpawnChestNearPlayer(def);
                }
            }

            var player = _ctx.Player;
            bool canOpen = player != null && player.Alive;
            for (int i = _chests.Count - 1; i >= 0; i--)
            {
                var c = _chests[i];
                c.Timer += dt;
                switch (c.State)
                {
                    case ChestState.Appearing:
                        if (c.Timer >= AppearSeconds) { c.State = ChestState.Closed; c.Timer = 0f; }
                        break;
                    case ChestState.Closed:
                        if (canOpen && (player.Position - c.Position).sqrMagnitude <= Square(c.Def.interactRadius + player.BodyRadius * 0.5f))
                            BeginOpen(c);
                        break;
                    case ChestState.Opening:
                        if (!c.ContentsResolved && c.Timer >= OpenDelay)
                        {
                            c.ContentsResolved = true;
                            SetSprite(c, open: true);
                            Burst(c);
                            ResolveContents(c);
                        }
                        if (c.Timer >= OpenDelay + 0.2f) { c.State = ChestState.Open; c.Timer = 0f; }
                        break;
                    case ChestState.Open:
                        if (c.Timer >= LingerSeconds) { c.State = ChestState.Vanishing; c.Timer = 0f; }
                        break;
                    case ChestState.Vanishing:
                        if (c.Timer >= VanishSeconds) Recycle(i);
                        break;
                }
            }
        }

        static float Square(float v) => v * v;

        void BeginOpen(Chest c)
        {
            c.State = ChestState.Opening;
            c.Timer = 0f;
            _ctx.Stats.ChestsOpened++;
            var cue = c.Def.openSound != null ? c.Def.openSound : (_ctx.Config != null ? _ctx.Config.audio.chestOpen : null);
            LootSfx.Play(cue, c.Position);
            Opened?.Invoke(c.Def, c.Position);
        }

        void ResolveContents(Chest c)
        {
            var def = c.Def;
            Vector2 at = c.Position + new Vector2(0f, 0.25f);
            if (def.kind == ChestKind.Ability)
            {
                var levels = _ctx.Get<LevelSystem>();
                if (levels != null && levels.HasEligibleOffers())
                {
                    levels.RequestChestOffer(def, () => DropChestLoot(def, at));
                    return;
                }
            }
            DropChestLoot(def, at);
        }

        void DropChestLoot(ChestDefinition def, Vector2 at)
        {
            var pickups = _ctx.Get<PickupSystem>();
            if (pickups == null || def == null) return;
            var table = def.loot;
            if (table == null || table.entries == null || table.entries.Length == 0)
            {
                var fallback = FallbackDefinition();
                table = fallback != null ? fallback.loot : null;
            }
            pickups.DropLoot(table, at, 1.3f);
        }

        void Burst(Chest c)
        {
            var vfx = _ctx.Get<VfxService>();
            if (vfx == null || _art == null) return;
            Color color = c.Def.kind == ChestKind.Ability ? AbilityBurst : GoldBurst;
            Vector2 at = c.Position + new Vector2(0f, 0.45f);
            vfx.Burst(at, color, 7, 4.5f, 0.32f, 0.4f);
            vfx.Spawn(_art.glow, at, 0f, 0.6f, 2.8f, 0.55f, new Color(color.r, color.g, color.b, 0.9f),
                      SortingLayers.AirFX, additive: true, fade: VfxService.FadeCurve.Pulse);
            if (_art.levelUpBurst != null && c.Def.kind == ChestKind.Ability)
                vfx.Spawn(_art.levelUpBurst, at, 0f, 0.4f, 1.8f, 0.5f, color, SortingLayers.AirFX, additive: true);
        }

        void Recycle(int index)
        {
            var c = _chests[index];
            _chests.RemoveAt(index);
            c.Go.SetActive(false);
            c.Shadow.gameObject.SetActive(false);
            c.Def = null;
            _free.Push(c);
        }

        void OnBossKilled(BossDefinition def, EnemyUnit unit)
        {
            if (def == null || unit == null) return;
            Vector2 at = unit.Position;
            if (def.rewardChest != null) SpawnChestAt(def.rewardChest, at);
            var pickups = _ctx.Get<PickupSystem>();
            if (pickups == null) return;
            pickups.DropLoot(def.reward, at, 1.6f);
            if (def.rewardCoins > 0) pickups.DropCoins(def.rewardCoins, at, 1.6f);
        }

        // ------------------------------------------------------------------------------------
        // Views

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _chests.Count; i++) UpdateView(_chests[i]);
        }

        void UpdateView(Chest c)
        {
            float sx = 1f, sy = 1f, alpha = 1f, lift = 0f;
            switch (c.State)
            {
                case ChestState.Appearing:
                {
                    float t = Mathf.Clamp01(c.Timer / AppearSeconds);
                    float s = EaseOutBack(t);
                    sx = sy = s;
                    lift = (1f - t) * 0.6f;
                    break;
                }
                case ChestState.Opening:
                {
                    // squash while the lid strains, then stretch as it pops open
                    float t = c.Timer;
                    if (t < OpenDelay) { float k = t / OpenDelay; sx = 1f + 0.14f * k; sy = 1f - 0.12f * k; }
                    else { float k = Mathf.Clamp01((t - OpenDelay) / 0.2f); sx = Mathf.Lerp(0.92f, 1f, k); sy = Mathf.Lerp(1.12f, 1f, k); }
                    break;
                }
                case ChestState.Vanishing:
                {
                    float t = Mathf.Clamp01(c.Timer / VanishSeconds);
                    sx = sy = 1f - 0.4f * t * t;
                    alpha = 1f - t;
                    break;
                }
            }
            float b = c.BaseScale;
            c.Go.transform.localPosition = new Vector3(c.Position.x, c.Position.y + lift, 0f);
            c.Go.transform.localScale = new Vector3(b * sx, b * sy, 1f);
            var col = c.Renderer.color;
            col.a = alpha;
            c.Renderer.color = col;
            c.Shadow.localPosition = new Vector3(c.Position.x, c.Position.y, 0f);
            float shadow = 0.8f * Mathf.Max(0.2f, sx) * alpha;
            c.Shadow.localScale = new Vector3(shadow, shadow * 0.5f, 1f);
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public void DisposeRun()
        {
            _ctx.BossKilled -= OnBossKilled;
            _chests.Clear();
            _free.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
