using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UObject = UnityEngine.Object;

namespace CodNameplates
{
    public enum MarkerIconStyle
    {
        DiamondBelow,
        DiamondLeft,
        DotBelow,
        None
    }

    public enum NameplateDisplayMode
    {
        NameAndIcon,
        NameOnly,
        IconOnly
    }

    public enum ProneAnchorMode
    {
        BodyCenter,
        Head,
        Shoulders
    }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.spangls.codnameplates";
        public const string PluginName = "CodNameplates";
        public const string PluginVersion = "1.0.0";

        private const string SectionGeneral = "1. General";
        private const string SectionCones = "2. Detection Cones & Cylinders";
        private const string SectionLongRange = "3. Long-Range Sniper ADS";
        private const string SectionTimers = "4. Timers";
        private const string SectionVisual = "5. Visual Style (MW 2019)";
        private const string SectionColors = "6. Bot Colors";

        internal static ManualLogSource Logger;

        // 1. General
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<float> HipfireMaxDistance;
        internal static ConfigEntry<float> AdsMaxDistance;
        internal static ConfigEntry<bool> FoliageBlocksSight;
        internal static ConfigEntry<bool> HidePmcsOnScavRun;

        // 2. Detection Cones & Cylinders
        internal static ConfigEntry<float> HipfireOuterConeAngle;
        internal static ConfigEntry<float> HipfireInnerConeAngle;
        internal static ConfigEntry<float> AdsOuterConeAngle;
        internal static ConfigEntry<float> AdsInnerConeAngle;
        internal static ConfigEntry<float> OuterMaxRadiusMeters;
        internal static ConfigEntry<float> InnerMaxRadiusMeters;
        internal static ConfigEntry<bool> ShowDebugCones;
        internal static ConfigEntry<Color> DebugOuterColor;
        internal static ConfigEntry<Color> DebugInnerColor;

        // 3. Long-Range Sniper ADS
        internal static ConfigEntry<bool> LongRangeAdsEnabled;
        internal static ConfigEntry<float> LongRangeAdsMaxDistance;
        internal static ConfigEntry<float> LongRangeAdsAngle;
        internal static ConfigEntry<float> LongRangeDirectRadiusMeters;
        internal static ConfigEntry<float> LongRangeRevealDelay;

        // 4. Timers
        internal static ConfigEntry<float> CoreRevealDelay;
        internal static ConfigEntry<float> InnerRevealDelay;
        internal static ConfigEntry<float> FadeInDuration;
        internal static ConfigEntry<float> FadeOutDuration;
        internal static ConfigEntry<bool> TrackBehindCoverDuringFade;

        // 5. Visual Style (MW 2019)
        internal static ConfigEntry<NameplateDisplayMode> DisplayMode;
        internal static ConfigEntry<MarkerIconStyle> IconStyle;
        internal static ConfigEntry<ProneAnchorMode> ProneAnchor;
        internal static ConfigEntry<int> FontSize;
        internal static ConfigEntry<bool> ScaleWithResolution;
        internal static ConfigEntry<float> VerticalOffsetMeters;
        internal static ConfigEntry<bool> ShowBackingGradient;
        internal static ConfigEntry<float> Opacity;
        internal static ConfigEntry<bool> ShowDistance;
        internal static ConfigEntry<bool> UppercaseNames;

        // 6. Bot Colors
        internal static ConfigEntry<Color> BossColor;
        internal static ConfigEntry<Color> GuardColor;
        internal static ConfigEntry<Color> RaiderColor;
        internal static ConfigEntry<Color> UsecColor;
        internal static ConfigEntry<Color> BearColor;
        internal static ConfigEntry<Color> ScavColor;
        internal static ConfigEntry<Color> TeammateColor;

        private NameplateManager _manager;

        public override void Load()
        {
            Logger = Log;
            BindConfig();
            ClassInjector.RegisterTypeInIl2Cpp<NameplateManager>();
            _manager = AddComponent<NameplateManager>();
            Log.LogInfo($"{PluginName} {PluginVersion} loaded.");
        }

        public override bool Unload()
        {
            if (_manager != null)
            {
                UObject.Destroy(_manager);
                _manager = null;
            }

            NameplateRenderer.Dispose();
            return true;
        }

        private void BindConfig()
        {
            // 1. General
            Enabled = Config.Bind(SectionGeneral, "Enabled", true,
                new ConfigDescription("Enable or disable enemy nameplates.", null,
                    new ConfigurationManagerAttributes { Order = 6 }));
            ToggleKey = Config.Bind(SectionGeneral, "Toggle Key", KeyCode.None,
                new ConfigDescription("Hotkey to toggle nameplates during a raid.", null,
                    new ConfigurationManagerAttributes { Order = 5 }));
            HipfireMaxDistance = Config.Bind(SectionGeneral, "Hipfire Max Distance (m)", 50f,
                new ConfigDescription("Max detection distance when not aiming down sights.",
                    new AcceptableValueRange<float>(5f, 300f),
                    new ConfigurationManagerAttributes { Order = 4 }));
            AdsMaxDistance = Config.Bind(SectionGeneral, "ADS Max Distance (m)", 180f,
                new ConfigDescription("Max standard detection distance when aiming down sights (ADS).",
                    new AcceptableValueRange<float>(15f, 500f),
                    new ConfigurationManagerAttributes { Order = 3 }));
            FoliageBlocksSight = Config.Bind(SectionGeneral, "Foliage Blocks Sight", true,
                new ConfigDescription("Include foliage layer in line-of-sight checks.", null,
                    new ConfigurationManagerAttributes { Order = 2 }));
            HidePmcsOnScavRun = Config.Bind(SectionGeneral, "Hide PMCs on Scav Run", false,
                new ConfigDescription("Do not show nameplates for PMCs while playing as a Scav.", null,
                    new ConfigurationManagerAttributes { Order = 1 }));

            // 2. Detection Cones & Cylinders
            HipfireOuterConeAngle = Config.Bind(SectionCones, "Hipfire Outer Cone Angle (deg)", 36f,
                new ConfigDescription("Full outer cone angle from hip for core body parts. Set to 180 for a pure cylinder right from the camera.",
                    new AcceptableValueRange<float>(1f, 180f),
                    new ConfigurationManagerAttributes { Order = 9 }));
            HipfireInnerConeAngle = Config.Bind(SectionCones, "Hipfire Inner Cone Angle (deg)", 10f,
                new ConfigDescription("Full inner narrow cone angle from hip for instant detection of limbs/any part. Clamped to <= Hipfire Outer Cone Angle.",
                    new AcceptableValueRange<float>(1f, 180f),
                    new ConfigurationManagerAttributes { Order = 8 }));
            AdsOuterConeAngle = Config.Bind(SectionCones, "ADS Outer Cone Angle (deg)", 24f,
                new ConfigDescription("Full outer cone angle in ADS for core body parts. Set to 180 for a pure cylinder right from the camera.",
                    new AcceptableValueRange<float>(1f, 180f),
                    new ConfigurationManagerAttributes { Order = 7 }));
            AdsInnerConeAngle = Config.Bind(SectionCones, "ADS Inner Cone Angle (deg)", 8f,
                new ConfigDescription("Full inner narrow cone angle in ADS for instant detection of limbs/any part. Clamped to <= ADS Outer Cone Angle.",
                    new AcceptableValueRange<float>(1f, 180f),
                    new ConfigurationManagerAttributes { Order = 6 }));
            OuterMaxRadiusMeters = Config.Bind(SectionCones, "Outer Max Radius (m)", 1.8f,
                new ConfigDescription("Maximum world-space cylinder radius (m) for the outer cone. Past the crossover distance the cone becomes a cylinder of this radius. 0 = pure cone with no cap.",
                    new AcceptableValueRange<float>(0f, 50f),
                    new ConfigurationManagerAttributes { Order = 5 }));
            InnerMaxRadiusMeters = Config.Bind(SectionCones, "Inner Max Radius (m)", 0.55f,
                new ConfigDescription("Maximum world-space cylinder radius (m) for the inner limb cone. 0 = pure cone with no cap.",
                    new AcceptableValueRange<float>(0f, 25f),
                    new ConfigurationManagerAttributes { Order = 4 }));
            ShowDebugCones = Config.Bind(SectionCones, "Show Debug Cones", false,
                new ConfigDescription("Draw active detection cone circles on screen for tuning (skipped when set to 180 deg pure cylinder).", null,
                    new ConfigurationManagerAttributes { Order = 3 }));
            DebugOuterColor = Config.Bind(SectionCones, "Debug Outer Circle Color", new Color(1f, 1f, 1f, 0.28f),
                new ConfigDescription("Color of the outer debug cone circle.", null,
                    new ConfigurationManagerAttributes { Order = 2, IsAdvanced = true }));
            DebugInnerColor = Config.Bind(SectionCones, "Debug Inner Circle Color", new Color(0.25f, 0.9f, 1f, 0.45f),
                new ConfigDescription("Color of the inner debug cone circle.", null,
                    new ConfigurationManagerAttributes { Order = 1, IsAdvanced = true }));

            // 3. Long-Range Sniper ADS
            LongRangeAdsEnabled = Config.Bind(SectionLongRange, "Enable Long-Range ADS", true,
                new ConfigDescription("Enable direct-aim nameplate detection beyond ADS Max Distance while aiming down sights.", null,
                    new ConfigurationManagerAttributes { Order = 5 }));
            LongRangeAdsMaxDistance = Config.Bind(SectionLongRange, "Long-Range ADS Max Distance (m)", 700f,
                new ConfigDescription("Maximum distance (m) for long-range direct-aim ADS detection.",
                    new AcceptableValueRange<float>(100f, 1200f),
                    new ConfigurationManagerAttributes { Order = 4 }));
            LongRangeAdsAngle = Config.Bind(SectionLongRange, "Long-Range ADS Cone Angle (deg)", 2.0f,
                new ConfigDescription("Full narrow cone angle (deg) for long-range ADS detection.",
                    new AcceptableValueRange<float>(0.1f, 15f),
                    new ConfigurationManagerAttributes { Order = 3 }));
            LongRangeDirectRadiusMeters = Config.Bind(SectionLongRange, "Long-Range Direct Radius (m)", 0.35f,
                new ConfigDescription("Maximum world-space radius (m) around target bones for long-range ADS direct aim (0 = pure narrow cone).",
                    new AcceptableValueRange<float>(0f, 5f),
                    new ConfigurationManagerAttributes { Order = 2 }));
            LongRangeRevealDelay = Config.Bind(SectionLongRange, "Long-Range Reveal Delay (s)", 0.2f,
                new ConfigDescription("Seconds the crosshair must stay on a long-range target in ADS before the nameplate appears.",
                    new AcceptableValueRange<float>(0f, 2f),
                    new ConfigurationManagerAttributes { Order = 1 }));

            // 4. Timers
            CoreRevealDelay = Config.Bind(SectionTimers, "Core Reveal Delay (s)", 0.2f,
                new ConfigDescription("Seconds a target's head/chest/stomach/pelvis must stay visible in the outer cone before the nameplate appears.",
                    new AcceptableValueRange<float>(0f, 2f),
                    new ConfigurationManagerAttributes { Order = 5 }));
            InnerRevealDelay = Config.Bind(SectionTimers, "Inner Cone Reveal Delay (s)", 0.0f,
                new ConfigDescription("Seconds any body part (including limbs) must stay visible in the inner cone before the nameplate appears.",
                    new AcceptableValueRange<float>(0f, 1f),
                    new ConfigurationManagerAttributes { Order = 4 }));
            FadeInDuration = Config.Bind(SectionTimers, "Fade In Duration (s)", 0.08f,
                new ConfigDescription("Duration of the fade-in animation once revealed.",
                    new AcceptableValueRange<float>(0f, 0.5f),
                    new ConfigurationManagerAttributes { Order = 3 }));
            FadeOutDuration = Config.Bind(SectionTimers, "Fade Out Duration (s)", 0.75f,
                new ConfigDescription("Duration to fade out the nameplate after losing sight or leaving the detection cone/cylinder (keeps tracking while still in line of sight; freezes at the last seen spot behind cover).",
                    new AcceptableValueRange<float>(0f, 3f),
                    new ConfigurationManagerAttributes { Order = 2 }));
            TrackBehindCoverDuringFade = Config.Bind(SectionTimers, "Track Behind Cover During Fade", false,
                new ConfigDescription("Keep updating the fading nameplate's position over the target even after they move behind cover. When off, position tracks only while still in line of sight and freezes at the last seen spot behind cover.", null,
                    new ConfigurationManagerAttributes { Order = 1 }));

            // 5. Visual Style (MW 2019)
            DisplayMode = Config.Bind(SectionVisual, "Display Mode", NameplateDisplayMode.NameAndIcon,
                new ConfigDescription("Choose between Name + Icon, Name Only, or Icon Only (MWII/MWIII style).", null,
                    new ConfigurationManagerAttributes { Order = 10 }));
            IconStyle = Config.Bind(SectionVisual, "Icon Style", MarkerIconStyle.DiamondBelow,
                new ConfigDescription("MW 2019 marker icon placed relative to the nickname.", null,
                    new ConfigurationManagerAttributes { Order = 9 }));
            ProneAnchor = Config.Bind(SectionVisual, "Prone Anchor", ProneAnchorMode.BodyCenter,
                new ConfigDescription("Nameplate position when a target is lying prone (standing/crouching always anchors above the head).", null,
                    new ConfigurationManagerAttributes { Order = 8 }));
            FontSize = Config.Bind(SectionVisual, "Font Size", 15,
                new ConfigDescription("Base nameplate font size (at 1080p when resolution scaling is enabled).",
                    new AcceptableValueRange<int>(10, 32),
                    new ConfigurationManagerAttributes { Order = 7 }));
            ScaleWithResolution = Config.Bind(SectionVisual, "Scale With Resolution", true,
                new ConfigDescription("Scale font, icon, and padding proportionally to screen height (reference 1080p).", null,
                    new ConfigurationManagerAttributes { Order = 6 }));
            VerticalOffsetMeters = Config.Bind(SectionVisual, "Vertical Offset (m)", 0.28f,
                new ConfigDescription("World-space vertical offset above the anchor bone of the target model.",
                    new AcceptableValueRange<float>(0f, 1.0f),
                    new ConfigurationManagerAttributes { Order = 5 }));
            ShowBackingGradient = Config.Bind(SectionVisual, "Show Backing Gradient", true,
                new ConfigDescription("Render a subtle feathered dark horizontal gradient behind the nickname for readability.", null,
                    new ConfigurationManagerAttributes { Order = 4 }));
            Opacity = Config.Bind(SectionVisual, "Opacity", 0.95f,
                new ConfigDescription("Overall nameplate opacity.",
                    new AcceptableValueRange<float>(0.1f, 1.0f),
                    new ConfigurationManagerAttributes { Order = 3 }));
            ShowDistance = Config.Bind(SectionVisual, "Show Distance", false,
                new ConfigDescription("Append distance in meters next to the nickname.", null,
                    new ConfigurationManagerAttributes { Order = 2 }));
            UppercaseNames = Config.Bind(SectionVisual, "Uppercase Names", false,
                new ConfigDescription("Display nicknames in uppercase.", null,
                    new ConfigurationManagerAttributes { Order = 1 }));

            // 6. Bot Colors
            BossColor = Config.Bind(SectionColors, "Boss Color", Hex("#FF3333"),
                new ConfigDescription("Nameplate color for bosses.", null,
                    new ConfigurationManagerAttributes { Order = 7 }));
            GuardColor = Config.Bind(SectionColors, "Guard Color", Hex("#D86BFF"),
                new ConfigDescription("Nameplate color for boss guards and cultist warriors.", null,
                    new ConfigurationManagerAttributes { Order = 6 }));
            RaiderColor = Config.Bind(SectionColors, "Raider / Rogue / BlackDiv Color", Hex("#FFB02E"),
                new ConfigDescription("Nameplate color for raiders, rogues, arena fighters, and Black Division.", null,
                    new ConfigurationManagerAttributes { Order = 5 }));
            UsecColor = Config.Bind(SectionColors, "USEC Color", Hex("#FFD94A"),
                new ConfigDescription("Nameplate color for USEC PMCs.", null,
                    new ConfigurationManagerAttributes { Order = 4 }));
            BearColor = Config.Bind(SectionColors, "BEAR Color", Hex("#6BD4FF"),
                new ConfigDescription("Nameplate color for BEAR PMCs.", null,
                    new ConfigurationManagerAttributes { Order = 3 }));
            ScavColor = Config.Bind(SectionColors, "Scav Color", Hex("#FF6448"),
                new ConfigDescription("Nameplate color for regular Scavs.", null,
                    new ConfigurationManagerAttributes { Order = 2 }));
            TeammateColor = Config.Bind(SectionColors, "Teammate Color", Hex("#4DA6FF"),
                new ConfigDescription("Nameplate color for players in the same group.", null,
                    new ConfigurationManagerAttributes { Order = 1 }));
        }

        private static Color Hex(string html)
        {
            return ColorUtility.TryParseHtmlString(html, out Color c) ? c : Color.white;
        }
    }
}
