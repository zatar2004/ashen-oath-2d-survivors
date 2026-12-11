using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Inventory;
using AshenOath.Progression;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Loot
{
    /// <summary>
    /// Experience gems, coins and consumables lying in the arena. Drops loot from slain enemies,
    /// attracts pickups inside the player's pickup range (with a short outward kick, then
    /// acceleration), and collects them on reach: gems feed the level system, coins the run's
    /// coin count, consumables the inventory (whose space is reserved while they fly, so a full
    /// slot leaves the item on the ground instead of destroying it).
    ///
    /// The live count is bounded by CombatSettings.maxPickups: when exceeded, far-away resting
    /// gems (then coins) are merged per direction sector into single pickups of the summed value.
    /// Consumables are never merged or removed.
    /// </summary>
    public sealed class PickupSystem : IRunSystem, IRunView, IRunDisposable
    {
        /// <summary>The pickup is collected when it gets this close to the player's body point.</summary>
        public const float CollectDistance = 0.3f;
        /// <summary>Pickups fly toward this point above the player's feet.</summary>
        public static readonly Vector2 BodyOffset = new Vector2(0f, 0.38f);
        const float AttractKick = 3.2f;
        const float AttractAcceleration = 46f;
        const float AttractMaxSpeed = 30f;
        /// <summary>Fraction of the pop-out after which a bouncing pickup may already be attracted.</summary>
        const float PopCollectableFrom = 0.4f;
        const int MergeSectors = 8;

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ArtCatalog _art;
        readonly ObjectPool<Pickup> _pool;
        readonly List<Pickup> _active = new List<Pickup>(256);
        readonly List<LootEntry> _lootScratch = new List<LootEntry>(8);
        readonly List<int> _pieces = new List<int>(12);
        readonly List<Pickup> _mergeCandidates = new List<Pickup>(128);
        readonly List<Pickup>[] _sectors = new List<Pickup>[MergeSectors];
        readonly Comparison<Pickup> _byDistanceDescending;
        bool _started;
        float _magnetLinger;
        float _visualTime;

        public int Order => SystemOrder.Pickups;
        public IReadOnlyList<Pickup> Active => _active;
        public int ActiveCount => _active.Count;
        /// <summary>How many pickups have been merged away by the cap so far (diagnostics).</summary>
        public int MergedPickups { get; private set; }

        /// <summary>Raised after a pickup has been collected and applied (the object returns to the pool right after).</summary>
        public event Action<Pickup> Collected;

        public PickupSystem(RunContext ctx)
        {
            _ctx = ctx;
            _art = ctx.Config != null ? ctx.Config.art : null;
            var go = new GameObject("Pickups");
            _root = go.transform;
            if (ctx.WorldRoot != null) _root.SetParent(ctx.WorldRoot, false);
            _pool = new ObjectPool<Pickup>(() => new Pickup { View = new PickupView(_root, _art) },
                                           p => p.View.SetVisible(true),
                                           p => { p.View.SetVisible(false); p.Reset(); });
            for (int i = 0; i < MergeSectors; i++) _sectors[i] = new List<Pickup>(32);
            _byDistanceDescending = (a, b) =>
            {
                var c = _ctx.Player.Position;
                return (b.Position - c).sqrMagnitude.CompareTo((a.Position - c).sqrMagnitude);
            };
            ctx.EnemyKilled += OnEnemyKilled;
        }

        // ------------------------------------------------------------------------------------
        // Spawning

        public Pickup SpawnExperience(int value, Vector2 at, float spread = 0.45f, bool pop = true)
        {
            if (value <= 0) return null;
            var p = Rent(PickupKind.Experience, at, spread, pop);
            p.Value = value;
            ApplySprite(p);
            return p;
        }

        public Pickup SpawnCoin(int value, Vector2 at, float spread = 0.45f, bool pop = true)
        {
            if (value <= 0) return null;
            var p = Rent(PickupKind.Coin, at, spread, pop);
            p.Value = value;
            ApplySprite(p);
            return p;
        }

        public Pickup SpawnConsumable(ConsumableDefinition def, Vector2 at, float spread = 0.45f, bool pop = true)
        {
            if (def == null) return null;
            var p = Rent(PickupKind.Consumable, at, spread, pop);
            p.Consumable = def;
            p.Value = 1;
            ApplySprite(p);
            return p;
        }

        /// <summary>Experience split into standard gems (50, 10, 2, 1).</summary>
        public void DropExperience(int total, Vector2 at, float spread = 0.6f)
        {
            LootRoller.Split(total, LootRoller.GemDenominations, _pieces);
            for (int i = 0; i < _pieces.Count; i++) SpawnExperience(_pieces[i], at, spread);
        }

        /// <summary>Coins split into standard denominations (50, 30, 5, 2, 1).</summary>
        public void DropCoins(int total, Vector2 at, float spread = 0.6f)
        {
            LootRoller.Split(total, LootRoller.CoinDenominations, _pieces);
            for (int i = 0; i < _pieces.Count; i++) SpawnCoin(_pieces[i], at, spread);
        }

        /// <summary>Rolls a loot table and pops the results out at <paramref name="at"/>. Returns how many entries dropped.</summary>
        public int DropLoot(LootTable table, Vector2 at, float spread = 0.5f)
        {
            _lootScratch.Clear();
            int n = LootRoller.Roll(table, _ctx.Rng, _lootScratch);
            for (int i = 0; i < _lootScratch.Count; i++) SpawnEntry(_lootScratch[i], at, spread);
            _lootScratch.Clear();
            return n;
        }

        public void SpawnEntry(in LootEntry entry, Vector2 at, float spread = 0.5f)
        {
            switch (entry.type)
            {
                case LootType.ExperienceGem: SpawnExperience(entry.value, at, spread); break;
                case LootType.Coin: SpawnCoin(entry.value, at, spread); break;
                case LootType.Consumable: SpawnConsumable(entry.consumable, at, spread); break;
                case LootType.Chest:
                    var chests = _ctx.Get<ChestSystem>();
                    if (chests != null && entry.chest != null) chests.SpawnChestAt(entry.chest, at + _ctx.Rng.InsideUnitCircle() * spread);
                    break;
            }
        }

        /// <summary>
        /// Every resting or bouncing gem and coin flies to the player. For <paramref name="lingerSeconds"/>
        /// afterwards, newly dropped gems and coins are attracted too.
        /// </summary>
        public void MagnetizeAll(float lingerSeconds = 0f)
        {
            _magnetLinger = Mathf.Max(_magnetLinger, lingerSeconds);
            for (int i = 0; i < _active.Count; i++)
            {
                var p = _active[i];
                if (!p.IsMagnetic || p.State == PickupState.Attracted) continue;
                p.Magnetized = true;
                if (p.State == PickupState.Idle) TryAttract(p);
            }
        }

        Pickup Rent(PickupKind kind, Vector2 at, float spread, bool pop)
        {
            var p = _pool.Get();
            p.Kind = kind;
            p.BobPhase = _ctx.Rng.Value * Mathf.PI * 2f;
            if (pop)
            {
                p.State = PickupState.Popping;
                p.PopFrom = at;
                p.PopTo = at + _ctx.Rng.InsideUnitCircle() * Mathf.Max(0f, spread);
                p.PopTime = 0f;
                p.PopDuration = _ctx.Rng.Range(0.42f, 0.56f);
                p.PopHeight = _ctx.Rng.Range(0.45f, 0.75f) * (spread > 0.8f ? 1.35f : 1f);
                p.Position = at;
            }
            else
            {
                p.State = PickupState.Idle;
                p.Position = at;
            }
            if (_magnetLinger > 0f && p.IsMagnetic) p.Magnetized = true;
            _active.Add(p);
            return p;
        }

        void ApplySprite(Pickup p)
        {
            var view = p.View;
            Sprite sprite = null;
            Color tint = Color.white;
            float fallbackScale = 1f;
            int order = 0;
            switch (p.Kind)
            {
                case PickupKind.Experience:
                {
                    int tier = LootRoller.GemTier(p.Value);
                    sprite = SpriteAt(_art?.gemSprites, tier);
                    if (sprite == null) { sprite = FallbackSprites.Diamond; tint = FallbackSprites.GemColor(tier); fallbackScale = 0.7f + tier * 0.18f; }
                    view.ShadowScale = 0.22f + tier * 0.05f;
                    order = tier;
                    break;
                }
                case PickupKind.Coin:
                {
                    int tier = LootRoller.CoinTier(p.Value);
                    sprite = SpriteAt(_art?.coinSprites, tier);
                    if (sprite == null) { sprite = FallbackSprites.Disc; tint = FallbackSprites.CoinColor(tier); fallbackScale = 0.6f + tier * 0.12f; }
                    view.ShadowScale = 0.22f + tier * 0.04f;
                    order = 5 + tier;
                    break;
                }
                default:
                    sprite = p.Consumable != null ? p.Consumable.icon : null;
                    if (sprite == null) { sprite = FallbackSprites.Disc; tint = FallbackSprites.ConsumableColor(p.Consumable); fallbackScale = 1.1f; }
                    view.ShadowScale = 0.34f;
                    order = 20;
                    break;
            }
            view.Renderer.sprite = sprite;
            view.Renderer.color = tint;
            view.Renderer.sortingOrder = order;
            // Inventory icons are UI-sized (128 px); show consumables at a ground-item size.
            float scale = fallbackScale;
            if (p.Kind == PickupKind.Consumable && p.Consumable != null && p.Consumable.icon != null)
            {
                float size = Mathf.Max(p.Consumable.icon.bounds.size.x, p.Consumable.icon.bounds.size.y);
                scale = size > 0.01f ? 0.62f / size : 1f;
            }
            view.BaseScale = scale;
            UpdateView(p);
        }

        static Sprite SpriteAt(Sprite[] sprites, int index)
        {
            if (sprites == null || sprites.Length == 0) return null;
            return sprites[Mathf.Clamp(index, 0, sprites.Length - 1)];
        }

        void SpawnInitialGems()
        {
            var stage = _ctx.Stage;
            if (stage == null || stage.initialGems <= 0) return;
            float r = Mathf.Max(1.5f, stage.initialGemRadius);
            Vector2 center = _ctx.Player.Position;
            for (int i = 0; i < stage.initialGems; i++)
            {
                // Area-uniform between radius 1 and the configured radius (reference behaviour).
                float dist = Mathf.Sqrt(_ctx.Rng.Range(1f, r * r));
                SpawnExperience(1, center + _ctx.Rng.OnUnitCircle() * dist, 0f, pop: false);
            }
        }

        // ------------------------------------------------------------------------------------
        // Simulation

        void OnEnemyKilled(EnemyUnit e)
        {
            if (e == null || e.Definition == null) return; // bosses drop their rewards via ChestSystem
            DropLoot(e.Definition.loot, e.Position, 0.45f);
        }

        public void Tick(float dt)
        {
            if (!_started)
            {
                _started = true;
                SpawnInitialGems();
            }
            if (_magnetLinger > 0f) _magnetLinger = Mathf.Max(0f, _magnetLinger - dt);

            var player = _ctx.Player;
            bool canCollect = player != null && player.Alive;
            Vector2 feet = player != null ? player.Position : Vector2.zero;
            Vector2 body = feet + BodyOffset;
            float range = _ctx.PlayerStats != null ? _ctx.PlayerStats.PickupRange : 1.4f;
            float rangeSq = range * range;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                p.Age += dt;
                switch (p.State)
                {
                    case PickupState.Popping:
                    {
                        p.PopTime += dt;
                        float t = Mathf.Clamp01(p.PopTime / Mathf.Max(0.01f, p.PopDuration));
                        float eased = 1f - (1f - t) * (1f - t);
                        p.Position = Vector2.LerpUnclamped(p.PopFrom, p.PopTo, eased);
                        p.Height = Bounce(t) * p.PopHeight;
                        if (t >= 1f) { p.State = PickupState.Idle; p.Height = 0f; }
                        if (canCollect && t >= PopCollectableFrom && WantsAttraction(p, feet, rangeSq)) TryAttract(p);
                        break;
                    }
                    case PickupState.Idle:
                        if (canCollect && WantsAttraction(p, feet, rangeSq)) TryAttract(p);
                        break;
                    case PickupState.Attracted:
                    {
                        if (!canCollect) break;
                        p.Speed = Mathf.Min(p.Speed + AttractAcceleration * dt, AttractMaxSpeed);
                        p.Height = Mathf.MoveTowards(p.Height, 0f, dt * 3f);
                        Vector2 to = body - p.Position;
                        float dist = to.magnitude;
                        float step = p.Speed * dt;
                        if (step > 0f && dist <= CollectDistance + step)
                        {
                            Collect(p);
                            RemoveAt(i);
                            continue;
                        }
                        if (dist > 1e-4f) p.Position += to / dist * step;
                        break;
                    }
                }
            }

            EnforceCap();
        }

        bool WantsAttraction(Pickup p, Vector2 feet, float rangeSq)
        {
            if (p.Magnetized && p.IsMagnetic) return true;
            return (p.Position - feet).sqrMagnitude <= rangeSq;
        }

        /// <summary>Starts the flight to the player; a consumable must first reserve inventory space.</summary>
        bool TryAttract(Pickup p)
        {
            if (p.State == PickupState.Attracted) return true;
            if (p.Kind == PickupKind.Consumable)
            {
                var inventory = _ctx.Get<InventorySystem>();
                if (inventory == null || !inventory.Inventory.TryReserve(p.Consumable)) return false;
                p.Reserved = true;
            }
            p.State = PickupState.Attracted;
            p.Speed = -AttractKick;
            return true;
        }

        void Collect(Pickup p)
        {
            var cues = _ctx.Config != null ? _ctx.Config.audio : null;
            switch (p.Kind)
            {
                case PickupKind.Experience:
                    _ctx.Get<LevelSystem>()?.AddExperience(p.Value);
                    LootSfx.Play(cues?.gemPickup, p.Position);
                    break;
                case PickupKind.Coin:
                    _ctx.Stats.CoinsCollected += p.Value;
                    LootSfx.Play(cues?.coinPickup, p.Position);
                    break;
                case PickupKind.Consumable:
                {
                    var inventory = _ctx.Get<InventorySystem>();
                    if (inventory != null)
                    {
                        if (p.Reserved) inventory.Inventory.CommitReservation(p.Consumable);
                        else inventory.Inventory.TryAdd(p.Consumable);
                    }
                    p.Reserved = false;
                    LootSfx.Play(cues?.coinPickup, p.Position);
                    break;
                }
            }
            Collected?.Invoke(p);
        }

        void RemoveAt(int index)
        {
            var p = _active[index];
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            _pool.Release(p);
        }

        void Release(Pickup p)
        {
            int index = _active.IndexOf(p);
            if (index >= 0) RemoveAt(index);
        }

        /// <summary>Visual hop: a main arc then a small second bounce.</summary>
        static float Bounce(float t)
        {
            if (t < 0.72f)
            {
                float u = t / 0.72f;
                return 4f * u * (1f - u);
            }
            float v = (t - 0.72f) / 0.28f;
            return 0.9f * v * (1f - v);
        }

        // ------------------------------------------------------------------------------------
        // Cap

        /// <summary>Merges far-away resting gems (then coins) until the live count is back under the cap.</summary>
        void EnforceCap()
        {
            int max = Mathf.Max(32, _ctx.Combat != null ? _ctx.Combat.maxPickups : 900);
            if (_active.Count <= max) return;
            int target = max - max / 10;
            if (MergeKind(PickupKind.Experience, _active.Count - target)) return;
            MergeKind(PickupKind.Coin, _active.Count - target);
        }

        /// <summary>Returns true when the count is back under the target.</summary>
        bool MergeKind(PickupKind kind, int excess)
        {
            if (excess <= 0) return true;
            _mergeCandidates.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                var p = _active[i];
                if (p.Kind == kind && p.State == PickupState.Idle && !p.Magnetized) _mergeCandidates.Add(p);
            }
            if (_mergeCandidates.Count < 2) return false;
            _mergeCandidates.Sort(_byDistanceDescending);

            // The farthest (excess + sectors) pickups, grouped by direction so merged gems stay far away.
            int take = Mathf.Min(_mergeCandidates.Count, excess + MergeSectors);
            for (int s = 0; s < MergeSectors; s++) _sectors[s].Clear();
            Vector2 center = _ctx.Player.Position;
            for (int i = 0; i < take; i++)
            {
                var p = _mergeCandidates[i];
                Vector2 d = p.Position - center;
                float angle = Mathf.Atan2(d.y, d.x);
                int sector = Mathf.Clamp(Mathf.FloorToInt((angle + Mathf.PI) / (2f * Mathf.PI) * MergeSectors), 0, MergeSectors - 1);
                _sectors[sector].Add(p);
            }
            int removed = 0;
            for (int s = 0; s < MergeSectors; s++)
            {
                var group = _sectors[s];
                if (group.Count < 2) continue;
                long total = 0;
                Vector2 sum = Vector2.zero;
                foreach (var p in group)
                {
                    total += p.Value;
                    sum += p.Position;
                }
                Vector2 at = sum / group.Count;
                foreach (var p in group) Release(p);
                int value = (int)Math.Min(total, int.MaxValue);
                if (kind == PickupKind.Experience) SpawnExperience(value, at, 0f, pop: false);
                else SpawnCoin(value, at, 0f, pop: false);
                removed += group.Count - 1;
                MergedPickups += group.Count;
                group.Clear();
            }
            _mergeCandidates.Clear();
            return removed >= excess;
        }

        // ------------------------------------------------------------------------------------
        // Views

        public void SyncViews(float frameDelta)
        {
            _visualTime += frameDelta;
            for (int i = 0; i < _active.Count; i++) UpdateView(_active[i]);
        }

        void UpdateView(Pickup p)
        {
            var v = p.View;
            float lift = p.Height;
            float scale = v.BaseScale;
            if (p.State == PickupState.Idle)
            {
                // Gentle bob; consumables float a little higher so they read as special.
                float amp = p.Kind == PickupKind.Consumable ? 0.07f : 0.045f;
                lift += amp + Mathf.Sin(_visualTime * 2.6f + p.BobPhase) * amp;
            }
            else if (p.State == PickupState.Popping)
            {
                float t = Mathf.Clamp01(p.PopTime / Mathf.Max(0.01f, p.PopDuration));
                scale *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t * 3f));
            }
            else
            {
                lift += 0.15f;
                scale *= 0.92f;
            }
            v.Transform.localPosition = new Vector3(p.Position.x, p.Position.y + lift, 0f);
            v.Transform.localScale = new Vector3(scale, scale, 1f);
            v.ShadowTransform.localPosition = new Vector3(p.Position.x, p.Position.y, 0f);
            float shadow = v.ShadowScale * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(lift / 0.9f));
            v.ShadowTransform.localScale = new Vector3(shadow, shadow * 0.55f, 1f);
            var c = v.Shadow.color;
            c.a = p.State == PickupState.Attracted ? 0.35f : 0.75f;
            v.Shadow.color = c;
        }

        public void DisposeRun()
        {
            _ctx.EnemyKilled -= OnEnemyKilled;
            var inventory = _ctx.Get<InventorySystem>();
            foreach (var p in _active)
                if (p.Reserved && inventory != null) inventory.Inventory.CancelReservation(p.Consumable);
            _active.Clear();
            // Every view (active or pooled) lives under the root.
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
