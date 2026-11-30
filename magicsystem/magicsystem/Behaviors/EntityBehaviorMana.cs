using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using magicsystem.Stats;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace magicsystem.Behaviors
{
    public class EntityBehaviorMana : EntityBehavior
    {
        private const string AttrKey = "magicsystem:mana";
 
        private const string ModifiersSubKey = "modifiers";
        private readonly Dictionary<string , float> _baseStats = new()
        {
           { ManaStatIds.MaxMana, 100f },
           { ManaStatIds.ManaRegen, 5f },
           { ManaStatIds.ManaCostReduction, 0f },
           { ManaStatIds.SpellPower, 1f } 
        };

        private readonly List<StatModifier> _modifiers = new();
        public IReadOnlyList<StatModifier> Modifiers => _modifiers.AsReadOnly();
        public float CurrentMana
        {
            get => entity.WatchedAttributes.GetFloat($"{AttrKey}.currentMana", EffectiveMaxMana);
            set => entity.WatchedAttributes.SetFloat($"{AttrKey}.currentMana", Math.Clamp(value, 0, EffectiveMaxMana));
        }

        public float EffectiveMaxMana => entity.WatchedAttributes.GetFloat($"{AttrKey}.{ManaStatIds.MaxMana}", 100f);
        public float EffectiveRegen => entity.WatchedAttributes.GetFloat($"{AttrKey}.{ManaStatIds.ManaRegen}", 5f);
        public float EffectiveCostReduction => Math.Clamp(entity.WatchedAttributes.GetFloat($"{AttrKey}.{ManaStatIds.ManaCostReduction}", 0f), 0f, 0.90f);
        public float EffectiveSpellPower => entity.WatchedAttributes.GetFloat($"{AttrKey}.{ManaStatIds.SpellPower}", 1f);

        public EntityBehaviorMana(Entity entity) : base(entity) { }
        public override string PropertyName() => "magicsystem.Mana";

        public override void Initialize(EntityProperties properties, JsonObject attributes)
        {
            base.Initialize(properties, attributes);

            _baseStats[ManaStatIds.MaxMana] = attributes["maxMana"].AsFloat(100f);
            _baseStats[ManaStatIds.ManaRegen] = attributes["regenPerSecond"].AsFloat(5f);
            _baseStats[ManaStatIds.ManaCostReduction] = attributes["manaCostReduction"].AsFloat(0f);
            _baseStats[ManaStatIds.SpellPower] = attributes["spellPower"].AsFloat(1f);


            LoadModifiersFromEntity();
            // Recalc stats to ensure they are set correctly on initialization
            RecalculateAllStats();

            if (!entity.WatchedAttributes.HasAttribute($"{AttrKey}.currentMana"))
            {
                CurrentMana = EffectiveMaxMana;
            }
        }

        public void SaveModifiersToEntity()
        {
            if (entity?.WatchedAttributes == null) return;

            ITreeAttribute manaTree = entity.WatchedAttributes.GetOrAddTreeAttribute(AttrKey);
            ITreeAttribute modTree = manaTree.GetOrAddTreeAttribute(ModifiersSubKey);
            modTree.SetInt("count", _modifiers.Count);

            for (int i = 0; i<_modifiers.Count; i++)
            {
                var mod = _modifiers[i];
                ITreeAttribute entry = modTree.GetOrAddTreeAttribute($"item_{i}");

                entry.SetString("sourceId", mod.SourceId ?? string.Empty);
                entry.SetString("statId", mod.StatId ?? string.Empty);
                entry.SetString("type", mod.Type.ToString()); 
                entry.SetFloat("value", mod.Value);
            }

            entity.WatchedAttributes.MarkPathDirty(AttrKey);
        }

        public void LoadModifiersFromEntity()
        {
            if (entity?.WatchedAttributes == null) return;

            _modifiers.Clear();

            if (!entity.WatchedAttributes.TryGetAttribute(AttrKey, out var manaAttr) 
                || manaAttr is not ITreeAttribute manaTree) return;
            
            if (!manaTree.TryGetAttribute(ModifiersSubKey, out var modAttr) 
                || modAttr is not ITreeAttribute modTree) return;

            int count = modTree.GetInt("count", 0);
            for (int i = 0; i < count; i++)
            {
                if (!modTree.TryGetAttribute($"item_{i}", out var entryAttr)
                    || entryAttr is not ITreeAttribute entry) continue;

                string sourceId = entry.GetString("sourceId", string.Empty);
                string statId  = entry.GetString("statId", string.Empty);
                string typeStr = entry.GetString("type", string.Empty);
                float value = entry.GetFloat("value", 0f);

                if (string.IsNullOrWhiteSpace(sourceId) || string.IsNullOrWhiteSpace(statId)) continue;
                if (!Enum.TryParse<EnumModifierType>(typeStr, ignoreCase: true, out var modType)) continue;

                _modifiers.Add(new StatModifier(sourceId, statId, modType, value));
            }
        }

        public void SetBaseStat(string statId, float value)
        {
            _baseStats[statId] = value;
            RecalculateStat(statId);
        }

        public void AddOrReplaceModifier(StatModifier modifier)
        {
            _modifiers.RemoveAll(m => m.SourceId == modifier.SourceId && m.StatId == modifier.StatId);
            _modifiers.Add(modifier);
            RecalculateStat(modifier.StatId);
        }

        public void RemoveModifierBySource(string sourceId)
        {
            var affectedStats = _modifiers
                .Where(m => m.SourceId == sourceId)
                .Select(m => m.StatId)
                .Distinct()
                .ToList();

            if (affectedStats.Count == 0) return;
            _modifiers.RemoveAll(m => m.SourceId == sourceId);
            foreach (string statId in affectedStats)
            {
                RecalculateStat(statId);
            }
        }

        public void RemoveAllModifiers()
        {
            _modifiers.Clear();
            RecalculateAllStats();
            SaveModifiersToEntity();
        }

        public void RemoveAllModifiersForStat(string statId)
        {
            var affected_stats = _modifiers.Where(m => m.StatId == statId).ToList();
            if (affected_stats.Count == 0) return;
            _modifiers.RemoveAll(m => m.StatId == statId);
            RecalculateStat(statId);
        }

        public void RecalculateAllStats()
        {
            foreach (var statId in _baseStats.Keys)
            {
                RecalculateStat(statId);
            }
        }

        public void RecalculateStat(string statId)
        {
            float baseVal = _baseStats.TryGetValue(statId, out float val) ? val : 0f;
            float flatSum = 0f;
            float percentAddSum = 0f;
            float percentMultProduct = 1f;

            foreach ( var mod in _modifiers)
            {
                if (mod.StatId != statId) continue;

                switch (mod.Type)
                {
                    case EnumModifierType.Flat:
                        flatSum += mod.Value;
                        break;
                    case EnumModifierType.PercentAdd:
                        percentAddSum += mod.Value;
                        break;
                    case EnumModifierType.PercentMult:
                        percentMultProduct *= mod.Value;
                        break;
                }
            }

            float finalValue = Math.Max(0f, (baseVal + flatSum) * (1f + percentAddSum) * percentMultProduct);
            entity.WatchedAttributes.SetFloat($"{AttrKey}.{statId}", finalValue);
            entity.WatchedAttributes.MarkPathDirty($"{AttrKey}.{statId}");

            if (statId == ManaStatIds.MaxMana && CurrentMana > finalValue)
            {
                CurrentMana = finalValue;
                entity.WatchedAttributes.MarkPathDirty($"{AttrKey}.currentMana");
            }
        }

        public override void OnGameTick(float deltaTime)
        {
            if (entity.World.Side != EnumAppSide.Server || !entity.Alive) return;
            if (CurrentMana < EffectiveMaxMana && EffectiveRegen > 0f)
            {
                CurrentMana += EffectiveRegen * deltaTime;
                entity.WatchedAttributes.MarkPathDirty($"{AttrKey}.currentMana"); 
            }
        }

        public bool TryConsumeMana(float baseCost)
        {
            float actualCost = Math.Max(0f, baseCost * (1f - EffectiveCostReduction));
            if (CurrentMana < actualCost) return false;

            CurrentMana -= actualCost;
            entity.WatchedAttributes.MarkPathDirty($"{AttrKey}.currentMana");
            return true;
        }

        public void RestoreMana(float amount)
        {
            if (amount <= 0f) return;
            CurrentMana += amount;
            entity.WatchedAttributes.MarkPathDirty($"{AttrKey}.currentMana");
        }

        public List<(string Label, string Value)> GetMagicalStatLines()
        {
            return new List<(string Label, string Value)>
            {
                ("Mana", $"{CurrentMana:0.0}/{EffectiveMaxMana:0.0}"),
                ("Regen", $"{EffectiveRegen:0.0}/s"),
                ("Cost Reduction", $"{EffectiveCostReduction * 100f:0.0}%"),
                ("Spell Power", $"{EffectiveSpellPower:0.00}x")
            };
        }
    }
}
