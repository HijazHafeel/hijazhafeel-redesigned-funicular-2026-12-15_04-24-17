using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TMPro;

public static class StrikeZoneBowlingAlleyGenerator
{
    const string k_ScenePath = "Assets/Scenes/SampleScene.unity";
    const string k_GeneratedRootName = "BowlingAlley_Generated";
    const string k_MaterialFolder = "Assets/StrikeZone/EnvironmentMaterials";

    sealed class MaterialDefinition
    {
        public readonly string Name;
        public readonly Color Color;
        public readonly float Metallic;
        public readonly float Smoothness;
        public readonly Color Emission;

        public MaterialDefinition(string name, Color color, float metallic = 0f, float smoothness = 0.25f, Color emission = default(Color))
        {
            Name = name;
            Color = color;
            Metallic = metallic;
            Smoothness = smoothness;
            Emission = emission;
        }
    }

    [MenuItem("Tools/Strike Zone/Generate Bowling Alley")]
    static void GenerateBowlingAlley()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != k_ScenePath)
        {
            EditorUtility.DisplayDialog(
                "Open SampleScene",
                "Open Assets/Scenes/SampleScene.unity before generating the bowling alley.",
                "OK");
            return;
        }

        if (FindGeneratedRoot(scene) != null &&
            !EditorUtility.DisplayDialog(
                "Regenerate Bowling Alley",
                "Replace the existing BowlingAlley_Generated environment?",
                "Regenerate",
                "Cancel"))
        {
            return;
        }

        EnsureTextMeshProEssentials();
        GameObject generatedRoot = BuildEnvironment(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = generatedRoot;
        Debug.Log("Strike Zone bowling alley generated. Save SampleScene to keep the environment.");
    }

    public static void GenerateAndVerifyBowlingAlleyForBatch()
    {
        Scene scene = EditorSceneManager.OpenScene(k_ScenePath, OpenSceneMode.Single);
        EnsureTextMeshProEssentials();
        Camera mainCamera = GetRequiredComponent<Camera>("Main Camera", scene);
        Light directionalLight = GetRequiredComponent<Light>("Directional Light", scene);
        Volume globalVolume = GetRequiredComponent<Volume>("Global Volume", scene);

        BuildEnvironment(scene);
        BuildEnvironment(scene);
        VerifyEnvironment(scene, mainCamera, directionalLight, globalVolume);
        StrikeZoneScoringTestRunner.RunScoringTests();
        StrikeZoneBowlingPhysicsTestRunner.RunPhysicsCollisionTest();

        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Unity could not save the generated SampleScene.");

        Debug.Log("STRIKE_ZONE_ENVIRONMENT_VERIFICATION_PASSED");
    }

    static void EnsureTextMeshProEssentials()
    {
        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (settings != null && font != null)
            return;

        if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0 ||
            AssetDatabase.FindAssets("t:TMP_FontAsset").Length > 0)
        {
            Debug.LogWarning("Existing TextMeshPro assets were left untouched. Import TMP Essential Resources if the UI font is missing.");
            return;
        }

        UnityEditor.PackageManager.PackageInfo uiPackage =
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Settings).Assembly);
        if (uiPackage == null)
            throw new InvalidOperationException("Could not locate the installed UGUI package for TextMeshPro resources.");

        string packagePath = Path.Combine(uiPackage.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
        if (!File.Exists(packagePath))
            throw new FileNotFoundException("The UGUI package does not contain TMP Essential Resources.", packagePath);

        UnityEditor.AssetPackage.Package.Import(packagePath, false);
        AssetDatabase.Refresh();
        if (Resources.Load<TMP_Settings>("TMP Settings") == null ||
            Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF") == null)
            throw new InvalidOperationException("Unity did not import the TextMeshPro settings and default font.");
    }

    static GameObject BuildEnvironment(Scene scene)
    {
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Strike Zone Bowling Alley");

        Camera mainCamera = FindOnlyComponent<Camera>("Main Camera", scene);
        if (mainCamera == null)
            throw new InvalidOperationException("SampleScene must contain exactly one Main Camera.");

        GameObject oldRoot = FindGeneratedRoot(scene);
        if (oldRoot != null)
        {
            if (mainCamera.transform.IsChildOf(oldRoot.transform))
                Undo.SetTransformParent(mainCamera.transform, null, "Preserve Main Camera");
            Undo.DestroyObjectImmediate(oldRoot);
        }

        Dictionary<string, Material> materials = CreateMaterials();
        PhysicsMaterial lanePhysics = CreatePhysicsMaterial("LanePhysics", 0.22f, 0.18f, 0f);
        PhysicsMaterial pinPhysics = CreatePhysicsMaterial("PinPhysics", 0.42f, 0.36f, 0.06f);
        PhysicsMaterial ballPhysics = CreatePhysicsMaterial("BallPhysics", 0.2f, 0.16f, 0.02f);
        GameObject pinPrefab = CreateOrLoadPinPrefab(materials, pinPhysics);
        GameObject ballPrefab = CreateOrLoadBallPrefab(materials, ballPhysics);

        GameObject root = new GameObject(k_GeneratedRootName);
        Undo.RegisterCreatedObjectUndo(root, "Generate Strike Zone Bowling Alley");
        SceneManager.MoveGameObjectToScene(root, scene);

        BuildLaneAndApproach(root.transform, materials);
        BuildAdjacentLanes(root.transform, materials, lanePhysics);
        ApplyLanePhysics(root.transform, lanePhysics);
        BowlingPin[] pins = BuildPins(root.transform, pinPrefab);
        BuildBallReturn(root.transform, materials);
        BuildSeating(root.transform, materials);
        BuildAudience(root.transform, materials);
        BuildRoom(root.transform, materials);
        BuildLighting(root.transform, materials);
        ConfigureNightAtmosphere(scene);
        BuildGameplay(root.transform, scene, mainCamera, pins, ballPrefab, ballPhysics, materials);

        Undo.CollapseUndoOperations(undoGroup);
        return root;
    }

    static Dictionary<string, Material> CreateMaterials()
    {
        EnsureAssetFolder("Assets/StrikeZone");
        EnsureAssetFolder(k_MaterialFolder);

        MaterialDefinition[] definitions =
        {
            new MaterialDefinition("LaneMaple", new Color(0.82f, 0.48f, 0.19f), 0.035f, 0.82f),
            new MaterialDefinition("ApproachMaple", new Color(0.61f, 0.34f, 0.14f), 0.02f, 0.58f),
            new MaterialDefinition("GutterDark", new Color(0.075f, 0.095f, 0.12f), 0.48f, 0.72f),
            new MaterialDefinition("LaneMarking", new Color(0.93f, 0.72f, 0.38f), 0f, 0.22f),
            new MaterialDefinition("PinWhite", new Color(0.92f, 0.94f, 0.91f), 0.02f, 0.28f),
            new MaterialDefinition("PinRed", new Color(0.72f, 0.035f, 0.045f), 0.02f, 0.3f),
            new MaterialDefinition("WallNavy", new Color(0.035f, 0.07f, 0.12f), 0.05f, 0.25f),
            new MaterialDefinition("WallAccent", new Color(0.08f, 0.30f, 0.37f), 0.12f, 0.34f),
            new MaterialDefinition("Metal", new Color(0.24f, 0.31f, 0.36f), 0.78f, 0.68f),
            new MaterialDefinition("MachineBlue", new Color(0.035f, 0.20f, 0.32f), 0.3f, 0.46f),
            new MaterialDefinition("SeatVinyl", new Color(0.55f, 0.11f, 0.075f), 0f, 0.3f),
            new MaterialDefinition("SeatDark", new Color(0.035f, 0.045f, 0.065f), 0.08f, 0.32f),
            new MaterialDefinition("BallTeal", new Color(0.035f, 0.48f, 0.46f), 0.22f, 0.52f),
            new MaterialDefinition("BallGold", new Color(0.9f, 0.48f, 0.07f), 0.18f, 0.46f),
            new MaterialDefinition("LampGlow", new Color(1f, 0.63f, 0.25f), 0f, 0.2f, new Color(1f, 0.44f, 0.12f) * 2.2f),
            new MaterialDefinition("DisplayGlow", new Color(0.08f, 0.58f, 0.67f), 0.1f, 0.25f, new Color(0.025f, 0.4f, 0.55f) * 1.7f),
            new MaterialDefinition("NeonCyan", new Color(0.035f, 0.48f, 0.65f), 0.05f, 0.22f, new Color(0.02f, 0.7f, 1f) * 2.5f),
            new MaterialDefinition("NeonMagenta", new Color(0.55f, 0.07f, 0.31f), 0.05f, 0.22f, new Color(1f, 0.035f, 0.35f) * 2.1f),
            new MaterialDefinition("PatronSkin", new Color(0.66f, 0.39f, 0.25f), 0f, 0.18f),
            new MaterialDefinition("PatronHair", new Color(0.055f, 0.035f, 0.03f), 0f, 0.18f),
            new MaterialDefinition("PatronShirtTeal", new Color(0.035f, 0.28f, 0.31f), 0f, 0.28f),
            new MaterialDefinition("PatronShirtRed", new Color(0.48f, 0.075f, 0.095f), 0f, 0.28f),
            new MaterialDefinition("PatronShirtGold", new Color(0.68f, 0.34f, 0.08f), 0f, 0.28f),
            new MaterialDefinition("PatronPants", new Color(0.045f, 0.065f, 0.12f), 0f, 0.18f),
            new MaterialDefinition("BrickRust", new Color(0.42f, 0.16f, 0.09f), 0f, 0.22f),
            new MaterialDefinition("BrickWarm", new Color(0.61f, 0.25f, 0.12f), 0f, 0.24f),
            new MaterialDefinition("BrickMortar", new Color(0.19f, 0.105f, 0.085f), 0f, 0.16f),
            new MaterialDefinition("CeilingWood", new Color(0.36f, 0.22f, 0.12f), 0.02f, 0.38f),
            new MaterialDefinition("ScoreboardBlue", new Color(0.018f, 0.045f, 0.15f), 0.16f, 0.4f,
                new Color(0.015f, 0.08f, 0.55f) * 0.65f),
            new MaterialDefinition("PlantGreen", new Color(0.07f, 0.31f, 0.13f), 0f, 0.2f)
        };

        Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
            throw new InvalidOperationException("No compatible Unity material shader was found.");

        foreach (MaterialDefinition definition in definitions)
        {
            string path = k_MaterialFolder + "/" + definition.Name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                material.name = definition.Name;
                AssetDatabase.CreateAsset(material, path);
            }

            SetMaterialColor(material, definition.Color);
            SetMaterialFloat(material, "_Metallic", definition.Metallic);
            SetMaterialFloat(material, "_Smoothness", definition.Smoothness);
            if (definition.Emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                if (material.HasProperty("_EmissionColor"))
                    material.SetColor("_EmissionColor", definition.Emission);
            }
            EditorUtility.SetDirty(material);
            materials.Add(definition.Name, material);
        }

        Texture2D woodGrain = CreateOrLoadWoodGrainTexture();
        materials["LaneMaple"].mainTexture = woodGrain;
        materials["LaneMaple"].mainTextureScale = new Vector2(1f, 18f);
        materials["ApproachMaple"].mainTexture = woodGrain;
        materials["ApproachMaple"].mainTextureScale = new Vector2(4f, 5f);
        AssetDatabase.SaveAssets();
        return materials;
    }

    static Texture2D CreateOrLoadWoodGrainTexture()
    {
        const string assetPath = "Assets/StrikeZone/EnvironmentMaterials/BowlingWoodGrain.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (existing != null)
            return existing;

        const int width = 512;
        const int height = 512;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, true)
        {
            name = "BowlingWoodGrain",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8
        };
        Color[] pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float alongBoard = y / (float)height;
            for (int x = 0; x < width; x++)
            {
                float acrossBoard = x / (float)width;
                float noise = Mathf.PerlinNoise(acrossBoard * 5.5f, alongBoard * 28f);
                float grain = Mathf.Sin((acrossBoard * 42f + noise * 0.32f) * Mathf.PI * 2f);
                float value = Mathf.Clamp(0.89f + noise * 0.09f + grain * 0.025f, 0.78f, 1f);
                pixels[y * width + x] = new Color(value, value, value, 1f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(true, false);
        string absolutePath = Path.Combine(Application.dataPath, "StrikeZone", "EnvironmentMaterials",
            "BowlingWoodGrain.png");
        File.WriteAllBytes(absolutePath, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        Texture2D importedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (importedTexture == null)
            throw new InvalidOperationException("Unity could not import the generated bowling wood texture.");
        return importedTexture;
    }

    static PhysicsMaterial CreatePhysicsMaterial(string name, float staticFriction, float dynamicFriction, float bounciness)
    {
        const string folder = "Assets/StrikeZone/PhysicsMaterials";
        EnsureAssetFolder("Assets/StrikeZone");
        EnsureAssetFolder(folder);
        string path = folder + "/" + name + ".physicMaterial";
        PhysicsMaterial physicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (physicsMaterial == null)
        {
            physicsMaterial = new PhysicsMaterial(name);
            AssetDatabase.CreateAsset(physicsMaterial, path);
        }

        physicsMaterial.staticFriction = staticFriction;
        physicsMaterial.dynamicFriction = dynamicFriction;
        physicsMaterial.bounciness = bounciness;
        physicsMaterial.frictionCombine = PhysicsMaterialCombine.Average;
        physicsMaterial.bounceCombine = PhysicsMaterialCombine.Average;
        EditorUtility.SetDirty(physicsMaterial);
        return physicsMaterial;
    }

    static GameObject CreateOrLoadPinPrefab(Dictionary<string, Material> materials, PhysicsMaterial pinPhysics)
    {
        const string folder = "Assets/StrikeZone/Prefabs";
        const string path = folder + "/BowlingPin.prefab";
        EnsureAssetFolder("Assets/StrikeZone");
        EnsureAssetFolder(folder);
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null)
                throw new InvalidOperationException("Unity could not load the existing BowlingPin prefab.");
            Rigidbody existingBody = contents.GetComponent<Rigidbody>();
            if (existingBody == null)
            {
                PrefabUtility.UnloadPrefabContents(contents);
                throw new InvalidOperationException("The existing BowlingPin prefab has no Rigidbody.");
            }
            existingBody.linearDamping = 0.14f;
            existingBody.angularDamping = 0.45f;
            GameObject updatedPrefab = PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            if (updatedPrefab == null)
                throw new InvalidOperationException("Unity could not update the BowlingPin physics settings.");
            return updatedPrefab;
        }

        GameObject pin = new GameObject("BowlingPin");
        CreatePrefabModelPart(pin.transform, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.11f, 0f),
            new Vector3(0.12f, 0.22f, 0.12f), materials["PinWhite"]);
        CreatePrefabModelPart(pin.transform, PrimitiveType.Capsule, "Neck", new Vector3(0f, 0.24f, 0f),
            new Vector3(0.055f, 0.10f, 0.055f), materials["PinWhite"]);
        CreatePrefabModelPart(pin.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.33f, 0f),
            new Vector3(0.075f, 0.085f, 0.075f), materials["PinWhite"]);
        CreatePrefabModelPart(pin.transform, PrimitiveType.Cylinder, "Stripe_Lower", new Vector3(0f, 0.245f, 0f),
            new Vector3(0.062f, 0.008f, 0.062f), materials["PinRed"]);
        CreatePrefabModelPart(pin.transform, PrimitiveType.Cylinder, "Stripe_Upper", new Vector3(0f, 0.275f, 0f),
            new Vector3(0.062f, 0.008f, 0.062f), materials["PinRed"]);

        CapsuleCollider collider = pin.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 0.19f, 0f);
        collider.radius = 0.065f;
        collider.height = 0.38f;
        collider.material = pinPhysics;
        Rigidbody body = pin.AddComponent<Rigidbody>();
        body.mass = 1.6f;
        body.linearDamping = 0.14f;
        body.angularDamping = 0.45f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        pin.AddComponent<BowlingPin>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(pin, path);
        UnityEngine.Object.DestroyImmediate(pin);
        if (prefab == null)
            throw new InvalidOperationException("Unity could not save the BowlingPin prefab.");
        return prefab;
    }

    static GameObject CreateOrLoadBallPrefab(Dictionary<string, Material> materials, PhysicsMaterial ballPhysics)
    {
        const string folder = "Assets/StrikeZone/Prefabs";
        const string path = folder + "/BowlingBall.prefab";
        EnsureAssetFolder("Assets/StrikeZone");
        EnsureAssetFolder(folder);
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        bool creating = existing == null;
        GameObject ball = creating
            ? GameObject.CreatePrimitive(PrimitiveType.Sphere)
            : PrefabUtility.LoadPrefabContents(path);
        if (ball == null)
            throw new InvalidOperationException("Unity could not load the BowlingBall prefab.");

        try
        {
            ball.name = "BowlingBall";
            if (creating)
                ball.transform.localScale = Vector3.one * 0.218f;

            MeshRenderer renderer = ball.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.sharedMaterial = materials["BallTeal"];

            SphereCollider collider = ball.GetComponent<SphereCollider>();
            if (collider == null)
                collider = ball.AddComponent<SphereCollider>();
            collider.material = ballPhysics;

            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (body == null)
                body = ball.AddComponent<Rigidbody>();
            if (creating)
            {
                body.mass = 7.26f;
                body.linearDamping = 0.025f;
                body.angularDamping = 0.08f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            body.isKinematic = true;

            if (ball.GetComponent<BowlingBall>() == null)
                ball.AddComponent<BowlingBall>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(ball, path);
            if (prefab == null)
                throw new InvalidOperationException("Unity could not save the BowlingBall prefab.");
            return prefab;
        }
        finally
        {
            if (creating)
                UnityEngine.Object.DestroyImmediate(ball);
            else
                PrefabUtility.UnloadPrefabContents(ball);
        }
    }

    static GameObject CreatePrefabModelPart(Transform parent, PrimitiveType type, string name, Vector3 position,
        Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider primitiveCollider = part.GetComponent<Collider>();
        if (primitiveCollider != null)
            UnityEngine.Object.DestroyImmediate(primitiveCollider);
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part;
    }

    static void ApplyLanePhysics(Transform root, PhysicsMaterial lanePhysics)
    {
        foreach (string objectName in new[]
                 {
                     "Player_Approach", "Lane_Surface", "Left_Gutter", "Right_Gutter",
                     "Pin_Deck_Surface", "Left_Gutter_Rail", "Right_Gutter_Rail", "Pin_Pit_Floor",
                     "Left_Pin_Pit_Guide", "Right_Pin_Pit_Guide"
                 })
        {
            Transform laneObject = root.Find(objectName);
            BoxCollider collider = laneObject != null ? laneObject.GetComponent<BoxCollider>() : null;
            if (collider != null)
                collider.material = lanePhysics;
        }
    }

    static void BuildLaneAndApproach(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Player_Approach", new Vector3(0f, -0.06f, -6.25f), new Vector3(7.2f, 0.2f, 12.5f),
            materials["ApproachMaple"], true);
        CreateBox(root, "Main_Approach_Divider_Left",
            new Vector3(-1f, 0.046f, -6.25f), new Vector3(0.025f, 0.008f, 12.5f), materials["NeonCyan"]);
        CreateBox(root, "Main_Approach_Divider_Right",
            new Vector3(1f, 0.046f, -6.25f), new Vector3(0.025f, 0.008f, 12.5f), materials["NeonMagenta"]);
        CreateBox(root, "Lane_Surface", new Vector3(0f, -0.06f, 8.275f), new Vector3(1.06f, 0.18f, 16.55f),
            materials["LaneMaple"], true);
        CreateBox(root, "Pin_Deck_Surface", new Vector3(0f, 0.024f, 17.475f), new Vector3(1.06f, 0.012f, 1.85f),
            materials["ApproachMaple"], true);
        CreateTriggerBox(root, "Pin_Deck_Trigger", new Vector3(0f, 0.4f, 17.65f),
            new Vector3(1.06f, 0.8f, 1.9f));
        CreateBox(root, "Pin_Pit_Floor", new Vector3(0f, -0.06f, 20.1f), new Vector3(2.5f, 0.18f, 3.8f),
            materials["GutterDark"], true);
        CreateBox(root, "Left_Pin_Pit_Guide", new Vector3(-1.2f, 0.3f, 20.1f),
            new Vector3(0.1f, 0.6f, 3.8f), materials["MachineBlue"], true);
        CreateBox(root, "Right_Pin_Pit_Guide", new Vector3(1.2f, 0.3f, 20.1f),
            new Vector3(0.1f, 0.6f, 3.8f), materials["MachineBlue"], true);
        CreateBox(root, "Pinsetter_Backstop", new Vector3(0f, 0.55f, 21.75f), new Vector3(2.5f, 1.1f, 0.25f),
            materials["MachineBlue"], true);

        CreateBox(root, "Left_Gutter", new Vector3(-0.665f, -0.025f, 9.145f), new Vector3(0.25f, 0.13f, 18.29f),
            materials["GutterDark"], true, Quaternion.Euler(0f, 0f, 14f));
        CreateBox(root, "Right_Gutter", new Vector3(0.665f, -0.025f, 9.145f), new Vector3(0.25f, 0.13f, 18.29f),
            materials["GutterDark"], true, Quaternion.Euler(0f, 0f, -14f));
        CreateBox(root, "Left_Gutter_Rail", new Vector3(-0.82f, 0.11f, 9.145f), new Vector3(0.06f, 0.18f, 18.5f),
            materials["Metal"], true);
        CreateBox(root, "Right_Gutter_Rail", new Vector3(0.82f, 0.11f, 9.145f), new Vector3(0.06f, 0.18f, 18.5f),
            materials["Metal"], true);

        CreateBox(root, "Foul_Line", new Vector3(0f, 0.039f, 0.045f), new Vector3(1.055f, 0.012f, 0.07f),
            materials["PinRed"]);

        float[] arrowPositions = { -0.38f, -0.19f, 0f, 0.19f, 0.38f };
        for (int i = 0; i < arrowPositions.Length; i++)
        {
            float z = 4.6f + Mathf.Abs(i - 2) * 0.23f;
            CreateBox(root, "Lane_Aim_Marker_" + (i + 1), new Vector3(arrowPositions[i], 0.039f, z),
                new Vector3(0.065f, 0.008f, 0.16f), materials["LaneMarking"]);
        }

        for (int i = -2; i <= 2; i++)
        {
            CreateCylinder(root, "Approach_Dot_" + (i + 3), new Vector3(i * 0.32f, 0.043f, -1.25f),
                new Vector3(0.055f, 0.006f, 0.055f), materials["LaneMarking"]);
        }
    }

    static BowlingPin[] BuildPins(Transform root, GameObject pinPrefab)
    {
        float rowSpacing = 0.34f;
        float firstRowZ = 16.75f;
        float rowDepth = 0.48f;
        int[] pinsPerRow = { 1, 2, 3, 2 };
        BowlingPin[] pins = new BowlingPin[8];
        for (int row = 0; row < pinsPerRow.Length; row++)
        {
            int rowPinCount = pinsPerRow[row];
            for (int column = 0; column < rowPinCount; column++)
            {
                int pinNumber = Array.FindIndex(pins, pin => pin == null);
                float x = (column - (rowPinCount - 1) * 0.5f) * rowSpacing;
                GameObject pinObject = PrefabUtility.InstantiatePrefab(pinPrefab) as GameObject;
                if (pinObject == null)
                    throw new InvalidOperationException("Unity could not instantiate the BowlingPin prefab.");
                Undo.RegisterCreatedObjectUndo(pinObject, "Generate Bowling Pins");
                pinObject.name = "Pin_" + (pinNumber + 1).ToString("00");
                pinObject.transform.SetParent(root, false);
                pinObject.transform.localPosition = new Vector3(x, 0.03f, firstRowZ + row * rowDepth);
                pinObject.transform.localRotation = Quaternion.identity;
                pins[pinNumber] = pinObject.GetComponent<BowlingPin>();
            }
        }
        return pins;
    }

    static void BuildAdjacentLanes(Transform root, Dictionary<string, Material> materials,
        PhysicsMaterial lanePhysics)
    {
        BuildAdjacentLane(root, "BowlingLane_Left", "Left", -2.55f, -1, materials, lanePhysics,
            materials["PatronShirtGold"], materials["BallGold"]);
        BuildAdjacentLane(root, "BowlingLane_Right", "Right", 2.55f, 1, materials, lanePhysics,
            materials["PatronShirtRed"], materials["BallTeal"]);
    }

    static void BuildAdjacentLane(Transform parent, string laneName, string sideName, float centerX, int side,
        Dictionary<string, Material> materials, PhysicsMaterial lanePhysics, Material bowlerShirt, Material ballMaterial)
    {
        GameObject lane = new GameObject(laneName);
        lane.transform.SetParent(parent, false);
        lane.transform.localPosition = new Vector3(centerX, 0f, 0f);
        Undo.RegisterCreatedObjectUndo(lane, "Generate Adjacent Bowling Lane");

        CreateBox(lane.transform, "Approach_Divider_Left",
            new Vector3(-1f, 0.046f, -6.25f), new Vector3(0.025f, 0.008f, 12.5f),
            materials["NeonCyan"]);
        CreateBox(lane.transform, "Approach_Divider_Right",
            new Vector3(1f, 0.046f, -6.25f), new Vector3(0.025f, 0.008f, 12.5f),
            materials["NeonMagenta"]);

        GameObject surface = CreateBox(lane.transform, "Lane_Surface",
            new Vector3(0f, -0.06f, 8.275f), new Vector3(1.06f, 0.18f, 16.55f),
            materials["LaneMaple"], true);
        surface.GetComponent<BoxCollider>().material = lanePhysics;
        GameObject deck = CreateBox(lane.transform, "Pin_Deck_Surface",
            new Vector3(0f, 0.024f, 17.475f), new Vector3(1.06f, 0.012f, 1.85f),
            materials["ApproachMaple"], true);
        deck.GetComponent<BoxCollider>().material = lanePhysics;

        CreateTriggerBox(lane.transform, "Pin_Deck_Trigger",
            new Vector3(0f, 0.4f, 17.65f), new Vector3(1.06f, 0.8f, 1.9f));

        CreateBox(lane.transform, "Gutter_Left", new Vector3(-0.665f, -0.025f, 9.145f),
            new Vector3(0.25f, 0.13f, 18.29f), materials["GutterDark"], true,
            Quaternion.Euler(0f, 0f, 14f));
        CreateBox(lane.transform, "Gutter_Right", new Vector3(0.665f, -0.025f, 9.145f),
            new Vector3(0.25f, 0.13f, 18.29f), materials["GutterDark"], true,
            Quaternion.Euler(0f, 0f, -14f));
        CreateBox(lane.transform, "Gutter_Rail_Left", new Vector3(-0.82f, 0.11f, 9.145f),
            new Vector3(0.06f, 0.18f, 18.5f), materials["Metal"], true);
        CreateBox(lane.transform, "Gutter_Rail_Right", new Vector3(0.82f, 0.11f, 9.145f),
            new Vector3(0.06f, 0.18f, 18.5f), materials["Metal"], true);
        CreateBox(lane.transform, "Foul_Line", new Vector3(0f, 0.039f, 0.045f),
            new Vector3(1.055f, 0.012f, 0.07f), materials["PinRed"]);
        CreateBox(lane.transform, "Pin_Pit_Floor", new Vector3(0f, -0.06f, 20.1f),
            new Vector3(2.5f, 0.18f, 3.8f), materials["GutterDark"], true);
        CreateBox(lane.transform, "Pinsetter_Backstop", new Vector3(0f, 0.55f, 21.75f),
            new Vector3(2.5f, 1.1f, 0.25f), materials["MachineBlue"], true);

        CreateBox(lane.transform, "Ball_Return_Base", new Vector3(side * 1.35f, 0.23f, -2.35f),
            new Vector3(0.78f, 0.42f, 3.45f), materials["MachineBlue"], true);
        CreateBox(lane.transform, "Ball_Return_Hood", new Vector3(side * 1.35f, 0.51f, -2.35f),
            new Vector3(0.88f, 0.18f, 1.3f), materials["Metal"], true);
        CreateSphere(lane.transform, "Return_Bowling_Ball",
            new Vector3(side * 1.35f, 0.55f, -2.35f), Vector3.one * 0.22f, ballMaterial);

        float[] markerPositions = { -0.38f, 0f, 0.38f };
        for (int i = 0; i < markerPositions.Length; i++)
        {
            float z = 4.6f + Mathf.Abs(i - 1) * 0.23f;
            CreateBox(lane.transform, "Lane_Aim_Marker_" + (i + 1),
                new Vector3(markerPositions[i], 0.039f, z), new Vector3(0.065f, 0.008f, 0.16f),
                materials["LaneMarking"]);
        }

        Transform[] ambientPins = CreateAmbientPinRack(lane.transform, materials);
        CreateAmbientBowler(lane.transform, sideName, side, bowlerShirt, ballMaterial, materials);
        Transform ambientBowler = lane.transform.Find("Bowler_" + sideName);
        Transform throwingArm = ambientBowler.Find(side < 0 ? "Left_Arm" : "Right_Arm");
        Transform thrownBall = ambientBowler.Find("Bowler_Ball");
        Transform returnBall = lane.transform.Find("Return_Bowling_Ball");
        AmbientLaneActivity activity = Undo.AddComponent<AmbientLaneActivity>(lane);
        activity.Configure(ambientBowler, throwingArm, thrownBall, returnBall, ambientPins);
    }

    static Transform[] CreateAmbientPinRack(Transform lane, Dictionary<string, Material> materials)
    {
        float rowSpacing = 0.3f;
        float firstRowZ = 16.75f;
        float rowDepth = 0.48f;
        int[] pinsPerRow = { 1, 2, 3, 4 };
        int pinNumber = 0;
        Transform[] pins = new Transform[10];
        for (int row = 0; row < pinsPerRow.Length; row++)
        {
            int rowPinCount = pinsPerRow[row];
            for (int column = 0; column < rowPinCount; column++)
            {
                float x = (column - (rowPinCount - 1) * 0.5f) * rowSpacing;
                GameObject pin = CreateAmbientPin(lane, "Ambient_Pin_" + (++pinNumber).ToString("00"),
                    new Vector3(x, 0.03f, firstRowZ + row * rowDepth), materials["PinWhite"],
                    materials["PinRed"]);
                pins[pinNumber - 1] = pin.transform;
            }
        }
        return pins;
    }

    static GameObject CreateAmbientPin(Transform parent, string name, Vector3 position, Material white, Material red)
    {
        GameObject pin = new GameObject(name);
        pin.transform.SetParent(parent, false);
        pin.transform.localPosition = position;
        CreateCapsule(pin.transform, "Body", new Vector3(0f, 0.18f, 0f),
            new Vector3(0.12f, 0.18f, 0.12f), white);
        CreateSphere(pin.transform, "Head", new Vector3(0f, 0.35f, 0f),
            new Vector3(0.07f, 0.08f, 0.07f), white);
        CreateCylinder(pin.transform, "Neck_Stripe_Upper", new Vector3(0f, 0.29f, 0f),
            new Vector3(0.055f, 0.008f, 0.055f), red);
        CreateCylinder(pin.transform, "Neck_Stripe_Lower", new Vector3(0f, 0.265f, 0f),
            new Vector3(0.055f, 0.008f, 0.055f), red);
        return pin;
    }

    static void CreateAmbientBowler(Transform lane, string sideName, int side, Material shirt,
        Material ballMaterial, Dictionary<string, Material> materials)
    {
        GameObject bowler = new GameObject("Bowler_" + sideName);
        bowler.transform.SetParent(lane, false);
        bowler.transform.localPosition = new Vector3(0f, 0f, -2.1f);
        CreateCapsule(bowler.transform, "Torso", new Vector3(0f, 0.94f, 0.08f),
            new Vector3(0.34f, 0.36f, 0.28f), shirt);
        CreateSphere(bowler.transform, "Head", new Vector3(0f, 1.43f, 0.1f),
            new Vector3(0.24f, 0.27f, 0.24f), materials["PatronSkin"]);
        CreateSphere(bowler.transform, "Hair", new Vector3(0f, 1.53f, 0.08f),
            new Vector3(0.25f, 0.1f, 0.25f), materials["PatronHair"]);

        for (int legSide = -1; legSide <= 1; legSide += 2)
        {
            GameObject leg = CreateCapsule(bowler.transform,
                legSide < 0 ? "Left_Leg" : "Right_Leg",
                new Vector3(legSide * 0.11f, 0.28f, legSide == side ? 0.12f : -0.08f),
                new Vector3(0.13f, 0.23f, 0.13f), materials["PatronPants"]);
            leg.transform.localRotation = Quaternion.Euler(legSide == side ? 12f : -8f, 0f, 0f);

            GameObject arm = CreateCapsule(bowler.transform,
                legSide < 0 ? "Left_Arm" : "Right_Arm",
                new Vector3(legSide * 0.23f, 0.91f, legSide == side ? 0.2f : 0f),
                new Vector3(0.11f, 0.2f, 0.11f), shirt);
            arm.transform.localRotation = Quaternion.Euler(legSide == side ? 52f : -8f, 0f,
                legSide == side ? -side * 18f : side * 12f);
        }

        CreateSphere(bowler.transform, "Bowler_Ball",
            new Vector3(side * 0.29f, 0.78f, 0.43f), Vector3.one * 0.21f, ballMaterial);
    }

    static void BuildGameplay(Transform root, Scene scene, Camera mainCamera, BowlingPin[] pins,
        GameObject ballPrefab, PhysicsMaterial ballPhysics, Dictionary<string, Material> materials)
    {
        GameObject playerObject = new GameObject("Bowling_Player");
        Undo.RegisterCreatedObjectUndo(playerObject, "Create Bowling Player");
        playerObject.transform.SetParent(root, false);
        playerObject.transform.position = new Vector3(0f, 0f, -2f);
        CharacterController character = playerObject.AddComponent<CharacterController>();
        character.height = 1.8f;
        character.radius = 0.32f;
        character.center = new Vector3(0f, 0.9f, 0f);
        character.stepOffset = 0.3f;
        character.slopeLimit = 45f;

        Undo.SetTransformParent(mainCamera.transform, playerObject.transform, "Reuse Main Camera");
        mainCamera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        mainCamera.transform.localRotation = Quaternion.identity;

        Vector3[] ballReturnPositions =
        {
            new Vector3(1.1f, 0.71f, -2.35f),
            new Vector3(1.35f, 0.71f, -2.35f),
            new Vector3(1.6f, 0.71f, -2.35f)
        };
        BowlingBall[] balls = new BowlingBall[ballReturnPositions.Length];
        for (int i = 0; i < ballReturnPositions.Length; i++)
        {
            GameObject ballObject = PrefabUtility.InstantiatePrefab(ballPrefab) as GameObject;
            if (ballObject == null)
                throw new InvalidOperationException("Unity could not instantiate the BowlingBall prefab.");
            Undo.RegisterCreatedObjectUndo(ballObject, "Create Bowling Ball");
            ballObject.name = "Bowling_Ball_" + (i + 1).ToString("00");
            ballObject.transform.SetParent(root, true);
            ballObject.transform.SetPositionAndRotation(ballReturnPositions[i], Quaternion.identity);
            ballObject.GetComponent<SphereCollider>().material = ballPhysics;
            ballObject.GetComponent<MeshRenderer>().sharedMaterial =
                i == 1 ? materials["BallGold"] : materials["BallTeal"];
            balls[i] = ballObject.GetComponent<BowlingBall>();
        }

        GameObject systems = new GameObject("Bowling_Game_Systems");
        Undo.RegisterCreatedObjectUndo(systems, "Create Bowling Game Systems");
        systems.transform.SetParent(root, false);
        PinResetManager pinManager = systems.AddComponent<PinResetManager>();
        pinManager.SetPins(pins);
        BowlingBallManager ballManager = systems.AddComponent<BowlingBallManager>();
        ballManager.SetBalls(balls);
        BowlingAudioManager audioManager = systems.AddComponent<BowlingAudioManager>();
        BowlingUI ui = systems.AddComponent<BowlingUI>();
        BowlingGameFlow gameFlow = systems.AddComponent<BowlingGameFlow>();
        DesktopBowlingController controller = playerObject.AddComponent<DesktopBowlingController>();

        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        if (actions == null)
            throw new InvalidOperationException("Assets/InputSystem_Actions.inputactions could not be loaded.");

        SetReference(gameFlow, "ballManager", ballManager);
        SetReference(gameFlow, "pins", pinManager);
        SetReference(gameFlow, "player", controller);
        SetReference(gameFlow, "ui", ui);
        SetReference(gameFlow, "audioManager", audioManager);
        SetReference(gameFlow, "actionsAsset", actions);
        Transform scoreboardTransform = root.transform.Find("Overhead_Scoreboard_Text");
        TextMeshPro scoreboardText = scoreboardTransform != null
            ? scoreboardTransform.GetComponent<TextMeshPro>()
            : null;
        if (scoreboardText == null)
            throw new InvalidOperationException("The generated LED scoreboard text is missing.");
        SetReference(ui, "overheadScoreboardText", scoreboardText);
        SetSerializedFloat(controller, "approachMinX", -0.45f);
        SetSerializedFloat(controller, "approachMaxX", 0.45f);
        SetSerializedFloat(controller, "approachMinZ", -10.5f);
        SetSerializedFloat(controller, "approachMaxZ", -0.65f);
        SetSerializedFloat(controller, "maximumAimOffset", 0.45f);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static void BuildBallReturn(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Ball_Return_Base", new Vector3(1.35f, 0.23f, -2.35f), new Vector3(0.78f, 0.42f, 3.45f),
            materials["MachineBlue"], true);
        CreateBox(root, "Ball_Return_Hood", new Vector3(1.35f, 0.51f, -2.35f), new Vector3(0.88f, 0.18f, 1.3f),
            materials["Metal"], true);
        CreateBox(root, "Ball_Return_Track", new Vector3(1.35f, 0.28f, 0.45f), new Vector3(0.57f, 0.10f, 2.45f),
            materials["SeatDark"], true);
        CreateBox(root, "Ball_Return_Side_Left", new Vector3(1.04f, 0.40f, 0.45f), new Vector3(0.06f, 0.28f, 2.45f),
            materials["Metal"], true);
        CreateBox(root, "Ball_Return_Side_Right", new Vector3(1.66f, 0.40f, 0.45f), new Vector3(0.06f, 0.28f, 2.45f),
            materials["Metal"], true);
    }

    static void BuildSeating(Transform root, Dictionary<string, Material> materials)
    {
        float[] rowPositions = { 2.8f, 6.2f, 9.6f };
        for (int row = 0; row < rowPositions.Length; row++)
        {
            CreateSeat(root, "Left_Seating_" + (row + 1), -5.15f, rowPositions[row], materials);
            CreateSeat(root, "Right_Seating_" + (row + 1), 5.15f, rowPositions[row], materials);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 4; i++)
            {
                float z = -4f + i * 5.3f;
                float x = side * 4.15f;
                CreateBox(root, "Decorative_Pillar_" + (side < 0 ? "L_" : "R_") + (i + 1),
                    new Vector3(x, 1.45f, z), new Vector3(0.24f, 2.9f, 0.3f), materials["WallAccent"], true);
                CreateBox(root, "Pillar_Cap_" + (side < 0 ? "L_" : "R_") + (i + 1),
                    new Vector3(x, 2.92f, z), new Vector3(0.4f, 0.12f, 0.46f), materials["Metal"]);
            }
        }
    }

    static void CreateSeat(Transform parent, string name, float x, float z, Dictionary<string, Material> materials)
    {
        GameObject seat = new GameObject(name);
        seat.transform.SetParent(parent, false);
        seat.transform.localPosition = new Vector3(x, 0f, z);
        seat.isStatic = true;
        Undo.RegisterCreatedObjectUndo(seat, "Generate Strike Zone Bowling Alley");

        CreateBox(seat.transform, "Bench_Base", new Vector3(0f, 0.32f, 0f), new Vector3(1.7f, 0.16f, 0.56f), materials["Metal"], true);
        CreateBox(seat.transform, "Seat_Cushion", new Vector3(0f, 0.51f, 0f), new Vector3(1.65f, 0.22f, 0.54f), materials["SeatVinyl"], true);
        CreateBox(seat.transform, "Seat_Back", new Vector3(0f, 0.94f, -0.23f), new Vector3(1.65f, 0.72f, 0.16f), materials["SeatVinyl"], true);
        for (int leg = -1; leg <= 1; leg += 2)
            CreateBox(seat.transform, "Seat_Leg_" + (leg < 0 ? "L" : "R"), new Vector3(leg * 0.65f, 0.16f, 0f),
                new Vector3(0.11f, 0.32f, 0.42f), materials["Metal"], true);
    }

    static void BuildAudience(Transform root, Dictionary<string, Material> materials)
    {
        CreateSeatedPatron(root, "Patron_Left_Teal", -5.15f, 2.8f, materials["PatronShirtTeal"], materials);
        CreateSeatedPatron(root, "Patron_Right_Red", 5.15f, 2.8f, materials["PatronShirtRed"], materials);
        CreateSeatedPatron(root, "Patron_Left_Gold", -5.15f, 6.2f, materials["PatronShirtGold"], materials);
        CreateSeatedPatron(root, "Patron_Right_Teal", 5.15f, 6.2f, materials["PatronShirtTeal"], materials);
        CreateSeatedPatron(root, "Patron_Left_Red", -5.15f, 9.6f, materials["PatronShirtRed"], materials);
        CreateSeatedPatron(root, "Patron_Right_Gold", 5.15f, 9.6f, materials["PatronShirtGold"], materials);
    }

    static void CreateSeatedPatron(Transform parent, string name, float x, float z, Material shirt,
        Dictionary<string, Material> materials)
    {
        GameObject patron = new GameObject(name);
        patron.transform.SetParent(parent, false);
        patron.transform.localPosition = new Vector3(x, 0f, z);

        CreateCapsule(patron.transform, "Torso", new Vector3(0f, 0.94f, 0.08f),
            new Vector3(0.34f, 0.34f, 0.28f), shirt);
        CreateSphere(patron.transform, "Head", new Vector3(0f, 1.39f, 0.1f),
            new Vector3(0.25f, 0.28f, 0.25f), materials["PatronSkin"]);
        CreateSphere(patron.transform, "Hair", new Vector3(0f, 1.49f, 0.08f),
            new Vector3(0.255f, 0.13f, 0.26f), materials["PatronHair"]);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject arm = CreateCapsule(patron.transform, side < 0 ? "Left_Arm" : "Right_Arm",
                new Vector3(side * 0.23f, 0.91f, 0.1f), new Vector3(0.12f, 0.27f, 0.12f), shirt);
            arm.transform.localRotation = Quaternion.Euler(0f, 0f, side * -14f);
            GameObject leg = CreateCapsule(patron.transform, side < 0 ? "Left_Leg" : "Right_Leg",
                new Vector3(side * 0.11f, 0.39f, 0.35f), new Vector3(0.13f, 0.31f, 0.13f),
                materials["PatronPants"]);
            leg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }

    static void BuildRoom(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Rear_Wall", new Vector3(0f, 2f, 22.1f), new Vector3(13.5f, 4f, 0.3f), materials["WallNavy"], true);
        CreateBox(root, "Left_Wall", new Vector3(-6.65f, 1.75f, 5f), new Vector3(0.28f, 3.5f, 24f), materials["WallNavy"], true);
        CreateBox(root, "Right_Wall", new Vector3(6.65f, 1.75f, 5f), new Vector3(0.28f, 3.5f, 24f), materials["WallNavy"], true);
        BuildBrickAccents(root, materials);
        BuildCeilingDetails(root, materials);
        BuildBackWallSign(root, materials);
        BuildOverheadDisplays(root, materials);
        BuildPottedPlants(root, materials);

        CreateBox(root, "Scoreboard_Frame", new Vector3(0f, 3.32f, 11.6f), new Vector3(3.2f, 1.05f, 0.18f), materials["SeatDark"]);
        CreateBox(root, "Scoreboard_Display", new Vector3(0f, 3.34f, 11.48f), new Vector3(2.9f, 0.78f, 0.045f), materials["ScoreboardBlue"]);
        CreateBox(root, "Scoreboard_Left_Panel", new Vector3(-1.03f, 3.34f, 11.44f), new Vector3(0.88f, 0.61f, 0.03f), materials["WallNavy"]);
        CreateBox(root, "Scoreboard_Right_Panel", new Vector3(1.03f, 3.34f, 11.44f), new Vector3(0.88f, 0.61f, 0.03f), materials["WallNavy"]);
        CreateBox(root, "Scoreboard_Neon_Top", new Vector3(0f, 3.9f, 11.48f), new Vector3(3.2f, 0.035f, 0.04f), materials["NeonCyan"]);
        foreach (int side in new[] { -1, 1 })
        {
            float laneX = side * 2.55f;
            string sideName = side < 0 ? "Left" : "Right";
            CreateBox(root, sideName + "_Lane_Scoreboard_Frame",
                new Vector3(laneX, 3.32f, 11.6f), new Vector3(2.0f, 0.8f, 0.16f), materials["SeatDark"]);
            CreateBox(root, sideName + "_Lane_Scoreboard_Display",
                new Vector3(laneX, 3.34f, 11.49f), new Vector3(1.75f, 0.58f, 0.04f),
                materials["ScoreboardBlue"]);
        }
        CreateBox(root, "Left_Wall_Neon", new Vector3(-6.48f, 0.22f, 5f), new Vector3(0.035f, 0.045f, 24f), materials["NeonCyan"]);
        CreateBox(root, "Right_Wall_Neon", new Vector3(6.48f, 0.22f, 5f), new Vector3(0.035f, 0.045f, 24f), materials["NeonMagenta"]);
        CreateBox(root, "Lane_Edge_Neon_Left", new Vector3(-0.91f, 0.02f, 9.145f), new Vector3(0.035f, 0.025f, 18.2f), materials["NeonCyan"]);
        CreateBox(root, "Lane_Edge_Neon_Right", new Vector3(0.91f, 0.02f, 9.145f), new Vector3(0.035f, 0.025f, 18.2f), materials["NeonMagenta"]);

        CreateBox(root, "Ceiling_Beam_Front", new Vector3(0f, 4.1f, -1.5f), new Vector3(12.8f, 0.22f, 0.28f), materials["CeilingWood"]);
        CreateBox(root, "Ceiling_Beam_Back", new Vector3(0f, 4.1f, 14.5f), new Vector3(12.8f, 0.22f, 0.28f), materials["CeilingWood"]);
    }

    static void BuildBrickAccents(Transform root, Dictionary<string, Material> materials)
    {
        float[] panelCenters = { -3.2f, 3.8f, 10.8f, 17.4f };
        for (int side = -1; side <= 1; side += 2)
        {
            string sideName = side < 0 ? "Left" : "Right";
            for (int panel = 0; panel < panelCenters.Length; panel++)
            {
                for (int row = 0; row < 6; row++)
                {
                    for (int column = 0; column < 4; column++)
                    {
                        float stagger = row % 2 == 0 ? 0f : 0.28f;
                        float z = panelCenters[panel] + (column - 1.5f) * 0.56f + stagger;
                        float y = 0.55f + row * 0.47f;
                        Material brick = (row + column + panel) % 3 == 0
                            ? materials["BrickWarm"]
                            : materials["BrickRust"];
                        CreateBox(root, sideName + "_Brick_" + panel + "_" + row + "_" + column,
                            new Vector3(side * 6.49f, y, z), new Vector3(0.075f, 0.42f, 0.51f), brick);
                    }
                }
            }
        }

        CreateBox(root, "Left_Bowl_Mural_Back", new Vector3(-6.43f, 2.2f, 5.2f),
            new Vector3(0.07f, 1.45f, 3.5f), materials["WallAccent"]);
        CreateWorldText(root, "Left_Bowl_Mural", "BOWL", new Vector3(-6.37f, 2.2f, 5.2f),
            new Vector2(3.2f, 1.25f), 1.15f, new Color(1f, 0.84f, 0.55f),
            Quaternion.Euler(0f, 90f, 0f));
        CreateBox(root, "Right_Good_Times_Mural_Back", new Vector3(6.43f, 2.2f, 11.8f),
            new Vector3(0.07f, 1.45f, 3.5f), materials["WallAccent"]);
        CreateWorldText(root, "Right_Good_Times_Mural", "GOOD\nTIMES", new Vector3(6.37f, 2.2f, 11.8f),
            new Vector2(3.2f, 1.25f), 0.78f, new Color(1f, 0.62f, 0.82f),
            Quaternion.Euler(0f, -90f, 0f));
    }

    static void BuildCeilingDetails(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Ceiling_Wood_Panels", new Vector3(0f, 4.48f, 5f),
            new Vector3(13.2f, 0.2f, 26f), materials["CeilingWood"]);
        for (int beam = 0; beam < 10; beam++)
        {
            float z = -6f + beam * 2.65f;
            CreateBox(root, "Ceiling_Cross_Beam_" + (beam + 1), new Vector3(0f, 4.31f, z),
                new Vector3(13f, 0.09f, 0.12f), materials["BrickMortar"]);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            string sideName = side < 0 ? "Left" : "Right";
            Material led = side < 0 ? materials["NeonCyan"] : materials["NeonMagenta"];
            CreateBox(root, sideName + "_Ceiling_Led_Track",
                new Vector3(side * 6.1f, 4.2f, 5f), new Vector3(0.08f, 0.1f, 24f), led);
            CreateBox(root, sideName + "_Ceiling_Warm_Trim",
                new Vector3(side * 5.82f, 4.2f, 5f), new Vector3(0.035f, 0.06f, 24f), materials["LampGlow"]);
        }

        float[] lightRows = { -4.5f, 2f, 8.5f, 15f };
        for (int row = 0; row < lightRows.Length; row++)
        {
            for (int column = -1; column <= 1; column++)
            {
                CreateBox(root, "Ceiling_Lamp_" + row + "_" + column,
                    new Vector3(column * 3.8f, 4.18f, lightRows[row]),
                    new Vector3(1.35f, 0.045f, 0.22f), materials["LampGlow"]);
            }
        }
    }

    static void BuildBackWallSign(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Back_Sign_Board", new Vector3(0f, 2.85f, 21.83f),
            new Vector3(8.7f, 1.55f, 0.12f), materials["SeatDark"]);
        CreateBox(root, "Back_Sign_Upper_Neon", new Vector3(0f, 3.66f, 21.74f),
            new Vector3(8.3f, 0.045f, 0.035f), materials["NeonCyan"]);
        CreateBox(root, "Back_Sign_Lower_Neon", new Vector3(0f, 2.04f, 21.74f),
            new Vector3(8.3f, 0.045f, 0.035f), materials["NeonMagenta"]);
        CreateBox(root, "Back_Sign_Logo_Swoosh", new Vector3(0f, 2.44f, 21.73f),
            new Vector3(6.9f, 0.08f, 0.04f), materials["BallGold"], false, Quaternion.Euler(0f, 0f, -4f));
        CreateWorldText(root, "Strike_Zone_Wall_Title", "STRIKE ZONE", new Vector3(0f, 2.98f, 21.72f),
            new Vector2(7.7f, 0.82f), 0.92f, new Color(1f, 0.86f, 0.68f),
            Quaternion.Euler(0f, 180f, 0f));
        CreateWorldText(root, "Strike_Zone_Wall_Subtitle", "BOWLING  •  OPEN PLAY", new Vector3(0f, 2.35f, 21.71f),
            new Vector2(5.5f, 0.42f), 0.3f, new Color(0.18f, 0.83f, 1f),
            Quaternion.Euler(0f, 180f, 0f));
    }

    static void BuildOverheadDisplays(Transform root, Dictionary<string, Material> materials)
    {
        CreateBox(root, "Overhead_Scoreboard_Frame", new Vector3(-0.95f, 3.72f, -0.75f),
            new Vector3(5.05f, 1.25f, 0.2f), materials["Metal"]);
        CreateBox(root, "Overhead_Scoreboard_Screen", new Vector3(-0.95f, 3.72f, -0.87f),
            new Vector3(4.78f, 1.08f, 0.045f), materials["ScoreboardBlue"]);
        CreateBox(root, "Overhead_Controls_Frame", new Vector3(3.05f, 3.72f, -0.75f),
            new Vector3(2.45f, 1.25f, 0.2f), materials["Metal"]);
        CreateBox(root, "Overhead_Controls_Screen", new Vector3(3.05f, 3.72f, -0.87f),
            new Vector3(2.2f, 1.08f, 0.045f), materials["SeatDark"]);
        foreach (float x in new[] { -3.05f, 1.15f, 2.15f, 3.95f })
        {
            CreateBox(root, "Overhead_Display_Hanger_" + x.ToString("0.00"),
                new Vector3(x, 4.17f, -0.75f), new Vector3(0.08f, 0.72f, 0.08f), materials["Metal"]);
        }

        CreateWorldText(root, "Overhead_Scoreboard_Text",
            "STRIKE ZONE  /  LANE 01\nBALLS 3/3   PINS 8/8\nLAST --   SCORE 000",
            new Vector3(-0.95f, 3.72f, -0.91f), new Vector2(4.55f, 0.92f), 0.22f,
            new Color(0.34f, 1f, 0.72f), Quaternion.Euler(0f, 180f, 0f));
        CreateWorldText(root, "Overhead_Controls_Text", "CONTROLS\nE  PICK UP BALL\nMOUSE  TURN / AIM\nR  RESET   •   ESC  PAUSE",
            new Vector3(3.05f, 3.72f, -0.91f), new Vector2(2.08f, 0.92f), 0.19f,
            new Color(1f, 0.91f, 0.78f), Quaternion.Euler(0f, 180f, 0f));
        CreateWorldText(root, "Left_Lane_Scoreboard_Text", "LANE 02\nPLAYER 02\nOPEN PLAY",
            new Vector3(-2.55f, 3.34f, 11.455f), new Vector2(1.62f, 0.56f), 0.16f,
            new Color(0.34f, 1f, 0.72f), Quaternion.Euler(0f, 180f, 0f));
        CreateWorldText(root, "Right_Lane_Scoreboard_Text", "LANE 03\nPLAYER 03\nOPEN PLAY",
            new Vector3(2.55f, 3.34f, 11.455f), new Vector2(1.62f, 0.56f), 0.16f,
            new Color(0.34f, 1f, 0.72f), Quaternion.Euler(0f, 180f, 0f));
    }

    static void BuildPottedPlants(Transform root, Dictionary<string, Material> materials)
    {
        foreach (int side in new[] { -1, 1 })
        {
            for (int index = 0; index < 2; index++)
            {
                float x = side * 5.55f;
                float z = index == 0 ? -1.4f : 13.2f;
                string plantName = (side < 0 ? "Left" : "Right") + "_Plant_" + (index + 1);
                CreateCylinder(root, plantName + "_Pot", new Vector3(x, 0.35f, z),
                    new Vector3(0.48f, 0.35f, 0.48f), materials["Metal"]);
                CreateCylinder(root, plantName + "_Soil", new Vector3(x, 0.69f, z),
                    new Vector3(0.4f, 0.05f, 0.4f), materials["BrickMortar"]);
                CreateCylinder(root, plantName + "_Stem", new Vector3(x, 1.15f, z),
                    new Vector3(0.08f, 0.48f, 0.08f), materials["PlantGreen"]);
                for (int leaf = 0; leaf < 5; leaf++)
                {
                    float angle = leaf * 72f;
                    Vector3 offset = Quaternion.Euler(0f, angle, 0f) * new Vector3(0.28f, 0.12f, 0f);
                    GameObject foliage = CreateSphere(root, plantName + "_Leaf_" + leaf,
                        new Vector3(x + offset.x, 1.55f + (leaf % 2) * 0.1f, z + offset.z),
                        new Vector3(0.38f, 0.15f, 0.17f), materials["PlantGreen"]);
                    foliage.transform.localRotation = Quaternion.Euler(0f, angle, 22f);
                }
            }
        }
    }

    static TextMeshPro CreateWorldText(Transform parent, string name, string text, Vector3 position,
        Vector2 size, float fontSize, Color color, Quaternion rotation)
    {
        GameObject textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = position;
        textObject.transform.localRotation = rotation;
        textObject.transform.localScale = new Vector3(-1f, 1f, 1f);
        Undo.RegisterCreatedObjectUndo(textObject, "Create Bowling Alley Signage");

        TextMeshPro worldText = Undo.AddComponent<TextMeshPro>(textObject);
        worldText.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        worldText.text = text;
        worldText.fontSize = fontSize;
        worldText.color = color;
        worldText.alignment = TextAlignmentOptions.Center;
        worldText.fontStyle = FontStyles.Bold;
        worldText.rectTransform.sizeDelta = size;
        worldText.margin = new Vector4(0.04f, 0.02f, 0.04f, 0.02f);
        return worldText;
    }

    static GameObject CreateTriggerBox(Transform parent, string name, Vector3 position, Vector3 size)
    {
        GameObject trigger = new GameObject(name);
        trigger.transform.SetParent(parent, false);
        trigger.transform.localPosition = position;
        BoxCollider collider = Undo.AddComponent<BoxCollider>(trigger);
        collider.size = size;
        collider.isTrigger = true;
        Undo.RegisterCreatedObjectUndo(trigger, "Create Bowling Pin Deck Trigger");
        return trigger;
    }

    static void BuildLighting(Transform root, Dictionary<string, Material> materials)
    {
        AddPointLight(root, "Lane_Fill_Light_Left", new Vector3(-2.2f, 3.2f, 3.5f), new Color(1f, 0.66f, 0.39f), 8f, 11f);
        AddPointLight(root, "Lane_Fill_Light_Right", new Vector3(2.2f, 3.2f, 8.5f), new Color(1f, 0.48f, 0.32f), 8f, 11f);
        AddPointLight(root, "Approach_Fill_Light", new Vector3(0f, 3.2f, -5f), new Color(1f, 0.66f, 0.42f), 6f, 9f);
        AddPointLight(root, "Pin_Deck_Fill_Light", new Vector3(0f, 3.5f, 16f), new Color(1f, 0.78f, 0.55f), 9f, 9f);
        AddPointLight(root, "Left_Adjacent_Pin_Light", new Vector3(-2.55f, 3.5f, 16f),
            new Color(0.45f, 0.84f, 1f), 5f, 8f);
        AddPointLight(root, "Right_Adjacent_Pin_Light", new Vector3(2.55f, 3.5f, 16f),
            new Color(1f, 0.52f, 0.2f), 5f, 8f);
    }

    static void ConfigureNightAtmosphere(Scene scene)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.11f, 0.075f, 0.06f);
        RenderSettings.ambientIntensity = 0.8f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.012f, 0.022f, 0.055f);
        RenderSettings.fogStartDistance = 25f;
        RenderSettings.fogEndDistance = 48f;

        Camera camera = FindOnlyComponent<Camera>("Main Camera", scene);
        if (camera != null)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.008f, 0.015f, 0.04f);
        }

        Light directionalLight = FindOnlyComponent<Light>("Directional Light", scene);
        if (directionalLight != null)
        {
            directionalLight.color = new Color(0.38f, 0.48f, 0.78f);
            directionalLight.intensity = 0.16f;
            directionalLight.shadows = LightShadows.None;
        }
    }

    static void AddPointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.localPosition = position;
        Undo.RegisterCreatedObjectUndo(lightObject, "Generate Strike Zone Bowling Alley");

        Light light = Undo.AddComponent<Light>(lightObject);
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    static void SetReference(UnityEngine.Object target, string propertyName, UnityEngine.Object reference)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException(target.name + " is missing the serialized field " + propertyName + ".");
        property.objectReferenceValue = reference;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    static void SetSerializedFloat(UnityEngine.Object target, string propertyName, float value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.propertyType != SerializedPropertyType.Float)
            throw new InvalidOperationException(target.name + " is missing the float field " + propertyName + ".");
        property.floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    static GameObject CreateBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material,
        bool addStaticCollider = false, Quaternion? rotation = null)
    {
        return CreatePrimitive(parent, PrimitiveType.Cube, name, position, scale, material, addStaticCollider, rotation);
    }

    static GameObject CreateSphere(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreatePrimitive(parent, PrimitiveType.Sphere, name, position, scale, material, false, null);
    }

    static GameObject CreateCylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreatePrimitive(parent, PrimitiveType.Cylinder, name, position, scale, material, false, null);
    }

    static GameObject CreateCapsule(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        return CreatePrimitive(parent, PrimitiveType.Capsule, name, position, scale, material, false, null);
    }

    static GameObject CreatePrimitive(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale,
        Material material, bool addStaticCollider, Quaternion? rotation)
    {
        GameObject gameObject = GameObject.CreatePrimitive(type);
        gameObject.name = name;
        gameObject.transform.SetParent(parent, false);
        gameObject.transform.localPosition = position;
        gameObject.transform.localRotation = rotation ?? Quaternion.identity;
        gameObject.transform.localScale = scale;

        Collider primitiveCollider = gameObject.GetComponent<Collider>();
        if (primitiveCollider != null)
            UnityEngine.Object.DestroyImmediate(primitiveCollider);

        MeshRenderer renderer = gameObject.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        if (addStaticCollider)
        {
            BoxCollider collider = Undo.AddComponent<BoxCollider>(gameObject);
            collider.isTrigger = false;
            gameObject.isStatic = true;
            GameObjectUtility.SetStaticEditorFlags(gameObject, StaticEditorFlags.BatchingStatic);
        }

        Undo.RegisterCreatedObjectUndo(gameObject, "Generate Strike Zone Bowling Alley");
        return gameObject;
    }

    static void EnsureAssetFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        string folderName = path.Substring(separator + 1);
        EnsureAssetFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }

    static void SetMaterialColor(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
    }

    static void SetMaterialFloat(Material material, string propertyName, float value)
    {
        if (material.HasProperty(propertyName))
            material.SetFloat(propertyName, value);
    }

    static GameObject FindGeneratedRoot(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == k_GeneratedRootName)
                return root;
        return null;
    }

    static T FindOnlyComponent<T>(string name, Scene scene) where T : Component
    {
        T[] components = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
        T found = null;
        foreach (T component in components)
        {
            if (component.gameObject.scene != scene || component.gameObject.name != name)
                continue;
            if (found != null)
                throw new InvalidOperationException("SampleScene has more than one " + name + ".");
            found = component;
        }
        return found;
    }

    static T GetRequiredComponent<T>(string name, Scene scene) where T : Component
    {
        T component = FindOnlyComponent<T>(name, scene);
        if (component == null)
            throw new InvalidOperationException("Expected exactly one " + name + " before generation.");
        return component;
    }

    static void VerifyEnvironment(Scene scene, Camera mainCamera, Light directionalLight, Volume globalVolume)
    {
        GameObject root = FindGeneratedRoot(scene);
        if (root == null)
            throw new InvalidOperationException("Generated environment root is missing.");

        int rootCount = 0;
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
            if (sceneRoot.name == k_GeneratedRootName)
                rootCount++;
        if (rootCount != 1)
            throw new InvalidOperationException("Expected one generated environment root, found " + rootCount + ".");

        VerifyObject<Camera>("Main Camera", scene, mainCamera);
        VerifyObject<Light>("Directional Light", scene, directionalLight);
        VerifyObject<Volume>("Global Volume", scene, globalVolume);

        Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include);
        int sceneCameraCount = 0;
        foreach (Camera camera in cameras)
            if (camera.gameObject.scene == scene)
                sceneCameraCount++;
        if (sceneCameraCount != 1)
            throw new InvalidOperationException("SampleScene must contain exactly one camera after generation.");

        VerifyStaticCollider(root.transform, "Player_Approach");
        VerifyStaticCollider(root.transform, "Lane_Surface");
        VerifyStaticCollider(root.transform, "Pin_Deck_Surface");
        VerifyStaticCollider(root.transform, "Left_Gutter");
        VerifyStaticCollider(root.transform, "Right_Gutter");
        VerifyStaticCollider(root.transform, "Left_Gutter_Rail");
        VerifyStaticCollider(root.transform, "Right_Gutter_Rail");
        VerifyStaticCollider(root.transform, "Pin_Pit_Floor");
        VerifyStaticCollider(root.transform, "Left_Pin_Pit_Guide");
        VerifyStaticCollider(root.transform, "Right_Pin_Pit_Guide");
        Transform pinDeckTrigger = root.transform.Find("Pin_Deck_Trigger");
        BoxCollider triggerCollider = pinDeckTrigger != null ? pinDeckTrigger.GetComponent<BoxCollider>() : null;
        if (triggerCollider == null || !triggerCollider.isTrigger)
            throw new InvalidOperationException("The pin-deck trigger is missing or is not configured as a trigger.");
        if (pinDeckTrigger.GetComponent<Renderer>() != null)
            throw new InvalidOperationException("The pin-deck trigger must be an invisible collider-only object.");

        if (root.GetComponentsInChildren<Camera>(true).Length != 1)
            throw new InvalidOperationException("The generated environment must contain only the preserved Main Camera.");
        if (root.GetComponentsInChildren<Light>(true).Length != 6)
            throw new InvalidOperationException("Expected six optimized fill lights in the generated environment.");
        Transform laneSurface = root.transform.Find("Lane_Surface");
        Renderer laneRenderer = laneSurface != null ? laneSurface.GetComponent<Renderer>() : null;
        if (laneRenderer == null || laneRenderer.sharedMaterial == null ||
            laneRenderer.sharedMaterial.mainTexture == null)
            throw new InvalidOperationException("The main lane must use the generated wood-grain material.");
        foreach (string requiredDetail in new[]
                 {
                     "Ceiling_Wood_Panels", "Back_Sign_Board", "Overhead_Scoreboard_Screen",
                     "Overhead_Controls_Screen", "Left_Lane_Scoreboard_Text", "Right_Lane_Scoreboard_Text",
                     "Left_Brick_0_0_0", "Right_Brick_0_0_0"
                 })
            if (root.transform.Find(requiredDetail) == null)
                throw new InvalidOperationException("The generated bowling-alley detail is missing: " + requiredDetail);
        TextMeshPro[] signs = root.GetComponentsInChildren<TextMeshPro>(true);
        if (signs.Length < 6)
            throw new InvalidOperationException("Expected readable world-space bowling-alley signs and displays.");
        foreach (string laneName in new[] { "BowlingLane_Left", "BowlingLane_Right" })
        {
            Transform lane = root.transform.Find(laneName);
            if (lane == null || lane.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name.StartsWith("Ambient_Pin_", StringComparison.Ordinal)) != 10 ||
                lane.Find("Bowler_" + (laneName.EndsWith("Left", StringComparison.Ordinal) ? "Left" : "Right")) == null)
                throw new InvalidOperationException(laneName + " must have its own ten-pin rack and bowler.");
            Transform laneTrigger = lane.Find("Pin_Deck_Trigger");
            BoxCollider laneTriggerCollider = laneTrigger != null ? laneTrigger.GetComponent<BoxCollider>() : null;
            if (laneTriggerCollider == null || !laneTriggerCollider.isTrigger ||
                laneTrigger.GetComponent<Renderer>() != null)
                throw new InvalidOperationException(laneName + " must have an invisible pin-deck trigger.");
            AmbientLaneActivity activity = lane.GetComponent<AmbientLaneActivity>();
            if (activity == null || !activity.IsConfigured)
                throw new InvalidOperationException(laneName + " must have an animated bowler and pin rack.");
        }
        BowlingPin[] pins = root.GetComponentsInChildren<BowlingPin>(true);
        if (pins.Length != 8)
            throw new InvalidOperationException("Expected exactly eight reusable physics bowling pins.");
        foreach (BowlingPin pin in pins)
            if (pin.GetComponent<CapsuleCollider>() == null || !pin.GetComponent<CapsuleCollider>().enabled ||
                pin.GetComponent<Rigidbody>() == null)
                throw new InvalidOperationException(pin.name + " is missing its collider or Rigidbody.");
        if (pins.Select(pin => pin.transform.position).Distinct().Count() != 8)
            throw new InvalidOperationException("The primary lane pins must occupy eight separate positions.");

        BowlingBallManager ballManager = root.GetComponentInChildren<BowlingBallManager>(true);
        BowlingBall[] balls = root.GetComponentsInChildren<BowlingBall>(true);
        if (balls.Length != 3 || ballManager == null || ballManager.Balls.Length != 3)
            throw new InvalidOperationException("Expected exactly three managed bowling balls.");
        foreach (BowlingBall ball in balls)
        {
            Rigidbody body = ball.GetComponent<Rigidbody>();
            if (ball.GetComponent<SphereCollider>() == null || !ball.GetComponent<SphereCollider>().enabled ||
                body == null || !body.isKinematic || body.linearVelocity.sqrMagnitude > 0.000001f ||
                body.angularVelocity.sqrMagnitude > 0.000001f)
                throw new InvalidOperationException(ball.name + " is missing its collider or Rigidbody.");
        }
        if (root.GetComponentsInChildren<DesktopBowlingController>(true).Length != 1)
            throw new InvalidOperationException("Expected one desktop player controller.");
        DesktopBowlingController controller = root.GetComponentInChildren<DesktopBowlingController>(true);
        VerifySerializedFloat(controller, "maximumAimOffset", 0.45f);
        VerifySerializedFloat(controller, "approachMinX", -0.45f);
        VerifySerializedFloat(controller, "approachMaxX", 0.45f);
        VerifySerializedFloat(controller, "approachMaxZ", -0.65f);
        BowlingUI ui = root.GetComponentInChildren<BowlingUI>(true);
        SerializedProperty scoreboardReference = new SerializedObject(ui).FindProperty("overheadScoreboardText");
        if (scoreboardReference == null || scoreboardReference.objectReferenceValue == null)
            throw new InvalidOperationException("The live LED scoreboard is not connected to the bowling UI.");
        if (Vector3.Distance(controller.transform.position, ballManager.AvailableBall.transform.position) >
            controller.InteractionRange)
            throw new InvalidOperationException("The player must start within pickup range of the first ball.");
        if (root.GetComponentsInChildren<BowlingGameFlow>(true).Length != 1)
            throw new InvalidOperationException("Expected one bowling game-flow manager.");
    }

    static void VerifyObject<T>(string name, Scene scene, T expected) where T : Component
    {
        T[] components = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
        foreach (T component in components)
            if (component.gameObject.scene == scene && component.gameObject.name == name &&
                ReferenceEquals(component, expected))
                return;
        throw new InvalidOperationException(name + " was not preserved during generation.");
    }

    static void VerifyStaticCollider(Transform root, string name)
    {
        Transform item = root.Find(name);
        if (item == null)
            throw new InvalidOperationException("Required generated object is missing: " + name + ".");

        BoxCollider collider = item.GetComponent<BoxCollider>();
        if (collider == null || collider.isTrigger || !item.gameObject.isStatic)
            throw new InvalidOperationException(name + " must have a non-trigger static BoxCollider.");
    }

    static void VerifySerializedFloat(UnityEngine.Object target, string propertyName, float expected)
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(propertyName);
        if (property == null || property.propertyType != SerializedPropertyType.Float ||
            !Mathf.Approximately(property.floatValue, expected))
            throw new InvalidOperationException(target.name + "." + propertyName +
                                                " must be set to " + expected + ".");
    }
}
