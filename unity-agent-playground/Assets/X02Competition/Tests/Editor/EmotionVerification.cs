#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Robot;

// Run in a separate batch editor with graphics enabled, -quit and -executeMethod EmotionVerification.Run.
public static class EmotionVerification
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly string[] Emotions = { "neutral", "happy", "sad", "surprised", "angry", "love" };

    static void Invoke(EmotionController face, string method) =>
        typeof(EmotionController).GetMethod(method, Private).Invoke(face, null);
    static void Set(EmotionController face, string field, object value) =>
        typeof(EmotionController).GetField(field, Private).SetValue(face, value);
    static T Get<T>(EmotionController face, string field) =>
        (T)typeof(EmotionController).GetField(field, Private).GetValue(face);
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        Require(Application.isBatchMode, "Use a separate batch editor.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("Expression verification");
        var face = root.AddComponent<EmotionController>();
        face.Verbose = false;
        Invoke(face, "Start");
        var screen = root.transform.Find("EmotionScreen");
        Require(screen != null, "Missing expression board.");
        Require(screen.localPosition == face.ScreenLocalPosition, "Screen mount was not applied.");
        Require(Quaternion.Angle(screen.localRotation, Quaternion.Euler(0, 180, 180)) < 0.01f,
            "Board rotation changed.");
        Require(face.ScreenSize.x < 0.14f && face.ScreenSize.y < 0.09f, "Display extends beyond head shell.");
        var texture = Get<Texture2D>(face, "_tex");
        Require(texture.width == 256 && texture.height == 160, "Display does not have smooth high resolution artwork.");
        Require(texture.filterMode == FilterMode.Bilinear, "Display magnification is pixelated.");

        var camera = new GameObject("Expression camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, face.ScreenLocalPosition.y, 0.5f);
        camera.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        camera.orthographic = true;
        camera.orthographicSize = 0.045f;
        camera.nearClipPlane = 0.01f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var target = new RenderTexture(320, 200, 24);
        camera.targetTexture = target;
        var atlas = new Texture2D(320 * Emotions.Length, 200 * 2, TextureFormat.RGB24, false);
        var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.diagnostics/emotions"));
        Directory.CreateDirectory(output);
        var stills = new List<Color32[]>();
        for (int column = 0; column < Emotions.Length; column++)
        {
            Require(face.SetEmotion(Emotions[column], 0), "Emotion rejected.");
            Color32[] still = null;
            for (int row = 0; row < 2; row++)
            {
                Set(face, "_mouthSmooth", row == 0 ? 0f : 1f);
                Invoke(face, "Redraw");
                var pixels = texture.GetPixels32();
                if (row == 0) { still = pixels; stills.Add(still); }
                else
                {
                    // Upper half (eyes/brows) must preserve emotion during TTS.
                    for (int y = 0; y < EmotionController.H / 2; y++)
                        for (int x = 0; x < EmotionController.W; x++)
                            Require(pixels[y * EmotionController.W + x].Equals(still[y * EmotionController.W + x]),
                                Emotions[column] + ": speech replaced the eyes/brows.");
                }
                camera.Render();
                RenderTexture.active = target;
                var capture = new Texture2D(320, 200, TextureFormat.RGB24, false);
                capture.ReadPixels(new Rect(0, 0, 320, 200), 0, 0);
                capture.Apply();
                atlas.SetPixels(column * 320, (1 - row) * 200, 320, 200, capture.GetPixels());
                File.WriteAllBytes(Path.Combine(output, Emotions[column] + (row == 0 ? "-idle.png" : "-talk.png")),
                    capture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(capture);
            }
        }
        for (int a = 0; a < stills.Count; a++)
            for (int b = a + 1; b < stills.Count; b++)
            {
                int difference = 0;
                for (int i = 0; i < stills[a].Length; i++)
                    if (!stills[a][i].Equals(stills[b][i])) difference++;
                Require(difference >= 80 * 16, Emotions[a] + "/" + Emotions[b] + ": insufficient silhouette difference.");
            }
        face.SetEmotion("angry", 0.1f);
        Set(face, "_holdUntil", -1f);
        Invoke(face, "Update");
        Require(Get<string>(face, "_emotion") == "neutral", "Timed expression did not return to neutral.");
        atlas.Apply();
        File.WriteAllBytes(Path.Combine(output, "atlas.png"), atlas.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        // This synchronous test never enters Play Mode, so invoke lifecycle cleanup explicitly.
        Invoke(face, "OnDestroy");
        UnityEngine.Object.DestroyImmediate(root);
        Require(screen == null && texture == null, "Display resources leaked when controller was destroyed.");
        Debug.Log("EMOTION_VERIFICATION_PASSED: six emotions, TTS identity, timed reset, smooth artwork and cleanup; " + output);
        CaptureRobot();
    }

    public static void CaptureRobot()
    {
        Require(Application.isBatchMode, "Use a separate batch editor.");
        EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity", OpenSceneMode.Single);
        var robot = GameObject.FindWithTag("robot");
        var face = robot.AddComponent<EmotionController>();
        face.Verbose = false;
        Invoke(face, "Start");
        var head = Get<Transform>(face, "_head");
        var screen = Get<GameObject>(face, "_screen");
        foreach (var existing in UnityEngine.Object.FindObjectsOfType<Camera>()) existing.enabled = false;
        var camera = new GameObject("Head preview camera").AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 0.135f;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.21f, 0.24f, 0.27f);
        camera.allowHDR = false;
        camera.allowMSAA = true;
        var target = new RenderTexture(640, 640, 24) { antiAliasing = 4 };
        camera.targetTexture = target;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../exe/.diagnostics/input-fix/face"));
        Directory.CreateDirectory(output);
        foreach (float angle in new[] { 0f, 35f, 75f, 180f })
        {
            var centre = head.TransformPoint(new Vector3(0, 0.005f, 0));
            var offset = head.rotation * Quaternion.Euler(0, angle, 0) * new Vector3(0, 0, 0.7f);
            camera.transform.position = centre + offset;
            camera.transform.rotation = Quaternion.LookRotation(-offset, head.up);
            camera.Render();
            RenderTexture.active = target;
            var capture = new Texture2D(640, 640, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
            capture.Apply();
            File.WriteAllBytes(Path.Combine(output, "head-" + angle + ".png"), capture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(capture);
        }
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        if (screen.GetComponent<MeshFilter>().sharedMesh.vertexCount > 4)
            VerifyHeadFit(head, screen);
        Debug.Log("EMOTION_HEAD_CAPTURE_PASSED: " + output);
    }

    static void VerifyHeadFit(Transform head, GameObject screen)
    {
        var probes = new List<MeshCollider>();
        var visuals = head.Find("Visuals");
        foreach (var filter in visuals.GetComponentsInChildren<MeshFilter>())
        {
            var probe = new GameObject("Head surface test probe");
            probe.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
            probe.transform.localScale = filter.transform.lossyScale;
            var collider = probe.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            probes.Add(collider);
        }
        Physics.SyncTransforms();
        var mesh = screen.GetComponent<MeshFilter>().sharedMesh;
        var vertices = mesh.vertices;
        int checkedPoints = 0;
        var outward = screen.transform.TransformDirection(Vector3.back);
        for (int i = 0; i < vertices.Length; i += 7)
        {
            var point = screen.transform.TransformPoint(vertices[i]);
            float nearest = float.PositiveInfinity;
            foreach (var probe in probes)
                if (probe.Raycast(new Ray(point + outward * 0.1f, -outward), out var hit, 0.3f))
                    nearest = Mathf.Min(nearest, hit.distance);
            Require(!float.IsPositiveInfinity(nearest), "Display extends outside the actual head surface.");
            Require(Mathf.Abs(nearest - 0.1012f) < 0.0005f, "Display floats or clips through head: " + nearest);
            checkedPoints++;
        }
        foreach (var probe in probes) UnityEngine.Object.DestroyImmediate(probe.gameObject);
        Require(screen.GetComponent<Collider>() == null, "Expression mesh interferes with articulation physics.");
        Debug.Log("EMOTION_HEAD_FIT_PASSED: " + checkedPoints + " samples, 1.2mm surface clearance.");
    }
}
#endif
