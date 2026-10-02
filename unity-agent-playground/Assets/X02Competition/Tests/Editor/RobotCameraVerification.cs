#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;

public static class RobotCameraVerification
{
    static readonly MethodInfo Frame = typeof(RobotCameraRig).GetMethod("UpdateFraming", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var source = new GameObject("Main camera");
        source.tag = "MainCamera";
        var sourceCamera = source.AddComponent<Camera>();
        var originalRect = new Rect(0.03f, 0.04f, 0.91f, 0.90f);
        sourceCamera.rect = originalRect;
        sourceCamera.aspect = 1.37f;
        source.AddComponent<AudioListener>();
        source.transform.position = new Vector3(0, 1.5f, 5);
        var robot = GameObject.CreatePrimitive(PrimitiveType.Cube);
        robot.transform.localScale = new Vector3(1, 2, 0.7f);
        robot.transform.position = Vector3.up;
        var root = new GameObject("Camera rig test");
        var rig = root.AddComponent<RobotCameraRig>();
        rig.Initialize(robot.transform, null);
        if (!rig.Ready) throw new Exception("Camera rig not initialized.");
        var initialBounds = rig.RobotBounds;
        var checks = 0;
        for (var view = 0; view < 4; view++)
        foreach (var aspect in new[] { 0.062842f, 0.75f, 4f / 3, 16f / 9, 21f / 9 })
        foreach (var viewport in new[] { new Rect(0, 0, 1, 1), new Rect(0.3f, 0.1f, 0.65f, 0.8f), new Rect(0.05f, 0.52f, 0.9f, 0.42f) })
        {
            rig.SetView(view);
            if (rig.ActiveCamera == sourceCamera || sourceCamera.rect != originalRect || Mathf.Abs(sourceCamera.aspect - 1.37f) > 0.0001f)
                throw new Exception("A workbench view modified the original camera projection.");
            rig.ActiveCamera.rect = viewport;
            rig.ActiveCamera.aspect = aspect;
            foreach (var point in new[] { Vector3.up, new Vector3(1, 1, 2), new Vector3(-8, 1, 12), new Vector3(35, 3, -40), Vector3.up })
            {
                robot.transform.position = point;
                robot.transform.rotation = Quaternion.Euler(0, checks * 37, 0);
                Frame.Invoke(rig, new object[] { 1f / 60 });
                VerifyBounds(rig.ActiveCamera, rig.RobotBounds, rig.SafeFrame);
                if (view == 0) VerifyBounds(rig.ActiveCamera, initialBounds, rig.SafeFrame);
                checks++;
            }
            var active = 0;
            var listeners = 0;
            foreach (var camera in UnityEngine.Object.FindObjectsOfType<Camera>()) if (camera.enabled) active++;
            foreach (var listener in UnityEngine.Object.FindObjectsOfType<AudioListener>()) if (listener.enabled) listeners++;
            if (active != 1 || listeners != 1) throw new Exception("Multiple active cameras/audio listeners.");
        }
        robot.transform.SetPositionAndRotation(Vector3.up, Quaternion.identity);
        rig.SetView(1);
        Frame.Invoke(rig, new object[] { 0f });
        var before = rig.ActiveCamera.transform.position;
        robot.transform.position += Vector3.right * 0.1f;
        Frame.Invoke(rig, new object[] { 1f / 60 });
        if (Vector3.Distance(before, rig.ActiveCamera.transform.position) >= 0.1f)
            throw new Exception("Follow dead zone did not retain visible robot movement.");
        DestroyRig(rig);
        if (sourceCamera.rect != originalRect || Mathf.Abs(sourceCamera.aspect - 1.37f) > 0.0001f)
            throw new Exception("Original camera viewport/aspect not restored: " + sourceCamera.rect + " / " + sourceCamera.aspect);
        if (!sourceCamera.enabled || UnityEngine.Object.FindObjectsOfType<Camera>().Length != 1)
            throw new Exception("Camera rig cleanup left an active clone or disabled original.");
        sourceCamera.ResetAspect();
        VerifyWorkbenchViewport(root, robot);
        sourceCamera.rect = new Rect(0, 0, 0.5f, 1);
        if (Mathf.Abs(sourceCamera.aspect - sourceCamera.pixelWidth / (float)sourceCamera.pixelHeight) > 0.01f)
            throw new Exception("Original automatic camera aspect stopped responding to viewport resize.");
        Debug.Log("ROBOT_CAMERA_VERIFICATION_PASSED: " + checks + " movement/rotation/reset/framing scenarios, inset viewports, pointer boundaries, workbench disable/re-enable and camera restoration.");
    }

    static void VerifyWorkbenchViewport(GameObject root, GameObject robot)
    {
        var hud = root.AddComponent<DebugHud>();
        var rig = root.AddComponent<RobotCameraRig>();
        rig.Initialize(robot.transform, hud);
        for (var view = 0; view < 4; view++)
        {
            rig.SetView(view);
            if (rig.ActiveCamera.rect != hud.SceneViewport) throw new Exception("View did not use workbench viewport.");
            var pixels = rig.ActiveCamera.pixelRect;
            if (Mathf.Abs(rig.ActiveCamera.aspect - pixels.width / pixels.height) > 0.001f)
                throw new Exception("Viewport aspect distorted.");
            if (!rig.IsPointerInScene(pixels.center) || rig.IsPointerInScene(Vector2.zero) ||
                rig.IsPointerInScene(new Vector2(pixels.xMin - 1, pixels.center.y)) ||
                rig.IsPointerInScene(new Vector2(pixels.xMax + 1, pixels.center.y)) ||
                rig.IsPointerInScene(new Vector2(pixels.center.x, pixels.yMin - 1)) ||
                rig.IsPointerInScene(new Vector2(pixels.center.x, pixels.yMax + 1)))
                throw new Exception("Scene input escaped viewport boundaries.");
            VerifyBounds(rig.ActiveCamera, rig.RobotBounds, rig.SafeFrame);
        }
        VerifyOrbitInput(rig);
        VerifyAllViewGestures(rig);
        hud.enabled = false;
        rig.SetView(1);
        if (rig.ActiveCamera.rect != new Rect(0, 0, 1, 1)) throw new Exception("Disabled workbench did not release viewport.");
        hud.enabled = true;
        rig.SetView(1);
        if (rig.ActiveCamera.rect != hud.SceneViewport) throw new Exception("Re-enabled workbench did not restore viewport.");
        DestroyRig(rig);
        UnityEngine.Object.DestroyImmediate(hud);
    }

    static void DestroyRig(RobotCameraRig rig)
    {
        // This synchronous check never enters Play Mode, so invoke the runtime
        // cleanup callback explicitly before disposing the test component.
        typeof(RobotCameraRig).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rig, null);
        UnityEngine.Object.DestroyImmediate(rig);
    }

    static void VerifyOrbitInput(RobotCameraRig rig)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var input = typeof(RobotCameraRig).GetMethod("UpdateOrbitInput", flags);
        var yaw = typeof(RobotCameraRig).GetField("_orbitYaw", flags);
        var zoom = typeof(RobotCameraRig).GetField("_zoom", flags);
        rig.SetView(3);
        var inside = rig.ActiveCamera.pixelRect.center;
        var initialYaw = (float)yaw.GetValue(rig);
        var initialZoom = (float)zoom.GetValue(rig);
        input.Invoke(rig, new object[] { Vector2.zero, true, true, Vector2.one, -1f });
        input.Invoke(rig, new object[] { new Vector2(rig.ActiveCamera.pixelRect.xMax + 1, inside.y), true, true, Vector2.one, -1f });
        if ((float)yaw.GetValue(rig) != initialYaw || (float)zoom.GetValue(rig) != initialZoom)
            throw new Exception("Workbench pointer input moved the scene.");
        input.Invoke(rig, new object[] { inside, false, true, Vector2.one, 0f });
        if ((float)yaw.GetValue(rig) != initialYaw) throw new Exception("Drag started outside viewport leaked inside.");
        input.Invoke(rig, new object[] { inside, true, true, Vector2.one, -1f });
        if ((float)yaw.GetValue(rig) == initialYaw || (float)zoom.GetValue(rig) <= initialZoom)
            throw new Exception("Valid viewport orbit/zoom input was ignored.");
        var draggedYaw = (float)yaw.GetValue(rig);
        input.Invoke(rig, new object[] { Vector2.zero, false, true, Vector2.one, 0f });
        input.Invoke(rig, new object[] { inside, false, true, Vector2.one, 0f });
        if ((float)yaw.GetValue(rig) != draggedYaw) throw new Exception("Drag resumed after leaving the viewport without a new press.");
    }

    static void VerifyBounds(Camera camera, Bounds bounds, Rect safe)
    {
        for (var i = 0; i < 8; i++)
        {
            var corner = bounds.center + Vector3.Scale(bounds.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            var p = camera.WorldToViewportPoint(corner);
            const float tolerance = 0.0002f;
            if (p.x < safe.xMin - tolerance || p.x > safe.xMax + tolerance ||
                p.y < safe.yMin - tolerance || p.y > safe.yMax + tolerance ||
                p.z < camera.nearClipPlane || p.z > camera.farClipPlane)
                throw new Exception("Robot left safe camera frame: " + p + " / " + safe);
            var screen = camera.WorldToScreenPoint(corner);
            var pixels = camera.pixelRect;
            if (screen.x < pixels.xMin - 0.01f || screen.x > pixels.xMax + 0.01f ||
                screen.y < pixels.yMin - 0.01f || screen.y > pixels.yMax + 0.01f)
                throw new Exception("Robot rendered outside the camera's screen rectangle.");
        }
    }

    static void VerifyAllViewGestures(RobotCameraRig rig)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var orbit = typeof(RobotCameraRig).GetMethod("UpdateOrbitInput", flags);
        var pan = typeof(RobotCameraRig).GetMethod("UpdatePanInput", flags);
        for (int view = 0; view < 4; view++)
        {
            rig.SetView(view);
            var camera = rig.ActiveCamera;
            var inside = camera.pixelRect.center;
            var initialPosition = camera.transform.position;
            var initialRotation = camera.transform.rotation;
            float initialDistance = Vector3.Distance(initialPosition, rig.RobotBounds.center);
            orbit.Invoke(rig, new object[] { inside, false, false, Vector2.zero, 2f });
            for (int frame = 0; frame < 60; frame++) Frame.Invoke(rig, new object[] { 1f / 60 });
            float nearDistance = Vector3.Distance(camera.transform.position, rig.RobotBounds.center);
            if (nearDistance >= initialDistance * 0.9f)
                throw new Exception("Scroll did not zoom in from preset view " + view);
            orbit.Invoke(rig, new object[] { inside, false, false, Vector2.zero, -4f });
            Frame.Invoke(rig, new object[] { 1f / 60 });
            if (Vector3.Distance(camera.transform.position, rig.RobotBounds.center) <= initialDistance)
                throw new Exception("Scroll did not zoom out in view " + view);

            rig.SetView(view);
            pan.Invoke(rig, new object[] { Vector2.zero, true, true, new Vector2(80f, 40f) });
            pan.Invoke(rig, new object[] { inside, false, true, new Vector2(80f, 40f) });
            Frame.Invoke(rig, new object[] { 0f });
            if (Vector3.Distance(camera.transform.position, initialPosition) > 0.001f)
                throw new Exception("Pan begun over a sidebar leaked into view " + view);
            pan.Invoke(rig, new object[] { inside, true, true, new Vector2(80f, 40f) });
            Frame.Invoke(rig, new object[] { 0f });
            if (Vector3.Distance(camera.transform.position, initialPosition) < 0.1f ||
                Quaternion.Angle(camera.transform.rotation, initialRotation) > 0.01f)
                throw new Exception("Pan did not translate the view independently of rotation: " + view);
            var panned = camera.transform.position;
            pan.Invoke(rig, new object[] { Vector2.zero, false, true, Vector2.one });
            pan.Invoke(rig, new object[] { inside, false, true, Vector2.one });
            Frame.Invoke(rig, new object[] { 0f });
            if (Vector3.Distance(camera.transform.position, panned) > 0.001f)
                throw new Exception("Pan resumed after leaving scene without a new press.");

            rig.SetView(view);
            orbit.Invoke(rig, new object[] { inside, true, true, Vector2.zero, 0f });
            Frame.Invoke(rig, new object[] { 0f });
            if (rig.ViewIndex != 3 || Quaternion.Angle(rig.ActiveCamera.transform.rotation, initialRotation) > 0.01f)
                throw new Exception("Orbit entry jumped from preset view " + view);
            orbit.Invoke(rig, new object[] { inside, false, true, new Vector2(80f, 40f), 0f });
            Frame.Invoke(rig, new object[] { 0f });
            if (Quaternion.Angle(rig.ActiveCamera.transform.rotation, initialRotation) < 5f)
                throw new Exception("Right drag did not orbit from view " + view);
            rig.SetView(view);
            if (Vector3.Distance(rig.ActiveCamera.transform.position, initialPosition) > 0.001f ||
                Quaternion.Angle(rig.ActiveCamera.transform.rotation, initialRotation) > 0.01f)
                throw new Exception("Preset reset did not restore framing: " + view);
        }
    }
}
#endif
