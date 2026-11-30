using System.Collections.Generic;

using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;


namespace magicsystem.Glyphs.Handlers
{
    public class CoreGlyphHandlers : FormGlyphLogic
    {
        public override void CastForm(SpellCastContext ctx, IReadOnlyList<GlyphDefinition> chain, int nextIndex)
        {
            var selfCtx = ctx;
            selfCtx.EntitySel = null;
            selfCtx.BlockSel = null;
            SpellEngine.RunChain(selfCtx, chain, nextIndex);
        }
    }

    public class GlyphSelf : FormGlyphLogic
    {
        public override void CastForm(SpellCastContext ctx, IReadOnlyList<GlyphDefinition> chain, int nextIndex)
        {
            var selfCtx = ctx;
            selfCtx.EntitySel = null;
            selfCtx.BlockSel = null;
            SpellEngine.RunChain(selfCtx, chain, nextIndex);
        }
    }

    public class GlyphTouch : FormGlyphLogic 
    {
        private float _baseRange= 4.5f;
        public override void Initialize(GlyphDefinition definition, ICoreAPI api)
        {
            base.Initialize(definition, api);
            _baseRange = Attributes["maxRange"].AsFloat(4.5f);
        }

        public override void CastForm(SpellCastContext ctx, IReadOnlyList<GlyphDefinition> chain, int nextIndex)
        {
            float reach = _baseRange + ctx.RangeBonus;

            BlockSelection? blockSel = ctx.BlockSel;
            EntitySelection? entitySel = ctx.EntitySel;

            if (blockSel == null && entitySel == null)
            {
                Vec3d fromPos = ctx.Caster.Pos.XYZ.Add(ctx.Caster.LocalEyePos);
                var lookDir = ctx.Caster.Pos.GetViewVector().Normalize();
                Vec3d toPos = fromPos.Clone().Add(lookDir.X * reach, lookDir.Y * reach, lookDir.Z * reach);

                ctx.Api.World.RayTraceForSelection(fromPos, toPos, ref blockSel, ref entitySel);
            }
            if (blockSel == null && entitySel == null) return;

            var touchCtx = ctx;
            touchCtx.BlockSel = blockSel;
            touchCtx.EntitySel = entitySel;
            SpellEngine.RunChain(touchCtx, chain, nextIndex);
        }        
    }
    public class GlyphAmplify : AugmentGlyphLogic
    {
        private float _powerBonus = 0.35f;
        public override void Initialize(GlyphDefinition definition, ICoreAPI api)
        {
            base.Initialize(definition, api);
            _powerBonus = Attributes["powerBonus"].AsFloat(0.35f);
        }

        public override void ApplyAugment(ref SpellCastContext ctx)
        {
            ctx.AmplifyLevel += 1;
            ctx.PowerMultiplier += _powerBonus;
        }
    }

    public class GlyphHeal : EffectGlyphLogic
    {
        private float _baseHeal = 4.0f;

        public override void Initialize(GlyphDefinition definition, ICoreAPI api)
        {
            base.Initialize(definition, api);
            _baseHeal = Attributes["healAmount"].AsFloat(4.0f);
        }

        public override void ApplyEffect(SpellCastContext ctx)
        {
            Entity target = ctx.EntitySel?.Entity ?? ctx.Caster;
            float amount = _baseHeal * ctx.PowerMultiplier;

            target.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Internal,
                Type = EnumDamageType.Heal,
            }, amount);
        }
    }

    public class GlyphHarm : EffectGlyphLogic
    {
        private float _baseHarm = 4.0f;
        public override void Initialize(GlyphDefinition definition, ICoreAPI api)
        {
            base.Initialize(definition, api);
            _baseHarm = Attributes["harmAmount"].AsFloat(4.0f);
        }
        public override void ApplyEffect(SpellCastContext ctx)
        {
            Entity target = ctx.EntitySel?.Entity ?? ctx.Caster;
            float amount = _baseHarm * ctx.PowerMultiplier;
            target.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Internal,
                Type = EnumDamageType.Gravity,
            }, amount);

        }
    }
}
