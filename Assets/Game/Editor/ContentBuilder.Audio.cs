using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AshenOath.Data;
using UnityEditor;
using UnityEngine;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// Audio content: AudioCue assets (Data/Audio/&lt;id&gt;.asset) built from the clips that
    /// Tools/Audio/make_audio.py writes to Assets/Game/Audio, the AudioCatalog in GameConfig, and the
    /// sound fields of abilities, enemies, bosses, consumables, chests and the stage.
    /// Clips: Audio/Sfx/&lt;id&gt;.wav or &lt;id&gt;_01.wav, _02.wav... (variations), Audio/Music/&lt;id&gt;.ogg|.wav.
    /// </summary>
    public static partial class ContentBuilder
    {
        const string AudioClipsRoot = Root + "/Audio";
        const string AudioCuesRoot = DataRoot + "/Audio";

        struct CueSpec
        {
            public string id;
            public AudioBus bus;
            public float volume, pitchMin, pitchMax, minInterval;
            public int maxConcurrent;
            public bool loop;
        }

        static CueSpec Cue(string id, AudioBus bus, float volume, float pitchMin = 1f, float pitchMax = 1f,
                           int maxConcurrent = 2, float minInterval = 0.05f, bool loop = false)
            => new CueSpec { id = id, bus = bus, volume = volume, pitchMin = pitchMin, pitchMax = pitchMax,
                             maxConcurrent = maxConcurrent, minInterval = minInterval, loop = loop };

        // Mixing notes: frequent sounds (gems, coins, hits, deaths) are quiet, randomly pitched and
        // tightly limited so a screen full of enemies stays readable. UI-bus cues ignore listener pause
        // (they play over the level-up and pause menus).
        static readonly CueSpec[] CueSpecs =
        {
            // music (AudioService loops music sources itself; `loop` documents intent)
            Cue("music_menu", AudioBus.Music, 0.70f, maxConcurrent: 1, minInterval: 0f, loop: true),
            Cue("music_arena", AudioBus.Music, 0.62f, maxConcurrent: 1, minInterval: 0f, loop: true),
            Cue("music_boss", AudioBus.Music, 0.68f, maxConcurrent: 1, minInterval: 0f, loop: true),

            // UI
            Cue("ui_move", AudioBus.Ui, 0.55f, 0.97f, 1.03f, 2, 0.04f),
            Cue("ui_confirm", AudioBus.Ui, 0.75f, 1f, 1f, 2, 0.05f),
            Cue("ui_back", AudioBus.Ui, 0.7f, 1f, 1f, 2, 0.05f),
            Cue("ui_denied", AudioBus.Ui, 0.7f, 1f, 1f, 1, 0.1f),
            Cue("purchase", AudioBus.Ui, 0.85f, 1f, 1f, 1, 0.1f),
            Cue("run_start", AudioBus.Ui, 0.85f, 1f, 1f, 1, 0.5f),
            Cue("level_up", AudioBus.Ui, 0.8f, 1f, 1f, 1, 0.2f),
            Cue("upgrade_select", AudioBus.Ui, 0.8f, 1f, 1f, 1, 0.1f),
            Cue("victory", AudioBus.Ui, 1f, 1f, 1f, 1, 1f),
            Cue("defeat", AudioBus.Ui, 1f, 1f, 1f, 1, 1f),

            // run events
            Cue("gem_pickup", AudioBus.Sfx, 0.45f, 0.94f, 1.08f, 4, 0.035f),
            Cue("coin_pickup", AudioBus.Sfx, 0.55f, 0.95f, 1.06f, 3, 0.05f),
            Cue("chest_open", AudioBus.Sfx, 0.9f, 1f, 1f, 1, 0.2f),
            Cue("consumable_use", AudioBus.Sfx, 0.75f, 0.97f, 1.03f, 2, 0.1f),
            Cue("player_hurt", AudioBus.Sfx, 0.8f, 0.92f, 1.06f, 2, 0.12f),
            Cue("player_death", AudioBus.Sfx, 1f, 1f, 1f, 1, 0.5f),
            Cue("enemy_hit", AudioBus.Sfx, 0.5f, 0.9f, 1.1f, 5, 0.03f),
            Cue("enemy_death", AudioBus.Sfx, 0.55f, 0.9f, 1.12f, 5, 0.035f),
            Cue("boss_arrival", AudioBus.Sfx, 1f, 1f, 1f, 1, 1f),
            Cue("boss_death", AudioBus.Sfx, 1f, 1f, 1f, 1, 1f),

            // player weapons
            Cue("sword_thrust", AudioBus.Sfx, 0.6f, 0.93f, 1.07f, 3, 0.06f),
            Cue("dagger_stab", AudioBus.Sfx, 0.55f, 0.92f, 1.08f, 3, 0.05f),
            Cue("mace_swing", AudioBus.Sfx, 0.65f, 0.92f, 1.05f, 2, 0.08f),
            Cue("knife_throw", AudioBus.Sfx, 0.5f, 0.92f, 1.08f, 3, 0.05f),
            Cue("crossbow_shot", AudioBus.Sfx, 0.55f, 0.95f, 1.05f, 3, 0.06f),
            Cue("arbalest_shot", AudioBus.Sfx, 0.85f, 0.97f, 1.03f, 1, 0.15f),
            Cue("explosion", AudioBus.Sfx, 0.8f, 0.92f, 1.05f, 2, 0.1f),
            Cue("book_hum", AudioBus.Sfx, 0.5f, 0.97f, 1.03f, 2, 0.15f),
            Cue("flask_throw", AudioBus.Sfx, 0.55f, 0.94f, 1.06f, 2, 0.08f),
            Cue("glass_shatter", AudioBus.Sfx, 0.6f, 0.92f, 1.08f, 3, 0.06f),
            Cue("fire_ignite", AudioBus.Sfx, 0.7f, 0.94f, 1.06f, 2, 0.1f),
            Cue("blade_spin", AudioBus.Sfx, 0.45f, 0.95f, 1.08f, 3, 0.08f),
            Cue("heal", AudioBus.Sfx, 0.75f, 1f, 1f, 1, 0.3f),

            // enemies and bosses
            Cue("enemy_bolt", AudioBus.Sfx, 0.5f, 0.94f, 1.06f, 3, 0.08f),
            Cue("enemy_throw", AudioBus.Sfx, 0.5f, 0.94f, 1.06f, 3, 0.1f),
            Cue("reaver_throw", AudioBus.Sfx, 0.5f, 0.94f, 1.06f, 3, 0.1f),
            Cue("boss_charge", AudioBus.Sfx, 0.9f, 0.97f, 1.03f, 1, 0.3f),
            Cue("boss_volley", AudioBus.Sfx, 0.85f, 0.97f, 1.03f, 1, 0.2f),
            Cue("boss_flask", AudioBus.Sfx, 0.8f, 0.94f, 1.06f, 2, 0.12f),
        };

        // ability id -> (activate cue, impact cue). Passives are cleared; unknown ids are reported.
        static readonly Dictionary<string, (string activate, string impact)> AbilitySounds =
            new Dictionary<string, (string, string)>
            {
                { "oathsteel_thrust", ("sword_thrust", null) },
                { "serrated_dagger", ("dagger_stab", null) },
                { "iron_war_mace", ("mace_swing", null) },
                { "throwing_knives", ("knife_throw", "enemy_hit") },
                { "repeating_crossbow", ("crossbow_shot", "enemy_hit") },
                { "runic_siege_arbalest", ("arbalest_shot", "explosion") },
                { "warding_grimoire", ("book_hum", null) },
                { "alchemical_shatterflask", ("flask_throw", "glass_shatter") },
                { "greek_fire_flask", ("flask_throw", "fire_ignite") },
                { "returning_hatchet", ("blade_spin", "enemy_hit") },
                { "crescent_falchion", ("blade_spin", "enemy_hit") },
                { "sunforged_blade", ("blade_spin", "enemy_hit") },
                { "blessing_of_renewal", ("heal", null) },
                { "sanguine_seal", (null, null) },   // procs on hits: a per-proc sound would be spam
            };

        static readonly Dictionary<string, AudioCue> Cues = new Dictionary<string, AudioCue>();

        static partial void BuildAudioCues()
        {
            Cues.Clear();
            EnsureFolder(AudioCuesRoot);
            foreach (var spec in CueSpecs)
            {
                var clips = LoadCueClips(spec.id, spec.bus == AudioBus.Music);
                if (clips.Length == 0) Warn($"Audio: no clips for cue '{spec.id}' (run python Tools/Audio/make_audio.py)");
                var cue = GetOrCreate<AudioCue>($"{AudioCuesRoot}/{spec.id}.asset");
                cue.id = spec.id;
                cue.clips = clips;
                cue.bus = spec.bus;
                cue.volume = spec.volume;
                cue.pitchRange = new Vector2(spec.pitchMin, spec.pitchMax);
                cue.maxConcurrent = spec.maxConcurrent;
                cue.minInterval = spec.minInterval;
                cue.loop = spec.loop;
                Save(cue);
                Cues[spec.id] = cue;
            }
        }

        static AudioCue AudioCueById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Cues.TryGetValue(id, out var cue) && cue != null) return cue;
            cue = AssetDatabase.LoadAssetAtPath<AudioCue>($"{AudioCuesRoot}/{id}.asset");
            if (cue == null) Warn($"Audio: cue '{id}' missing");
            else Cues[id] = cue;
            return cue;
        }

        static AudioClip[] LoadCueClips(string id, bool music)
        {
            string folder = AudioClipsRoot + (music ? "/Music" : "/Sfx");
            if (!Directory.Exists(folder)) return new AudioClip[0];
            var pattern = new Regex("^" + Regex.Escape(id) + @"(_\d{2})?\.(wav|ogg)$", RegexOptions.IgnoreCase);
            var paths = Directory.GetFiles(folder)
                .Select(p => p.Replace('\\', '/'))
                .Where(p => pattern.IsMatch(Path.GetFileName(p)))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToArray();
            var clips = new List<AudioClip>();
            foreach (var path in paths)
            {
                ConfigureAudioImporter(path, music);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) clips.Add(clip);
                else Warn($"Audio: could not load clip '{path}'");
            }
            return clips.ToArray();
        }

        /// <summary>SFX: decompressed on load (instant, many voices). Music: streamed Vorbis, stereo.</summary>
        static void ConfigureAudioImporter(string path, bool music)
        {
            if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;
            var s = importer.defaultSampleSettings;
            bool changed = false;
            var load = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            var format = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            float quality = music ? 0.7f : 1f;
            if (s.loadType != load) { s.loadType = load; changed = true; }
            if (s.compressionFormat != format) { s.compressionFormat = format; changed = true; }
            if (music && Mathf.Abs(s.quality - quality) > 0.001f) { s.quality = quality; changed = true; }
            if (s.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate)
            {
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                changed = true;
            }
            if (importer.forceToMono != !music) { importer.forceToMono = !music; changed = true; }
            if (importer.loadInBackground != music) { importer.loadInBackground = music; changed = true; }
            if (!changed) return;
            importer.defaultSampleSettings = s;
            importer.SaveAndReimport();
        }

        static partial void BuildAudioCatalog(ref AudioCatalog catalog)
        {
            catalog.menuMusic = AudioCueById("music_menu");
            catalog.arenaMusic = AudioCueById("music_arena");
            catalog.bossMusic = AudioCueById("music_boss");

            catalog.uiMove = AudioCueById("ui_move");
            catalog.uiConfirm = AudioCueById("ui_confirm");
            catalog.uiBack = AudioCueById("ui_back");
            catalog.uiDenied = AudioCueById("ui_denied");
            catalog.purchase = AudioCueById("purchase");
            catalog.runStart = AudioCueById("run_start");

            catalog.levelUp = AudioCueById("level_up");
            catalog.upgradeSelect = AudioCueById("upgrade_select");
            catalog.gemPickup = AudioCueById("gem_pickup");
            catalog.coinPickup = AudioCueById("coin_pickup");
            catalog.chestOpen = AudioCueById("chest_open");
            catalog.consumableUse = AudioCueById("consumable_use");
            catalog.playerHurt = AudioCueById("player_hurt");
            catalog.playerDeath = AudioCueById("player_death");
            catalog.enemyHit = AudioCueById("enemy_hit");
            catalog.enemyDeath = AudioCueById("enemy_death");
            catalog.bossArrival = AudioCueById("boss_arrival");
            catalog.victory = AudioCueById("victory");
            catalog.defeat = AudioCueById("defeat");

            AssignAbilitySounds();
            AssignEnemySounds();
            AssignBossSounds();
            AssignConsumableSounds();
            AssignChestSounds();
            AssignStageMusic();
        }

        static void AssignAbilitySounds()
        {
            foreach (var a in All<AbilityDefinition>(DataRoot + "/Abilities"))
            {
                if (a is PassiveDefinition || a.kind == AbilityKind.Passive)
                {
                    a.activateSound = null;
                    a.impactSound = null;
                }
                else if (AbilitySounds.TryGetValue(a.id ?? "", out var s))
                {
                    a.activateSound = AudioCueById(s.activate);
                    a.impactSound = AudioCueById(s.impact);
                }
                else
                {
                    Warn($"Audio: no sound mapping for ability '{a.id}'");
                    continue;
                }
                Save(a);
            }
        }

        static void AssignEnemySounds()
        {
            var death = AudioCueById("enemy_death");
            foreach (var e in All<EnemyDefinition>(DataRoot + "/Enemies"))
            {
                switch (e.family)
                {
                    case EnemyFamily.Ranged: e.attackSound = AudioCueById("enemy_bolt"); break;
                    case EnemyFamily.Throwing: e.attackSound = AudioCueById("enemy_throw"); break;
                    case EnemyFamily.Returning: e.attackSound = AudioCueById("reaver_throw"); break;
                    default: e.attackSound = null; break;   // melee contact: the player-hurt sound covers it
                }
                e.deathSound = death;
                Save(e);
            }
        }

        static void AssignBossSounds()
        {
            var arrival = AudioCueById("boss_arrival");
            var death = AudioCueById("boss_death");
            foreach (var b in All<BossDefinition>(DataRoot + "/Bosses"))
            {
                b.arrivalSound = arrival;
                b.deathSound = death;
                // BossDefinition has one attack cue for every attack: pick the one that fits the
                // loadout best (charge-only bosses roar; ranged bosses get the volley).
                bool ranged = b.attacks != null && b.attacks.Any(x => x.type == BossAttackType.FanVolley
                                                                   || x.type == BossAttackType.FlaskBarrage
                                                                   || x.type == BossAttackType.BulletHell);
                b.attackSound = AudioCueById(ranged ? "boss_volley" : "boss_charge");
                // Flask barrage: the flask's ProjectileSpec.hitSound is the landing sound.
                if (b.attacks != null)
                    foreach (var atk in b.attacks)
                        if (atk.type == BossAttackType.FlaskBarrage && atk.projectile != null)
                            atk.projectile.hitSound = AudioCueById("boss_flask");
                Save(b);
            }
        }

        static void AssignConsumableSounds()
        {
            foreach (var c in All<ConsumableDefinition>(DataRoot + "/Consumables"))
            {
                // The catalog's consumable_use (cork pop) always plays; useSound layers the effect on top.
                switch (c.effect)
                {
                    case ConsumableEffect.HealInstant:
                    case ConsumableEffect.HealOverTime: c.useSound = AudioCueById("heal"); break;
                    case ConsumableEffect.Magnet: c.useSound = AudioCueById("book_hum"); break;
                    case ConsumableEffect.Bomb: c.useSound = AudioCueById("explosion"); break;
                    default: c.useSound = null; break;
                }
                Save(c);
            }
        }

        static void AssignChestSounds()
        {
            var open = AudioCueById("chest_open");
            foreach (var chest in All<ChestDefinition>(DataRoot + "/Chests"))
            {
                chest.openSound = open;
                Save(chest);
            }
        }

        static void AssignStageMusic()
        {
            foreach (var stage in All<StageDefinition>(DataRoot + "/Stages"))
            {
                stage.music = AudioCueById("music_arena");
                stage.bossMusic = AudioCueById("music_boss");
                Save(stage);
            }
        }
    }
}
