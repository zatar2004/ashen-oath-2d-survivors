using System;
using System.IO;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Save
{
    public enum PurchaseResult { Success, AlreadyOwned, NotEnoughCoins, MaxRank, SaveFailed, Invalid }

    /// <summary>
    /// Versioned JSON save with atomic writes: data is written to a temporary file and swapped in
    /// with File.Replace, keeping the previous file as a backup. A malformed save falls back to the
    /// backup, then to defaults (the corrupt file is kept for inspection). Purchases change coins
    /// and ownership together and are rolled back in memory if the write fails.
    /// </summary>
    public sealed class SaveService
    {
        public const string FileName = "ashen_oath_save.json";
        public const string BackupName = "ashen_oath_save.bak";
        public const int MaxRememberedRuns = 64;

        readonly string _directory;
        readonly GameConfig _config;

        public SaveData Data { get; private set; }
        public string FilePath => Path.Combine(_directory, FileName);
        public string BackupPath => Path.Combine(_directory, BackupName);
        public string LastError { get; private set; }
        /// <summary>True when the last load had to recover from a damaged file.</summary>
        public bool RecoveredFromDamage { get; private set; }

        public event Action Changed;

        public SaveService(string directory, GameConfig config)
        {
            _directory = directory;
            _config = config;
        }

        public void Load()
        {
            RecoveredFromDamage = false;
            Data = TryRead(FilePath, out var error);
            if (Data == null && File.Exists(FilePath))
            {
                RecoveredFromDamage = true;
                LastError = error;
                PreserveCorrupt(FilePath);
                Data = TryRead(BackupPath, out _);
            }
            else if (Data == null && File.Exists(BackupPath))
            {
                Data = TryRead(BackupPath, out _);
            }
            if (Data == null) Data = new SaveData();
            Normalize(Data);
            if (RecoveredFromDamage) Write();
            Changed?.Invoke();
        }

        static SaveData TryRead(string path, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) { error = "empty file"; return null; }
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) { error = "unreadable json"; return null; }
                if (data.schemaVersion <= 0 || data.schemaVersion > SaveData.CurrentSchema)
                {
                    error = $"unsupported schema {data.schemaVersion}";
                    return null;
                }
                return data;
            }
            catch (Exception e)
            {
                error = e.Message;
                return null;
            }
        }

        void PreserveCorrupt(string path)
        {
            try
            {
                string target = Path.Combine(_directory, $"ashen_oath_save.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}.json");
                File.Copy(path, target, true);
            }
            catch (Exception e) { Debug.LogWarning($"[Save] Could not preserve damaged save: {e.Message}"); }
        }

        /// <summary>Fills defaults and removes ids that no longer exist; owned-by-default heroes are always owned.</summary>
        void Normalize(SaveData d)
        {
            d.schemaVersion = SaveData.CurrentSchema;
            d.ownedHeroes ??= new System.Collections.Generic.List<string>();
            d.upgradeRanks ??= new System.Collections.Generic.List<UpgradeRank>();
            d.resolvedRuns ??= new System.Collections.Generic.List<string>();
            d.settings ??= new SettingsData();
            d.stats ??= new ProgressStats();
            if (d.coins < 0) d.coins = 0;
            if (_config != null)
            {
                foreach (var h in _config.heroes)
                    if (h != null && h.ownedByDefault && !d.ownedHeroes.Contains(h.id)) d.ownedHeroes.Add(h.id);
                d.ownedHeroes.RemoveAll(id => _config.FindHero(id) == null);
                for (int i = d.upgradeRanks.Count - 1; i >= 0; i--)
                {
                    var def = _config.FindUpgrade(d.upgradeRanks[i].id);
                    if (def == null) { d.upgradeRanks.RemoveAt(i); continue; }
                    int clamped = Mathf.Clamp(d.upgradeRanks[i].rank, 0, def.MaxRank);
                    d.upgradeRanks[i] = new UpgradeRank { id = def.id, rank = clamped };
                }
                var selected = _config.FindHero(d.selectedHero);
                if (selected == null || !d.ownedHeroes.Contains(selected.id))
                    d.selectedHero = _config.defaultHero != null ? _config.defaultHero.id : "";
            }
            d.settings.uiScale = Mathf.Clamp(d.settings.uiScale, 0.85f, 1.25f);
            d.settings.screenShake = Mathf.Clamp01(d.settings.screenShake);
        }

        /// <summary>Atomic write. Returns false (and keeps LastError) if the disk write failed.</summary>
        public bool Write()
        {
            try
            {
                Directory.CreateDirectory(_directory);
                string json = JsonUtility.ToJson(Data, true);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, BackupPath, true);
                else File.Move(tmp, FilePath);
                LastError = null;
                Changed?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogError($"[Save] Write failed: {e.Message}");
                return false;
            }
        }

        public bool OwnsHero(string heroId) => Data.ownedHeroes.Contains(heroId);

        public PurchaseResult PurchaseHero(HeroDefinition hero)
        {
            if (hero == null) return PurchaseResult.Invalid;
            if (OwnsHero(hero.id)) return PurchaseResult.AlreadyOwned;
            if (Data.coins < hero.unlockPrice) return PurchaseResult.NotEnoughCoins;
            var backup = Data.Clone();
            Data.coins -= hero.unlockPrice;
            Data.ownedHeroes.Add(hero.id);
            if (Write()) return PurchaseResult.Success;
            Data = backup;
            return PurchaseResult.SaveFailed;
        }

        public PurchaseResult PurchaseUpgrade(PermanentUpgradeDefinition upgrade)
        {
            if (upgrade == null) return PurchaseResult.Invalid;
            int rank = Data.RankOf(upgrade.id);
            int price = upgrade.PriceOfNext(rank);
            if (price < 0) return PurchaseResult.MaxRank;
            if (Data.coins < price) return PurchaseResult.NotEnoughCoins;
            var backup = Data.Clone();
            Data.coins -= price;
            Data.SetRank(upgrade.id, rank + 1);
            if (Write()) return PurchaseResult.Success;
            Data = backup;
            return PurchaseResult.SaveFailed;
        }

        public bool SelectHero(string heroId)
        {
            if (!OwnsHero(heroId)) return false;
            if (Data.selectedHero == heroId) return true;
            Data.selectedHero = heroId;
            return Write();
        }

        public bool IsRunResolved(string runId) => Data.resolvedRuns.Contains(runId);

        /// <summary>
        /// Applies a run's payout exactly once per run id. Repeated calls (double events, retries)
        /// return false without changing anything.
        /// </summary>
        public bool ApplyRunResult(string runId, int coinsEarned, bool victory, int kills, float survivalTime, bool completed)
        {
            if (string.IsNullOrEmpty(runId) || IsRunResolved(runId)) return false;
            Data.coins += Mathf.Max(0, coinsEarned);
            Data.stats.totalCoinsEarned += Mathf.Max(0, coinsEarned);
            Data.stats.totalKills += Mathf.Max(0, kills);
            if (completed) Data.stats.runsCompleted++;
            if (victory) Data.stats.victories++;
            Data.stats.bestSurvivalTime = Mathf.Max(Data.stats.bestSurvivalTime, survivalTime);
            Data.resolvedRuns.Add(runId);
            while (Data.resolvedRuns.Count > MaxRememberedRuns) Data.resolvedRuns.RemoveAt(0);
            Write();
            return true;
        }

        public void NoteRunStarted()
        {
            Data.stats.runsStarted++;
            Write();
        }

        public void ResetProgress()
        {
            var keepSettings = Data.settings;
            Data = new SaveData { settings = keepSettings };
            Normalize(Data);
            Write();
        }
    }
}
