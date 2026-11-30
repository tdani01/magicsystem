using System;
using System.Collections.Generic;
using System.Text;
using System.Transactions;

using magicsystem.Behaviors;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace magicsystem.GUI
{
    public class GuiDialogMagicalStats : GuiDialog
    {
        private const string DialogKey = "magicsystem-magical-stats";
        private const double LabelColWidth = 175.0;
        private const double ColGap = 16.0;
        private const double MinValColWidth = 100.0;

        private long _tickListenerId;
        private double _currentValColWidth = MinValColWidth;

        public override string ToggleKeyCombinationCode => DialogKey;
        public GuiDialogMagicalStats(ICoreClientAPI capi) : base(capi)
        {
            //ComposeDialog(MinValColWidth);
        }

        public override bool TryOpen()
        {
            if (SingleComposer == null)
            {
                ComposeDialog(_currentValColWidth);
            }

            bool opened = base.TryOpen();
            if (opened)
            {
                UpdateValues();
                _tickListenerId = capi.Event.RegisterGameTickListener(_ => UpdateValues(), 200);
            }
            //ComposeDialog(_currentValColWidth);
            return opened;
            
        }

        public override bool TryClose()
        {
            if (_tickListenerId != 0)
            {
                capi.Event.UnregisterGameTickListener(_tickListenerId);
                _tickListenerId = 0;
            }
            return base.TryClose();
        }

        private void ComposeDialog(double valColWidth)
        {
            
            List<(string Label, string Value)> stats = new();
            var mana = capi.World?.Player?.Entity != null
                ? magicsystemModSystem.EnsureManaBehavior(capi.World.Player.Entity)
                : null;

            if (mana != null)
            {
                stats = mana.GetMagicalStatLines();
            }
            else
            {
                capi.Logger.Warning("[MAGICSYSTEM] GuiDialogMagicalStats: EntityBehaviorMana was NULL on player!");
            }            
            SingleComposer?.Dispose(); // just for safety, in case this is called multiple times
            _currentValColWidth = valColWidth;
            double totalContentWidth = LabelColWidth + ColGap + valColWidth;

            var labels = new[]
            {
                ("stat-mana", "Mana"),
                ("stat-regen", "Mana Regen" ),
                ("stat-cost", "Mana Cost Reduction" ),
                ("stat-power", "Spell Power" )
            };

            double rowHeight = 28.0;
            double totalContentHeight = labels.Length * rowHeight;

            ElementBounds dialogBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.LeftMiddle)
                .WithFixedPosition(20, 0);

            ElementBounds contentBounds = ElementBounds.Fixed(0, 28, totalContentWidth, totalContentHeight);

            ElementBounds bgBounds = ElementBounds.Fill
                .WithFixedPadding(GuiStyle.ElementToDialogPadding)
                .WithChild(contentBounds);
            bgBounds.BothSizing = ElementSizing.FitToChildren;

            var composer = capi.Gui
                .CreateCompo(DialogKey, dialogBounds)
                .AddDialogBG(bgBounds, true)
                .AddDialogTitleBar("Magical", () => TryClose())
                .BeginChildElements(contentBounds);

            double y = 0;
            foreach( var( key, label) in stats)
            {
                ElementBounds labelBounds = ElementBounds.Fixed(0, y, LabelColWidth, 24);
                ElementBounds valueBounds = ElementBounds.Fixed(LabelColWidth + ColGap, y, valColWidth, 24);
                composer
                    .AddStaticText(key, CairoFont.WhiteSmallishText(), labelBounds)
                    .AddDynamicText
                    (label, 
                    CairoFont.WhiteSmallishText().WithOrientation(EnumTextOrientation.Right), 
                    valueBounds,
                    key
                );
                y += rowHeight;
            }
            SingleComposer = composer.EndChildElements().Compose();

            
        }

        public void UpdateValues()
        {
            if (!IsOpened() || SingleComposer == null) return;
            var playerEntity = capi.World?.Player?.Entity;
            if (playerEntity == null) return;
            
            var mana = magicsystemModSystem.EnsureManaBehavior(playerEntity);

            string manaText = $"{mana.CurrentMana:0.0} / {mana.EffectiveMaxMana:0.0}";
            string regenText = $"{mana.EffectiveRegen:0.0} / s";
            string costText = $"{mana.EffectiveCostReduction * 100f:0.0}%";
            string powerText = $"{mana.EffectiveSpellPower:0.00}x";

            double guiScale = Math.Max(0.5, RuntimeEnv.GUIScale);
            CairoFont font = CairoFont.WhiteDetailText();
            double neededWidth = MinValColWidth;
            foreach (string text in new[] { manaText, regenText, costText, powerText })
            {
                double unscaledWidth = (font.GetTextExtents(text).Width / guiScale) + 36.0;
                if (unscaledWidth > neededWidth)
                {
                    neededWidth = unscaledWidth;
                }
            }

            if (Math.Abs(neededWidth - _currentValColWidth) > 6.0) // Only recompose if the width difference is significant
            {
                ComposeDialog(neededWidth);
            }

            SetDynText("stat-mana", manaText);
            SetDynText("stat-regen", regenText);
            SetDynText("stat-cost", costText);
            SetDynText("stat-power", powerText);
        }

        private void SetDynText(string key, string text)
        {
            var elem = SingleComposer?.GetDynamicText(key);
            if (elem != null)
            {
                elem.SetNewText(text);
            }
        }
    }
}
