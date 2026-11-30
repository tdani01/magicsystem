using System;
using System.Collections.Generic;
using System.Text;

namespace magicsystem.Stats 
{
    public enum EnumModifierType
    {
        Flat,
        PercentAdd,
        PercentMult
    }
    public static class ManaStatIds
    {
        public const string MaxMana = "maxMana";
        public const string ManaRegen = "manaRegen";
        public const string ManaCostReduction = "manaCostReduction";
        public const string SpellPower = "spellPower";
        // Add more stat IDs as needed
    }

    /// <summary>
    /// <param name="SourceId"> The source of the modifier, e.g., an item or effect.</param>
    /// <param name="StatId"> The ID of the stat being modified.</param>
    /// <param name="Type"> The type of the modifier.</param>
    /// <param name="Value"> The value of the modifier.</param>
    /// </summary>
    public class StatModifier
    {
        public string SourceId { get; } // e.g. "item:ruby_ring"
        public string StatId { get; } // e.g. ManaStatIds.MaxMana
        public EnumModifierType Type {get; } // Flat, PercentAdd, PercentMult
        public float Value { get; } // The value of the modifier
        public StatModifier(string sourceId, string statId, EnumModifierType type, float value)
        {
            SourceId = sourceId;
            StatId = statId;
            Type = type;
            Value = value;
        }
    }
}
