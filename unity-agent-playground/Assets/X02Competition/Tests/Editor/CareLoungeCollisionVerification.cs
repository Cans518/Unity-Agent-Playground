#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Checks saved collision coverage and actual contacts against the lounge prefab.</summary>
public static class CareLoungeCollisionVerification
{
    const string PrefabPath = "Assets/SceneEnvironment/CareLounge/CareLounge.prefab";

    public static void Run()
    {
        if (!Application.isBatchMode || Application.isPlaying)
            throw new InvalidOperationException("Use a separate batch editor.");
        EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity");
        var lounge = GameObject.Find("CareLounge");
        Require(lounge != null, "Saved scene has no lounge.");
        var count = CheckCoverage(lounge);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Require(prefab != null, "Lounge prefab is missing.");
        Require(CheckCoverage(prefab) == count, "Scene and prefab collision coverage differ.");
        var floor = GameObject.Find("plane").GetComponent<Collider>();
        Require(floor != null && floor.enabled && !floor.isTrigger, "Ground contact was lost.");
        CheckRobotCollisionLayers(lounge);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var autoSimulation = Physics.autoSimulation;
        Physics.autoSimulation = false;
        try
        {
            var instance = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(instance, scene);
            var physics = scene.GetPhysicsScene();
            CheckSupport(scene, physics, Find(instance, "Table top"), "Table");
            CheckSupport(scene, physics, Find(instance, "Seat"), "Chair seat");
            var wall = Find(instance, "Back right");
            CheckWall(scene, physics, wall, -wall.transform.forward);
            CheckWall(scene, physics, wall, wall.transform.forward);
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Physics.autoSimulation = autoSimulation;
        }
        CareLoungeScaleVerification.Run();
        Debug.Log("CARE_LOUNGE_COLLISION_VERIFICATION_PASSED: " + count +
            " saved boxes; table/seat support and wall blocking passed.");
    }

    static int CheckCoverage(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        Require(renderers.Length > 0, root.name + " has no furnishings.");
        foreach (var renderer in renderers)
        {
            var boxes = renderer.GetComponents<BoxCollider>();
            Require(boxes.Length == 1, renderer.name + " must have exactly one collision box.");
            var box = boxes[0];
            Require(box.enabled && !box.isTrigger && box.attachedRigidbody == null,
                renderer.name + " must have solid static collision.");
            Require(box.size.x > 0 && box.size.y > 0 && box.size.z > 0,
                renderer.name + " has a flat or invalid collision box.");
            var meshBounds = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            var bounds = new Bounds(box.center, box.size);
            Require(bounds.Contains(meshBounds.min) && bounds.Contains(meshBounds.max),
                renderer.name + " collision does not enclose the mesh.");
        }
        Require(root.GetComponentsInChildren<Collider>(true).Length == renderers.Length,
            root.name + " has extra or non-box colliders.");
        return renderers.Length;
    }

    static BoxCollider Find(GameObject root, string name)
    {
        foreach (var box in root.GetComponentsInChildren<BoxCollider>())
            if (box.name == name) return box;
        throw new Exception("Lounge collision verification: Missing " + name);
    }

    static void CheckRobotCollisionLayers(GameObject lounge)
    {
        var robot = GameObject.FindWithTag("robot");
        Require(robot != null, "Scene robot is missing.");
        var robotColliders = robot.GetComponentsInChildren<Collider>();
        Require(robotColliders.Length > 0, "Robot has no physical colliders.");
        foreach (var robotCollider in robotColliders)
        {
            if (!robotCollider.enabled || robotCollider.isTrigger) continue;
            foreach (var box in lounge.GetComponentsInChildren<BoxCollider>())
                Require(!Physics.GetIgnoreLayerCollision(robotCollider.gameObject.layer, box.gameObject.layer),
                    "Robot collision layer ignores " + box.name);
        }
    }

    static void CheckSupport(Scene scene, PhysicsScene physics, BoxCollider surface, string label)
    {
        var top = surface.transform.TransformPoint(surface.center +
            Vector3.up * surface.size.y * 0.5f);
        var body = Probe(scene, top + Vector3.up * 0.3f);
        body.useGravity = true;
        for (var step = 0; step < 100; step++) physics.Simulate(0.02f);
        Require(Mathf.Abs(body.position.y - top.y - 0.05f) < 0.02f,
            label + " did not support a falling body: " + body.position);
        UnityEngine.Object.DestroyImmediate(body.gameObject);
    }

    static void CheckWall(Scene scene, PhysicsScene physics, BoxCollider wall, Vector3 inward)
    {
        var centre = wall.transform.TransformPoint(wall.center);
        var body = Probe(scene, centre + inward * 0.5f);
        body.useGravity = false;
        body.velocity = -inward * 2f;
        for (var step = 0; step < 60; step++) physics.Simulate(0.02f);
        Require(Vector3.Dot(body.position - centre, inward) >= 0.04f,
            "A moving body passed through the wall.");
        UnityEngine.Object.DestroyImmediate(body.gameObject);
    }

    static Rigidbody Probe(Scene scene, Vector3 position)
    {
        var probe = new GameObject("Collision probe");
        SceneManager.MoveGameObjectToScene(probe, scene);
        probe.transform.position = position;
        probe.AddComponent<SphereCollider>().radius = 0.05f;
        var body = probe.AddComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        return body;
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Lounge collision verification: " + message);
    }
}
#endif
