using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StrikeZoneEnvironmentGenerator
{
    private const string MenuPath = "Tools/Strike Zone/Generate Bowling Alley";
    private const string GeneratedRootName = "BowlingAlley_Generated";
    private const string AssetRoot = "Assets/StrikeZone";
    private const string MaterialsPath = AssetRoot + "/Materials";
    private const string MeshesPath = AssetRoot + "/Meshes";
    private const string PrefabsPath = AssetRoot + "/Prefabs";
    private const string SeatPrefabPath = PrefabsPath + "/BowlingSeat.prefab";
    private const float LaneWidth = 1.0668f;
    private const float FoulLineZ = 0f;
    private const float LaneLength = 18.288f;
    private const float PinDeckLength = 0.92f;
    private const float ApproachLength = 4.6f;
    private const float SurfaceTop = 0.28f;

    private sealed class Materials
    {
        public Material LaneWood;
        public Material LaneBoardLight;
        public Material LaneBoardDark;
        public Material ApproachWood;
        public Material DeckWood;
        public Material Gutter;
        public Material Edge;
        public Material Floor;
        public Material Wall;
        public Material Trim;
        public Material Seat;
        public Material SeatFabric;
        public Material Metal;
        public Material Screen;
        public Material ScreenAccent;
        public Material LightFixture;
        public Material Line;
    }

    [MenuItem(MenuPath)]
    public static void GenerateBowlingAlley()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != "Assets/Scenes/SampleScene.unity")
        {
            EditorUtility.DisplayDialog(
                "Strike Zone",
                "Open Assets/Scenes/SampleScene.unity before generating the bowling alley.",
                "OK");
            return;
        }

        EnsureFolder("Assets/StrikeZone");
        EnsureFolder(MaterialsPath);
        EnsureFolder(MeshesPath);
        EnsureFolder(PrefabsPath);

        Materials materials = CreateMaterials();
        Mesh leftGutterMesh = CreateGutterMesh("Gutter_Left.asset", true);
        Mesh rightGutterMesh = CreateGutterMesh("Gutter_Right.asset", false);
        GameObject seatPrefab = EnsureSeatPrefab(materials);
        AssetDatabase.SaveAssets();

        GameObject newRoot = new GameObject(GeneratedRootName + "_Building");
        bool built = false;
        try
        {
            BuildEnvironment(newRoot.transform, materials, leftGutterMesh, rightGutterMesh, seatPrefab);
            built = true;
        }
        finally
        {
            if (!built && newRoot != null)
                UnityEngine.Object.DestroyImmediate(newRoot);
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Strike Zone Bowling Alley");

        GameObject previousRoot = FindGeneratedRoot(activeScene);
        if (previousRoot != null)
            Undo.DestroyObjectImmediate(previousRoot);

        newRoot.name = GeneratedRootName;
        Undo.RegisterCreatedObjectUndo(newRoot, "Generate Strike Zone Bowling Alley");
        Selection.activeGameObject = newRoot;
        EditorSceneManager.MarkSceneDirty(activeScene);
        Undo.CollapseUndoOperations(undoGroup);

        EditorUtility.DisplayDialog(
            "Strike Zone",
            "Bowling alley environment generated. Save SampleScene to keep the scene changes.",
            "OK");
    }

    private static void BuildEnvironment(
        Transform root,
        Materials materials,
        Mesh leftGutterMesh,
        Mesh rightGutterMesh,
        GameObject seatPrefab)
    {
        Transform architecture = CreateGroup(root, "Architecture");
        Transform lane = CreateGroup(root, "Lane");
        Transform ballReturn = CreateGroup(root, "BallReturn");
        Transform seating = CreateGroup(root, "Seating");
        Transform signage = CreateGroup(root, "Scoreboard_Location");
        Transform lighting = CreateGroup(root, "Lighting");

        CreateBox(
            "Alley_Floor",
            architecture,
            new Vector3(0f, -0.25f, 8f),
            new Vector3(24f, 0.4f, 42f),
            materials.Floor);
        CreateBox(
            "Left_Wall",
            architecture,
            new Vector3(-11.8f, 2.8f, 7f),
            new Vector3(0.3f, 5.7f, 38f),
            materials.Wall);
        CreateBox(
            "Right_Wall",
            architecture,
            new Vector3(11.8f, 2.8f, 7f),
            new Vector3(0.3f, 5.7f, 38f),
            materials.Wall);
        CreateBox(
            "Back_Wall",
            architecture,
            new Vector3(0f, 2.8f, 26.1f),
            new Vector3(23.6f, 5.7f, 0.3f),
            materials.Wall);
        CreateBox(
            "Ceiling",
            architecture,
            new Vector3(0f, 5.85f, 7f),
            new Vector3(23.6f, 0.3f, 38f),
            materials.Wall);

        BuildLane(lane, materials, leftGutterMesh, rightGutterMesh);
        BuildBallReturn(ballReturn, materials);
        BuildSeating(seating, materials, seatPrefab);
        BuildScoreboard(signage, materials);
        BuildLighting(lighting, materials);
        BuildDecor(architecture, materials);
    }

    private static void BuildLane(
        Transform parent,
        Materials materials,
        Mesh leftGutterMesh,
        Mesh rightGutterMesh)
    {
        float approachCenterZ = FoulLineZ - ApproachLength * 0.5f;
        float laneCenterZ = FoulLineZ + LaneLength * 0.5f;
        float deckCenterZ = FoulLineZ + LaneLength + PinDeckLength * 0.5f;
        float totalTrackLength = LaneLength + PinDeckLength;

        CreateBox(
            "Approach_Base",
            parent,
            new Vector3(0f, 0.05f, approachCenterZ),
            new Vector3(2.2f, 0.2f, ApproachLength),
            materials.Edge);
        CreateBox(
            "Approach_Surface",
            parent,
            new Vector3(0f, 0.215f, approachCenterZ),
            new Vector3(2.2f, 0.13f, ApproachLength),
            materials.ApproachWood);

        CreateBox(
            "Lane_Base",
            parent,
            new Vector3(0f, 0.05f, laneCenterZ),
            new Vector3(1.12f, 0.2f, LaneLength),
            materials.Edge);
        CreateBox(
            "Lane_Surface",
            parent,
            new Vector3(0f, 0.215f, laneCenterZ),
            new Vector3(LaneWidth, 0.13f, LaneLength),
            materials.LaneWood);

        CreateLaneBoards(parent, materials);

        CreateBox(
            "Pin_Deck_Base",
            parent,
            new Vector3(0f, 0.05f, deckCenterZ),
            new Vector3(1.12f, 0.2f, PinDeckLength),
            materials.Edge);
        CreateBox(
            "Pin_Deck_Surface",
            parent,
            new Vector3(0f, 0.215f, deckCenterZ),
            new Vector3(LaneWidth, 0.13f, PinDeckLength),
            materials.DeckWood);

        CreateBox(
            "Foul_Line",
            parent,
            new Vector3(0f, SurfaceTop + 0.004f, FoulLineZ),
            new Vector3(LaneWidth, 0.008f, 0.035f),
            materials.Line,
            false);

        AddGutter(parent, "Left_Gutter", leftGutterMesh, materials.Gutter);
        AddGutter(parent, "Right_Gutter", rightGutterMesh, materials.Gutter);

        CreateBox(
            "Left_Outer_Rail",
            parent,
            new Vector3(-0.94f, 0.13f, totalTrackLength * 0.5f),
            new Vector3(0.12f, 0.26f, totalTrackLength),
            materials.Trim);
        CreateBox(
            "Right_Outer_Rail",
            parent,
            new Vector3(0.94f, 0.13f, totalTrackLength * 0.5f),
            new Vector3(0.12f, 0.26f, totalTrackLength),
            materials.Trim);

        CreateLaneMarkers(parent, materials);

        CreateBox(
            "Approach_Left_Trim",
            parent,
            new Vector3(-1.12f, 0.08f, approachCenterZ),
            new Vector3(0.12f, 0.18f, ApproachLength),
            materials.Trim);
        CreateBox(
            "Approach_Right_Trim",
            parent,
            new Vector3(1.12f, 0.08f, approachCenterZ),
            new Vector3(0.12f, 0.18f, ApproachLength),
            materials.Trim);
    }

    private static void CreateLaneBoards(Transform parent, Materials materials)
    {
        const int boardCount = 12;
        float boardWidth = LaneWidth / boardCount;
        float z = LaneLength * 0.5f;

        for (int i = 0; i < boardCount; i++)
        {
            float x = -LaneWidth * 0.5f + boardWidth * (i + 0.5f);
            Material boardMaterial = (i % 3 == 1) ? materials.LaneBoardLight : materials.LaneBoardDark;
            CreateBox(
                "Lane_Board_" + (i + 1).ToString("00"),
                parent,
                new Vector3(x, SurfaceTop + 0.001f, z),
                new Vector3(boardWidth - 0.001f, 0.002f, LaneLength - 0.01f),
                boardMaterial,
                false);
        }
    }

    private static void CreateLaneMarkers(Transform parent, Materials materials)
    {
        const int markerCount = 7;
        float z = 4.5f;
        for (int i = 0; i < markerCount; i++)
        {
            float x = (i - (markerCount - 1) * 0.5f) * 0.13f;
            CreateBox(
                "Lane_Aim_Marker_" + (i + 1),
                parent,
                new Vector3(x, SurfaceTop + 0.003f, z),
                new Vector3(0.07f, 0.003f, 0.12f),
                materials.Trim,
                false,
                Quaternion.Euler(0f, 45f, 0f));
        }

        for (int i = 0; i < 5; i++)
        {
            float x = (i - 2) * 0.19f;
            CreateBox(
                "Approach_Dot_" + (i + 1),
                parent,
                new Vector3(x, SurfaceTop + 0.002f, -1.7f),
                new Vector3(0.055f, 0.003f, 0.055f),
                materials.Trim,
                false,
                Quaternion.Euler(0f, 45f, 0f));
        }
    }

    private static void AddGutter(
        Transform parent,
        string name,
        Mesh mesh,
        Material material)
    {
        GameObject gutter = new GameObject(name);
        gutter.transform.SetParent(parent, false);

        MeshFilter filter = gutter.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = gutter.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        MeshCollider collider = gutter.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = false;
        collider.isTrigger = false;
    }

    private static Mesh CreateGutterMesh(string fileName, bool left)
    {
        string path = MeshesPath + "/" + fileName;
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = PathNameWithoutExtension(fileName) };
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            mesh.Clear();
        }

        float[] x = left
            ? new[] { -0.84f, -0.76f, -0.62f, -LaneWidth * 0.5f }
            : new[] { LaneWidth * 0.5f, 0.62f, 0.76f, 0.84f };
        float[] y = left
            ? new[] { 0.24f, 0.105f, 0.105f, SurfaceTop }
            : new[] { SurfaceTop, 0.105f, 0.105f, 0.24f };
        float length = LaneLength + PinDeckLength;

        Vector3[] vertices = new Vector3[8];
        for (int i = 0; i < 4; i++)
        {
            vertices[i] = new Vector3(x[i], y[i], 0f);
            vertices[i + 4] = new Vector3(x[i], y[i], length);
        }

        List<int> triangles = new List<int>(18);
        for (int i = 0; i < 3; i++)
        {
            int a = i;
            int b = i + 1;
            int c = i + 5;
            int d = i + 4;
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
            triangles.Add(a);
            triangles.Add(d);
            triangles.Add(c);
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static string PathNameWithoutExtension(string fileName)
    {
        int extensionIndex = fileName.LastIndexOf('.');
        return extensionIndex < 0 ? fileName : fileName.Substring(0, extensionIndex);
    }

    private static void BuildBallReturn(Transform parent, Materials materials)
    {
        Transform machine = CreateGroup(parent, "Ball_Return_Machine");
        CreateBox(
            "Return_Base",
            machine,
            new Vector3(1.7f, 0.28f, -2.45f),
            new Vector3(0.82f, 0.52f, 1.75f),
            materials.Edge);
        CreateBox(
            "Return_Housing",
            machine,
            new Vector3(1.7f, 0.72f, -2.15f),
            new Vector3(0.78f, 0.42f, 0.92f),
            materials.Metal);
        CreateBox(
            "Return_Track",
            machine,
            new Vector3(1.7f, 0.51f, -1.5f),
            new Vector3(0.58f, 0.09f, 1.1f),
            materials.Trim);
        CreateBox(
            "Return_Roller_Left",
            machine,
            new Vector3(1.48f, 0.61f, -1.55f),
            new Vector3(0.055f, 0.08f, 1.05f),
            materials.Metal);
        CreateBox(
            "Return_Roller_Right",
            machine,
            new Vector3(1.92f, 0.61f, -1.55f),
            new Vector3(0.055f, 0.08f, 1.05f),
            materials.Metal);
        CreateBox(
            "Return_Status_Light",
            machine,
            new Vector3(1.7f, 0.95f, -2.12f),
            new Vector3(0.22f, 0.035f, 0.025f),
            materials.ScreenAccent,
            false);
    }

    private static void BuildSeating(Transform parent, Materials materials, GameObject seatPrefab)
    {
        float[] rowZ = { -4.1f, -1.15f };
        float[] sideX = { -3.1f, 3.1f };

        for (int sideIndex = 0; sideIndex < sideX.Length; sideIndex++)
        {
            float x = sideX[sideIndex];
            Quaternion facingLane = Quaternion.Euler(0f, x < 0f ? 90f : -90f, 0f);

            for (int rowIndex = 0; rowIndex < rowZ.Length; rowIndex++)
            {
                InstantiateSeat(
                    seatPrefab,
                    parent,
                    new Vector3(x, 0f, rowZ[rowIndex]),
                    facingLane);
            }

            float tableX = x + (x < 0f ? -0.72f : 0.72f);
            float tableZ = -2.65f;
            CreateBox(
                "Side_Table_" + sideIndex,
                parent,
                new Vector3(tableX, 0.68f, tableZ),
                new Vector3(0.85f, 0.08f, 0.62f),
                materials.Trim);
            for (int leg = 0; leg < 4; leg++)
            {
                float legX = tableX + ((leg & 1) == 0 ? -0.32f : 0.32f);
                float legZ = tableZ + ((leg & 2) == 0 ? -0.22f : 0.22f);
                CreateBox(
                    "Side_Table_Leg_" + sideIndex + "_" + leg,
                    parent,
                    new Vector3(legX, 0.34f, legZ),
                    new Vector3(0.06f, 0.68f, 0.06f),
                    materials.Metal);
            }
        }
    }

    private static void InstantiateSeat(
        GameObject prefab,
        Transform parent,
        Vector3 position,
        Quaternion rotation)
    {
        GameObject seat = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (seat == null)
            throw new InvalidOperationException("Could not instantiate the BowlingSeat prefab.");

        seat.transform.localPosition = position;
        seat.transform.localRotation = rotation;
        seat.name = "Bowling_Seat";
    }

    private static GameObject EnsureSeatPrefab(Materials materials)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SeatPrefabPath);
        if (prefab != null)
            return prefab;

        GameObject stagingRoot = new GameObject("BowlingSeat");
        try
        {
            Transform root = stagingRoot.transform;
            CreateBox("Seat_Legs_Frame", root, new Vector3(0f, 0.27f, 0f), new Vector3(0.62f, 0.12f, 0.62f), materials.Metal);
            CreateBox("Seat_Cushion", root, new Vector3(0f, 0.5f, 0.02f), new Vector3(0.72f, 0.18f, 0.68f), materials.SeatFabric);
            CreateBox("Seat_Back", root, new Vector3(0f, 0.87f, -0.29f), new Vector3(0.72f, 0.62f, 0.14f), materials.SeatFabric);
            CreateBox("Seat_Back_Shell", root, new Vector3(0f, 0.87f, -0.37f), new Vector3(0.78f, 0.68f, 0.06f), materials.Seat);

            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    CreateBox(
                        "Seat_Leg_" + x + "_" + z,
                        root,
                        new Vector3(x * 0.25f, 0.19f, z * 0.24f),
                        new Vector3(0.07f, 0.38f, 0.07f),
                        materials.Metal);
                }
            }

            prefab = PrefabUtility.SaveAsPrefabAsset(stagingRoot, SeatPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(stagingRoot);
        }

        if (prefab == null)
            throw new InvalidOperationException("Could not create the BowlingSeat prefab asset.");

        return prefab;
    }

    private static void BuildScoreboard(Transform parent, Materials materials)
    {
        CreateBox(
            "Overhead_Scoreboard_Frame",
            parent,
            new Vector3(0f, 4.18f, -0.55f),
            new Vector3(4.3f, 0.92f, 0.18f),
            materials.Metal);
        CreateBox(
            "Overhead_Scoreboard_Screen",
            parent,
            new Vector3(0f, 4.18f, -0.65f),
            new Vector3(3.95f, 0.62f, 0.025f),
            materials.Screen,
            false);

        for (int i = 0; i < 10; i++)
        {
            float x = -1.72f + i * 0.382f;
            CreateBox(
                "Score_Display_Cell_" + (i + 1).ToString("00"),
                parent,
                new Vector3(x, 4.18f, -0.67f),
                new Vector3(0.025f, 0.42f, 0.02f),
                materials.ScreenAccent,
                false);
        }

        CreateBox(
            "Back_Wall_Display_Frame",
            parent,
            new Vector3(0f, 4.4f, 25.88f),
            new Vector3(4.5f, 0.9f, 0.16f),
            materials.Metal);
        CreateBox(
            "Back_Wall_Display_Screen",
            parent,
            new Vector3(0f, 4.4f, 25.78f),
            new Vector3(4.15f, 0.62f, 0.025f),
            materials.Screen,
            false);
    }

    private static void BuildLighting(Transform parent, Materials materials)
    {
        float[] positionsZ = { 2.5f, 9.2f, 16f };
        for (int i = 0; i < positionsZ.Length; i++)
        {
            CreateBox(
                "Ceiling_Light_Fixture_" + (i + 1),
                parent,
                new Vector3(0f, 5.62f, positionsZ[i]),
                new Vector3(1.4f, 0.08f, 0.5f),
                materials.LightFixture,
                false);

            GameObject lightObject = new GameObject("Lane_Spotlight_" + (i + 1));
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = new Vector3(0f, 5.5f, positionsZ[i]);
            lightObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            Light spot = lightObject.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1f, 0.91f, 0.76f);
            spot.intensity = 900f;
            spot.range = 17f;
            spot.spotAngle = 58f;
            spot.shadows = LightShadows.None;
            spot.renderMode = LightRenderMode.Auto;
        }
    }

    private static void BuildDecor(Transform parent, Materials materials)
    {
        for (int i = 0; i < 4; i++)
        {
            float z = -3f + i * 7.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 11.62f;
                CreateBox(
                    "Wall_Accent_Panel_" + i + "_" + side,
                    parent,
                    new Vector3(x, 2.35f, z),
                    new Vector3(0.035f, 1.1f, 2.6f),
                    materials.Trim,
                    false);
                CreateBox(
                    "Wall_Accent_Light_" + i + "_" + side,
                    parent,
                    new Vector3(x - side * 0.035f, 2.35f, z),
                    new Vector3(0.035f, 0.75f, 0.16f),
                    materials.ScreenAccent,
                    false);
            }
        }

        CreateBox(
            "Approach_Back_Trim",
            parent,
            new Vector3(0f, 0.12f, -4.72f),
            new Vector3(2.25f, 0.24f, 0.12f),
            materials.Trim);
    }

    private static Materials CreateMaterials()
    {
        return new Materials
        {
            LaneWood = CreateMaterial("Lane_Wood", new Color(0.43f, 0.23f, 0.105f), 0.12f, 0.48f),
            LaneBoardLight = CreateMaterial("Lane_Board_Light", new Color(0.53f, 0.31f, 0.15f), 0.1f, 0.42f),
            LaneBoardDark = CreateMaterial("Lane_Board_Dark", new Color(0.38f, 0.19f, 0.08f), 0.12f, 0.5f),
            ApproachWood = CreateMaterial("Approach_Wood", new Color(0.34f, 0.18f, 0.09f), 0.08f, 0.38f),
            DeckWood = CreateMaterial("Pin_Deck_Wood", new Color(0.28f, 0.14f, 0.065f), 0.08f, 0.35f),
            Gutter = CreateMaterial("Gutter_Dark", new Color(0.035f, 0.045f, 0.06f), 0.3f, 0.4f),
            Edge = CreateMaterial("Lane_Edge", new Color(0.12f, 0.075f, 0.045f), 0.08f, 0.25f),
            Floor = CreateMaterial("Carpet_Floor", new Color(0.075f, 0.09f, 0.115f), 0f, 0.18f),
            Wall = CreateMaterial("Alley_Wall", new Color(0.055f, 0.072f, 0.11f), 0.02f, 0.22f),
            Trim = CreateMaterial("Warm_Trim", new Color(0.55f, 0.21f, 0.065f), 0.18f, 0.44f),
            Seat = CreateMaterial("Seat_Shell", new Color(0.16f, 0.19f, 0.24f), 0.12f, 0.3f),
            SeatFabric = CreateMaterial("Seat_Fabric", new Color(0.12f, 0.23f, 0.29f), 0f, 0.2f),
            Metal = CreateMaterial("Brushed_Metal", new Color(0.31f, 0.35f, 0.39f), 0.72f, 0.58f),
            Screen = CreateMaterial("Scoreboard_Screen", new Color(0.015f, 0.045f, 0.07f), 0.08f, 0.28f),
            ScreenAccent = CreateMaterial("Screen_Accent", new Color(0.1f, 0.8f, 0.65f), 0.12f, 0.55f),
            LightFixture = CreateMaterial("Light_Fixture", new Color(0.95f, 0.82f, 0.59f), 0.05f, 0.4f),
            Line = CreateMaterial("Foul_Line", new Color(0.92f, 0.85f, 0.68f), 0f, 0.24f)
        };
    }

    private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
    {
        string path = MaterialsPath + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                throw new InvalidOperationException("No compatible Lit shader was found for generated materials.");

            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        string folderName = path.Substring(separator + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static GameObject FindGeneratedRoot(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name == GeneratedRootName)
                return roots[i];
        }

        return null;
    }

    private static Transform CreateGroup(Transform parent, string name)
    {
        GameObject group = new GameObject(name);
        group.transform.SetParent(parent, false);
        return group.transform;
    }

    private static GameObject CreateBox(
        string name,
        Transform parent,
        Vector3 position,
        Vector3 size,
        Material material,
        bool withCollider = true,
        Quaternion? rotation = null)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localRotation = rotation ?? Quaternion.identity;
        box.transform.localScale = size;

        if (!withCollider)
        {
            Collider collider = box.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);
        }

        Renderer renderer = box.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        return box;
    }
}
