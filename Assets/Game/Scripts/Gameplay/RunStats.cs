using System.Collections.Generic;

namespace AshenOath.Gameplay
{
    /// <summary>Statistics shown on the results screen. Only real, applied values are counted.</summary>
    public sealed class RunStats
    {
        public int Kills;
        public float DamageDealt;
        public float DamageTaken;
        public int CoinsCollected;
        public int Level = 1;
        public float SurvivalTime;
        public int ChestsOpened;
        public int BossesDefeated;
        /// <summary>Applied damage per ability id.</summary>
        public readonly Dictionary<string, float> DamageByAbility = new Dictionary<string, float>();

        public void AddAbilityDamage(string abilityId, float amount)
        {
            if (string.IsNullOrEmpty(abilityId) || amount <= 0f) return;
            DamageByAbility.TryGetValue(abilityId, out float current);
            DamageByAbility[abilityId] = current + amount;
        }
    }
}
