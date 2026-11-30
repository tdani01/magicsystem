using System;
using System.Collections.Generic;
using System.Text;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
namespace magicsystem.Glyphs
{
    public enum EnumGlyphCategory
    {
        Form,
        Augment,
        Effect
    }
    public class GlyphDefinition
    {
        public AssetLocation Code { get; set; } = null!;
        public EnumGlyphCategory Category { get; set; }
        public float ManaCost { get; set; }
        public string? Handler { get; set; }
        public JsonObject Attributes { get; set; } = new JsonObject(null);
        public GlyphLogic? Logic { get; set; }

        public string GetDisplayName()
        {
            if (Code == null) return string.Empty;
            return Lang.Get($"{Code.Domain}:glyph-{Code.Path}");
        }
        public string GetDescription()
        {
            if (Code == null) return string.Empty;
            return Lang.Get($"{Code.Domain}:glyphdesc-{Code.Path}");
        }        
    }
    public sealed class GlyphJsonDto
    {
        public string? Code { get; set; }
        public string? Category { get; set; }
        public float ManaCost { get; set; }
        public string? Handler { get; set; }
        public JObject? Attributes { get; set; }
    }
}
