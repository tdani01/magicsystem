using System.Collections.Generic;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace magicsystem.Glyphs
{
    public static class SpellEngine
    {
        public static bool TryCast(
            ICoreAPI api,
            EntityAgent caster,
            IReadOnlyList<GlyphDefinition> chain,
            out string errorMessage,
            BlockSelection? blockSel = null,
            EntitySelection? entitySel = null)
        {
            errorMessage = string.Empty;

            if (chain == null || chain.Count == 0)
            {
                errorMessage = "Spell chain is empty";
                return false;
            }

            if (chain[0].Category != EnumGlyphCategory.Form || chain[0].Logic is not FormGlyphLogic)
            {
                errorMessage = "A spell must begin with a Form glyph (e.g. self, touch).";
                return false;
            }

            float totalBaseCost = 0f;
            foreach (var glyph in chain)
            {
                totalBaseCost += glyph.ManaCost;
            }

            var mana = magicsystemModSystem.EnsureManaBehavior(caster);
            if (!mana.TryConsumeMana(totalBaseCost))
            {
                float needed = totalBaseCost * (1f - mana.EffectiveCostReduction);
                errorMessage = $"Not enough mana (need {needed:0.0}, have {mana.CurrentMana:0.0})";
                return false;
            }

            var ctx = new SpellCastContext
            {
                Api = api,
                Caster = caster,
                Mana = mana,
                BlockSel = blockSel,
                EntitySel = entitySel,
                PowerMultiplier = mana.EffectiveSpellPower,
                RangeBonus = 0f,
                AmplifyLevel = 0
            };

            RunChain(ctx, chain, 0);
            return true;
        }

        public static void RunChain(SpellCastContext ctx, IReadOnlyList<GlyphDefinition> chain, int startIndex)
        {
            var runningCtx = ctx;

            for (int i = startIndex; i < chain.Count; i++)
            {
                var logic = chain[i].Logic;
                if (logic == null) continue;
                if (logic is AugmentGlyphLogic augment)
                    augment.ApplyAugment(ref runningCtx);
                else if (logic is FormGlyphLogic form)
                {
                    form.CastForm(runningCtx, chain, i+1 );
                    return;
                }
                else if (logic is EffectGlyphLogic effect)
                {
                    effect.ApplyEffect(runningCtx);
                }
            }
        }
    }
}
