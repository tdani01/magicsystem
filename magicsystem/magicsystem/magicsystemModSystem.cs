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
using magicsystem.Glyphs.Handlers;

using System.Globalization;
using System;

using Newtonsoft.Json.Linq;
using System.Collections.Generic;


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
            // ============= REGISTERS =============
            // 
            // ============= EntityBehavior =============
            api.RegisterEntityBehaviorClass("magicsystem.Mana",     typeof(EntityBehaviorMana));
            // ============= Item =============
            api.RegisterItemClass("magicsystem.wand",               typeof(ItemWand));
            // ============= Glyphs =============
            Glyphs.RegisterGlyphClass("magicsystem.Glyphs.Self",    typeof(GlyphSelf));
            Glyphs.RegisterGlyphClass("magicsystem.Glyphs.Touch",   typeof(GlyphTouch));
            Glyphs.RegisterGlyphClass("magicsystem.Glyphs.Amplify", typeof(GlyphAmplify));
            Glyphs.RegisterGlyphClass("magicsystem.Glyphs.Heal",    typeof(GlyphHeal));
            Glyphs.RegisterGlyphClass("magicsystem.Glyphs.Harm",    typeof(GlyphHarm));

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
            // /mana mods -> Lists modifiers
            // /mana clearmod <sourceId> -> removes a stat modifier by sourceId
            // /mana clearall -> Removes all stat modifiers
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

                        EnumModifierType modType = TypeStr.ToLower() switch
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
                     .EndSubCommand()

                     .BeginSubCommand("clearall")
                     .WithDescription("Remove all stat modifiers")
                     .HandleWith(args =>
                     {
                         var mana = GetManaBehavior(args);
                         if (mana == null) return TextCommandResult.Error("Mana behavior not found on player.");

                         mana.RemoveAllModifiers();
                         return TextCommandResult.Success("Removed all stat modifiers.");
                     })
                     .EndSubCommand()

                     .BeginSubCommand("clearallforstat")
                     .WithDescription("Remove all stat modifiers for a specific stat")
                     .WithArgs(parsers.Word("statid"))
                     .HandleWith(args =>
                     {
                         var mana = GetManaBehavior(args);
                         if (mana == null) return TextCommandResult.Error("Mana behavior not found on player.");
                         string statId = (string)args[0];
                         mana.RemoveAllModifiersForStat(statId);
                         return TextCommandResult.Success($"Removed all modifiers for stat '{statId}'.");
                     })
                     .EndSubCommand()

                    .BeginSubCommand("fg")
                    .WithDescription("Fire an ordered sequence of glyphs, e.g. /mana fg self heal amplify")
                    .WithArgs(_sapi?.ChatCommands.Parsers.All("glyphs"))
                    .HandleWith(args =>
                    {
                        var playerEntity = args.Caller.Entity as EntityAgent;
                        if (playerEntity == null) return TextCommandResult.Error("Only an entity can cast glyphs.");

                        string raw = (args[0] as string)?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(raw)) return TextCommandResult.Error("Usage: /mana fg <glyph1> <glyph2> ...");

                        // Accepts space or comma/bracket separated arrays ("self amplify heal") or ("[self, amplify, heal]") or ("self,amplify,heal")
                        string[] tokens = raw
                            .Trim('[',']')
                            .Split(new[] { ' ', ','}, StringSplitOptions.RemoveEmptyEntries);
                        var chain = new List<GlyphDefinition>();
                        foreach (string token in tokens)
                        {
                            if (!Glyphs.TryGet(token.Trim(), out var glyph) || glyph == null) 
                                return TextCommandResult.Error($"Unknown glyph: '{token}'.");
                            chain.Add(glyph);                            
                        }

                        if (!SpellEngine.TryCast(_sapi!, playerEntity, chain, out string err))
                            return TextCommandResult.Error(err);

                        return TextCommandResult.Success($"Cast spell: {string.Join(" -> ", tokens)}");
                    })
                    .EndSubCommand()
                    
                    .BeginSubCommand("mods")
                    .WithDescription("List all active stat modifieres")
                    .HandleWith(args =>
                    {
                        if (args.Caller.Entity is not EntityAgent entity) 
                            return TextCommandResult.Error("Only an entity has stat modifiers.");

                        var mana = EnsureManaBehavior(entity);

                        // Replace "modifiers" with the actual collection on mana behav, if named differently
                        var modifiers = mana.Modifiers;
                        if (modifiers == null || modifiers.Count == 0)
                            return TextCommandResult.Success("No active mana stat modifiers.");

                        var lines = new List<string> { $"Active mana stat modifiers ({modifiers.Count}):" };
                        foreach (var mod in modifiers)
                            lines.Add($"- [{mod.SourceId}] {mod.StatId} ({mod.Type}): {mod.Value}");
                        return TextCommandResult.Success(string.Join("\n", lines));
                    })
                    .EndSubCommand()
                    ;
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
