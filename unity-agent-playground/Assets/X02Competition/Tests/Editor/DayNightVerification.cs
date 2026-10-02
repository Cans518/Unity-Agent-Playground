#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;

public static class DayNightVerification
{
    public static void RunUiRegression()
    {
        RobotCameraVerification.Run();
        DebugHudVerification.Run();
    }

    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Advance(DayNightController mode, float seconds) =>
        typeof(DayNightController).GetMethod("Advance", Private).Invoke(mode, new object[] { seconds });
    static void Cleanup(DayNightController mode)
    {
        if (mode == null) return;
        typeof(DayNightController).GetMethod("OnDestroy", Private).Invoke(mode, null);
        UnityEngine.Object.DestroyImmediate(mode);
    }
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Day/night verification: " + message);
    }
    static void Same(Color actual, Color expected, string label) =>
        Require(Vector4.Distance(actual, expected) < 0.00001f, label + " did not restore");

    public static void Run()
    {
        Require(Application.isBatchMode && !Application.isPlaying, "use a separate batch Editor");
        bool hadPreference = PlayerPrefs.HasKey(DayNightController.PreferenceKey);
        int savedPreference = PlayerPrefs.GetInt(DayNightController.PreferenceKey);
        DayNightController mode = null;
        GameObject owner = null;
        try
        {
            PlayerPrefs.SetInt(DayNightController.PreferenceKey, 0);
            EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity", OpenSceneMode.Single);
            var sceneLauncher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
            Require(sceneLauncher != null && sceneLauncher.AppIcon != null &&
                UnityEditor.AssetDatabase.GetAssetPath(sceneLauncher.AppIcon) == "Assets/Branding/agibot-x2-icon.png",
                "title bar is not wired to the application's original icon");
            var skyAsset = RenderSettings.skybox;
            var ambient = RenderSettings.ambientSkyColor;
            var equator = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            float reflection = RenderSettings.reflectionIntensity;
            var sun = RenderSettings.sun;
            float sunlight = sun.intensity;
            var sunColor = sun.color;
            var garden = GameObject.Find("Garden sky").GetComponent<Renderer>();
            var gardenAsset = garden.sharedMaterial;
            var gardenColor = gardenAsset.color;
            var gardenEmission = gardenAsset.GetColor("_EmissionColor");
            var skyZenith = skyAsset.GetColor("_Zenith");
            owner = new GameObject("Day/night verification");
            var launcher = owner.AddComponent<CompetitionLauncher>();
            var hud = owner.AddComponent<DebugHud>();
            hud.Launcher = launcher;
            mode = owner.AddComponent<DayNightController>();
            mode.Initialize();
            launcher.DayNight = mode;
            var skyRuntime = RenderSettings.skybox;
            var gardenRuntime = garden.sharedMaterial;
            Require(!hud.IsNight && !mode.IsTransitioning, "initial UI mode is not day");
            Same(RenderSettings.ambientSkyColor, ambient, "initial daylight");
            Require(skyRuntime != skyAsset && gardenRuntime != gardenAsset, "asset materials were not isolated");

            mode.SetNight(true);
            Require(hud.IsNight && mode.IsTransitioning, "UI did not select night with the scene");
            Advance(mode, 0.1f);
            Require(sun.intensity < sunlight && sun.intensity > 0.12f, "lighting transition is not gradual");
            Advance(mode, 1f);
            Require(!mode.IsTransitioning, "transition did not finish");
            Require(sun.intensity < sunlight * 0.3f, "daylight was not dimmed");
            Require(RenderSettings.ambientSkyColor.grayscale < ambient.grayscale * 0.5f, "ambient stayed bright");
            Require(skyRuntime.GetColor("_Zenith").grayscale < skyZenith.grayscale * 0.3f, "sky stayed bright");
            Require(gardenRuntime.GetColor("_EmissionColor").grayscale < gardenEmission.grayscale, "window emission stayed bright");
            var roomLamp = GameObject.Find("Warm room light").GetComponent<Light>();
            var readingLamp = GameObject.Find("Reading lamp light").GetComponent<Light>();
            Require(roomLamp.enabled && roomLamp.intensity > 1f && readingLamp.enabled, "interior lamps did not turn on");
            Same(gardenAsset.color, gardenColor, "source garden asset");
            Same(skyAsset.GetColor("_Zenith"), skyZenith, "source sky asset");

            for (int cycle = 0; cycle < 8; cycle++)
            {
                mode.SetNight(false);
                Advance(mode, 1f);
                Require(!hud.IsNight && !mode.IsTransitioning, "day UI/scene did not settle");
                Same(RenderSettings.ambientSkyColor, ambient, "ambient sky");
                Same(RenderSettings.ambientEquatorColor, equator, "ambient equator");
                Same(RenderSettings.ambientGroundColor, ground, "ambient ground");
                Same(sun.color, sunColor, "sun color");
                Require(Mathf.Abs(sun.intensity - sunlight) < 0.00001f &&
                    Mathf.Abs(RenderSettings.reflectionIntensity - reflection) < 0.00001f, "day lighting drifted");
                Same(gardenRuntime.color, gardenColor, "garden color");
                Same(gardenRuntime.GetColor("_EmissionColor"), gardenEmission, "garden emission");
                Same(skyRuntime.GetColor("_Zenith"), skyZenith, "sky colors");
                Require(!roomLamp.enabled && !readingLamp.enabled, "night lamps remained on");
                Require(RenderSettings.skybox == skyRuntime && garden.sharedMaterial == gardenRuntime,
                    "toggling allocated replacement materials");
                mode.SetNight(true);
                Advance(mode, 1f);
            }
            mode.SetNight(false);
            Advance(mode, 0.05f);
            mode.SetNight(true);
            Advance(mode, 1f);
            Require(hud.IsNight && !mode.IsTransitioning, "interrupted transition lost the latest selection");
            Cleanup(mode);
            Require(RenderSettings.skybox == skyAsset && garden.sharedMaterial == gardenAsset, "source references not restored on cleanup");
            Require(skyRuntime == null && gardenRuntime == null && roomLamp == null, "runtime resources leaked");
            mode = owner.AddComponent<DayNightController>();
            mode.Initialize();
            launcher.DayNight = mode;
            Require(mode.IsNight && hud.IsNight && !mode.IsTransitioning, "saved mode not restored");
            foreach (var palette in new[] { WorkbenchPalette.Day, WorkbenchPalette.Night })
            {
                Require(Contrast(palette.Ink, palette.Surface) >= 4.5f, "body text contrast too low");
                Require(Contrast(palette.Muted, palette.Card) >= 4.5f, "secondary text contrast too low");
                Require(Contrast(palette.Accent, palette.Selected) >= 4.5f, "selected button contrast too low");
                Require(Contrast(palette.OnAccent, palette.Accent) >= 4.5f, "primary button contrast too low");
            }
            DesktopWindowVerification.Run();
            Debug.Log("DAY_NIGHT_VERIFICATION_PASSED: synchronized UI/scene, gradual transitions, eight round trips, " +
                "rapid reversal, saved preference, material isolation/cleanup, contrast and header layout.");
        }
        finally
        {
            Cleanup(mode);
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            if (hadPreference) PlayerPrefs.SetInt(DayNightController.PreferenceKey, savedPreference);
            else PlayerPrefs.DeleteKey(DayNightController.PreferenceKey);
            PlayerPrefs.Save();
        }
    }

    static float Contrast(Color a, Color b)
    {
        float x = Luminance(a), y = Luminance(b);
        return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
    }
    static float Luminance(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);
    static float Linear(float channel) => channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
}
#endif
