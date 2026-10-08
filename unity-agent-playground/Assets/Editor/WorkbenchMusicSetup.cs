using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;

/// <summary>Wires the user's music clips into the saved workbench scene.</summary>
internal static class WorkbenchMusicSetup
{
    public static void ConfigureIcons()
    {
        foreach (var name in new[] { "volume-2", "volume-x" })
        {
            var path = "Assets/Resources/Workbench/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Music icon is missing: " + path);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        Debug.Log("WORKBENCH_MUSIC_ICONS_CONFIGURED");
    }

    [MenuItem("X2/Scene/Configure Background Music")]
    public static void Configure()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var day = PrepareClip("Assets/Audio/sun.mp3");
        var night = PrepareClip("Assets/Audio/moon.mp3");
        var scene = EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity");
        var launcher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
        if (launcher == null) throw new InvalidOperationException("Scene launcher is missing.");
        var serialized = new SerializedObject(launcher);
        serialized.FindProperty("_dayBackgroundMusic").objectReferenceValue = day;
        serialized.FindProperty("_nightBackgroundMusic").objectReferenceValue = night;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("WORKBENCH_MUSIC_CONFIGURED: sun.mp3 (day), moon.mp3 (night), stereo streaming.");
    }

    static AudioClip PrepareClip(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) throw new InvalidOperationException("Music clip is missing: " + path);
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = true;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
