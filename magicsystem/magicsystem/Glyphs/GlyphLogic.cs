using System.Collections.Generic;

using magicsystem.Behaviors;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace magicsystem.Glyphs
{
    public struct SpellCastContext
    {
        public ICoreAPI Api;
        public EntityAgent Caster;
        public EntityBehaviorMana Mana;
        public BlockSelection? BlockSel;
        public EntitySelection? EntitySel;
        public float PowerMultiplier;
        public float RangeBonus;
        public int AmplifyLevel;
    }

    public abstract class  GlyphLogic
    {
        public GlyphDefinition Definition {get; private set;} = null!;
        public JsonObject Attributes => Definition.Attributes;

        public virtual void Initialize(GlyphDefinition definition, ICoreAPI api)
        {
            Definition = definition;
        }
    }    

    public abstract class FormGlyphLogic : GlyphLogic
    {
        public abstract void CastForm(
            SpellCastContext ctx,
            IReadOnlyList<GlyphDefinition> chain,
            int nextIndex
        );
    }

    public abstract class EffectGlyphLogic : GlyphLogic
    {
        public abstract void ApplyEffect(SpellCastContext ctx);
    }

    public abstract class AugmentGlyphLogic : GlyphLogic
    {
        public abstract void ApplyAugment(ref SpellCastContext ctx);
    }
}
