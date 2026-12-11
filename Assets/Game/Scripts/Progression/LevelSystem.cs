using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Loot;
using AshenOath.UI;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Progression
{
    public enum OfferSource { LevelUp, Chest }

    /// <summary>A pending choice of abilities: one per level gained, or one per opened ability chest.</summary>
    public sealed class OfferRequest
    {
        public OfferSource Source;
        /// <summary>The player level the offer belongs to (the level just reached for level-ups).</summary>
        public int Level;
        /// <summary>0 = standard rule (3 cards plus a chance of a 4th); otherwise a fixed number of cards.</summary>
        public int Choices;
        public ChestDefinition Chest;
        /// <summary>Granted instead when no card can be offered. Null = the level-up fallback.</summary>
        public Action Fallback;
    }

    /// <summary>
    /// Experience and level-ups. Experience comes from gems; every level gained (several can come
    /// from one pickup) queues one offer, and the level-up panel presents them one at a time.
    /// Ability chests queue their offers here too, so all choices share one ordered queue.
    ///
    /// The HUD shows the level being presented: while further level-ups wait, the bar stays full.
    /// RunStats.Level always holds the true level.
    /// </summary>
    public sealed class LevelSystem : ILevelProgress, IRunDisposable
    {
        public const float FallbackHealFraction = 0.3f;
        public const int FallbackCoins = 25;
        static readonly Color BurstColor = new Color32(244, 213, 126, 255);

        readonly RunContext _ctx;
        readonly ExperienceTrack _track;
        readonly OfferGenerator _generator = new OfferGenerator();
        readonly Queue<OfferRequest> _queue = new Queue<OfferRequest>();
        readonly List<OfferCandidate> _candidates = new List<OfferCandidate>(32);
        readonly List<int> _picked = new List<int>(4);
        int _shownLevel = 1;

        /// <summary>Level shown by the HUD (the one being presented).</summary>
        public int Level => _shownLevel;
        /// <summary>Experience bar fill; full while further level-ups are waiting.</summary>
        public float Progress => _shownLevel < _track.Level ? 1f : _track.Progress;
        public int TrueLevel => _track.Level;
        public int Experience => _track.Experience;
        public int Requirement => _track.Requirement;
        public int PendingCount => _queue.Count;
        public OfferGenerator Generator => _generator;

        /// <summary>Raised for every level reached (the new level).</summary>
        public event Action<int> LevelGained;
        /// <summary>Raised when a level-up had nothing to offer (health restored, coins granted).</summary>
        public event Action<float, int> FallbackGranted;

        public LevelSystem(RunContext ctx)
        {
            _ctx = ctx;
            _track = new ExperienceTrack(new LevelCurve(ctx.Combat ?? new CombatSettings()));
            _ctx.Stats.Level = _track.Level;
        }

        public void AddExperience(int amount)
        {
            if (amount <= 0 || _ctx.Player == null || !_ctx.Player.Alive) return;
            int before = _track.Level;
            int gained = _track.Add(amount);
            if (gained <= 0) return;
            _ctx.Stats.Level = _track.Level;
            for (int i = 1; i <= gained; i++)
            {
                int level = before + i;
                _queue.Enqueue(new OfferRequest { Source = OfferSource.LevelUp, Level = level });
                LevelGained?.Invoke(level);
            }
            SpawnLevelBurst();
        }

        /// <summary>Queues an ability choice from an opened ability chest; <paramref name="fallback"/> runs if it ends up empty.</summary>
        public void RequestChestOffer(ChestDefinition chest, Action fallback)
        {
            _queue.Enqueue(new OfferRequest
            {
                Source = OfferSource.Chest,
                Level = _track.Level,
                Choices = chest != null ? Mathf.Max(1, chest.abilityChoices) : OfferGenerator.BaseCards,
                Chest = chest,
                Fallback = fallback,
            });
        }

        /// <summary>True when at least one ability could currently be offered.</summary>
        public bool HasEligibleOffers()
        {
            BuildCandidates();
            return _generator.CountEligible(_candidates) > 0;
        }

        public bool TryDequeue(out OfferRequest request)
        {
            if (_queue.Count == 0) { request = null; return false; }
            request = _queue.Dequeue();
            if (request.Source == OfferSource.LevelUp) _shownLevel = Mathf.Max(_shownLevel, request.Level);
            return true;
        }

        /// <summary>Fills <paramref name="offer"/> with the abilities to show for a request (possibly none).</summary>
        public void Generate(OfferRequest request, List<AbilityDefinition> offer)
        {
            offer.Clear();
            if (request == null) return;
            BuildCandidates();
            float luck = _ctx.PlayerStats != null ? _ctx.PlayerStats.Luck : 1f;
            _generator.Generate(_candidates, luck, request.Level, _ctx.Rng, _picked, request.Choices);
            for (int i = 0; i < _picked.Count; i++) offer.Add((AbilityDefinition)_candidates[_picked[i]].Item);
        }

        /// <summary>Called when a request has no card to show: runs its fallback (chest loot or the level-up grant).</summary>
        public void ResolveEmpty(OfferRequest request)
        {
            if (request?.Fallback != null) request.Fallback();
            else GrantLevelFallback();
        }

        /// <summary>Nothing left to learn: restore 30% health and grant 25 coins.</summary>
        public void GrantLevelFallback()
        {
            float healed = 0f;
            if (_ctx.Damage != null && _ctx.PlayerStats != null)
                healed = _ctx.Damage.HealPlayer(_ctx.PlayerStats.MaxHealth * FallbackHealFraction);
            _ctx.Stats.CoinsCollected += FallbackCoins;
            var at = _ctx.Player != null ? _ctx.Player.Position : Vector2.zero;
            LootSfx.Play(_ctx.Config != null ? _ctx.Config.audio.coinPickup : null, at);
            FallbackGranted?.Invoke(healed, FallbackCoins);
        }

        void BuildCandidates()
        {
            _candidates.Clear();
            var abilities = _ctx.Abilities;
            var all = _ctx.Config != null ? _ctx.Config.abilities : null;
            if (all != null)
                foreach (var def in all) AddCandidate(def, abilities);
            // Owned abilities outside the config list (e.g. a hero's private starting weapon) stay upgradable.
            if (abilities != null)
                foreach (var inst in abilities.Owned) AddCandidate(inst.Definition, abilities);
        }

        void AddCandidate(AbilityDefinition def, Abilities.AbilitySystem abilities)
        {
            if (def == null) return;
            for (int i = 0; i < _candidates.Count; i++) if (ReferenceEquals(_candidates[i].Item, def)) return;
            _candidates.Add(new OfferCandidate
            {
                Item = def,
                OwnedLevel = abilities != null ? abilities.LevelOf(def) : 0,
                MaxLevel = def.maxLevel,
                Weight = def.SelectionWeight,
                InStagePool = def.inStagePool,
            });
        }

        void SpawnLevelBurst()
        {
            var vfx = _ctx.Get<VfxService>();
            var art = _ctx.Config != null ? _ctx.Config.art : null;
            if (vfx == null || art == null || _ctx.Player == null) return;
            Vector2 at = _ctx.Player.Position + new Vector2(0f, 0.7f);
            vfx.Spawn(art.levelUpBurst != null ? art.levelUpBurst : art.glow, at, 0f, 0.5f, 2.6f, 0.6f, BurstColor,
                      Enemies.SortingLayers.AirFX, additive: true);
        }

        public void DisposeRun()
        {
            _queue.Clear();
            _candidates.Clear();
            LevelGained = null;
            FallbackGranted = null;
        }
    }
}
