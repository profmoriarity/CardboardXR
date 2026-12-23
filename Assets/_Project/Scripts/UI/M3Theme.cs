using UnityEngine;

namespace CardboardXR.UI
{
    // The UI's design tokens: Material Design for XR's sizes, type scale and roles
    // (developer.android.com/design/ui/xr), with a glass color scheme and rounder shapes in the manner
    // of visionOS, and how big a dp is in the world.
    //   Android XR sizes UI in dp, at 0.868 dmm each; a dmm is a millimeter seen from a meter away, so
    //   1 dp at distance d is 0.868 d mm. A phone in a Cardboard viewer has about half a headset's
    //   pixels per degree, so everything is CardboardScale times bigger than that: 14 dp text, XR's
    //   smallest, would otherwise be about 9 pixels tall per eye. Proportions are untouched.
    // World-space canvases here use one canvas unit per dp (see M3Canvas), so sizes in code are dp.
    public static class M3Theme
    {
        public const float k_DpToDmm = 0.868f;
        public const float k_DefaultCardboardScale = 1.6f;

        // Set at startup from the "uiScale" launch option (percent); see UiScaleOption.
        public static float CardboardScale { get; set; } = k_DefaultCardboardScale;

        // Where Android XR puts a panel: 1.75 m away, its middle 5 degrees below eye level.
        public const float k_PanelDistance = 1.75f;
        public const float k_PanelPitch = -5f;
        // Nearer than that, for the app's own overlay (the settings panel), so it's always in front of
        // a scene's panels rather than cutting through them. Sizes are angular, so it looks the same.
        public const float k_OverlayDistance = 1.25f;

        public static float DpToMeters(float dp, float distance) => dp * k_DpToDmm * 1e-3f * distance * CardboardScale;

        // A glass scheme in the manner of visionOS, under Material's role names so the components keep
        // theirs: panels are dark translucent glass that the room (or the scene) shows through, controls
        // sit on them as lighter translucent platters, and what's chosen or prominent turns white with
        // dark content. There's no blur behind the glass, which a phone can't spare the frames for, so
        // the panels are darker and less clear than real frosted glass to keep text readable over a
        // bright room. Colors with alpha are meant to be drawn over a panel; Over composites them.
        public static readonly Color Primary = Hex(0xF5F5F7);
        public static readonly Color OnPrimary = Hex(0x1D1D1F);
        public static readonly Color PrimaryContainer = Hex(0x0A84FF);
        public static readonly Color OnPrimaryContainer = Hex(0xFFFFFF);
        public static readonly Color SecondaryContainer = new(1f, 1f, 1f, 0.14f);
        public static readonly Color OnSecondaryContainer = Hex(0xFFFFFF);
        public static readonly Color Surface = new(0.09f, 0.09f, 0.10f, 0.84f);
        public static readonly Color SurfaceContainer = new(0.16f, 0.16f, 0.18f, 0.76f);
        public static readonly Color SurfaceContainerHigh = new(0.23f, 0.23f, 0.26f, 0.84f);
        public static readonly Color SurfaceContainerHighest = new(1f, 1f, 1f, 0.10f);
        public static readonly Color OnSurface = Hex(0xFFFFFF);
        public static readonly Color OnSurfaceVariant = new(0.92f, 0.92f, 0.96f, 0.74f);
        public static readonly Color Outline = new(1f, 1f, 1f, 0.38f);
        public static readonly Color OutlineVariant = new(1f, 1f, 1f, 0.16f);
        public static readonly Color Error = Hex(0xFF6961);
        public static readonly Color InverseSurface = new(0.96f, 0.96f, 0.97f, 0.94f);
        public static readonly Color InverseOnSurface = Hex(0x1D1D1F);
        // The bright line around a glass panel's edge, where real glass catches the light.
        public static readonly Color GlassRim = new(1f, 1f, 1f, 0.30f);

        // State layers: the content color at these opacities over the container. Twice Material's 8% and
        // 10%: through a phone in a viewer, at about half a headset's pixels per degree, those were
        // too faint to tell hovered from not.
        public const float k_HoverOpacity = 0.16f;
        public const float k_PressedOpacity = 0.2f;
        // Disabled: content at 38%, container at 12% of on-surface.
        public const float k_DisabledContent = 0.38f;
        public const float k_DisabledContainer = 0.12f;

        // Corner radii, in dp. Full rounds a shape's shorter side.
        public const float k_ShapeFull = 1000f;
        public const float k_ShapePanel = 46f;
        public const float k_ShapeDialog = 36f;
        public const float k_ShapeLarge = 22f;
        public const float k_ShapeCard = 18f;
        public const float k_ShapeSmall = 12f;

        // Spatial elevation, in dp toward the viewer.
        public const float k_ElevationOrbiter = 16f;
        public const float k_ElevationPopup = 32f;
        public const float k_ElevationDialog = 56f;

        // Targets: 56 dp, 8 dp apart.
        public const float k_Target = 56f;
        public const float k_TargetGap = 8f;

        public enum Type
        {
            HeadlineSmall,
            TitleLarge,
            TitleMedium,
            BodyLarge,
            BodyMedium,
            LabelLarge,
        }

        // Size in dp, and whether it's set in the medium weight. Nothing under 14 dp, XR's minimum.
        public static (float size, bool medium) Style(Type type) => type switch
        {
            Type.HeadlineSmall => (24f, false),
            Type.TitleLarge => (22f, false),
            Type.TitleMedium => (16f, true),
            Type.BodyLarge => (16f, false),
            Type.BodyMedium => (14f, false),
            _ => (14f, true),
        };

        // WCAG contrast ratio between two colors, for checking pairs of roles.
        public static float Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        static float Luminance(Color c)
        {
            static float Channel(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);
        }

        // A translucent color drawn over an opaque one, as the eye gets it: for checking the contrast of
        // content on glass, whose own color depends on what's behind it.
        public static Color Over(Color top, Color under)
        {
            var a = Mathf.Clamp01(top.a);
            return new Color(Mathf.Lerp(under.r, top.r, a), Mathf.Lerp(under.g, top.g, a), Mathf.Lerp(under.b, top.b, a), 1f);
        }

        public static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        static Color Hex(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
