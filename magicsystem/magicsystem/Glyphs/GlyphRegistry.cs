using System;
using System.Collections.Generic;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace magicsystem.Glyphs
{

    public class GlyphRegistry
    {
        private readonly Dictionary<string, GlyphDefinition> _byFullCode = new Dictionary<string, GlyphDefinition>(StringComparer.OrdinalIgnoreCase);
        
        public IReadOnlyDictionary<string, GlyphDefinition> All => _byFullCode;

        public void Clear()
        {
            _byFullCode.Clear();
        }

        public void LoadFromAssets(ICoreAPI api)
        {
            Clear();

            // scans for every loaded mod/domain that has assets/<domain>/glyphs/*.json and loads them
            var assets = api.Assets.GetMany("glyphs/");
            foreach( var asset in assets)
            {
                if (!asset.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;

                try
                {
                    var dto = asset.ToObject<GlyphJsonDto>();
                    if (dto == null || string.IsNullOrWhiteSpace(dto.Code)) continue;

                    AssetLocation fullCode = dto.Code.Contains(':')
                        ? new AssetLocation(dto.Code)
                        : new AssetLocation(asset.Location.Domain, dto.Code);
                    EnumGlyphCategory category = ParseCategory(dto.Category);

                    var def = new GlyphDefinition
                    {
                        Code = fullCode,
                        Category = category,
                        ManaCost = Math.Max(0f, dto.ManaCost),
                        Handler = dto.Handler,
                        Attributes = new JsonObject(dto.Attributes ?? new JObject())
                    };
                    _byFullCode[fullCode.ToShortString()] = def;
                }
                catch (Exception ex)
                {
                    api.Logger.Error($"[MAGIC SYSTEM] Failed to parse glyph asset '{asset.Location}': {ex.Message}");
                }
            }
            api.Logger.Notification($"[MAGIC SYSTEM] Loaded {_byFullCode.Count} glyph definitions from assets.");
        }

        public bool TryGet(string codeOrShortString, out GlyphDefinition? glyph)
        {
            if (_byFullCode.TryGetValue(codeOrShortString, out glyph)) return true;
            if (!codeOrShortString.Contains(':')) 
                return _byFullCode.TryGetValue($"magicsystem:{codeOrShortString}", out glyph);
            glyph = null;
            return false;
        }

        private static EnumGlyphCategory ParseCategory(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return EnumGlyphCategory.Effect;

            return raw.Trim().ToLowerInvariant() switch
            {
                "form" => EnumGlyphCategory.Form,
                "augment" => EnumGlyphCategory.Augment,
                "effect" => EnumGlyphCategory.Effect,
                _ => EnumGlyphCategory.Effect
            };                  
        }
    }
}