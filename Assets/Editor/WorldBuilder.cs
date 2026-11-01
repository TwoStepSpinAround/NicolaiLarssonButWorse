using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Builds the level scenes, the Extra prefab, textures, materials, sky and lighting.
// Runs automatically only when a level scene is missing, or via Tools > Build All Levels.
// Shared objects (player, platforms, camera, HUD, ...) are swapped for the prefabs in Assets/Prefabs,
// and existing prefabs, materials and textures are never overwritten, so your edits to them survive a rebuild.
[InitializeOnLoad]
public static class WorldBuilder
{
    const string MaterialFolder = "Assets/Materials";
    const string PrefabFolder = "Assets/Prefabs";
    const string ExtraPrefabPath = PrefabFolder + "/Extra.prefab";
    const string SceneFolder = "Assets/Scenes";
    const string VolumeProfilePath = "Assets/Settings/LevelPostProcessing.asset";

    static readonly Vector3 PlatformSize = new Vector3(4f, 0.5f, 4f);

    // Each level is a floating island with a start elevator sunk into it and an end elevator,
    // either sunk into the floor (endHeight 0) or sitting on a pillar with its top at endHeight.
    struct LevelDefinition
    {
        public string name;
        public string title;
        public Vector2 groundSize;
        public Vector2 start;
        public Vector2 end;
        public float endHeight;
        public int maxExtras;
        public string hint;
        public System.Action<Transform> buildObstacles;
    }

    // Player jump reaches about 1.8 units, or about 2.8 when jumping off an extra.
    static readonly LevelDefinition[] Levels =
    {
        new LevelDefinition
        {
            name = "Level1", title = "LEVEL 1  ·  EXTRAS",
            groundSize = new Vector2(16f, 30f), start = new Vector2(0f, -11f), end = new Vector2(0f, 11f),
            endHeight = 2.5f, maxExtras = 1,
            hint = "Hold Shift to place an extra. Jump onto it to climb up to the goal.",
        },
        new LevelDefinition
        {
            name = "Level2", title = "LEVEL 2  ·  BUTTONS",
            groundSize = new Vector2(30f, 30f), start = new Vector2(-10f, -10f), end = new Vector2(10f, 10f),
            endHeight = 0f, maxExtras = 2,
            hint = "Buttons open gates while something stands on them. Leave an extra on a button.",
            buildObstacles = BuildLevel2Obstacles,
        },
        new LevelDefinition
        {
            name = "Level3", title = "LEVEL 3  ·  SCALES",
            groundSize = new Vector2(44f, 24f), start = new Vector2(-17f, 0f), end = new Vector2(17f, 0f),
            endHeight = 3.8f, maxExtras = 3,
            hint = "Scales tip toward the heavier side. Use your extras as counterweight.",
            buildObstacles = BuildLevel3Obstacles,
        },
        new LevelDefinition
        {
            name = "Level4", title = "LEVEL 4  ·  EVERYTHING",
            groundSize = new Vector2(30f, 56f), start = new Vector2(0f, -24f), end = new Vector2(10f, 22f),
            endHeight = 3.8f, maxExtras = 5,
            hint = "Climb, press and balance. Everything you have learned, all at once.",
            buildObstacles = BuildLevel4Obstacles,
        },
    };

    static Material grassMat, stoneMat, cliffMat, startMat, endMat, gateMat, woodMat;
    static Material buttonMat, buttonPressedMat, playerMat, eyeWhiteMat, eyePupilMat;
    static Material foliageMat, barkMat, cloudMat;
    static VolumeProfile volumeProfile;
    static Material skyMat;

    static WorldBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (Levels.All(l => AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(l)) != null)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAllLevels();
        };
    }

    static string ScenePath(LevelDefinition level) => $"{SceneFolder}/{level.name}.unity";

    [MenuItem("Tools/Build All Levels")]
    static void BuildAllLevelsFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Build All Levels",
            "This regenerates every level scene from code and replaces any changes made directly in those scenes.\n\n" +
            "Prefabs, materials and textures are kept as they are.", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildAllLevels();
    }

    public static void BuildAllLevels()
    {
        try
        {
            EditorUtility.DisplayProgressBar("Building levels", "Painting textures", 0.1f);
            BuildMaterials();
            volumeProfile = BuildVolumeProfile();
            var extraPrefab = BuildExtraPrefab();

            for (int i = 0; i < Levels.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Building levels", Levels[i].name, 0.4f + 0.6f * i / Levels.Length);
                BuildLevel(Levels[i], extraPrefab, seed: i + 1);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        EditorBuildSettings.scenes = Levels.Select(l => new EditorBuildSettingsScene(ScenePath(l), true)).ToArray();
        EditorSceneManager.OpenScene(ScenePath(Levels[0]));
        Debug.Log("Levels built. Press Play: WASD to move, Space to jump, hold Shift to place an extra, right-drag to orbit.");
    }

    static void BuildMaterials()
    {
        var grass = TextureGenerator.Grass();
        var stone = TextureGenerator.Stone();
        var metal = TextureGenerator.Metal();
        var wood = TextureGenerator.Wood();
        var hazard = TextureGenerator.Hazard();
        var box = TextureGenerator.BoxFace();
        var button = TextureGenerator.ButtonPlate();

        grassMat = GetMaterial("Ground", Color.white, grass, smoothness: 0.05f);
        stoneMat = GetMaterial("Obstacle", Color.white, stone, smoothness: 0.15f);
        cliffMat = GetMaterial("Cliff", new Color(0.72f, 0.68f, 0.64f), stone, smoothness: 0.1f);
        startMat = GetMaterial("StartPlatform", new Color(0.92f, 0.94f, 0.96f), metal, smoothness: 0.55f, metallic: 0.6f);
        endMat = GetMaterial("EndPlatform", new Color(1f, 0.78f, 0.3f), metal, smoothness: 0.6f, metallic: 0.7f,
            emission: new Color(0.3f, 0.2f, 0.03f));
        gateMat = GetMaterial("Gate", Color.white, hazard, smoothness: 0.4f, metallic: 0.4f);
        woodMat = GetMaterial("Scale", Color.white, wood, smoothness: 0.2f);
        buttonMat = GetMaterial("Button", new Color(0.95f, 0.22f, 0.16f), button, smoothness: 0.5f,
            emission: new Color(0.7f, 0.08f, 0.04f));
        buttonPressedMat = GetMaterial("ButtonPressed", new Color(0.25f, 0.9f, 0.3f), button, smoothness: 0.5f,
            emission: new Color(0.1f, 0.9f, 0.2f));
        playerMat = GetMaterial("Player", new Color(1f, 0.45f, 0.2f), box, smoothness: 0.45f);
        eyeWhiteMat = GetMaterial("EyeWhite", Color.white, smoothness: 0.7f);
        eyePupilMat = GetMaterial("EyePupil", new Color(0.05f, 0.05f, 0.07f), smoothness: 0.9f);
        foliageMat = GetMaterial("Foliage", new Color(0.55f, 0.8f, 0.45f), grass, smoothness: 0f);
        barkMat = GetMaterial("Bark", new Color(0.6f, 0.45f, 0.35f), wood, smoothness: 0.1f);
        cloudMat = GetMaterial("Cloud", Color.white, smoothness: 0f, emission: new Color(0.35f, 0.38f, 0.42f));

        skyMat = GetSkyMaterial();
    }

    static void BuildLevel(LevelDefinition def, Extra extraPrefab, int seed)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpEnvironment();

        var world = new GameObject("World");
        var start = new Vector3(def.start.x, -PlatformSize.y * 0.5f, def.start.y);
        var end = new Vector3(def.end.x, def.endHeight - PlatformSize.y * 0.5f, def.end.y);

        BuildIsland(world.transform, def);

        var startPlatform = CreatePlatform("Start Platform", start, startMat, isExit: false);
        var endPlatform = CreatePlatform("End Platform", end, endMat, isExit: true);
        if (def.endHeight > 0f)
        {
            float pillarHeight = def.endHeight - PlatformSize.y;
            CreateBox("Goal Pillar", world.transform, new Vector3(def.end.x, pillarHeight * 0.5f, def.end.y),
                new Vector3(PlatformSize.x, pillarHeight, PlatformSize.z), stoneMat, tile: 4f);
        }

        // Warm glow above the goal so it reads from anywhere in the level. Rides up with the platform.
        var glow = new GameObject("Goal Light").AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.8f, 0.4f);
        glow.intensity = 4f;
        glow.range = 9f;
        glow.transform.position = end + Vector3.up * 2.5f;
        glow.transform.SetParent(endPlatform.transform, true);

        def.buildObstacles?.Invoke(world.transform);
        BuildScenery(def, seed);

        var player = CreateBox("Player", null, start + new Vector3(0f, 0.75f, 0f), Vector3.one, playerMat);
        player.AddComponent<Rigidbody>();
        player.AddComponent<BoxMover>();
        var playerController = player.AddComponent<PlayerController>();
        AddFace(player);

        var playerCamera = BuildCamera(player.transform);

        var level = new GameObject("Level Manager").AddComponent<LevelManager>();
        level.MaxExtras = def.maxExtras;
        level.extraPrefab = extraPrefab;
        level.player = playerController;
        level.startPlatform = startPlatform;
        level.playerCamera = playerCamera;
        level.levelTitle = def.title;
        level.hint = def.hint;

        BuildHUD(def);

        // Swap the shared objects for prefab instances (or create the prefabs on the very first build).
        PrefabConverter.ConvertScene(scene);
        EditorSceneManager.SaveScene(scene, ScenePath(def));
    }

    // Grass floor on a thick stone base, with shafts cut through it for sunken elevators,
    // a low stone rim around the edge and invisible walls above it.
    static void BuildIsland(Transform world, LevelDefinition def)
    {
        var holes = def.endHeight > 0f ? new[] { def.start } : new[] { def.start, def.end };
        var holeSize = new Vector2(PlatformSize.x, PlatformSize.z);

        foreach (var rect in SubtractHoles(def.groundSize, holes, holeSize))
        {
            CreateBox("Ground", world, new Vector3(rect.center.x, -0.5f, rect.center.y), new Vector3(rect.width, 1f, rect.height), grassMat, tile: 4f);
            CreateBox("Cliff", world, new Vector3(rect.center.x, -2.75f, rect.center.y), new Vector3(rect.width, 3.5f, rect.height), cliffMat, tile: 4f);
        }
        // A narrower layer underneath gives the island a rocky, floating silhouette.
        foreach (var rect in SubtractHoles(def.groundSize - new Vector2(4f, 4f), holes, holeSize))
            CreateBox("Cliff", world, new Vector3(rect.center.x, -6f, rect.center.y), new Vector3(rect.width, 3f, rect.height), cliffMat, tile: 4f);

        float hx = def.groundSize.x * 0.5f, hz = def.groundSize.y * 0.5f;
        const float rimWidth = 0.6f, rimHeight = 0.4f;
        CreateBox("Rim", world, new Vector3(0f, rimHeight * 0.5f, hz - rimWidth * 0.5f), new Vector3(def.groundSize.x, rimHeight, rimWidth), stoneMat, tile: 4f);
        CreateBox("Rim", world, new Vector3(0f, rimHeight * 0.5f, -hz + rimWidth * 0.5f), new Vector3(def.groundSize.x, rimHeight, rimWidth), stoneMat, tile: 4f);
        CreateBox("Rim", world, new Vector3(hx - rimWidth * 0.5f, rimHeight * 0.5f, 0f), new Vector3(rimWidth, rimHeight, def.groundSize.y), stoneMat, tile: 4f);
        CreateBox("Rim", world, new Vector3(-hx + rimWidth * 0.5f, rimHeight * 0.5f, 0f), new Vector3(rimWidth, rimHeight, def.groundSize.y), stoneMat, tile: 4f);

        // Invisible walls around the edge so nothing can fall off.
        CreateWall("Edge North", world, new Vector3(0f, 5f, hz + 0.5f), new Vector3(def.groundSize.x + 2f, 10f, 1f));
        CreateWall("Edge South", world, new Vector3(0f, 5f, -hz - 0.5f), new Vector3(def.groundSize.x + 2f, 10f, 1f));
        CreateWall("Edge East", world, new Vector3(hx + 0.5f, 5f, 0f), new Vector3(1f, 10f, def.groundSize.y + 2f));
        CreateWall("Edge West", world, new Vector3(-hx - 0.5f, 5f, 0f), new Vector3(1f, 10f, def.groundSize.y + 2f));
    }

    // Two walls split the level into three rooms. Each wall has a gate that drops into the floor
    // while its button is held down. The buttons sit against the walls, so an extra copying your
    // moves gets pushed into the wall and stays on the button as you walk through the gate.
    static void BuildLevel2Obstacles(Transform world)
    {
        // Wall across the middle, gate on the west side, button on the east side.
        var gate1 = BuildGateWall(world, z: 0f, halfWidth: 15f, gateX: -10f);
        CreateButton("Button 1", world, new Vector3(6f, 0f, -1.6f), gate1);

        // Wall splitting the north half, guarding the goal.
        const float wallHeight = 5f;
        CreateBox("Wall 2", world, new Vector3(3f, wallHeight * 0.5f, 3.25f), new Vector3(1f, wallHeight, 5.5f), stoneMat, tile: 4f);
        CreateBox("Wall 2", world, new Vector3(3f, wallHeight * 0.5f, 12.5f), new Vector3(1f, wallHeight, 5f), stoneMat, tile: 4f);
        var gate2 = CreateGate("Gate 2", world, new Vector3(3f, wallHeight * 0.5f, 8f), new Vector3(1f, wallHeight, 4f));
        CreateButton("Button 2", world, new Vector3(1.4f, 0f, 13f), gate2);
    }

    // A seesaw next to the goal pillar. Its high end is the only way up, and it only
    // stays up while something heavier (your extras) sits on the other end.
    static void BuildLevel3Obstacles(Transform world)
    {
        CreateSeesaw(world, new Vector3(9.5f, 1.25f, 0f));
    }

    // All three ideas in a row: climb a cliff wall off an extra, hold a gate open with
    // a button, then balance the seesaw to reach the goal pillar.
    static void BuildLevel4Obstacles(Transform world)
    {
        CreateBox("Climbing Wall", world, new Vector3(0f, 1.25f, -12f), new Vector3(30f, 2.5f, 2f), stoneMat, tile: 4f);

        var gate = BuildGateWall(world, z: 6f, halfWidth: 15f, gateX: -10f);
        CreateButton("Button", world, new Vector3(8f, 0f, 4.4f), gate);

        CreateSeesaw(world, new Vector3(2.5f, 1.25f, 22f));
    }

    // A tall wall across the level along x with a 4-wide gate in it.
    static MovingPlatform BuildGateWall(Transform world, float z, float halfWidth, float gateX)
    {
        const float wallHeight = 5f, gateWidth = 4f;
        float gateMin = gateX - gateWidth * 0.5f, gateMax = gateX + gateWidth * 0.5f;

        float westWidth = gateMin + halfWidth;
        float eastWidth = halfWidth - gateMax;
        if (westWidth > 0f)
            CreateBox("Wall", world, new Vector3(-halfWidth + westWidth * 0.5f, wallHeight * 0.5f, z), new Vector3(westWidth, wallHeight, 1f), stoneMat, tile: 4f);
        if (eastWidth > 0f)
            CreateBox("Wall", world, new Vector3(halfWidth - eastWidth * 0.5f, wallHeight * 0.5f, z), new Vector3(eastWidth, wallHeight, 1f), stoneMat, tile: 4f);

        return CreateGate("Gate", world, new Vector3(gateX, wallHeight * 0.5f, z), new Vector3(gateWidth, wallHeight, 1f));
    }

    static void CreateSeesaw(Transform world, Vector3 pivot)
    {
        CreateBox("Scale Pivot", world, new Vector3(pivot.x, (pivot.y - 0.35f) * 0.5f, pivot.z), new Vector3(0.6f, pivot.y - 0.35f, 3f), stoneMat, tile: 2f);

        var plank = CreateBox("Scale Plank", world, pivot, new Vector3(10f, 0.5f, 3f), woodMat, tile: 3f);
        var body = plank.AddComponent<Rigidbody>();
        body.mass = 2f;
        body.angularDamping = 0.5f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;

        var hinge = plank.AddComponent<HingeJoint>();
        hinge.anchor = Vector3.zero;
        hinge.axis = Vector3.forward;
        hinge.useLimits = true;
        hinge.limits = new JointLimits { min = -15f, max = 15f };
    }

    static MovingPlatform CreateGate(string name, Transform parent, Vector3 position, Vector3 size)
    {
        var go = CreateBox(name, parent, position, size, gateMat, tile: 2f);
        go.AddComponent<Rigidbody>();
        var gate = go.AddComponent<MovingPlatform>();
        // Sink until the top is just below the floor.
        gate.loweredOffset = new Vector3(0f, -(size.y + 0.02f), 0f);
        gate.speed = 6f;
        return gate;
    }

    static void CreateButton(string name, Transform parent, Vector3 position, MovingPlatform target)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;

        // Trigger volume above the button that notices anything standing on it.
        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.5f, 0f);
        trigger.size = new Vector3(2f, 1f, 2f);

        // Thin plate with no collider, so it never trips up the boxes walking onto it.
        var visual = CreateDecor(PrimitiveType.Cube, "Plate", go.transform, position, new Vector3(1.8f, 0.1f, 1.8f), buttonMat);

        var button = go.AddComponent<PressureButton>();
        button.target = target;
        button.visual = visual.transform;
        button.releasedMaterial = buttonMat;
        button.pressedMaterial = buttonPressedMat;
    }

    static ElevatorPlatform CreatePlatform(string name, Vector3 position, Material material, bool isExit)
    {
        var go = CreateBox(name, null, position, PlatformSize, material, tile: 4f);
        var platform = go.AddComponent<ElevatorPlatform>();
        platform.isExit = isExit;

        if (isExit)
        {
            // Trigger volume sitting on top of the platform to detect the player landing on it.
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1f, 0f);
            trigger.size = Vector3.one;
        }
        return platform;
    }

    // Eyes on the front of a box. BoxFace turns them toward the way the box is moving.
    static void AddFace(GameObject box)
    {
        var face = new GameObject("Face").transform;
        face.SetParent(box.transform, false);

        foreach (float side in new[] { -0.2f, 0.2f })
        {
            var white = CreateDecor(PrimitiveType.Cube, "Eye", face, Vector3.zero, new Vector3(0.2f, 0.26f, 0.04f), eyeWhiteMat);
            white.transform.localPosition = new Vector3(side, 0.12f, 0.5f);
            var pupil = CreateDecor(PrimitiveType.Cube, "Pupil", face, Vector3.zero, new Vector3(0.1f, 0.15f, 0.04f), eyePupilMat);
            pupil.transform.localPosition = new Vector3(side, 0.1f, 0.52f);
        }

        box.AddComponent<BoxFace>().face = face;
    }

    // Distant floating islands with trees, and clouds, to give the sky some depth. No colliders.
    static void BuildScenery(LevelDefinition def, int seed)
    {
        var random = new System.Random(seed * 7919);
        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        var root = new GameObject("Scenery").transform;
        float clearance = Mathf.Max(def.groundSize.x, def.groundSize.y) * 0.5f + 14f;

        for (int i = 0; i < 9; i++)
        {
            float angle = i / 9f * Mathf.PI * 2f + Range(-0.25f, 0.25f);
            float distance = clearance + Range(0f, 45f);
            var center = new Vector3(Mathf.Cos(angle) * distance, Range(-20f, 4f), Mathf.Sin(angle) * distance);
            var size = new Vector3(Range(5f, 14f), 1f, Range(5f, 14f));

            var island = new GameObject("Floating Island").transform;
            island.SetParent(root);
            island.position = center;
            CreateDecor(PrimitiveType.Cube, "Top", island, center + Vector3.down * 0.5f, size, grassMat, tile: 4f);
            CreateDecor(PrimitiveType.Cube, "Rock", island, center + Vector3.down * 2.5f, new Vector3(size.x * 0.9f, 3f, size.z * 0.9f), cliffMat, tile: 4f);
            CreateDecor(PrimitiveType.Cube, "Rock", island, center + Vector3.down * 5f, new Vector3(size.x * 0.55f, 2f, size.z * 0.55f), cliffMat, tile: 4f);

            int trees = random.Next(0, 4);
            for (int t = 0; t < trees; t++)
            {
                var spot = center + new Vector3(Range(-size.x, size.x) * 0.35f, 0f, Range(-size.z, size.z) * 0.35f);
                float height = Range(1.4f, 2.4f);
                CreateDecor(PrimitiveType.Cylinder, "Trunk", island, spot + Vector3.up * height * 0.5f, new Vector3(0.35f, height * 0.5f, 0.35f), barkMat);
                float crown = Range(1.6f, 2.6f);
                CreateDecor(PrimitiveType.Sphere, "Crown", island, spot + Vector3.up * (height + crown * 0.35f), new Vector3(crown, crown * 0.85f, crown), foliageMat);
            }
        }

        for (int i = 0; i < 14; i++)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            float distance = clearance + Range(10f, 70f);
            var center = new Vector3(Mathf.Cos(angle) * distance, Range(8f, 26f), Mathf.Sin(angle) * distance);
            var cloud = new GameObject("Cloud").transform;
            cloud.SetParent(root);
            cloud.position = center;
            int puffs = random.Next(3, 6);
            for (int p = 0; p < puffs; p++)
            {
                float s = Range(3f, 6f);
                var offset = new Vector3(Range(-4f, 4f), Range(-0.6f, 0.8f), Range(-2f, 2f));
                CreateDecor(PrimitiveType.Sphere, "Puff", cloud, center + offset, new Vector3(s * 1.4f, s * 0.7f, s), cloudMat);
            }
        }
    }

    // Splits the ground rectangle into boxes that leave square holes at the given points.
    static List<Rect> SubtractHoles(Vector2 groundSize, Vector2[] holeCenters, Vector2 holeSize)
    {
        var bounds = new Rect(-groundSize * 0.5f, groundSize);
        var holes = holeCenters.Select(c => new Rect(c - holeSize * 0.5f, holeSize)).ToList();

        var xs = new List<float> { bounds.xMin, bounds.xMax };
        foreach (var h in holes)
        {
            xs.Add(Mathf.Clamp(h.xMin, bounds.xMin, bounds.xMax));
            xs.Add(Mathf.Clamp(h.xMax, bounds.xMin, bounds.xMax));
        }
        xs = xs.Distinct().OrderBy(x => x).ToList();

        var result = new List<Rect>();
        for (int i = 0; i < xs.Count - 1; i++)
        {
            float x0 = xs[i], x1 = xs[i + 1];
            float midX = (x0 + x1) * 0.5f;
            var cuts = holes.Where(h => h.xMin <= midX && h.xMax >= midX).OrderBy(h => h.yMin);

            float z = bounds.yMin;
            foreach (var h in cuts)
            {
                float cutStart = Mathf.Min(h.yMin, bounds.yMax);
                if (cutStart > z) result.Add(Rect.MinMaxRect(x0, z, x1, cutStart));
                z = Mathf.Max(z, h.yMax);
            }
            if (z < bounds.yMax) result.Add(Rect.MinMaxRect(x0, z, x1, bounds.yMax));
        }
        return result;
    }

    static Extra BuildExtraPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Extra>(ExtraPrefabPath);
        if (existing != null) return existing;

        var box = TextureGenerator.BoxFace();
        var solid = GetMaterial("Extra", new Color(0.3f, 0.6f, 1f), box, smoothness: 0.45f);
        var ghost = GetMaterial("ExtraGhost", new Color(0.45f, 0.72f, 1f, 0.4f), box, smoothness: 0.6f,
            emission: new Color(0.05f, 0.15f, 0.3f), transparent: true);

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Extra";
        go.GetComponent<Renderer>().sharedMaterial = solid;
        go.AddComponent<Rigidbody>();
        go.AddComponent<BoxMover>();
        var extra = go.AddComponent<Extra>();
        extra.ghostMaterial = ghost;
        extra.solidMaterial = solid;
        AddFace(go);

        EnsureFolder(PrefabFolder);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, ExtraPrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Extra>();
    }

    static CinemachineCamera BuildCamera(Transform player)
    {
        var cam = Camera.main;
        cam.gameObject.AddComponent<CinemachineBrain>();
        var cameraData = cam.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cameraData.antialiasingQuality = AntialiasingQuality.High;

        // Cinemachine camera that orbits the player and keeps it centered on screen.
        var playerCamera = new GameObject("Player Camera");
        var cmCamera = playerCamera.AddComponent<CinemachineCamera>();
        cmCamera.Follow = player;
        cmCamera.LookAt = player;
        cmCamera.Lens.FieldOfView = 55f;

        var orbit = playerCamera.AddComponent<CinemachineOrbitalFollow>();
        orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
        orbit.Radius = 10f;
        orbit.VerticalAxis.Range = new Vector2(-10f, 80f);
        orbit.VerticalAxis.Value = 25f;

        var composer = playerCamera.AddComponent<CinemachineRotationComposer>();
        composer.Damping = Vector2.zero;

        playerCamera.AddComponent<CameraOrbit>();
        return cmCamera;
    }

    // Sky, sun, ambient light, fog and post-processing for the open scene.
    static void SetUpEnvironment()
    {
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f);
        RenderSettings.ambientEquatorColor = new Color(0.58f, 0.62f, 0.64f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.3f, 0.28f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.7f, 0.8f, 0.9f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 150f;

        var sun = Object.FindFirstObjectByType<Light>();
        sun.color = new Color(1f, 0.94f, 0.84f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        RenderSettings.sun = sun;

        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = volumeProfile;
    }

    static Material GetSkyMaterial()
    {
        string path = $"{MaterialFolder}/Sky.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Skybox/Procedural"));
        AssetDatabase.CreateAsset(mat, path);
        mat.SetFloat("_SunDisk", 2f);
        mat.SetFloat("_SunSize", 0.035f);
        mat.SetFloat("_SunSizeConvergence", 6f);
        mat.SetFloat("_AtmosphereThickness", 0.85f);
        mat.SetColor("_SkyTint", new Color(0.42f, 0.58f, 0.86f));
        mat.SetColor("_GroundColor", new Color(0.55f, 0.66f, 0.78f));
        mat.SetFloat("_Exposure", 1.3f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static VolumeProfile BuildVolumeProfile()
    {
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (existing != null) return existing;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumeProfilePath);

        var tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.Override(TonemappingMode.ACES);

        var colors = profile.Add<ColorAdjustments>(true);
        colors.postExposure.Override(0.35f);
        colors.contrast.Override(10f);
        colors.saturation.Override(15f);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.6f);
        bloom.scatter.Override(0.65f);

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.4f);

        foreach (var component in profile.components)
        {
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static void BuildHUD(LevelDefinition def)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var panelColor = new Color(0.06f, 0.07f, 0.1f, 0.55f);

        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Level title and extras counter, top left.
        var info = CreatePanel("Level Info", canvasGo.transform, new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(440f, 140f), panelColor);
        var title = CreateText("Title", info, font, def.title, 30, FontStyle.Bold, TextAnchor.UpperLeft);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(400f, 40f));
        var extrasText = CreateText("Extras Text", info, font, $"EXTRAS  0 / {def.maxExtras}", 22, FontStyle.Normal, TextAnchor.UpperLeft);
        extrasText.color = new Color(1f, 1f, 1f, 0.8f);
        Place(extrasText.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -58f), new Vector2(400f, 30f));

        var icons = new GameObject("Extras Icons", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
        icons.SetParent(info, false);
        Place(icons, new Vector2(0f, 1f), new Vector2(22f, -94f), new Vector2(400f, 28f));
        var layout = icons.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        // Reset level button, top right.
        var buttonRect = CreatePanel("Reset Button", canvasGo.transform, new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(240f, 64f), panelColor);
        var button = buttonRect.gameObject.AddComponent<Button>();
        var colorsBlock = button.colors;
        colorsBlock.normalColor = Color.white;
        colorsBlock.highlightedColor = new Color(1.6f, 1.6f, 1.6f);
        colorsBlock.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        colorsBlock.colorMultiplier = 1.5f;
        button.colors = colorsBlock;
        var buttonText = CreateText("Label", buttonRect, font, "RESET LEVEL", 24, FontStyle.Bold, TextAnchor.MiddleCenter);
        Stretch(buttonText.rectTransform);

        // Level hint, bottom center.
        var hintPanel = CreatePanel("Hint", canvasGo.transform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1300f, 64f), panelColor);
        var hintText = CreateText("Hint Text", hintPanel, font, def.hint, 26, FontStyle.Normal, TextAnchor.MiddleCenter);
        Stretch(hintText.rectTransform);

        var hud = canvasGo.AddComponent<LevelHUD>();
        hud.titleText = title;
        hud.extrasText = extrasText;
        hud.hintText = hintText;
        hud.resetButton = button;
        hud.extrasIconRoot = icons;

        // UI clicks need an EventSystem; this project uses the new Input System only.
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    static RectTransform CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        var rect = go.GetComponent<RectTransform>();
        Place(rect, anchor, position, size);
        return rect;
    }

    static Text CreateText(string name, Transform parent, Font font, string content, int size, FontStyle style, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = content;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material, float tile = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        if (tile > 0f) go.AddComponent<TiledBox>().tileSize = tile;
        return go;
    }

    // Visual-only primitive: no collider, so it never affects gameplay physics.
    static GameObject CreateDecor(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, float tile = 0f)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, true);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        if (tile > 0f) go.AddComponent<TiledBox>().tileSize = tile;
        return go;
    }

    static void CreateWall(string name, Transform parent, Vector3 position, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.localScale = scale;
        go.AddComponent<BoxCollider>();
    }

    static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder("Assets", path.Substring("Assets/".Length));
    }

    static Material GetMaterial(string name, Color color, TextureGenerator.TextureSet? textures = null,
        float smoothness = 0.3f, float metallic = 0f, Color emission = default, bool transparent = false)
    {
        EnsureFolder(MaterialFolder);

        // Existing materials are left alone so tweaks made in the editor are kept.
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, path);
        mat.SetColor("_BaseColor", color);
        mat.color = color;
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);

        mat.SetTexture("_BaseMap", textures?.albedo);
        mat.SetTexture("_BumpMap", textures?.normal);
        if (textures?.normal != null) mat.EnableKeyword("_NORMALMAP");
        else mat.DisableKeyword("_NORMALMAP");

        if (emission.maxColorComponent > 0f)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }

        if (transparent)
        {
            // URP Lit: Surface Type = Transparent, Blending Mode = Alpha.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
