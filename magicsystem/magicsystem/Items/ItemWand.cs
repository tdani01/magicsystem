using System;
using System.Collections.Generic;
using System.Text;

using Vintagestory.API.Common;
using Vintagestory.API.Server;
using magicsystem.Behaviors;
using Vintagestory.API.Config;

namespace magicsystem.Items
{
    internal class ItemWand : Item
    {
        private float ManaCost => Attributes?["manaCost"]?.AsFloat(20f) ?? 20;

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            if (!firstEvent)
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            var mana = byEntity?.GetBehavior<EntityBehaviorMana>();
            if (mana == null)
            {
                api.Logger.Warning("[MAGICSYSTEM] Simple wand: EntityBehaviorMana was NULL on player!");
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            // Tell VS this item handled the right click so it doesn't interact the blocks behind it
            handling = EnumHandHandling.PreventDefault;

            if (api.Side == EnumAppSide.Server)
            {
                if (mana.TryConsumeMana(ManaCost))
                {
                    if (byEntity is EntityPlayer entityplayer && entityplayer.Player is IServerPlayer serverPlayer)
                    {
                        serverPlayer.SendMessage(
                            GlobalConstants.GeneralChatGroup,
                            $"Cast spell! Remaining mana: {mana.CurrentMana:0.0}/{mana.EffectiveMaxMana:0.0}",
                            EnumChatType.Notification
                        );
                    }
                    // TODO: Spawn projectile, heal, apply buff/effect etc. [SPELL]
                }
                else
                {
                    if (byEntity is EntityPlayer entityPlayer && entityPlayer.Player is IServerPlayer serverPlayer)
                    {
                        serverPlayer.SendMessage(
                            GlobalConstants.GeneralChatGroup,
                            $"Not enough mana!",
                            EnumChatType.Notification
                        );
                    }
                }
            }
        }
    }
}
