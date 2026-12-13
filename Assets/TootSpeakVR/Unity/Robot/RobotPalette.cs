using UnityEngine;

namespace TootSpeak.VR.Unity.Robot
{
    /// <summary>
    /// Single source of truth for the project's art direction (craft-game-floors art bible):
    /// "Serene futuristic study nook: soft rounded pearl-ceramic binocular robot, warm amber optics,
    ///  cool slate shadows, frosted-glass editorial UI with a single celadon accent."
    /// </summary>
    public static class RobotPalette
    {
        public static readonly Color Ink = FromHex("141A24");
        public static readonly Color Mist = FromHex("232C3B");
        public static readonly Color MistLight = FromHex("323E52");
        public static readonly Color Ceramic = FromHex("E8E6DF");
        public static readonly Color CeramicShadow = FromHex("B8B8B2");
        public static readonly Color Graphite = FromHex("5A6472");
        public static readonly Color Brass = FromHex("D4A364");
        public static readonly Color Celadon = FromHex("8FB8A8");
        public static readonly Color CeladonGlow = FromHex("A6E3CC");
        public static readonly Color RoseQuartz = FromHex("D98C8C");
        public static readonly Color Paper = FromHex("F4F1EA");
        public static readonly Color GlassTint = new Color(0.13f, 0.17f, 0.23f, 0.88f);

        public static Material CreateLit(string name, Color color, float metallic = 0f, float smoothness = 0.45f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name, color = color };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        public static Material CreateEmissive(string name, Color baseColor, Color emission, float intensity = 1.6f)
        {
            var mat = CreateLit(name, baseColor, 0.1f, 0.7f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission * intensity);
            return mat;
        }

        private static Color FromHex(string hex)
        {
            ColorUtility.TryParseHtmlString($"#{hex}", out Color c);
            return c;
        }
    }
}
