using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HellSchool
{
    /// <summary>
    /// Creates and caches cartoon materials at runtime. Uses the HellSchool/Toon
    /// shader (Built-in pipeline). If the project runs URP/HDRP, falls back to that
    /// pipeline's lit shader so nothing turns pink.
    /// </summary>
    public static class ToonMaterials
    {
        static Shader shader;
        static bool toon;
        static readonly Dictionary<long, Material> cache = new Dictionary<long, Material>();

        public const float OutlineThin = 0.012f;
        public const float OutlineNormal = 0.025f;
        public const float OutlineBold = 0.035f;

        static void Init()
        {
            if (shader != null) return;
            bool srp = GraphicsSettings.currentRenderPipeline != null;
            if (!srp)
            {
                shader = Shader.Find("HellSchool/Toon");
                toon = shader != null && shader.isSupported;
            }
            if (!toon)
            {
                shader = Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("HDRP/Lit")
                         ?? Shader.Find("Standard");
            }
        }

        public static Material Get(Color c, float outline = OutlineNormal)
        {
            Init();
            Color32 c32 = c;
            long key = ((long)c32.r << 40) | ((long)c32.g << 32) | ((long)c32.b << 24) | (long)Mathf.RoundToInt(outline * 10000f);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(shader) { name = $"Toon_{ColorUtility.ToHtmlStringRGB(c)}" };
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (toon && m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", outline);
            cache[key] = m;
            return m;
        }

        public static void ClearCache() => cache.Clear();
    }
}
