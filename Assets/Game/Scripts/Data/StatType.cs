namespace AshenOath.Data
{
    /// <summary>Player statistics that passives and permanent upgrades can change.</summary>
    public enum StatType
    {
        MaxHealth,
        Armor,
        MoveSpeed,          // multiplier
        Luck,               // additive
        Damage,             // multiplier on all ability damage
        Cooldown,           // multiplier on all ability cooldowns (lower is faster)
        Area,               // multiplier on hit areas and radii
        ProjectileSpeed,    // multiplier
        Knockback,          // multiplier
        ProjectileCount,    // additive integer bonus where a weapon supports it
        PickupRange,        // additive units
        Recovery,           // HP per second, additive
    }

    public enum ModifierMode
    {
        /// <summary>value is added to the stat (integer counts, flat armour, flat range).</summary>
        Additive,
        /// <summary>value is a fraction added to the stat's multiplier: +0.1 means +10%.</summary>
        Percent,
    }
}
