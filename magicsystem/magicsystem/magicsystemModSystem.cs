using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

using magicsystem.Behaviors;
using magicsystem.Stats;
using magicsystem.Items;
using magicsystem.GUI;
using magicsystem.Glyphs;

using System.Globalization;
using System.ComponentModel;
using System;

using Newtonsoft.Json.Linq;
using Vintagestory.GameContent;
using System.Runtime.CompilerServices;

namespace magicsystem
{
    public class magicsystemModSystem : ModSystem
    {
        private ICoreServerAPI? _sapi;
        private ICoreClientAPI? _capi;


        private GuiDialogMagicalStats? _magicalStatsDialog;
        public GlyphRegistry Glyphs {get; } = new GlyphRegistry();

        public override void AssetsLoaded(ICoreAPI api)
        {
            base.AssetsLoaded(api);
            Glyphs.LoadFromAssets(api);
        }

        public override void Start(ICoreAPI api)
        {
            base.Start(api);
            api.RegisterEntityBehaviorClass("magicsystem.Mana", typeof(EntityBehaviorMana));
            api.RegisterItemClass("magicsystem.wand", typeof(ItemWand));


            Mod.Logger.Notification("Hello from template mod: " + api.Side);
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            base.StartServerSide(api);
            _sapi = api;
            api.Event.OnEntitySpawn += OnEntityCreated;
            api.Event.OnEntityLoaded += OnEntityCreated;
            Mod.Logger.Notification("Hello from template mod server side: " + Lang.Get("magicsystem:hello"));

            RegisterServerCommands(api);
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            api.Event.OnEntitySpawn += OnEntityCreated;
            api.Event.OnEntityLoaded += OnEntityCreated;

            Mod.Logger.Notification("Hello from template mod client side: " + Lang.Get("magicsystem:hello"));
            _capi = api;

            _magicalStatsDialog = new GuiDialogMagicalStats(api);
            api.Input.RegisterHotKey(
                "magicsystem-magical-stats",
                "Open Magical Stats",
                GlKeys.M,
                HotkeyType.GUIOrOtherControls
            );
            api.Input.SetHotKeyHandler("magicsystem-magical-stats", _ => 
            { 
                if (_magicalStatsDialog.IsOpened())
                {
                    _magicalStatsDialog.TryClose();
                    api.Logger.Notification("Closed magical stats dialog");
                }
                else
                {
                    _magicalStatsDialog.TryOpen();
                    api.Logger.Notification("Opened magical stats dialog");
                }

                return true;
            });
        }

        private void OnEntityCreated(Entity entity)
        {
            if (entity.Code?.Path != "player") return;
            if (entity.HasBehavior<EntityBehaviorMana>()) return;

            entity.AddBehavior(new EntityBehaviorMana(entity));

            if (entity is EntityPlayer)
            {
                EnsureManaBehavior(entity);
            }
        }    

        private void RegisterServerCommands(ICoreServerAPI api)
        {
            var parsers = api.ChatCommands.Parsers;

            // /mana -> shows current / max mana and active stats
            // /mana spend <amount> -> tests spending mana
            // /mana mod <sourceId> <statId> <flat|percentadd|percentmult> <value> -> adds a test stat modifier
            // /mana clearmod <sourceId> -> removes a stat modifier by sourceId
            api.ChatCommands
                .Create("mana")
                .WithDescription("Inspect or test player mana and stat modifiers")
                .RequiresPlayer()
                .RequiresPrivilege(Privilege.chat)
                .HandleWith(args =>
                {
                    var mana = GetManaBehavior(args);
                    if (mana == null) return TextCommandResult.Error("Mana behavior not found for player.");

                    return TextCommandResult.Success(
                        $"Mana: {mana.CurrentMana:0.0}/{mana.EffectiveMaxMana:0.0} | "+
                        $"Regen: {mana.EffectiveRegen:0.0}/s | "+
                        $"CostReduction: {mana.EffectiveCostReduction * 100f:0.0} | " +
                        $"SpellPower: {mana.EffectiveSpellPower:0.00}x"
                    );
                })
                .BeginSubCommand("spend")
                    .WithDescription("Spend mana (respect cost reduction)")
                    .WithArgs(parsers.Float("amount"))
                    .HandleWith(args =>
                    {
                        var mana = GetManaBehavior(args);
                        if (mana == null) return TextCommandResult.Error("Mana behavior not found for player.");

                        float cost = (float)args[0];
                        bool ok = mana.TryConsumeMana(cost);
                        return ok
                            ? TextCommandResult.Success($"Spent {cost:0.0} mana. Remaining: {mana.CurrentMana:0.0}/{mana.EffectiveMaxMana:0.0}")
                            : TextCommandResult.Error($"Not enough mana ({mana.CurrentMana:0.0} available.");
                    })
                .EndSubCommand()
                .BeginSubCommand("mod")
                    .WithDescription("Add/replace a stat modifier: /mana mod <sourceId> <statId> <flat|percentadd|percentmult> <value>")
                    .WithArgs(
                        parsers.Word("sourceId"),
                        parsers.Word("statId"),
                        parsers.Word("modifierType"),
                        parsers.Float("value")
                    )
                    .HandleWith(args =>
                    {
                        var mana = GetManaBehavior(args);
                        if (mana == null) return TextCommandResult.Error("Mana behavior not found on player.");

                        string sourceId = (string)args[0];
                        string statId = (string)args[1];
                        string TypeStr = (string)args[2];
                        float value = (float)args[3];

                        EnumModifierType modType = TypeStr switch
                        {
                            "flat" => EnumModifierType.Flat,
                            "percentadd" => EnumModifierType.PercentAdd,
                            "percentmult" => EnumModifierType.PercentMult,
                            _ => (EnumModifierType)(-1)
                        };

                        if ((int)modType == -1)
                        {
                            return TextCommandResult.Error($"Type must be one of: flat, percentadd, percentmult");
                        }
                        mana.AddOrReplaceModifier(new StatModifier(sourceId, statId, modType, value));
                        return TextCommandResult.Success(
                            $"Applied {modType} ({value.ToString(CultureInfo.InvariantCulture)}) to '{statId}' from '{sourceId}'."
                        );
                    })
                    .EndSubCommand()
                    .BeginSubCommand("clearmod")
                        .WithDescription("Remove modifiers by sourceId")
                        .WithArgs(parsers.Word("sourceid"))
                        .HandleWith(args =>
                        {
                            var mana = GetManaBehavior(args);
                            if (mana == null) return TextCommandResult.Error("Mana behavior not found on player.");

                            string sourceId = (string)args[0];
                            mana.RemoveModifierBySource(sourceId);
                            return TextCommandResult.Success($"Removed modifiers from source '{sourceId}'.");
                        })
                        .EndSubCommand();
        }

        private static EntityBehaviorMana? GetManaBehavior(TextCommandCallingArgs args)
        {
            var player = args.Caller.Player as IServerPlayer;
            return player?.Entity?.GetBehavior<EntityBehaviorMana>();
        }

        public override void Dispose()
        {
            base.Dispose();
            if (_sapi != null)
            {
                _sapi.Event.OnEntitySpawn -= OnEntityCreated;
                _sapi.Event.OnEntityLoaded -= OnEntityCreated;
            }
            if (_capi != null)
            {
                _capi.Event.OnEntitySpawn -= OnEntityCreated;
                _capi.Event.OnEntityLoaded -= OnEntityCreated;
            }
        }        

        public static EntityBehaviorMana EnsureManaBehavior(Entity entity)
        {
            var existing = entity.GetBehavior<EntityBehaviorMana>();
            if (existing != null) return existing;

            var behavior = new EntityBehaviorMana(entity);
            behavior.Initialize(entity.Properties, new JsonObject(new JObject()));
            entity.AddBehavior(behavior);
            return behavior;
        }

        static magicsystemModSystem()
        {
            AssetCategory.categories["glyphs"] = new AssetCategory("glyphs", true, EnumAppSide.Universal);
        }
    }
}
