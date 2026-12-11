using System;
using System.Collections.Generic;

namespace AshenOath.Save
{
    /// <summary>
    /// Everything persisted between launches. Player state only: design data stays in
    /// ScriptableObjects and is referenced here by stable string ids.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentSchema = 1;

        public int schemaVersion = CurrentSchema;
        public int coins;
        public List<string> ownedHeroes = new List<string>();
        public List<UpgradeRank> upgradeRanks = new List<UpgradeRank>();
        public string selectedHero = "";
        public SettingsData settings = new SettingsData();
        public ProgressStats stats = new ProgressStats();
        /// <summary>Ids of runs whose payout was already applied (most recent last).</summary>
        public List<string> resolvedRuns = new List<string>();

        public int RankOf(string upgradeId)
        {
            foreach (var r in upgradeRanks) if (r.id == upgradeId) return r.rank;
            return 0;
        }

        public void SetRank(string upgradeId, int rank)
        {
            for (int i = 0; i < upgradeRanks.Count; i++)
            {
                if (upgradeRanks[i].id == upgradeId)
                {
                    upgradeRanks[i] = new UpgradeRank { id = upgradeId, rank = rank };
                    return;
                }
            }
            upgradeRanks.Add(new UpgradeRank { id = upgradeId, rank = rank });
        }

        public SaveData Clone()
        {
            return UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(this));
        }
    }

    [Serializable]
    public struct UpgradeRank
    {
        public string id;
        public int rank;
    }

    [Serializable]
    public sealed class SettingsData
    {
        public float masterVolume = 0.8f;
        public float musicVolume = 0.65f;
        public float sfxVolume = 0.8f;
        /// <summary>0 = off, 1 = full.</summary>
        public float screenShake = 1f;
        public bool reducedFlashes;
        public bool damageNumbers = true;
        /// <summary>0.85 .. 1.25 multiplier on the UI reference scale.</summary>
        public float uiScale = 1f;
        /// <summary>Empty = follow the system language on first launch.</summary>
        public string locale = "";
        /// <summary>0 = automatic (shown on touch devices), 1 = always, 2 = never.</summary>
        public int touchControls;
        public bool fullscreen = true;
        public bool pauseOnFocusLoss = true;
    }

    [Serializable]
    public sealed class ProgressStats
    {
        public int runsStarted;
        public int runsCompleted;
        public int victories;
        public int totalKills;
        public float bestSurvivalTime;
        public int totalCoinsEarned;
    }
}
