using UnityEngine;
using UnityEngine.Rendering;

namespace HorizonVR
{
    /// <summary>
    /// Single source of truth for the HorizonVR Humanoid Avatar palette
    /// (satin white ceramic armor, dark carbon undersuit, metallic cobalt blue, crimson accents, brushed silver face, cyan optics).
    /// </summary>
    public static class HorizonPalette
    {
        // Pedestal & Studio Backdrop
        public static readonly Color Floor = Hex("#262D38");
        public static readonly Color FloorAccent = Hex("#313A47");
        public static readonly Color PedestalOuter = Hex("#151921");
        public static readonly Color PedestalInner = Hex("#DCE3EC");
        public static readonly Color ShadowNavy = Hex("#121721");

        // Avatar Body Armor (Image 1) & Orion Pax Head (Image 2)
        public static readonly Color ArmorWhite = Hex("#EEF2F7");
        public static readonly Color UnderframeDark = Hex("#1C212B");
        public static readonly Color JointMetal = Hex("#3A4352");
        public static readonly Color ArmorBlue = Hex("#1B5299");
        public static readonly Color HelmetBlue = Hex("#185E9E");
        public static readonly Color ArmorRed = Hex("#C82B3A");
        public static readonly Color FaceSilver = Hex("#CFD6E0");
        public static readonly Color FaceWarmSilver = Hex("#D7CFCB");
        public static readonly Color CrestGunmetal = Hex("#5D6674");
        public static readonly Color ScreenGlass = Hex("#0E1722");

        // Avatar Optics & Feedback States (FR6 / NFR3 / NFR4)
        public static readonly Color StateIdle = Hex("#2CE2FF");
        public static readonly Color StateListening = Hex("#4DB8FF");
        public static readonly Color StateThinking = Hex("#9E7BFF");
        public static readonly Color StateTalking = Hex("#38E89A");
        public static readonly Color StateClarifying = Hex("#FFB838");
        public static readonly Color StateActing = Hex("#2CE2FF");
        public static readonly Color StateRejected = Hex("#F24957");

        // UI & Text Tokens
        public static readonly Color UiSurface = Hex("#131D2B");
        public static readonly Color UiTextPrimary = Hex("#F0F5FA");
        public static readonly Color UiTextMuted = Hex("#9FB3CC");

        public static Color WithAlpha(Color c, float a)
        {
            return new Color(c.r, c.g, c.b, a);
        }

        public static Color Hex(string htmlHex)
        {
            return ColorUtility.TryParseHtmlString(htmlHex, out var c)
                ? c
                : new Color(0.17f, 0.89f, 1f, 1f);
        }

        public static Material CreateLitMaterial(string name, Color baseColor, float smoothness = 0.55f, float metallic = 0.1f, Color? emission = null, float emissionIntensity = 1.8f)
        {
            Material mat;
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null)
            {
                mat = new Material(rp.defaultMaterial);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
            }

            mat.name = name;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value * emissionIntensity);
            }
            return mat;
        }
    }
}
