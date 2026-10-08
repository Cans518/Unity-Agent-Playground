using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Authors editable, static lounge furniture; nothing is generated during Play.</summary>
internal static class CareLoungeBuilder
{
    const string Folder = "Assets/SceneEnvironment/CareLounge";
    const string ScenePath = "Assets/X02Competition/Scenes/scene.unity";
    const string RootName = "CareLounge";
    // Metres from the floor to the usable top surface, not cushion/panel centres.
    const float SeatHeight = 0.46f;
    const float ChairHeight = 1.00f;
    const float SofaHeight = 0.95f;
    const float TableHeight = 0.44f;
    const float PanelCollisionThickness = 0.08f;
    static Mesh _roundedBlock, _wall;
    static Material _plaster, _sage, _wood, _linen, _cream, _leaf, _leafLight, _brass, _soil;

    [MenuItem("X2/Scene/Rebuild Care Lounge")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/SceneEnvironment", "CareLounge");
        _roundedBlock = CreateRoundedBlock();
        _wall = CreateWallMesh();
        _plaster = Material("Warm plaster", new Color(0.88f, 0.85f, 0.77f));
        _sage = Material("Sage upholstery", new Color(0.43f, 0.53f, 0.39f));
        _wood = Material("Natural oak", new Color(0.60f, 0.42f, 0.25f));
        _linen = Material("Linen", new Color(0.78f, 0.72f, 0.59f));
        _cream = Material("Ivory", new Color(0.94f, 0.92f, 0.85f));
        _leaf = Material("Foliage", new Color(0.22f, 0.37f, 0.20f));
        _leafLight = Material("Light foliage", new Color(0.38f, 0.51f, 0.27f));
        _brass = Material("Muted brass", new Color(0.47f, 0.39f, 0.24f), 0.25f);
        _soil = Material("Soil", new Color(0.19f, 0.15f, 0.10f));

        foreach (var previous in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (previous.name == RootName) Object.DestroyImmediate(previous);
        var root = new GameObject(RootName).transform;
        BuildRoom(root);
        BuildSeating(root);
        BuildReadingCorner(root);
        Plant(root, new Vector3(5.5f, 0, 3.75f), 0.9f);
        Plant(root, new Vector3(-5.4f, 0, 2.8f), 0.8f);
        Plant(root, new Vector3(5.7f, 0, -2.5f), 0.75f);
        ConfigureLighting(root);

        var floor = GameObject.Find("plane");
        // Keep the existing contact height and collider; only extend its footprint.
        floor.transform.localScale = new Vector3(14, 0.01f, 10);
        floor.transform.position = new Vector3(0, -0.01f, -0.2f);
        var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/SceneEnvironment/DefaultScene.mat");
        floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Folder + "/CareLounge.prefab");
        Object.DestroyImmediate(root.gameObject);
        PrefabUtility.InstantiatePrefab(prefab);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("CARE_LOUNGE_CREATED: static furnishings, clear central floor and unchanged ground height.");
    }

    [MenuItem("X2/Scene/Update Care Lounge Collisions")]
    public static void UpdateCollisions()
    {
        var path = Folder + "/CareLounge.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var meshes = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mesh in meshes)
                AddCollisionBox(mesh.gameObject, mesh.sharedMesh);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            AssetDatabase.SaveAssets();
            Debug.Log("CARE_LOUNGE_COLLISIONS_UPDATED: " + meshes.Length + " static collision boxes.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void BuildRoom(Transform root)
    {
        var room = Group(root, "Architecture", Vector3.zero);
        // One-sided wall panels keep the orbit camera usable from outside the room.
        Panel(room, "Back left", new Vector3(-5.85f, 1.5f, 4.8f), new Vector3(2.3f, 3f, 1), _plaster);
        Panel(room, "Back right", new Vector3(2.95f, 1.5f, 4.8f), new Vector3(8.1f, 3f, 1), _plaster);
        Panel(room, "Window apron", new Vector3(-2.9f, 0.45f, 4.8f), new Vector3(3.6f, 0.9f, 1), _plaster);
        Panel(room, "Window lintel", new Vector3(-2.9f, 2.775f, 4.8f), new Vector3(3.6f, 0.45f, 1), _plaster);
        var right = Panel(room, "Right wall", new Vector3(7, 1.5f, -0.2f), new Vector3(10, 3f, 1), _plaster);
        right.localRotation = Quaternion.Euler(0, 90, 0);
        var left = Panel(room, "Left wall", new Vector3(-7, 1.5f, -0.2f), new Vector3(10, 3f, 1), _plaster);
        left.localRotation = Quaternion.Euler(0, -90, 0);
        var lowerWall = Material("Sage wall panels", new Color(0.65f, 0.70f, 0.59f));
        Box(room, "Back wainscot", new Vector3(0, 0.42f, 4.76f), new Vector3(14, 0.84f, 0.05f), lowerWall);
        Box(room, "Back handrail", new Vector3(0, 0.88f, 4.65f), new Vector3(13.8f, 0.065f, 0.085f), _wood);
        foreach (var x in new[] { -6.96f, 6.96f })
        {
            Box(room, "Side wainscot", new Vector3(x, 0.42f, -0.2f), new Vector3(0.05f, 0.84f, 10), lowerWall);
            Box(room, "Side handrail", new Vector3(x * 0.982f, 0.88f, -0.2f), new Vector3(0.085f, 0.065f, 9.8f), _wood);
        }
        Box(room, "Back skirting", new Vector3(0, 0.07f, 4.69f), new Vector3(14, 0.14f, 0.08f), _cream);
        Window(room);
        Sign(room);
        Clock(room, new Vector3(5.35f, 2.35f, 4.68f));
    }

    static void Window(Transform room)
    {
        var window = Group(room, "Garden window", new Vector3(-2.9f, 0, 4.7f));
        var sky = Material("Garden daylight", new Color(0.50f, 0.65f, 0.69f));
        sky.EnableKeyword("_EMISSION");
        sky.SetColor("_EmissionColor", new Color(0.06f, 0.07f, 0.08f));
        Box(window, "Garden sky", new Vector3(0, 1.725f, 0.65f), new Vector3(3.6f, 1.65f, 0.04f), sky);
        var garden = Material("Garden green", new Color(0.56f, 0.68f, 0.40f));
        Box(window, "Garden lawn", new Vector3(0, 1.08f, 0.5f), new Vector3(3.6f, 0.36f, 0.05f), garden);
        for (var i = 0; i < 4; i++)
        {
            var x = -1.35f + i * 0.9f;
            Box(window, "Tree trunk", new Vector3(x, 1.45f, 0.4f), new Vector3(0.055f, 0.95f, 0.05f), _wood);
            Sphere(window, "Garden canopy", new Vector3(x, 1.9f + (i % 2) * 0.15f, 0.4f),
                new Vector3(0.75f, 0.8f, 0.13f), i % 2 == 0 ? _leafLight : garden);
        }
        foreach (var x in new[] { -1.8f, -0.6f, 0.6f, 1.8f })
            Box(window, "Window upright", new Vector3(x, 1.725f, 0), new Vector3(0.05f, 1.71f, 0.09f), _cream);
        foreach (var y in new[] { 0.9f, 1.77f, 2.55f })
            Box(window, "Window frame", new Vector3(0, y, 0), new Vector3(3.66f, 0.05f, 0.09f), _cream);
        Box(window, "Oak windowsill", new Vector3(0, 0.88f, -0.1f), new Vector3(3.8f, 0.06f, 0.24f), _wood);
        foreach (var side in new[] { -1, 1 })
        for (var fold = 0; fold < 6; fold++)
            Cylinder(window, "Linen curtain", new Vector3(side * (1.6f + fold * 0.05f), 1.69f, -0.15f),
                new Vector3(0.085f, 1.85f, 0.08f), _linen);
        Box(window, "Curtain pelmet", new Vector3(0, 2.68f, -0.12f), new Vector3(3.95f, 0.12f, 0.16f), _linen);
    }

    static void BuildSeating(Transform root)
    {
        var seating = Group(root, "Conversation seating", new Vector3(2.8f, 0, 3.35f));
        var rug = Material("Woven rug", new Color(0.72f, 0.70f, 0.58f));
        Box(seating, "Flat woven rug", new Vector3(0, 0.001f, -0.65f), new Vector3(3.6f, 0.008f, 2.5f), rug);
        Sofa(seating, Vector3.zero);
        Chair(seating, new Vector3(1.8f, 0, -0.9f), -65);
        Table(seating, new Vector3(0, 0, -1.0f), 0.70f);
        var cushion = Material("Terracotta cushion", new Color(0.67f, 0.41f, 0.29f));
        Box(seating, "Loose cushion", new Vector3(-0.56f, 0.63f, 0.02f), new Vector3(0.33f, 0.34f, 0.13f), cushion, true);
        Box(seating, "Linen cushion", new Vector3(0.56f, 0.63f, 0.02f), new Vector3(0.33f, 0.34f, 0.13f), _linen, true);
    }

    static void Sofa(Transform parent, Vector3 position)
    {
        var sofa = Group(parent, "Supportive sofa", position);
        Box(sofa, "Oak base", new Vector3(0, 0.25f, 0), new Vector3(2.08f, 0.14f, 0.74f), _wood, true);
        Box(sofa, "Backrest", new Vector3(0, SofaHeight - 0.29f, 0.28f), new Vector3(1.94f, 0.58f, 0.18f), _sage, true);
        foreach (var x in new[] { -0.60f, 0, 0.60f })
            Box(sofa, "Seat cushion", new Vector3(x, SeatHeight - 0.07f, -0.08f), new Vector3(0.585f, 0.14f, 0.58f), _sage, true);
        foreach (var x in new[] { -0.97f, 0.97f })
        {
            Box(sofa, "Padded armrest", new Vector3(x, 0.46f, 0), new Vector3(0.14f, 0.36f, 0.76f), _sage, true);
            foreach (var z in new[] { -0.26f, 0.26f })
                Cylinder(sofa, "Oak foot", new Vector3(x, 0.09f, z), new Vector3(0.07f, 0.18f, 0.07f), _wood);
        }
    }

    static void Chair(Transform parent, Vector3 position, float yaw)
    {
        var chair = Group(parent, "Armchair", position);
        chair.localRotation = Quaternion.Euler(0, yaw, 0);
        Box(chair, "Seat frame", new Vector3(0, 0.31f, 0), new Vector3(0.64f, 0.06f, 0.56f), _wood);
        Box(chair, "Seat", new Vector3(0, SeatHeight - 0.06f, 0), new Vector3(0.56f, 0.12f, 0.56f), _linen, true);
        Box(chair, "Back", new Vector3(0, ChairHeight - 0.28f, 0.23f), new Vector3(0.56f, 0.56f, 0.14f), _linen, true);
        foreach (var x in new[] { -0.32f, 0.32f })
        {
            Box(chair, "Wood arm", new Vector3(x, 0.61f, 0), new Vector3(0.07f, 0.06f, 0.64f), _wood, true);
            foreach (var z in new[] { -0.22f, 0.22f })
                Box(chair, "Chair leg", new Vector3(x, 0.29f, z), new Vector3(0.06f, 0.58f, 0.06f), _wood);
        }
    }

    static void Table(Transform parent, Vector3 position, float diameter)
    {
        var table = Group(parent, "Round tea table", position);
        Cylinder(table, "Table top", new Vector3(0, TableHeight - 0.025f, 0), new Vector3(diameter, 0.05f, diameter), _wood);
        Cylinder(table, "Pedestal", new Vector3(0, 0.22f, 0), new Vector3(0.13f, 0.39f, 0.13f), _wood);
        Cylinder(table, "Base", new Vector3(0, 0.025f, 0), new Vector3(diameter * 0.6f, 0.05f, diameter * 0.6f), _wood);
        Cylinder(table, "Ceramic vase", new Vector3(0.10f, TableHeight + 0.06f, 0.04f), new Vector3(0.10f, 0.12f, 0.10f), _cream);
        Box(table, "Flower stem", new Vector3(0.10f, TableHeight + 0.19f, 0.04f), new Vector3(0.01f, 0.18f, 0.01f), _leaf);
        Sphere(table, "Flower", new Vector3(0.10f, TableHeight + 0.28f, 0.04f), Vector3.one * 0.08f, _linen);
        Cylinder(table, "Tea cup", new Vector3(-0.12f, TableHeight + 0.035f, -0.06f), new Vector3(0.08f, 0.07f, 0.08f), _cream);
    }

    static void BuildReadingCorner(Transform root)
    {
        var corner = Group(root, "Reading corner", new Vector3(-3.7f, 0, 2.55f));
        Chair(corner, Vector3.zero, 18);
        Chair(corner, new Vector3(1.45f, 0, 0), -18);
        Table(corner, new Vector3(0.73f, 0, -0.4f), 0.45f);
        var bookcase = Group(root, "Low bookcase", new Vector3(-6.25f, 0, 0.8f));
        bookcase.localRotation = Quaternion.Euler(0, -90, 0);
        Box(bookcase, "Back panel", new Vector3(0, 0.55f, 0.17f), new Vector3(1.3f, 1.1f, 0.045f), _wood);
        foreach (var x in new[] { -0.65f, 0.65f })
            Box(bookcase, "Side panel", new Vector3(x, 0.55f, 0), new Vector3(0.06f, 1.1f, 0.42f), _wood);
        var bookColors = new[] { _sage, _linen, _cream, _brass };
        for (var shelf = 0; shelf < 4; shelf++)
        {
            var y = 0.075f + shelf / 3f;
            Box(bookcase, "Shelf", new Vector3(0, y, 0), new Vector3(1.3f, 0.05f, 0.44f), _wood);
            if (shelf == 3) continue;
            for (var book = 0; book < 8; book++)
            {
                var bookHeight = 0.20f + book % 3 * 0.022f;
                Box(bookcase, "Book", new Vector3(-0.49f + book * 0.135f, y + 0.025f + bookHeight / 2, -0.015f),
                    new Vector3(0.08f, bookHeight, 0.25f), bookColors[(book + shelf) % bookColors.Length]);
            }
        }
        var lamp = Group(root, "Reading lamp", new Vector3(-5.0f, 0, 1.75f));
        Cylinder(lamp, "Base", new Vector3(0, 0.025f, 0), new Vector3(0.35f, 0.05f, 0.35f), _brass);
        Cylinder(lamp, "Stem", new Vector3(0, 0.7f, 0), new Vector3(0.035f, 1.4f, 0.035f), _brass);
        Cylinder(lamp, "Linen shade", new Vector3(0, 1.43f, 0), new Vector3(0.43f, 0.4f, 0.43f), _cream);
    }

    static void Plant(Transform root, Vector3 position, float scale)
    {
        var plant = Group(root, "Indoor plant", position);
        plant.localScale = Vector3.one * scale;
        Cylinder(plant, "Ceramic pot", new Vector3(0, 0.22f, 0), new Vector3(0.4f, 0.44f, 0.4f), _cream);
        Cylinder(plant, "Soil", new Vector3(0, 0.445f, 0), new Vector3(0.35f, 0.012f, 0.35f), _soil);
        Cylinder(plant, "Stem", new Vector3(0, 0.84f, 0), new Vector3(0.035f, 0.86f, 0.035f), _wood);
        for (var i = 0; i < 9; i++)
        {
            var angle = i * 137.5f * Mathf.Deg2Rad;
            var leaf = Sphere(plant, "Leaf", new Vector3(Mathf.Cos(angle) * 0.18f, 0.72f + i * 0.075f, Mathf.Sin(angle) * 0.18f),
                new Vector3(0.17f, 0.43f, 0.07f), i % 2 == 0 ? _leaf : _leafLight);
            leaf.localRotation = Quaternion.Euler(25, -angle * Mathf.Rad2Deg, 40);
        }
    }

    static void Sign(Transform room)
    {
        Box(room, "Lounge sign backing", new Vector3(2.3f, 1.85f, 4.72f), new Vector3(1.3f, 0.43f, 0.04f), _wood, true);
        var material = Material("Lounge sign", Color.white);
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/LoungeSign.png");
        Panel(room, "Lounge sign", new Vector3(2.3f, 1.85f, 4.69f), new Vector3(1.2f, 0.35f, 1), material);
    }

    static void Clock(Transform room, Vector3 position)
    {
        var clock = Group(room, "Wall clock", position);
        clock.localScale = Vector3.one * 0.75f;
        var rim = Cylinder(clock, "Oak rim", Vector3.zero, new Vector3(0.48f, 0.05f, 0.48f), _wood);
        rim.localRotation = Quaternion.Euler(90, 0, 0);
        var face = Cylinder(clock, "Clock face", new Vector3(0, 0, -0.03f), new Vector3(0.43f, 0.016f, 0.43f), _cream);
        face.localRotation = Quaternion.Euler(90, 0, 0);
        for (var i = 0; i < 12; i++)
        {
            var angle = i * Mathf.PI / 6;
            var tick = Box(clock, "Hour marker", new Vector3(Mathf.Sin(angle) * 0.175f, Mathf.Cos(angle) * 0.175f, -0.042f),
                new Vector3(0.012f, 0.028f, 0.004f), _brass);
            tick.localRotation = Quaternion.Euler(0, 0, -i * 30);
        }
        Box(clock, "Hour hand", new Vector3(-0.04f, 0.025f, -0.05f), new Vector3(0.10f, 0.013f, 0.006f), _brass).localRotation = Quaternion.Euler(0, 0, -30);
        Box(clock, "Minute hand", new Vector3(0.035f, 0.058f, -0.052f), new Vector3(0.012f, 0.14f, 0.006f), _brass).localRotation = Quaternion.Euler(0, 0, -30);
    }

    static void ConfigureLighting(Transform root)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.50f, 0.51f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.35f, 0.31f);
        RenderSettings.ambientGroundColor = new Color(0.23f, 0.21f, 0.18f);
        var key = GameObject.Find("Directional Light").GetComponent<Light>();
        key.color = new Color(1f, 0.97f, 0.92f);
        key.intensity = 0.8f;
        key.shadowStrength = 0.6f;
        key.transform.rotation = Quaternion.Euler(48, -38, 0);
        var fill = Group(root, "Soft daylight fill", Vector3.zero).gameObject.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.82f, 0.9f, 1f);
        fill.intensity = 0.2f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(35, 135, 0);
    }

    static Transform Group(Transform parent, string name, Vector3 position)
    {
        var group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        return group;
    }

    static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool rounded = false)
    {
        if (rounded) return MeshObject(parent, name, position, size, material, _roundedBlock);
        return Primitive(parent, name, position, size, material, PrimitiveType.Cube);
    }

    static Transform Sphere(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        => Primitive(parent, name, position, size, material, PrimitiveType.Sphere);
    static Transform Cylinder(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        // Unity's cylinder is two units tall; callers supply full dimensions in metres.
        => Primitive(parent, name, position, Vector3.Scale(size, new Vector3(1, 0.5f, 1)), material, PrimitiveType.Cylinder);
    static Transform Panel(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        => MeshObject(parent, name, position, size, material, _wall);

    static Transform Primitive(Transform parent, string name, Vector3 position, Vector3 size, Material material, PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        AddCollisionBox(go, go.GetComponent<MeshFilter>().sharedMesh);
        return go.transform;
    }

    static Transform MeshObject(Transform parent, string name, Vector3 position, Vector3 size, Material material, Mesh mesh)
    {
        var t = Group(parent, name, position);
        t.localScale = size;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        AddCollisionBox(t.gameObject, mesh);
        return t;
    }

    static void AddCollisionBox(GameObject go, Mesh mesh)
    {
        var collider = go.GetComponent<Collider>();
        var box = collider as BoxCollider;
        if (collider != null && box == null) Object.DestroyImmediate(collider);
        if (box == null) box = go.AddComponent<BoxCollider>();
        var bounds = mesh.bounds;
        var size = bounds.size;
        // One-sided visual panels still need a solid volume for contacts from either side.
        if (size.z == 0) size.z = PanelCollisionThickness;
        box.center = bounds.center;
        box.size = size;
        box.enabled = true;
        box.isTrigger = false;
    }

    static Material Material(string name, Color color, float metallic = 0)
    {
        var path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Glossiness", 0.22f);
        material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Mesh CreateWallMesh()
    {
        var path = Folder + "/WallPanel.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = "One sided wall panel" };
        else mesh.Clear();
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static Mesh CreateRoundedBlock()
    {
        var path = Folder + "/RoundedBlock.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var isNew = mesh == null;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        const int steps = 8;
        foreach (var normal in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down })
        {
            var axis = Mathf.Abs(normal.y) > 0.5f ? Vector3.right : Vector3.up;
            var u = Vector3.Cross(axis, normal);
            var v = Vector3.Cross(normal, u);
            var start = vertices.Count;
            for (var y = 0; y <= steps; y++)
            for (var x = 0; x <= steps; x++)
            {
                var p = normal * 0.5f + u * ((float)x / steps - 0.5f) + v * ((float)y / steps - 0.5f);
                var centre = new Vector3(Mathf.Clamp(p.x, -0.4f, 0.4f), Mathf.Clamp(p.y, -0.4f, 0.4f), Mathf.Clamp(p.z, -0.4f, 0.4f));
                var direction = (p - centre).normalized;
                vertices.Add(centre + direction * 0.1f);
                normals.Add(direction);
                if (x == steps || y == steps) continue;
                var a = start + y * (steps + 1) + x;
                triangles.AddRange(new[] { a, a + 1, a + steps + 2, a, a + steps + 2, a + steps + 1 });
            }
        }
        if (isNew) mesh = new Mesh { name = "Soft rounded block" };
        else mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }
}
