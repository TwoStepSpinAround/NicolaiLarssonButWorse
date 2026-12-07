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
        // Extra openings in the floor (pits, lift shafts) besides the elevator shafts.
        public Rect[] extraHoles;
        // Clean test-chamber panels instead of grass.
        public bool lab;
        // Level rules, see LevelManager.
        public bool allowSwap;
        public float echoDelay;
        public bool noHolding;
        // Which world it belongs to; World 2 (index 1) is the ice world with snow, ice and a cold sky.
        public int world;
        // Patches of slippery ice floor, cut out of the regular floor.
        public IceArea[] iceAreas;
        // Raised blocks of land (plateaus, landings). The start elevator can sit on one (startHeight).
        public Terrace[] terraces;
        public float startHeight;
        // Above 0, falling further than this kills (see LevelManager.fallDamageHeight).
        public float fallDamage;
    }

    struct IceArea
    {
        public Rect rect;
        public IceSurface.Kind kind;
        public IceArea(Rect rect, IceSurface.Kind kind) { this.rect = rect; this.kind = kind; }
    }

    struct Terrace
    {
        public Rect rect;
        public float height;
        public Terrace(Rect rect, float height) { this.rect = rect; this.height = height; }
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
            name = "Level4", title = "LEVEL 4  ·  FIELDS",
            groundSize = new Vector2(24f, 150f), start = new Vector2(0f, -70f), end = new Vector2(-6f, 72.2f),
            endHeight = 0f, maxExtras = 5, lab = true,
            hint = "Five chambers in a row. Blue fields between them dissolve your extras and give them back. Orange pads launch you.",
            buildObstacles = BuildLevel4Obstacles,
            extraHoles = new[]
            {
                new Rect(4.5f, -43f, 3f, 3f),    // lift shaft
                new Rect(-12f, 24f, 24f, 12f),   // chasm across the whole level
            },
        },
        new LevelDefinition
        {
            name = "Level5", title = "LEVEL 5  ·  REFLECTION",
            groundSize = new Vector2(26f, 110f), start = new Vector2(-6f, -50f), end = new Vector2(-6f, 49f),
            endHeight = 0f, maxExtras = 2, lab = true,
            hint = "Your reflection copies you, mirrored. Extras are not in the mirror. Walls stop only one of you.",
            buildObstacles = BuildLevel5Obstacles,
        },
        new LevelDefinition
        {
            name = "Level6", title = "LEVEL 6  ·  CRATES",
            groundSize = new Vector2(24f, 50f), start = new Vector2(0f, -20f), end = new Vector2(6f, 20f),
            endHeight = 3.6f, maxExtras = 2,
            hint = "Walk into crates to push them. Purple buttons need one weight per stud: crates and boxes both count.",
            buildObstacles = BuildLevel6Obstacles,
        },
        new LevelDefinition
        {
            name = "Level7", title = "LEVEL 7  ·  SWAP",
            groundSize = new Vector2(26f, 62f), start = new Vector2(0f, -26f), end = new Vector2(6f, 26f),
            endHeight = 0f, maxExtras = 2, lab = true, allowSwap = true,
            hint = "Red lasers stop you, not your extras. Press E to swap places with your newest moving extra.",
            buildObstacles = BuildLevel7Obstacles,
        },
        new LevelDefinition
        {
            name = "Level8", title = "LEVEL 8  ·  INVERTED",
            groundSize = new Vector2(28f, 54f), start = new Vector2(-8f, -22f), end = new Vector2(-4f, 23f),
            endHeight = 0f, maxExtras = 3,
            hint = "Orange fields flip extras: an orange extra moves the opposite way to you. Pass through again to flip back.",
            buildObstacles = BuildLevel8Obstacles,
        },
        new LevelDefinition
        {
            name = "Level9", title = "LEVEL 9  ·  ECHO",
            groundSize = new Vector2(24f, 56f), start = new Vector2(0f, -24f), end = new Vector2(0f, 24.5f),
            endHeight = 0f, maxExtras = 2, lab = true, echoDelay = 4f, noHolding = true,
            hint = "Your extras are echoes. Shift sends one off, and it repeats everything you do from then on, 4 seconds later.",
            buildObstacles = BuildLevel9Obstacles,
        },
        new LevelDefinition
        {
            name = "Level10", title = "LEVEL 10  ·  MIRROR SWAP",
            groundSize = new Vector2(26f, 72f), start = new Vector2(-6f, -31f), end = new Vector2(6f, 31f),
            endHeight = 0f, maxExtras = 2, lab = true, allowSwap = true,
            hint = "E swaps you with your newest moving extra. Q swaps you with your reflection, across the mirror.",
            buildObstacles = BuildLevel10Obstacles,
        },

        // World 2: Ice World.
        new LevelDefinition
        {
            name = "Ice1", title = "ICE 1  ·  SLIPPERY", world = 1,
            groundSize = new Vector2(28f, 48f), start = new Vector2(-9f, -19f), end = new Vector2(-6f, 12f),
            endHeight = 0f, maxExtras = 2,
            hint = "Extras slide on ice and can't stop or steer until they hit something. You keep your grip: steer them from the shore.",
            buildObstacles = BuildIce1Obstacles,
            iceAreas = new[]
            {
                new IceArea(new Rect(-2f, -18f, 14f, 14f), IceSurface.Kind.Extras),   // the rink
                new IceArea(new Rect(2f, 4f, 8f, 6f), IceSurface.Kind.Extras),        // a frozen pond by the goal, just for fun
            },
        },
        new LevelDefinition
        {
            name = "Ice2", title = "ICE 2  ·  ROSE ICE", world = 1,
            groundSize = new Vector2(26f, 52f), start = new Vector2(0f, -21f), end = new Vector2(0f, 20f),
            endHeight = 0f, maxExtras = 2,
            hint = "Rose ice is slippery for you, not for your extras. An extra standing still is the perfect place to stop.",
            buildObstacles = BuildIce2Obstacles,
            extraHoles = new[] { Rect.MinMaxRect(-9f, -2f, 5f, 7f) },
            iceAreas = new[] { new IceArea(Rect.MinMaxRect(-9f, -12.5f, 9f, 13f), IceSurface.Kind.Player) },
        },
        new LevelDefinition
        {
            name = "Ice3", title = "ICE 3  ·  GLACIER", world = 1,
            groundSize = new Vector2(26f, 48f), start = new Vector2(-6f, -19f), end = new Vector2(8f, 19f),
            endHeight = 0f, maxExtras = 2,
            hint = "Deep blue glacier ice is slippery for everyone. Slide in a line, and whoever is in front stops whoever is behind.",
            buildObstacles = BuildIce3Obstacles,
            iceAreas = new[] { new IceArea(Rect.MinMaxRect(-8f, -14f, 8f, 6f), IceSurface.Kind.Everyone) },
        },
        new LevelDefinition
        {
            name = "Ice4", title = "ICE 4  ·  DOWNHILL", world = 1,
            groundSize = new Vector2(28f, 60f), start = new Vector2(-6f, -24f), startHeight = 4f, end = new Vector2(-6f, 24f),
            endHeight = 0f, maxExtras = 2,
            hint = "Steep chutes only go down. Send your extras first: once you're at the bottom, there's no way back up.",
            buildObstacles = BuildIce4Obstacles,
            terraces = new[] { new Terrace(Rect.MinMaxRect(-14f, -30f, 14f, -12f), 4f) },
            iceAreas = new[] { new IceArea(Rect.MinMaxRect(5f, 2f, 7f, 16f), IceSurface.Kind.Extras) },
        },
        new LevelDefinition
        {
            name = "Ice5", title = "ICE 5  ·  ICICLES", world = 1,
            groundSize = new Vector2(26f, 60f), start = new Vector2(0f, -25f), end = new Vector2(0f, 25f),
            endHeight = 0f, maxExtras = 3,
            hint = "Icicles drop on whatever passes underneath, so keep moving. A fallen icicle stays put as solid ice, heavy enough to hold a button down.",
            buildObstacles = BuildIce5Obstacles,
            iceAreas = new[] { new IceArea(Rect.MinMaxRect(-8f, 2f, 8f, 16f), IceSurface.Kind.Extras) },
        },
        new LevelDefinition
        {
            name = "Ice6", title = "ICE 6  ·  DEEP FREEZE", world = 1,
            groundSize = new Vector2(28f, 60f), start = new Vector2(-8f, -25f), end = new Vector2(8f, 25f),
            endHeight = 3.5f, maxExtras = 4,
            hint = "Freezing mist freezes anything that stays too long: watch your COLD meter. Frozen extras become solid ice blocks. Fires thaw you out.",
            buildObstacles = BuildIce6Obstacles,
            terraces = new[] { new Terrace(Rect.MinMaxRect(-14f, 18f, 14f, 30f), 3.5f) },
        },
        new LevelDefinition
        {
            name = "Ice7", title = "ICE 7  ·  AVALANCHE", world = 1,
            groundSize = new Vector2(28f, 64f), start = new Vector2(0f, -26f), startHeight = 5f, end = new Vector2(0f, 26f),
            endHeight = 0f, maxExtras = 2,
            hint = "Down the chute, under the icicles, onto rose ice by a crevasse. Your extra can wait at the bottom as a stopping post, if you let go of the keys in time.",
            buildObstacles = BuildIce7Obstacles,
            terraces = new[] { new Terrace(Rect.MinMaxRect(-14f, -32f, 14f, -18f), 5f) },
            extraHoles = new[] { Rect.MinMaxRect(-6f, 5f, 3f, 14f) },
            iceAreas = new[] { new IceArea(Rect.MinMaxRect(-6f, -2f, 6f, 14f), IceSurface.Kind.Player) },
        },
        new LevelDefinition
        {
            name = "Ice8", title = "ICE 8  ·  FROSTBITE", world = 1,
            groundSize = new Vector2(28f, 52f), start = new Vector2(-8f, -21f), end = new Vector2(-10f, 20f),
            endHeight = 0f, maxExtras = 3,
            hint = "The top of the rink is freezing. Extras that sit there for 4 seconds freeze solid where they are, and a frozen extra never moves again.",
            buildObstacles = BuildIce8Obstacles,
            iceAreas = new[]
            {
                new IceArea(Rect.MinMaxRect(-6f, -12f, 10f, 6f), IceSurface.Kind.Extras),
                new IceArea(Rect.MinMaxRect(-14f, 6.5f, -6.5f, 11.5f), IceSurface.Kind.Player),
            },
        },
        new LevelDefinition
        {
            name = "Ice9", title = "ICE 9  ·  FROZEN MIRROR", world = 1,
            groundSize = new Vector2(28f, 52f), start = new Vector2(-9f, -21f), end = new Vector2(-10f, 18f),
            endHeight = 0f, maxExtras = 1,
            hint = "Your reflection slides on the glacier too, mirrored. Get it onto its button, then find your own way to the door.",
            buildObstacles = BuildIce9Obstacles,
            iceAreas = new[]
            {
                new IceArea(Rect.MinMaxRect(-12f, -14f, 0f, 6f), IceSurface.Kind.Everyone),
                new IceArea(Rect.MinMaxRect(0f, -14f, 12f, 6f), IceSurface.Kind.Everyone),
            },
        },
        new LevelDefinition
        {
            name = "Ice10", title = "ICE 10  ·  THE MOUNTAIN", world = 1,
            groundSize = new Vector2(60f, 92f), start = new Vector2(-24f, -36f), startHeight = 28f, end = new Vector2(-26f, 2f),
            endHeight = 0f, maxExtras = 3, fallDamage = 10f,
            hint = "Ski down the mountain! You can't stop on a run, only steer: dodge the icicles. Falls are deadly up here, and every barrier needs an extra.",
            buildObstacles = BuildIce10Obstacles,
            terraces = new[]
            {
                new Terrace(Rect.MinMaxRect(-30f, -44f, -18f, -28f), 28f),   // summit
                new Terrace(Rect.MinMaxRect(18f, -44f, 30f, -20f), 20f),     // landing 1
                new Terrace(Rect.MinMaxRect(-30f, -28f, -18f, -8f), 12f),    // landing 2
                new Terrace(Rect.MinMaxRect(18f, -16f, 30f, 6f), 4f),        // landing 3
            },
            extraHoles = new[] { Rect.MinMaxRect(-2f, -16f, 4f, -8f) },     // the crevasse under the jump
        },
    };

    // Bump a level's number here to rebuild just that level automatically next time Unity loads
    // (its scene is regenerated; all other scenes are left alone). Levels not listed are at design 1.
    static readonly Dictionary<string, int> LevelDesigns = new Dictionary<string, int>
    {
        { "Level4", 2 },
        { "Ice10", 4 },
    };

    static int DesignOf(string level) => LevelDesigns.TryGetValue(level, out int design) ? design : 1;
    static string DesignKey(string level) => $"LevelDesign:{Application.dataPath}:{level}";

    static int BuiltDesign(string level)
    {
        // Level 4's version used to be stored under an older key.
        int fallback = level == "Level4" ? EditorPrefs.GetInt($"Level4Design:{Application.dataPath}", 1) : 1;
        return EditorPrefs.GetInt(DesignKey(level), fallback);
    }

    static void MarkBuilt(string level) => EditorPrefs.SetInt(DesignKey(level), DesignOf(level));

    static Material grassMat, stoneMat, cliffMat, startMat, endMat, gateMat, woodMat;
    static Material buttonMat, buttonPressedMat, playerMat, eyeWhiteMat, eyePupilMat;
    static Material foliageMat, barkMat, cloudMat;
    static Material labWallMat, labFloorMat, liftMat, fieldMat, glassMat, padMat, mirrorMat, reflectionMat;
    static Material crateMat, laserMat, inverterMat, heavyButtonMat, studMat;
    static Material iceSkyMat, snowMat, iceMat, iceBlockMat, iceWallMat, iceCliffMat, pineMat;
    static Material roseIceMat, glacierMat, chuteMat, skiMat, icicleMat, coldMistMat, emberMat, brazierMat, snowflakeMat, extraWallMat;
    static Material emberMatBlue, liftBeltMat, liftSteelMat, liftRoofMat;
    // Reflections created by a level's obstacle builder, handed to its LevelManager.
    static readonly List<Reflection> builtReflections = new List<Reflection>();
    static VolumeProfile volumeProfile;
    static Material skyMat;

    static WorldBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Build only the levels that don't exist yet; existing scenes are never touched here.
            var missing = Enumerable.Range(0, Levels.Length)
                .Where(i => AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(Levels[i])) == null).ToList();
            if (missing.Count == Levels.Length)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                BuildAllLevels();
                foreach (var level in Levels) MarkBuilt(level.name);
                return;
            }

            // Missing levels, plus existing ones whose design number was bumped.
            var outdated = Enumerable.Range(0, Levels.Length)
                .Where(i => missing.Contains(i) || BuiltDesign(Levels[i].name) < DesignOf(Levels[i].name)).ToList();
            if (outdated.Count == 0) return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (int i in outdated)
            {
                RebuildLevel(i);
                MarkBuilt(Levels[i].name);
            }
            if (missing.Count > 0) UpdateBuildSettings();
        };
    }

    [MenuItem("Tools/Rebuild Open Level")]
    static void RebuildOpenLevelFromMenu()
    {
        string open = EditorSceneManager.GetActiveScene().name;
        int index = System.Array.FindIndex(Levels, l => l.name == open);
        if (index < 0)
        {
            EditorUtility.DisplayDialog("Rebuild Open Level", $"\"{open}\" isn't one of the generated levels.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Rebuild Open Level",
            $"This regenerates {open} from code and replaces any changes made directly in that scene.", "Rebuild", "Cancel"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        RebuildLevel(index);
        MarkBuilt(open);
    }

    // Lists every level scene that exists, in level order, so each level's exit leads to the next.
    static void UpdateBuildSettings()
    {
        EditorBuildSettings.scenes = Levels
            .Where(l => AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(l)) != null)
            .Select(l => new EditorBuildSettingsScene(ScenePath(l), true))
            .ToArray();
    }

    // Rebuilds one level scene, leaving the others untouched.
    static void RebuildLevel(int index)
    {
        try
        {
            EditorUtility.DisplayProgressBar("Building level", Levels[index].name, 0.5f);
            BuildMaterials();
            volumeProfile = BuildVolumeProfile();
            BuildLevel(Levels[index], BuildExtraPrefab(), seed: index + 1);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        EditorSceneManager.OpenScene(ScenePath(Levels[index]));
        Debug.Log($"{Levels[index].name} rebuilt.");
    }

    // Where a level's scene lives: wherever it already is (scenes can be moved around freely),
    // otherwise in its world's folder, e.g. Assets/Scenes/Ice World/Ice2.unity.
    static string ScenePath(LevelDefinition level)
    {
        foreach (string guid in AssetDatabase.FindAssets($"{level.name} t:Scene", new[] { SceneFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == level.name) return path;
        }

        string folder = $"{SceneFolder}/{WorldFolders[Mathf.Clamp(level.world, 0, WorldFolders.Length - 1)]}";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(SceneFolder, System.IO.Path.GetFileName(folder));
        return $"{folder}/{level.name}.unity";
    }

    static readonly string[] WorldFolders = { "Sky Islands", "Ice World" };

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
        var grass = LoadTextures("Grass");
        var stone = LoadTextures("Stone");
        var metal = LoadTextures("Metal");
        var wood = LoadTextures("Wood");
        var hazard = LoadTextures("Hazard");
        TextureSet? box = null;
        TextureSet? button = null;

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

        var panels = LoadTextures("LabPanels");
        labWallMat = GetMaterial("LabWall", new Color(0.95f, 0.96f, 0.97f), panels, smoothness: 0.35f);
        labFloorMat = GetMaterial("LabFloor", new Color(0.46f, 0.48f, 0.52f), panels, smoothness: 0.3f);
        liftMat = GetMaterial("Lift", new Color(0.55f, 0.82f, 1f), metal, smoothness: 0.55f, metallic: 0.6f,
            emission: new Color(0.02f, 0.1f, 0.2f));
        fieldMat = GetMaterial("ExtraField", new Color(0.3f, 0.75f, 1f, 0.22f), smoothness: 0.9f,
            emission: new Color(0.15f, 0.5f, 1f), transparent: true);
        glassMat = GetMaterial("Glass", new Color(0.75f, 0.9f, 1f, 0.18f), smoothness: 0.95f, transparent: true);
        padMat = GetMaterial("JumpPad", new Color(1f, 0.55f, 0.1f), button, smoothness: 0.5f,
            emission: new Color(1f, 0.4f, 0.05f));
        mirrorMat = GetMaterial("Mirror", new Color(0.82f, 0.86f, 1f, 0.32f), smoothness: 1f, metallic: 0.5f,
            emission: new Color(0.04f, 0.05f, 0.09f), transparent: true);
        reflectionMat = GetMaterial("Reflection", new Color(0.78f, 0.7f, 1f, 0.6f), box, smoothness: 0.8f,
            emission: new Color(0.18f, 0.12f, 0.35f), transparent: true);
        crateMat = GetMaterial("Crate", new Color(0.85f, 0.7f, 0.5f), wood, smoothness: 0.15f);
        laserMat = GetMaterial("Laser", new Color(1f, 0.15f, 0.15f, 0.3f), smoothness: 0.9f,
            emission: new Color(1.2f, 0.1f, 0.1f), transparent: true);
        inverterMat = GetMaterial("Inverter", new Color(1f, 0.55f, 0.1f, 0.25f), smoothness: 0.9f,
            emission: new Color(1f, 0.4f, 0.05f), transparent: true);
        heavyButtonMat = GetMaterial("HeavyButton", new Color(0.6f, 0.3f, 0.95f), button, smoothness: 0.5f,
            emission: new Color(0.35f, 0.1f, 0.7f));
        studMat = GetMaterial("Stud", new Color(0.08f, 0.08f, 0.1f), smoothness: 0.6f);

        skyMat = GetSkyMaterial("Sky", new Color(0.42f, 0.58f, 0.86f), new Color(0.55f, 0.66f, 0.78f), 0.85f, 1.3f);
        iceSkyMat = GetSkyMaterial("IceSky", new Color(0.6f, 0.72f, 0.9f), new Color(0.86f, 0.9f, 0.96f), 0.6f, 1.45f);

        var snow = LoadTextures("Snow");
        var ice = LoadTextures("Ice");
        snowMat = GetMaterial("Snow", Color.white, snow, smoothness: 0.2f);
        iceMat = GetMaterial("IceFloor", Color.white, ice, smoothness: 0.92f, metallic: 0.1f);
        iceBlockMat = GetMaterial("IceBlock", new Color(0.75f, 0.9f, 1f), ice, smoothness: 0.95f,
            emission: new Color(0.05f, 0.12f, 0.2f));
        iceWallMat = GetMaterial("IceWall", new Color(0.82f, 0.9f, 1f), stone, smoothness: 0.35f);
        iceCliffMat = GetMaterial("IceCliff", new Color(0.62f, 0.7f, 0.8f), stone, smoothness: 0.2f);
        pineMat = GetMaterial("Pine", new Color(0.35f, 0.55f, 0.45f), grass, smoothness: 0f);
        roseIceMat = GetMaterial("RoseIce", new Color(1f, 0.72f, 0.86f), ice, smoothness: 0.92f, metallic: 0.1f,
            emission: new Color(0.12f, 0.03f, 0.08f));
        glacierMat = GetMaterial("GlacierIce", new Color(0.45f, 0.72f, 0.95f), ice, smoothness: 0.97f, metallic: 0.2f,
            emission: new Color(0.02f, 0.06f, 0.14f));
        chuteMat = GetMaterial("Chute", new Color(0.6f, 0.82f, 1f), ice, smoothness: 0.95f, metallic: 0.1f);
        skiMat = GetMaterial("SkiSnow", new Color(0.97f, 0.98f, 1f), snow, smoothness: 0.35f);
        icicleMat = GetMaterial("Icicle", new Color(0.8f, 0.93f, 1f, 0.85f), smoothness: 0.98f,
            emission: new Color(0.08f, 0.16f, 0.25f), transparent: true);
        coldMistMat = GetMaterial("ColdMist", new Color(0.85f, 0.95f, 1f, 0.16f), smoothness: 0.5f,
            emission: new Color(0.15f, 0.22f, 0.3f), transparent: true);
        emberMat = GetMaterial("Embers", new Color(1f, 0.5f, 0.1f), smoothness: 0.3f, emission: new Color(2.2f, 0.8f, 0.15f));
        brazierMat = GetMaterial("Brazier", new Color(0.18f, 0.16f, 0.15f), stone, smoothness: 0.3f, metallic: 0.5f);
        snowflakeMat = GetParticleMaterial("Snowflake");
        extraWallMat = GetMaterial("ExtraWall", new Color(0.3f, 0.55f, 1f, 0.35f), smoothness: 0.9f,
            emission: new Color(0.1f, 0.3f, 0.9f), transparent: true);
        emberMatBlue = GetMaterial("ExtraWallGlow", new Color(0.5f, 0.75f, 1f), smoothness: 0.5f, emission: new Color(0.4f, 1.2f, 2.5f));
        liftBeltMat = GetMaterial("LiftBelt", new Color(0.22f, 0.23f, 0.26f), metal, smoothness: 0.35f, metallic: 0.3f);
        liftSteelMat = GetMaterial("LiftSteel", new Color(0.78f, 0.22f, 0.18f), metal, smoothness: 0.55f, metallic: 0.7f);
        liftRoofMat = GetMaterial("LiftRoof", new Color(0.7f, 0.15f, 0.12f), wood, smoothness: 0.2f);
    }

    static void BuildLevel(LevelDefinition def, Extra extraPrefab, int seed)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpEnvironment(def.world == 1);
        builtReflections.Clear();

        var world = new GameObject("World");
        var start = new Vector3(def.start.x, def.startHeight - PlatformSize.y * 0.5f, def.start.y);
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
        if (def.world == 1) CreateSnowfall(def);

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
        level.reflections = builtReflections.ToArray();
        level.startPlatform = startPlatform;
        level.playerCamera = playerCamera;
        level.levelTitle = def.title;
        level.hint = def.hint;
        level.allowSwap = def.allowSwap;
        level.echoDelay = def.echoDelay;
        level.holdExtras = !def.noHolding;
        level.fallDamageHeight = def.fallDamage;

        BuildHUD(def);

        // Swap the shared objects for prefab instances (or create the prefabs on the very first build).
        PrefabConverter.ConvertScene(scene);
        EditorSceneManager.SaveScene(scene, ScenePath(def));
    }

    // Grass floor on a thick stone base, with shafts cut through it for sunken elevators,
    // a low stone rim around the edge and invisible walls above it.
    static void BuildIsland(Transform world, LevelDefinition def)
    {
        var platformSize = new Vector2(PlatformSize.x, PlatformSize.z);
        var holes = new List<Rect> { new Rect(def.start - platformSize * 0.5f, platformSize) };
        if (def.endHeight <= 0f) holes.Add(new Rect(def.end - platformSize * 0.5f, platformSize));
        if (def.extraHoles != null) holes.AddRange(def.extraHoles);

        bool iceWorld = def.world == 1;
        var floorMat = iceWorld ? snowMat : def.lab ? labFloorMat : grassMat;
        var rockMat = iceWorld ? iceCliffMat : cliffMat;
        var island = new Rect(-def.groundSize * 0.5f, def.groundSize);

        // Ice patches replace the floor (not the rock underneath).
        var floorHoles = new List<Rect>(holes);
        if (def.iceAreas != null) floorHoles.AddRange(def.iceAreas.Select(area => area.rect));
        foreach (var rect in SubtractHoles(island, floorHoles))
            CreateBox("Ground", world, new Vector3(rect.center.x, -0.5f, rect.center.y), new Vector3(rect.width, 1f, rect.height), floorMat, tile: 4f);
        foreach (var area in def.iceAreas ?? new IceArea[0])
        {
            foreach (var rect in SubtractHoles(area.rect, holes))
                CreateIceFloor(world, new Vector3(rect.center.x, -0.5f, rect.center.y), new Vector3(rect.width, 1f, rect.height), area.kind);
        }

        // Raised land, with the start shaft (if it's up here) cut through it.
        foreach (var terrace in def.terraces ?? new Terrace[0])
        {
            foreach (var rect in SubtractHoles(terrace.rect, holes))
            {
                float rockHeight = terrace.height - 0.4f;
                CreateBox("Terrace", world, new Vector3(rect.center.x, rockHeight * 0.5f, rect.center.y), new Vector3(rect.width, rockHeight, rect.height), rockMat, tile: 4f);
                CreateBox("Terrace Top", world, new Vector3(rect.center.x, terrace.height - 0.2f, rect.center.y), new Vector3(rect.width, 0.4f, rect.height), floorMat, tile: 4f);
            }
        }
        foreach (var rect in SubtractHoles(island, holes))
            CreateBox("Cliff", world, new Vector3(rect.center.x, -2.75f, rect.center.y), new Vector3(rect.width, 3.5f, rect.height), rockMat, tile: 4f);
        // A narrower layer underneath gives the island a rocky, floating silhouette.
        var inset = new Rect(island.position + new Vector2(2f, 2f), island.size - new Vector2(4f, 4f));
        foreach (var rect in SubtractHoles(inset, holes))
            CreateBox("Cliff", world, new Vector3(rect.center.x, -6f, rect.center.y), new Vector3(rect.width, 3f, rect.height), rockMat, tile: 4f);

        // Low stone rim around the edge, broken where a pit reaches the edge so it can't be used as a bridge.
        float hx = def.groundSize.x * 0.5f, hz = def.groundSize.y * 0.5f;
        const float rimWidth = 0.6f, rimHeight = 0.4f;
        var rimStrips = new[]
        {
            Rect.MinMaxRect(-hx, hz - rimWidth, hx, hz),
            Rect.MinMaxRect(-hx, -hz, hx, -hz + rimWidth),
            Rect.MinMaxRect(hx - rimWidth, -hz, hx, hz),
            Rect.MinMaxRect(-hx, -hz, -hx + rimWidth, hz),
        };
        foreach (var strip in rimStrips)
        {
            foreach (var rect in SubtractHoles(strip, holes))
                CreateBox("Rim", world, new Vector3(rect.center.x, rimHeight * 0.5f, rect.center.y), new Vector3(rect.width, rimHeight, rect.height), iceWorld ? iceWallMat : stoneMat, tile: 4f);
        }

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

    // Fields: a long run of five chambers, each trying a new idea, with blue fields between them:
    //   1. Lift      - a slow lift rises while its button is held; ride it up a tall ledge.
    //   2. Timer     - the button is inside a blue field (no extras allowed), and its door
    //                  only stays open a few seconds: press it yourself and sprint.
    //   3. Two keys  - the door needs both corner buttons held at once.
    //   4. Chasm     - an orange pad launches you over a bottomless gap.
    //   5. Mirror    - two corridors split by glass. Your extra walks the other corridor in step
    //                  with you and has to reach the button that opens your door.
    // Blue fields between chambers dissolve extras and give them back.
    static void BuildLevel4Obstacles(Transform world)
    {
        const float half = 12f;

        // Start room -> chamber 1.
        BuildGateWall(world, z: -60f, halfWidth: half, gateX: 0f, labWallMat, withGate: false);

        // 1. Lift. The ledge is too tall to climb; the lift beside it rises slowly while its button is pressed.
        CreateBox("Ledge", world, new Vector3(0f, 2f, -38f), new Vector3(2f * half, 4f, 4f), labWallMat, tile: 4f);
        var lift = CreateBox("Lift", world, new Vector3(6f, -0.25f, -41.5f), new Vector3(3f, 0.5f, 3f), liftMat, tile: 3f);
        lift.AddComponent<Rigidbody>();
        var liftPlatform = lift.AddComponent<MovingPlatform>();
        liftPlatform.loweredOffset = new Vector3(0f, 4f, 0f);
        liftPlatform.speed = 1.2f;
        CreateButton("Button Lift", world, new Vector3(0f, 0f, -44f), liftPlatform);
        CreateField("Extra Field", world, new Vector3(0f, 5.5f, -36.4f), new Vector3(2f * half, 3f, 0.3f));

        // 2. Timer. The door stays open 3.5 seconds after the button is released.
        var timedGate = BuildGateWall(world, z: -12f, halfWidth: half, gateX: 8f, labWallMat, gateName: "Gate Timed");
        timedGate.stayOpenTime = 3.5f;
        CreateButton("Button Timed", world, new Vector3(-7f, 0f, -22f), timedGate);
        CreateField("Extra Field", world, new Vector3(-7f, 1.5f, -22f), new Vector3(3.2f, 3f, 3.2f));
        CreateField("Extra Field", world, new Vector3(8f, 2.5f, -12f), new Vector3(4f, 5f, 1.4f));

        // 3. Two keys. Buttons tucked into the north corners, door in the middle.
        var doubleGate = BuildGateWall(world, z: 14f, halfWidth: half, gateX: 0f, labWallMat, gateName: "Gate Double");
        doubleGate.requiredButtons = 2;
        CreateButton("Button West", world, new Vector3(-10.2f, 0f, 12.4f), doubleGate);
        CreateButton("Button East", world, new Vector3(10.2f, 0f, 12.4f), doubleGate);
        CreateField("Extra Field", world, new Vector3(0f, 2.5f, 14f), new Vector3(4f, 5f, 1.4f));

        // 4. Chasm (the hole is cut in the floor by extraHoles). The pad throws you about 17 units forward.
        CreateJumpPad("Jump Pad", world, new Vector3(0f, 0f, 21f), launchSpeed: 14f);

        // 5. Mirror corridors.
        CreateBox("Glass Divider", world, new Vector3(0f, 2.5f, 58f), new Vector3(0.3f, 5f, 22f), glassMat)
            .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        CreateBox("Hurdle West", world, new Vector3(-6f, 0.45f, 60f), new Vector3(2f * half / 2f, 0.9f, 1f), labWallMat, tile: 2f);
        CreateBox("Hurdle East", world, new Vector3(6f, 0.45f, 54f), new Vector3(2f * half / 2f, 0.9f, 1f), labWallMat, tile: 2f);
        var finalGate = BuildGateWall(world, z: 69.5f, halfWidth: half, gateX: -6f, labWallMat, gateName: "Gate Final");
        CreateButton("Button Mirror", world, new Vector3(6f, 0f, 67.9f), finalGate);
    }

    // A mirror runs down the middle (x = 0). You play on the west side; your reflection walks the east side,
    // copying you with east and west swapped. Extras can't cross the mirror. Each chamber's door is on your
    // side, and the puzzles are about getting your reflection onto the right buttons on its side:
    //   1. Reflection   - the button is on its side; stand opposite it, then hurry through before the door shuts.
    //   2. Not in the   - the door needs a button on each side at once. Hold an extra on yours, park the reflection
    //      mirror        in a corner pocket whose wall keeps it on its button while you walk to the door.
    //   3. Cross-wired  - your button opens the reflection's vault; the vault's button opens your door. The spot
    //                     opposite the vault button is inside a block on your side, so walk into that block and let
    //                     the reflection carry on alone. The glass and shared walls put you back in step.
    static void BuildLevel5Obstacles(Transform world)
    {
        CreateMirror(world, 110f);

        // 1. Reflection. Door on your side, its button against the wall on the reflection's side.
        WallX(world, -25f, -13f, -8f);
        WallX(world, -25f, -4f, 0f);
        WallX(world, -25f, 0f, 3f);
        WallX(world, -25f, 9f, 13f);
        var gateA = CreateGate("Gate Reflection", world, new Vector3(-6f, 2.5f, -25f), new Vector3(4f, 5f, 1f));
        gateA.stayOpenTime = 2.5f;
        CreateButton("Button Reflection", world, new Vector3(10f, 0f, -26.6f), gateA);

        // 2. Not in the mirror. Two buttons, one per side. The reflection's sits in a pocket against
        //    the outer edge, the wall and a short stub, which pin it there whichever way you walk.
        WallX(world, 5f, -13f, -8f);
        WallX(world, 5f, -4f, 0f);
        WallX(world, 5f, 0f, 3f);
        WallX(world, 5f, 9f, 13f);
        CreateBox("Pocket Stub", world, new Vector3(9.2f, 2.5f, 2.75f), new Vector3(0.8f, 5f, 3.5f), labWallMat, tile: 4f);
        var gateB = CreateGate("Gate Pair", world, new Vector3(-6f, 2.5f, 5f), new Vector3(4f, 5f, 1f));
        gateB.requiredButtons = 2;
        CreateButton("Button Pair Yours", world, new Vector3(-3f, 0f, -10f), gateB);
        CreateButton("Button Pair Reflection", world, new Vector3(11.2f, 0f, 3.4f), gateB);

        // 3. Cross-wired. A block fills the spot opposite the vault button on your side.
        WallX(world, 40f, -13f, -5f);
        WallX(world, 40f, -1f, 0f);
        WallX(world, 40f, 0f, 13f);
        CreateBox("Block", world, new Vector3(-10f, 2.5f, 36.25f), new Vector3(6f, 5f, 6.5f), labWallMat, tile: 4f);
        CreateBox("Vault Wall", world, new Vector3(6f, 2.5f, 33.5f), new Vector3(1f, 5f, 12f), labWallMat, tile: 4f);
        WallX(world, 28f, 10.5f, 13f);
        var vaultGate = CreateGate("Gate Vault", world, new Vector3(8.5f, 2.5f, 28f), new Vector3(4f, 5f, 1f));
        var exitGate = CreateGate("Gate Exit", world, new Vector3(-3f, 2.5f, 40f), new Vector3(4f, 5f, 1f));
        CreateButton("Button Vault", world, new Vector3(-10f, 0f, 18f), vaultGate);
        CreateButton("Button Exit", world, new Vector3(7.6f, 0f, 38.4f), exitGate);

        // The reflection starts opposite the start platform.
        CreateReflection(new Vector3(6f, 0.5f, -50f));
    }

    // Level 6 - Crates.
    //   Room 1: the gate's heavy button needs two weights. Push the crate onto it and add an extra.
    //   Room 2: the goal pillar (3.6) is out of reach even from an extra (2.8). Line two crates up against it,
    //           put an extra on the front crate, step back onto the other crate, climb the extra, jump up.
    static void BuildLevel6Obstacles(Transform world)
    {
        var gate = BuildGateWall(world, z: 0f, halfWidth: 12f, gateX: 0f, stoneMat, gateName: "Gate Crates");
        CreateButton("Heavy Button", world, new Vector3(-7f, 0f, -8f), gate, requiredWeight: 2);
        CreateCrate(world, new Vector3(5f, 0f, -12f));

        CreateCrate(world, new Vector3(-4f, 0f, 8f));
        CreateCrate(world, new Vector3(-7f, 0f, 5f));
    }

    // Level 7 - Swap. E swaps you with your newest *moving* extra (held extras don't count).
    //   Room 1: a laser wall. Walk into it; your extra walks on through. Swap.
    //   Room 2: the button is in a laser cage. Get an extra in, swap in, hold a second extra on the
    //           button, then swap back out with the first one, which is now the newest moving extra.
    //   Room 3: the goal sits in a laser cage. Send an extra in and swap onto the goal.
    static void BuildLevel7Obstacles(Transform world)
    {
        CreateLaser(world, new Vector3(0f, 2.5f, -14f), new Vector3(26f, 5f, 0.25f));

        var gate = BuildGateWall(world, z: 10f, halfWidth: 13f, gateX: -8f, labWallMat, gateName: "Gate Swap");
        CreateButton("Button Caged", world, new Vector3(8f, 0f, -2f), gate);
        CreateLaserCage(world, new Vector2(8f, -2f), 3.2f);

        CreateLaserCage(world, new Vector2(6f, 26f), 4.4f);
    }

    // Level 8 - Inverted. Buttons sit in laser cages, so only extras can press them, and you can't park
    // a held extra there. An inverted extra walks away as you walk toward a door.
    //   Room 1: button against the south edge, door to the north. Invert an extra in line with the door
    //           so it backs onto the button as you walk forward.
    //   Room 2: two buttons in opposite corners. A normal extra stays pinned in the north-west corner while
    //           you head north-west; an inverted one stays pinned in the south-east corner.
    static void BuildLevel8Obstacles(Transform world)
    {
        var gateA = BuildGateWall(world, z: 0f, halfWidth: 14f, gateX: 8f, stoneMat, gateName: "Gate Invert A");
        CreateButton("Button South", world, new Vector3(8f, 0f, -25.4f), gateA);
        CreateLaserCage(world, new Vector2(8f, -25.4f), 3f, skipSides: "S");
        CreateInverter(world, new Vector3(7f, 1.5f, -12f), new Vector3(14f, 3f, 0.4f));
        CreateField("Extra Field", world, new Vector3(8f, 2.5f, 0f), new Vector3(4f, 5f, 1.4f));

        var gateB = BuildGateWall(world, z: 18f, halfWidth: 14f, gateX: -4f, stoneMat, gateName: "Gate Invert B");
        gateB.requiredButtons = 2;
        CreateButton("Button North-West", world, new Vector3(-12.4f, 0f, 16.5f), gateB);
        CreateLaserCage(world, new Vector2(-12.4f, 16.5f), 3f, skipSides: "NW");
        CreateButton("Button South-East", world, new Vector3(12.4f, 0f, 1.5f), gateB);
        CreateLaserCage(world, new Vector2(12.4f, 1.5f), 3f, skipSides: "SE");
        CreateInverter(world, new Vector3(4f, 1.5f, 9f), new Vector3(0.4f, 3f, 12f));
    }

    // Level 9 - Echo. Extras can't be held; each one repeats your moves 4 seconds late.
    //   Room 1: stand on the button a moment, then walk to the door. Your echo stands there after you've gone.
    //   Room 2: the door needs both buttons at once (and then stays open 4 s). A wall between them makes the
    //           walk from one to the other about 3 seconds: just under the echo's delay.
    static void BuildLevel9Obstacles(Transform world)
    {
        var gateA = BuildGateWall(world, z: -6f, halfWidth: 12f, gateX: 6f, labWallMat, gateName: "Gate Echo A");
        CreateButton("Button Echo", world, new Vector3(-6f, 0f, -14f), gateA);

        var gateB = BuildGateWall(world, z: 20f, halfWidth: 12f, gateX: 0f, labWallMat, gateName: "Gate Echo B");
        gateB.requiredButtons = 2;
        gateB.stayOpenTime = 4f;
        WallZ(world, 0f, 2f, 16f);
        CreateButton("Button West", world, new Vector3(-6f, 0f, 9f), gateB);
        CreateButton("Button East", world, new Vector3(6f, 0f, 9f), gateB);
    }

    // Level 10 - Mirror Swap. The mirror again, and now Q swaps you with your reflection.
    //   Room 1: warm-up. Your door's button is on the reflection's side.
    //   Room 2: the reflection must push a crate onto a heavy button on its side and stand beside it,
    //           pinned by a stub wall, while you walk to your door. Pushing a crate through a mirror is a mind-bender.
    //   Room 3: the button for the far side's door is in a laser cage on your side, so an extra must press it.
    //           Then Q over to the far side, walk through, and send a second extra into the goal's laser cage: E onto the goal.
    static void BuildLevel10Obstacles(Transform world)
    {
        CreateMirror(world, 72f);

        // 1. Warm-up.
        WallX(world, -12f, -13f, -8f);
        WallX(world, -12f, -4f, 0f);
        WallX(world, -12f, 0f, 4f);
        WallX(world, -12f, 8f, 13f);
        var gateA = CreateGate("Gate Mirror A", world, new Vector3(-6f, 2.5f, -12f), new Vector3(4f, 5f, 1f));
        gateA.stayOpenTime = 3f;
        CreateButton("Button Mirror A", world, new Vector3(10f, 0f, -14f), gateA);

        // 2. Crate through the looking glass.
        WallX(world, 14f, -13f, -8f);
        WallX(world, 14f, -4f, 0f);
        WallX(world, 14f, 0f, 2f);
        WallX(world, 14f, 6f, 13f);
        CreateBox("Pocket Stub", world, new Vector3(8.2f, 2.5f, 11.75f), new Vector3(0.8f, 5f, 3.5f), labWallMat, tile: 4f);
        var gateB = CreateGate("Gate Mirror B", world, new Vector3(-6f, 2.5f, 14f), new Vector3(4f, 5f, 1f));
        CreateButton("Heavy Button Mirror", world, new Vector3(10.5f, 0f, 12f), gateB, requiredWeight: 2);
        CreateCrate(world, new Vector3(6f, 0f, 2f));

        // 3. Across the mirror.
        WallX(world, 24f, -13f, 0f);
        WallX(world, 24f, 0f, 4f);
        WallX(world, 24f, 8f, 13f);
        var gateC = CreateGate("Gate Mirror C", world, new Vector3(6f, 2.5f, 24f), new Vector3(4f, 5f, 1f));
        CreateButton("Button Caged Mirror", world, new Vector3(-11.4f, 0f, 22.5f), gateC);
        CreateLaserCage(world, new Vector2(-11.4f, 22.5f), 3f, skipSides: "NW");
        CreateLaserCage(world, new Vector2(6f, 31f), 4.4f);

        CreateReflection(new Vector3(6f, 0.5f, -31f));
    }

    // Ice 1 - Slippery. A walled ice rink with ice-block rocks. You can't get in (a laser covers the only
    // gap), but your extra can, and on ice it slides until it hits something. The gate's button sits in a
    // laser-guarded pocket at the top of the rink, so only a sliding extra can reach it:
    //   walk north at the gap: the extra slides in and stops under the first rock,
    //   walk east: it slides along to the second rock, right below the pocket,
    //   walk north: it slides up through the laser onto the button.
    // The pocket's wall and rock then hold it in place while you head west and north to the gate.
    static void BuildIce1Obstacles(Transform world)
    {
        // Rink walls (inside is x -2..12, z -18..-4), with a laser-covered gap in the south wall at x 0..2.
        const float wallHeight = 3f;
        CreateBox("Rink Wall", world, new Vector3(-1.25f, wallHeight * 0.5f, -18.25f), new Vector3(2.5f, wallHeight, 0.5f), iceWallMat, tile: 4f);
        CreateBox("Rink Wall", world, new Vector3(7.25f, wallHeight * 0.5f, -18.25f), new Vector3(10.5f, wallHeight, 0.5f), iceWallMat, tile: 4f);
        CreateBox("Rink Wall", world, new Vector3(5f, wallHeight * 0.5f, -3.75f), new Vector3(15f, wallHeight, 0.5f), iceWallMat, tile: 4f);
        CreateBox("Rink Wall", world, new Vector3(-2.25f, wallHeight * 0.5f, -11f), new Vector3(0.5f, wallHeight, 14f), iceWallMat, tile: 4f);
        CreateBox("Rink Wall", world, new Vector3(12.25f, wallHeight * 0.5f, -11f), new Vector3(0.5f, wallHeight, 14f), iceWallMat, tile: 4f);
        CreateLaser(world, new Vector3(1f, wallHeight * 0.5f, -18.25f), new Vector3(2f, wallHeight, 0.5f));

        // Ice-block rocks that stop sliding extras.
        IceRock(world, new Vector2(1f, -10f));
        IceRock(world, new Vector2(10f, -11f));
        IceRock(world, new Vector2(8f, -4.5f));

        // The button pocket against the north wall, guarded on its open sides by lasers.
        var gate = BuildGateWall(world, z: 0f, halfWidth: 14f, gateX: -8f, iceWallMat, gateName: "Gate Ice");
        CreateButton("Button Rink", world, new Vector3(9f, 0f, -5f), gate);
        CreateLaser(world, new Vector3(9.55f, 1.5f, -6.2f), new Vector3(2.1f, 3f, 0.2f));
        CreateLaser(world, new Vector3(10.5f, 1.5f, -5.1f), new Vector3(0.2f, 3f, 2.2f));

        // A few snowy pines around the goal.
        foreach (var spot in new[] { new Vector3(10f, 0f, 18f), new Vector3(12f, 0f, 8f), new Vector3(7.5f, 0f, 21f), new Vector3(-12f, 0f, 21f) })
            BuildPine(world, spot, 3f);
    }

    // Ice 2 - Rose Ice. A walled lake of rose ice (slippery only for you) with a wide crevasse across most
    // of it; only the east side is open. Entering at the south gap you'd slide straight into the crevasse,
    // so walk an extra out onto the lake first (it doesn't slide) and let go of the keys: it stands still
    // and stops you. Then slide east to the wall and north through the gap.
    static void BuildIce2Obstacles(Transform world)
    {
        Rink(world, Rect.MinMaxRect(-9f, -12.5f, 9f, 13f), 3f, ("S", -1f, 1f), ("N", -9.5f, 9.5f));
        foreach (var spot in new[] { new Vector3(-10f, 0f, 18f), new Vector3(10f, 0f, 22f), new Vector3(-11f, 0f, -20f) })
            BuildPine(world, spot, 3f);
    }

    // Ice 3 - Glacier. Everyone slides. The door needs both little buttons at once: slide in with your extra
    // ahead of you in the same line, it stops on the first button against the rock and you stop right behind it
    // on the second. The door then stays open long enough to slide east and up through it.
    static void BuildIce3Obstacles(Transform world)
    {
        Rink(world, Rect.MinMaxRect(-8f, -14f, 8f, 6f), 3f, ("S", -1f, 1f), ("N", 4f, 8f));
        var gate = CreateGate("Gate Glacier", world, new Vector3(6f, 2.5f, 6.25f), new Vector3(4f, 5f, 0.5f));
        gate.requiredButtons = 2;
        gate.stayOpenTime = 6f;

        IceRock(world, new Vector2(0f, -2f));
        CreateButton("Button Front", world, new Vector3(0f, 0f, -3f), gate, size: 1f);
        CreateButton("Button Back", world, new Vector3(0f, 0f, -4f), gate, size: 1f);

        // Rocks that don't sit on the solution's path, to make it less obvious.
        IceRock(world, new Vector2(-5f, -8f));
        IceRock(world, new Vector2(5f, -10f));
        IceRock(world, new Vector2(-3f, 3f));
    }

    // Ice 4 - Downhill. From the plateau two chutes go down. The east one is behind a laser, so only extras
    // go down it; it ends in a narrow ice channel whose heavy button needs both extras. Send them both down,
    // then take the west chute yourself and walk to the door. The channel holds them in place.
    static void BuildIce4Obstacles(Transform world)
    {
        // Low railing along the plateau edge, open at the two chute tops.
        foreach (var (a, b) in new[] { (-14f, -7f), (-5f, 5f), (7f, 14f) })
            Block(world, "Railing", Rect.MinMaxRect(a, -12.6f, b, -12f), 0.8f, iceWallMat, baseY: 4f);

        CreateRamp(world, "Chute East", new Vector3(6f, 4f, -12f), Vector3.forward, 14f, 4f, 2f, ski: false, rails: true);
        CreateLaser(world, new Vector3(6f, 5.5f, -12.3f), new Vector3(2f, 3f, 0.4f));
        CreateRamp(world, "Chute West", new Vector3(-6f, 4f, -12f), Vector3.forward, 14f, 4f, 2f, ski: false, rails: true);

        // The extras' channel at the bottom of the east chute.
        Block(world, "Channel Wall", Rect.MinMaxRect(4.5f, 2f, 5f, 16.5f), 3f, iceWallMat);
        Block(world, "Channel Wall", Rect.MinMaxRect(7f, 2f, 7.5f, 16.5f), 3f, iceWallMat);
        Block(world, "Channel Wall", Rect.MinMaxRect(5f, 16f, 7f, 16.5f), 3f, iceWallMat);

        var gate = BuildGateWall(world, z: 20f, halfWidth: 14f, gateX: -6f, iceWallMat, gateName: "Gate Downhill");
        CreateButton("Heavy Button Channel", world, new Vector3(6f, 0f, 15f), gate, requiredWeight: 2, size: 2f);
    }

    // Ice 5 - Icicles.
    //   Room 1: the door's button sits right under an icicle. Step on and off (or run an extra over it):
    //           the icicle crashes onto the button and holds it down for good.
    //   Room 2: the rink's button is in open ice. Slide one extra up the channel under the icicle so the icicle
    //           drops behind it, then slide a second extra up: it stops against the fallen ice, on the button.
    static void BuildIce5Obstacles(Transform world)
    {
        // Room 1.
        Block(world, "Corridor Wall", Rect.MinMaxRect(-3.5f, -16f, -3f, -4.5f), 3f, iceWallMat);
        Block(world, "Corridor Wall", Rect.MinMaxRect(3f, -16f, 3.5f, -4.5f), 3f, iceWallMat);
        var gateA = BuildGateWall(world, z: -4f, halfWidth: 13f, gateX: 0f, iceWallMat, gateName: "Gate Icicles");
        CreateButton("Button Under Icicle", world, new Vector3(0f, 0f, -6f), gateA);
        CreateIcicle(world, new Vector3(0f, 0f, -6f));
        foreach (var spot in new[] { new Vector3(0f, 0f, -14f), new Vector3(-1.5f, 0f, -11.5f), new Vector3(1.5f, 0f, -11.5f), new Vector3(0f, 0f, -9f) })
            CreateIcicle(world, spot);

        // Room 2.
        Rink(world, Rect.MinMaxRect(-8f, 2f, 8f, 16f), 3f, ("S", 3f, 5f));
        CreateLaser(world, new Vector3(4f, 1.5f, 1.75f), new Vector3(2f, 3f, 0.5f));
        Block(world, "Channel Wall", Rect.MinMaxRect(3.05f, 4f, 3.35f, 9.9f), 3f, iceWallMat);
        Block(world, "Channel Wall", Rect.MinMaxRect(4.65f, 4f, 4.95f, 9.9f), 3f, iceWallMat);
        CreateIcicle(world, new Vector3(4f, 0f, 9.5f));
        var gateB = BuildGateWall(world, z: 20f, halfWidth: 13f, gateX: 0f, iceWallMat, gateName: "Gate Rink");
        CreateButton("Button Rink", world, new Vector3(4f, 0f, 8.5f), gateB, size: 1f);
    }

    // Ice 6 - Deep Freeze.
    //   Room 1: the button is deep in freezing mist, too far to stand on and come back. Walk an extra onto it
    //           from outside the mist and wait: it freezes there and holds the button down for good.
    //   Room 2: the goal ledge (3.5) is too high even from an extra. In the mist below it, freeze a staircase:
    //           one extra against the ledge, a second on top of it, a third in front. Climb before you freeze.
    static void BuildIce6Obstacles(Transform world)
    {
        CreateColdZone(world, Rect.MinMaxRect(-14f, -20f, 14f, -6f));
        CreateHeater(world, new Vector3(-8f, 0f, -13f));
        var gate = BuildGateWall(world, z: -2f, halfWidth: 14f, gateX: -8f, iceWallMat, gateName: "Gate Freeze");
        CreateButton("Button In The Cold", world, new Vector3(8f, 0f, -13f), gate);

        CreateColdZone(world, Rect.MinMaxRect(-14f, 11f, 14f, 18f), height: 5f);
        CreateHeater(world, new Vector3(0f, 3.5f, 21f));
        CreateHeater(world, new Vector3(-10f, 0f, 4f));
    }

    // Ice 7 - Avalanche. Send an extra down the icicle chute first: it sets the icicles off behind it (they
    // shatter on the chute) and stops on the rose ice at the bottom, where rose ice doesn't make it slide.
    // Walk it forward a few steps from up top, then slide down yourself: you skid along the rose ice into it
    // and stop, short of the crevasse. Slide east to the wall, then north past the crevasse.
    static void BuildIce7Obstacles(Transform world)
    {
        foreach (var (a, b) in new[] { (-14f, -1.5f), (1.5f, 14f) })
            Block(world, "Railing", Rect.MinMaxRect(a, -18.6f, b, -18f), 0.8f, iceWallMat, baseY: 5f);

        var top = new Vector3(0f, 5f, -18f);
        CreateRamp(world, "Chute", top, Vector3.forward, 16f, 5f, 3f, ski: false, rails: true);
        foreach (float t in new[] { 0.25f, 0.5f, 0.75f })
            CreateIcicle(world, PointOnRamp(top, Vector3.forward, 16f, 5f, t));

        Block(world, "Landing Wall", Rect.MinMaxRect(-6.5f, -2f, -6f, 14f), 3f, iceWallMat);
        Block(world, "Landing Wall", Rect.MinMaxRect(6f, -2f, 6.5f, 14f), 3f, iceWallMat);

        // Icicles over the way out, so you keep moving.
        CreateIcicle(world, new Vector3(4.5f, 0f, 17f));
        CreateIcicle(world, new Vector3(2f, 0f, 20f));
    }

    // Ice 8 - Frostbite. You can't get into the rink; extras slide in through the laser. The top of the
    // rink is freezing. Route an extra through the rocks into the top-left corner and let it freeze there.
    // Then route a second one the same way: it stops against the frozen one, on the button, and freezes too.
    static void BuildIce8Obstacles(Transform world)
    {
        Rink(world, Rect.MinMaxRect(-6f, -12f, 10f, 6f), 3f, ("S", 7f, 9f));
        CreateLaser(world, new Vector3(8f, 1.5f, -12.25f), new Vector3(2f, 3f, 0.5f));
        CreateColdZone(world, Rect.MinMaxRect(-6f, 3f, 10f, 6f), height: 3f);

        IceRock(world, new Vector2(8f, 1f));
        IceRock(world, new Vector2(-2f, 0f));

        var gate = BuildGateWall(world, z: 12f, halfWidth: 14f, gateX: -10f, iceWallMat, gateName: "Gate Frostbite");
        CreateButton("Button Corner", world, new Vector3(-4.5f, 0f, 5.5f), gate, size: 1f);
        CreateHeater(world, new Vector3(12f, 0f, -18f));
    }

    // Ice 9 - Frozen Mirror. A mirror splits a glacier: your reflection slides on the other side, mirrored.
    // Its button is in a pocket at the top; your door is in the top-left corner. Line up together with the
    // rocks at the bottom, slide north (a rock stops you, but not it), then west and north out through the
    // door. The pocket's wall and rock keep the reflection on its button.
    static void BuildIce9Obstacles(Transform world)
    {
        CreateMirror(world, 52f);

        // Your side (west) and the reflection's side (east); the mirror is the wall between them.
        Block(world, "Rink Wall", Rect.MinMaxRect(-12.5f, -14f, -12f, 6f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(-12.5f, -14.5f, -10f, -14f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(-8f, -14.5f, 0f, -14f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(-8f, 6f, 0f, 6.5f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(12f, -14f, 12.5f, 6f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(0f, -14.5f, 8f, -14f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(10f, -14.5f, 12.5f, -14f), 3f, iceWallMat);
        Block(world, "Rink Wall", Rect.MinMaxRect(0f, 6f, 12.5f, 6.5f), 3f, iceWallMat);

        var gate = CreateGate("Gate Mirror Ice", world, new Vector3(-10f, 2.5f, 6.25f), new Vector3(4f, 5f, 0.5f));
        CreateButton("Button Reflection", world, new Vector3(3f, 0f, 5.5f), gate, size: 1f);

        // Matching rocks to stop you both just inside, and to line you up.
        IceRock(world, new Vector2(-9f, -12f));
        IceRock(world, new Vector2(9f, -12f));
        IceRock(world, new Vector2(-2f, -13f));
        IceRock(world, new Vector2(2f, -13f));
        // Only on your side: stops you partway up while the reflection carries on.
        IceRock(world, new Vector2(-3f, -6f));
        // Pins the reflection on its button.
        IceRock(world, new Vector2(4f, 5.5f));
        // Decoys.
        IceRock(world, new Vector2(-7f, -10f));
        IceRock(world, new Vector2(5f, -9f));
        IceRock(world, new Vector2(7f, 0f));

        CreateReflection(new Vector3(9f, 0.5f, -21f));
    }

    // Ice 10 - The Mountain. Ski four switchback runs from the summit to the base. Falls are deadly here,
    // the runs and landings are walled in, and each stage needs an extra:
    //   landing 1: a barrier blocks run 2. Its button is in a laser cage only extras can enter, and the
    //              barrier stays open for 6 seconds after it's released, long enough to get going.
    //   run 2:     an icicle gauntlet. Each icicle is set off by a strip across the run well uphill of it,
    //              so it lands just as you arrive: watch for the rattle and steer out of the way.
    //   landing 2: freezing. The crevasse bridge on run 3 only rises while a button in the far corner is
    //              held. Hold an extra there, back off to the fire, and wait for it to freeze in place.
    //   run 3:     cross the bridge (without it you ski off into the crevasse).
    //   run 4:     a tree slalom under more icicles, with a fenced side lane: an extra skiing down it rides
    //              over a button that opens the gate at the bottom for a few seconds.
    static void BuildIce10Obstacles(Transform world)
    {
        const float railHeight = 2.5f;

        // Walls around the summit and landings, open only where the runs join.
        EdgeWalls(world, Rect.MinMaxRect(-30f, -44f, -18f, -28f), 28f, railHeight, ("E", -40f, -32f));
        EdgeWalls(world, Rect.MinMaxRect(18f, -44f, 30f, -20f), 20f, railHeight, ("W", -40f, -32f), ("W", -28f, -20f));
        EdgeWalls(world, Rect.MinMaxRect(-30f, -28f, -18f, -8f), 12f, railHeight, ("E", -28f, -20f), ("E", -16f, -8f));
        // Landing 3 is also open where the ski lift arrives (z -8.7 to -6.3), next to run 3's end.
        EdgeWalls(world, Rect.MinMaxRect(18f, -16f, 30f, 6f), 4f, railHeight, ("W", -16f, -6.25f), ("W", -5f, 5f));

        // Run 1: summit to landing 1, heading east. A warm-up.
        CreateRamp(world, "Ski Run 1", new Vector3(-18f, 28f, -36f), Vector3.right, 36f, 8f, 8f, ski: true, rails: true, railHeight);

        // Landing 1: the barrier across the top of run 2, and its caged button.
        var barrier = CreateBox("Barrier Run 2", world, new Vector3(19.25f, 22.5f, -24f), new Vector3(0.5f, 5f, 8f), gateMat, tile: 2f);
        barrier.AddComponent<Rigidbody>();
        var barrierPlatform = barrier.AddComponent<MovingPlatform>();
        barrierPlatform.loweredOffset = new Vector3(0f, -5.1f, 0f);
        barrierPlatform.speed = 6f;
        barrierPlatform.stayOpenTime = 6f;
        CreateButton("Button Barrier", world, new Vector3(28.6f, 20f, -32f), barrierPlatform);
        CreateLaserCage(world, new Vector2(28.6f, -32f), 2.4f, skipSides: "E", baseY: 20f);
        CreateHeater(world, new Vector3(24f, 20f, -41f));

        // Run 2: landing 1 to landing 2, heading west, through an icicle gauntlet. Each icicle's trigger strip
        // is 8.5 units uphill: at ski speed that's about the icicle's warning plus its fall.
        var run2Top = new Vector3(18f, 20f, -24f);
        CreateRamp(world, "Ski Run 2", run2Top, Vector3.left, 36f, 8f, 8f, ski: true, rails: true, railHeight);
        foreach (var (x, z) in new[] { (8f, -21.5f), (4f, -26.5f), (0f, -24f), (-4f, -21.5f), (-8f, -26f), (-12f, -23f) })
            SkiIcicle(world, run2Top, Vector3.left, 36f, 8f, x, z, runCenterZ: -24f, runWidth: 8f);

        // Landing 2: freezing mist, a fire by the arrival, and the bridge button in the far corner.
        CreateColdZone(world, Rect.MinMaxRect(-29.5f, -27.5f, -18f, -8.5f), baseY: 12f, height: 3f);
        CreateHeater(world, new Vector3(-20.5f, 12f, -24.5f));

        // Run 3: two halves with a bottomless crevasse between, bridged only while the corner button is held.
        var run3Top = new Vector3(-18f, 12f, -12f);
        const float run3Drop = 8f / 36f;
        CreateRamp(world, "Ski Run 3a", run3Top, Vector3.right, 16f, 16f * run3Drop, 8f, ski: true, rails: true, railHeight);
        CreateRamp(world, "Ski Run 3b", new Vector3(4f, 12f - 22f * run3Drop, -12f), Vector3.right, 14f, 14f * run3Drop, 8f, ski: true, rails: true, railHeight);
        var bridge = CreateRamp(world, "Bridge", new Vector3(-2f, 12f - 16f * run3Drop, -12f), Vector3.right, 6f, 6f * run3Drop, 8f, ski: true, rails: false);
        bridge.transform.position += Vector3.down * 9f;
        bridge.AddComponent<Rigidbody>();
        var bridgePlatform = bridge.AddComponent<MovingPlatform>();
        bridgePlatform.loweredOffset = new Vector3(0f, 9f, 0f);
        bridgePlatform.speed = 3f;
        CreateButton("Button Bridge", world, new Vector3(-28.6f, 12f, -26.6f), bridgePlatform);

        // Run 4: to the base, with a fenced side lane on the south side, trees and icicles in the main lane.
        var run4Top = new Vector3(18f, 4f, 0f);
        CreateRamp(world, "Ski Run 4", run4Top, Vector3.left, 36f, 4f, 10f, ski: true, rails: true, railHeight);
        CreateRampFence(world, run4Top, Vector3.left, 36f, 4f, lateral: -1.5f);
        foreach (var (x, z) in new[] { (10f, 3.5f), (5f, 0f), (-1f, 4f), (-6f, 1f), (-13f, 3.5f) })
        {
            var p = PointOnRamp(run4Top, Vector3.left, 36f, 4f, (18f - x) / 36f);
            CreateTree(world, new Vector3(x, p.y, z));
        }
        foreach (var (x, z) in new[] { (2f, 1.5f), (-9f, 3f) })
            SkiIcicle(world, run4Top, Vector3.left, 36f, 4f, x, z, runCenterZ: 1.75f, runWidth: 6.5f);

        // Gate across the base, opened for a while by the side lane's button.
        Block(world, "Base Wall", Rect.MinMaxRect(-22.5f, -46f, -21.5f, -2f), 5f, iceWallMat);
        Block(world, "Base Wall", Rect.MinMaxRect(-22.5f, 2f, -21.5f, 46f), 5f, iceWallMat);
        var gate = CreateGate("Gate Mountain", world, new Vector3(-22f, 2.5f, 0f), new Vector3(1f, 5f, 4f));
        gate.stayOpenTime = 5f;
        var buttonSpot = PointOnRamp(run4Top, Vector3.left, 36f, 4f, 0.5f);
        CreateButton("Button Side Lane", world, new Vector3(buttonSpot.x, buttonSpot.y, -3.25f), gate, size: 2.5f);

        CreateHeater(world, new Vector3(26f, 4f, -6f));
        foreach (var spot in new[] { new Vector3(-27f, 0f, 10f), new Vector3(-28f, 0f, -6f), new Vector3(10f, 0f, 20f), new Vector3(-6f, 0f, 24f) })
            BuildPine(world, spot, 3.5f);

        // At the bottom of run 4 the lane fence carries on as a solid wall, with a cap of snow.
        Block(world, "Wall", Rect.MinMaxRect(-21.5f, -1.9f, -18f, -1.3f), 3f, iceWallMat);
        CreateDecor(PrimitiveType.Cube, "Snow Cap", world, new Vector3(-19.75f, 3.06f, -1.6f), new Vector3(3.6f, 0.12f, 0.7f), snowMat);

        // A ski lift alongside run 4, from the base back up to landing 3, so you can have another go.
        CreateSkiLift(world, new Vector3(-19.5f, 0f, -7.5f), new Vector3(18f, 4f, -7.5f), width: 2.4f, destination: new Vector3(20.5f, 4.5f, -7.5f));
    }

    // An icicle over a ski run at (x, z), set off by a strip across the run 8.5 units uphill, so that a skier
    // who set it off arrives just as it lands. The run heads along -x or +x from top.
    static void SkiIcicle(Transform world, Vector3 top, Vector3 direction, float length, float drop, float x, float z, float runCenterZ, float runWidth)
    {
        const float lead = 8.5f;
        float along = Mathf.Abs(x - top.x);
        var ground = PointOnRamp(top, direction, length, drop, along / length);
        float sensorAlong = Mathf.Max(0.5f, along - lead);
        var sensorGround = PointOnRamp(top, direction, length, drop, sensorAlong / length);
        CreateIcicle(world, new Vector3(x, ground.y, z),
            sensorCenter: new Vector3(sensorGround.x, sensorGround.y + 1.25f, runCenterZ),
            sensorSize: new Vector3(1.5f, 2.5f, runWidth));
    }

    // A launch strip across a ski run: anything crossing it is thrown up into the air.
    static void CreateLaunchStrip(Transform world, Vector3 position, float width, float launchSpeed)
    {
        var go = new GameObject("Launch Strip");
        go.transform.SetParent(world);
        go.transform.position = position;
        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.5f, 0f);
        trigger.size = new Vector3(1.5f, 1.2f, width);
        go.AddComponent<JumpPad>().launchSpeed = launchSpeed;
        CreateDecor(PrimitiveType.Cube, "Strip", go.transform, position + Vector3.up * 0.05f, new Vector3(1.3f, 0.12f, width - 0.4f), padMat);
    }

    // A low fence running down a ramp, `lateral` units to the side of its centre line (positive = right of downhill).
    static void CreateRampFence(Transform world, Vector3 top, Vector3 direction, float length, float drop, float lateral)
    {
        direction = new Vector3(direction.x, 0f, direction.z).normalized;
        Vector3 bottom = top + direction * length + Vector3.down * drop;
        Vector3 slope = (bottom - top).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, direction);
        Vector3 normal = Vector3.Cross(slope, right);
        var fence = CreateBox("Lane Fence", world, (top + bottom) * 0.5f + right * lateral + normal * 0.4f,
            new Vector3(0.3f, 0.8f, (bottom - top).magnitude), iceWallMat, tile: 2f);
        fence.transform.rotation = Quaternion.LookRotation(slope, normal);
    }

    static void IceRock(Transform world, Vector2 position, float baseY = 0f)
    {
        CreateBox("Ice Rock", world, new Vector3(position.x, baseY + 1f, position.y), new Vector3(1f, 2f, 1f), iceBlockMat);
    }

    // ---------- Ice world building blocks ----------

    // A solid axis-aligned block covering rect, from baseY up to baseY + height (walls, rink sides, ledges).
    static GameObject Block(Transform world, string name, Rect rect, float height, Material material, float baseY = 0f)
    {
        return CreateBox(name, world, new Vector3(rect.center.x, baseY + height * 0.5f, rect.center.y),
            new Vector3(rect.width, height, rect.height), material, tile: 4f);
    }

    // A ring of 3-tall walls around the inside rect (thickness 0.5, just outside it), with optional gaps.
    // Each gap is (side, from, to): side "S"/"N" measure along x, "W"/"E" along z.
    static void Rink(Transform world, Rect inside, float height = 3f, params (string side, float from, float to)[] gaps)
    {
        const float t = 0.5f;
        void Side(string side, float a0, float a1)
        {
            var cuts = gaps.Where(g => g.side == side).OrderBy(g => g.from).ToList();
            float a = a0;
            foreach (var gap in cuts)
            {
                if (gap.from > a) Piece(side, a, gap.from);
                a = Mathf.Max(a, gap.to);
            }
            if (a < a1) Piece(side, a, a1);
        }
        void Piece(string side, float a, float b)
        {
            Rect r = side switch
            {
                "S" => Rect.MinMaxRect(a, inside.yMin - t, b, inside.yMin),
                "N" => Rect.MinMaxRect(a, inside.yMax, b, inside.yMax + t),
                "W" => Rect.MinMaxRect(inside.xMin - t, a, inside.xMin, b),
                _ => Rect.MinMaxRect(inside.xMax, a, inside.xMax + t, b),
            };
            Block(world, "Rink Wall", r, height, iceWallMat);
        }
        Side("S", inside.xMin - t, inside.xMax + t);
        Side("N", inside.xMin - t, inside.xMax + t);
        Side("W", inside.yMin, inside.yMax);
        Side("E", inside.yMin, inside.yMax);
    }

    static GameObject CreateIceFloor(Transform world, Vector3 center, Vector3 size, IceSurface.Kind kind)
    {
        var material = kind == IceSurface.Kind.Player ? roseIceMat : kind == IceSurface.Kind.Everyone ? glacierMat : iceMat;
        var ice = CreateBox("Ice", world, center, size, material, tile: 4f);
        ice.AddComponent<IceSurface>().slipperyFor = kind;
        return ice;
    }

    // A tilted slope from top, heading in direction for length (horizontally) while dropping by drop.
    // Chutes push everything straight down; ski runs let you steer. Rails keep you from falling off the sides.
    static GameObject CreateRamp(Transform world, string name, Vector3 top, Vector3 direction, float length, float drop, float width,
        bool ski, bool rails, float railHeight = 1f)
    {
        direction = new Vector3(direction.x, 0f, direction.z).normalized;
        Vector3 bottom = top + direction * length + Vector3.down * drop;
        Vector3 slope = (bottom - top).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, direction);
        Vector3 normal = Vector3.Cross(slope, right);
        float slopeLength = (bottom - top).magnitude;
        var rotation = Quaternion.LookRotation(slope, normal);

        var ramp = CreateBox(name, world, (top + bottom) * 0.5f - normal * 0.25f, new Vector3(width, 0.5f, slopeLength), ski ? skiMat : chuteMat, tile: 4f);
        ramp.transform.rotation = rotation;
        if (ski)
        {
            var slopeInfo = ramp.AddComponent<SkiSlope>();
            slopeInfo.slopeDirection = slope;
        }
        else
        {
            ramp.AddComponent<SlideChute>().slopeDirection = slope;
        }

        if (rails)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var rail = CreateBox("Rail", world, (top + bottom) * 0.5f + right * s * (width * 0.5f + 0.15f) + normal * (railHeight * 0.5f - 0.25f),
                    new Vector3(0.3f, railHeight, slopeLength), iceWallMat, tile: 2f);
                rail.transform.rotation = rotation;
            }
        }
        return ramp;
    }

    // Height of a ramp's surface at a point partway down it (0 = top, 1 = bottom).
    static Vector3 PointOnRamp(Vector3 top, Vector3 direction, float length, float drop, float t)
    {
        direction = new Vector3(direction.x, 0f, direction.z).normalized;
        return top + direction * length * t + Vector3.down * drop * t;
    }

    // An icicle hanging `hang` above the ground point. By default its sensor is the column right underneath it;
    // pass sensorCenter/sensorSize to set it off from somewhere else, e.g. a strip across a ski run further up,
    // so it drops just as a skier arrives.
    static void CreateIcicle(Transform world, Vector3 ground, float hang = 4.5f, Vector3? sensorCenter = null, Vector3? sensorSize = null)
    {
        var root = new GameObject("Icicle");
        root.transform.SetParent(world);
        root.transform.position = ground + Vector3.up * hang;

        var spike = new GameObject("Spike");
        spike.transform.SetParent(root.transform, false);
        spike.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        var spikeCollider = spike.AddComponent<BoxCollider>();
        spikeCollider.size = new Vector3(0.8f, 1.6f, 0.8f);
        spike.AddComponent<Rigidbody>().isKinematic = true;
        spike.AddComponent<ButtonWeight>();

        // Three shrinking tiers pointing down, turned 45° so they read as a spike.
        var tiers = new[] { (0.8f, 0.55f, 0.5f), (0.55f, 0.55f, 0f), (0.3f, 0.5f, -0.52f) };
        foreach (var (width, height, y) in tiers)
        {
            var tier = CreateDecor(PrimitiveType.Cube, "Ice", spike.transform, spike.transform.position + Vector3.up * y,
                new Vector3(width, height, width), icicleMat);
            tier.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            tier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        CreateDecor(PrimitiveType.Cube, "Frozen Mount", root.transform, root.transform.position + Vector3.up * 0.15f,
            new Vector3(1.3f, 0.3f, 1.3f), iceWallMat);

        var icicle = root.AddComponent<Icicle>();
        icicle.spike = spike.transform;

        var sensor = new GameObject("Sensor");
        sensor.transform.SetParent(root.transform, false);
        sensor.transform.position = sensorCenter ?? ground + Vector3.up * 1.25f;
        var sensorCollider = sensor.AddComponent<BoxCollider>();
        sensorCollider.isTrigger = true;
        sensorCollider.size = sensorSize ?? new Vector3(1.2f, 2.5f, 1.2f);
        sensor.AddComponent<IcicleSensor>().icicle = icicle;
    }

    // Freezing mist over rect, with a light flurry of snow inside it.
    static void CreateColdZone(Transform world, Rect rect, float baseY = 0f, float height = 4f)
    {
        var center = new Vector3(rect.center.x, baseY + height * 0.5f, rect.center.y);
        var mist = CreateDecor(PrimitiveType.Cube, "Freezing Mist", world, center, new Vector3(rect.width, height, rect.height), coldMistMat);
        mist.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        mist.AddComponent<BoxCollider>().isTrigger = true;
        mist.AddComponent<FreezeZone>();

        CreateSnowParticles(world, "Mist Flurries", center + Vector3.up * height * 0.5f, new Vector3(rect.width, 0.5f, rect.height),
            rate: rect.width * rect.height * 0.6f, lifetime: 3f, fall: 0.6f, size: 0.12f);
    }

    // A fire in an iron brazier. Standing near it thaws you out quickly.
    static void CreateHeater(Transform world, Vector3 position)
    {
        var root = new GameObject("Fire");
        root.transform.SetParent(world);
        root.transform.position = position;

        CreateDecor(PrimitiveType.Cylinder, "Brazier", root.transform, position + Vector3.up * 0.3f, new Vector3(1.1f, 0.3f, 1.1f), brazierMat);
        CreateDecor(PrimitiveType.Sphere, "Embers", root.transform, position + Vector3.up * 0.65f, new Vector3(0.85f, 0.45f, 0.85f), emberMat);

        var light = new GameObject("Fire Light").AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.55f, 0.2f);
        light.intensity = 3f;
        light.range = 6f;
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = Vector3.up * 1.5f;

        var warmth = root.AddComponent<BoxCollider>();
        warmth.isTrigger = true;
        warmth.center = new Vector3(0f, 1.5f, 0f);
        warmth.size = new Vector3(4.5f, 3f, 4.5f);
        root.AddComponent<HeatZone>();
    }

    // A glowing blue energy wall from a to b (on the ground) that only extras bump into: two frame posts,
    // a top beam and a see-through panel with brighter bands. Only the panel is solid, and only for extras.
    static void CreateExtraWall(Transform world, Vector3 a, Vector3 b, float height = 3f)
    {
        var root = new GameObject("Extra Wall").transform;
        root.SetParent(world);
        root.position = (a + b) * 0.5f;
        Vector3 along = b - a;
        var rotation = Quaternion.LookRotation(new Vector3(along.x, 0f, along.z).normalized, Vector3.up);
        float length = along.magnitude;

        var panel = CreateBox("Energy Panel", root, root.position + Vector3.up * height * 0.5f, new Vector3(0.15f, height, length), extraWallMat);
        panel.transform.rotation = rotation;
        panel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        panel.AddComponent<ExtraWall>();

        for (int i = 1; i <= 3; i++)
        {
            var band = CreateDecor(PrimitiveType.Cube, "Glow Band", root, root.position + Vector3.up * height * i / 4f,
                new Vector3(0.18f, 0.06f, length), emberMatBlue);
            band.transform.rotation = rotation;
        }
        foreach (var end in new[] { a, b })
            CreateDecor(PrimitiveType.Cube, "Post", root, end + Vector3.up * (height + 0.2f) * 0.5f, new Vector3(0.35f, height + 0.2f, 0.35f), liftSteelMat)
                .transform.rotation = rotation;
        var beam = CreateDecor(PrimitiveType.Cube, "Top Beam", root, root.position + Vector3.up * (height + 0.1f), new Vector3(0.3f, 0.2f, length + 0.35f), liftSteelMat);
        beam.transform.rotation = rotation;
    }

    // A ski lift from bottom up to top (points on the belt's surface): a moving belt that carries anyone
    // stepping on it to `destination`, with side guards, steel pylons, an overhead cable with T-bars running
    // up it, and a little hut at each end.
    static void CreateSkiLift(Transform world, Vector3 bottom, Vector3 top, float width, Vector3 destination)
    {
        var root = new GameObject("Ski Lift").transform;
        root.SetParent(world);
        root.position = bottom;

        Vector3 dir = new Vector3(top.x - bottom.x, 0f, top.z - bottom.z).normalized;
        Vector3 slope = (top - bottom).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        Vector3 normal = Vector3.Cross(slope, right);
        float length = (top - bottom).magnitude;
        var rotation = Quaternion.LookRotation(slope, normal);
        Vector3 mid = (top + bottom) * 0.5f;

        // The belt itself.
        var belt = CreateBox("Lift Belt", root, mid - normal * 0.15f, new Vector3(width, 0.3f, length), liftBeltMat, tile: 2f);
        belt.transform.rotation = rotation;
        var lift = belt.AddComponent<SkiLift>();
        lift.origin = destination;
        lift.speed = 6f;
        belt.AddComponent<BeltScroller>().speed = new Vector2(0f, -0.4f);

        foreach (float s in new[] { -1f, 1f })
        {
            var guard = CreateDecor(PrimitiveType.Cube, "Side Guard", root, mid + right * s * (width * 0.5f + 0.08f) + normal * 0.2f,
                new Vector3(0.15f, 0.4f, length), liftSteelMat);
            guard.transform.rotation = rotation;
        }

        // Pylons along the side, each with an arm reaching over the belt, carrying the cable.
        const float cableHeight = 3.4f;
        float side = width * 0.5f + 0.9f;
        int pylons = Mathf.CeilToInt(length / 9f) + 1;
        for (int i = 0; i < pylons; i++)
        {
            Vector3 p = Vector3.Lerp(bottom, top, i / (float)(pylons - 1));
            Vector3 foot = new Vector3(p.x, 0f, p.z) + right * side;
            float h = p.y + cableHeight + 0.2f;
            CreateDecor(PrimitiveType.Cylinder, "Pylon", root, foot + Vector3.up * h * 0.5f, new Vector3(0.35f, h * 0.5f, 0.35f), liftSteelMat);
            var arm = CreateDecor(PrimitiveType.Cube, "Pylon Arm", root, new Vector3(p.x, h, p.z) + right * side * 0.5f,
                new Vector3(0.15f, 0.15f, side + 0.3f), liftSteelMat);
            arm.transform.rotation = Quaternion.LookRotation(right, Vector3.up);
        }

        Vector3 cableStart = bottom + Vector3.up * cableHeight;
        Vector3 cableEnd = top + Vector3.up * cableHeight;
        var cable = CreateDecor(PrimitiveType.Cube, "Cable", root, (cableStart + cableEnd) * 0.5f,
            new Vector3(0.06f, 0.06f, Vector3.Distance(cableStart, cableEnd)), studMat);
        cable.transform.rotation = Quaternion.LookRotation(cableEnd - cableStart, Vector3.up);

        // T-bars travelling up the cable.
        var riders = new GameObject("T-Bars").AddComponent<CableRiders>();
        riders.transform.SetParent(root);
        riders.start = cableStart;
        riders.end = cableEnd;
        riders.speed = lift.speed;
        var bars = new List<Transform>();
        for (int i = 0; i < 5; i++)
        {
            var bar = new GameObject("T-Bar").transform;
            bar.SetParent(riders.transform);
            bar.position = cableStart;
            bar.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var rod = CreateDecor(PrimitiveType.Cube, "Rod", bar, cableStart + Vector3.down * 0.9f, new Vector3(0.06f, 1.8f, 0.06f), liftSteelMat);
            rod.transform.localRotation = Quaternion.identity;
            var handle = CreateDecor(PrimitiveType.Cube, "Handle", bar, cableStart + Vector3.down * 1.8f, new Vector3(0.9f, 0.08f, 0.1f), studMat);
            handle.transform.localRotation = Quaternion.identity;
            bars.Add(bar);
        }
        riders.riders = bars.ToArray();

        // Huts at the bottom and top stations.
        BuildLiftHut(root, new Vector3(bottom.x, 0f, bottom.z) - dir * 0.5f + right * (width * 0.5f + 2.3f), dir);
        BuildLiftHut(root, top + dir * 1.5f + right * (width * 0.5f + 2.3f), dir);
    }

    static void BuildLiftHut(Transform parent, Vector3 foot, Vector3 facing)
    {
        var rotation = Quaternion.LookRotation(facing, Vector3.up);
        CreateDecor(PrimitiveType.Cube, "Hut", parent, foot + Vector3.up * 1.1f, new Vector3(2f, 2.2f, 2f), woodMat, tile: 2f).transform.rotation = rotation;
        CreateDecor(PrimitiveType.Cube, "Hut Roof", parent, foot + Vector3.up * 2.35f, new Vector3(2.5f, 0.3f, 2.5f), liftRoofMat).transform.rotation = rotation;
        CreateDecor(PrimitiveType.Cube, "Snow On Roof", parent, foot + Vector3.up * 2.55f, new Vector3(2.3f, 0.12f, 2.3f), snowMat).transform.rotation = rotation;
        CreateDecor(PrimitiveType.Cube, "Window", parent, foot + Vector3.up * 1.3f + facing * 1.01f, new Vector3(0.9f, 0.6f, 0.04f), emberMat)
            .transform.rotation = rotation;
    }

    // A pine you can't ski or walk through.
    static void CreateTree(Transform world, Vector3 foot, float height = 3f)
    {
        BuildPine(world, foot, height);
        var trunk = new GameObject("Tree Trunk");
        trunk.transform.SetParent(world);
        trunk.transform.position = foot + Vector3.up * 1.5f;
        trunk.AddComponent<BoxCollider>().size = new Vector3(0.8f, 3f, 0.8f);
    }

    // Gentle snow drifting down over the whole level.
    static void CreateSnowfall(LevelDefinition def)
    {
        var size = new Vector3(def.groundSize.x + 40f, 1f, def.groundSize.y + 40f);
        CreateSnowParticles(null, "Snowfall", new Vector3(0f, 22f, 0f), size, rate: size.x * size.z * 0.05f, lifetime: 16f, fall: 0.12f, size: 0.14f);
    }

    static void CreateSnowParticles(Transform parent, string name, Vector3 position, Vector3 area, float rate, float lifetime, float fall, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;
        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.gravityModifier = fall;
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = particles.emission;
        emission.rateOverTime = Mathf.Min(rate, 400f);

        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = area;

        var noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.25f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = snowflakeMat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        particles.Play();
    }

    static Material GetParticleMaterial(string name)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        AssetDatabase.CreateAsset(mat, path);
        mat.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
        mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.9f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // The player's mirror copy across the x = 0 mirror. Handed to the level's LevelManager.
    static void CreateReflection(Vector3 position)
    {
        var reflection = CreateBox("Reflection", null, position, Vector3.one, reflectionMat);
        reflection.AddComponent<Rigidbody>();
        reflection.AddComponent<BoxMover>();
        builtReflections.Add(reflection.AddComponent<Reflection>());
        AddFace(reflection);
    }

    static void CreateMirror(Transform world, float length)
    {
        var mirror = CreateBox("Mirror", world, new Vector3(0f, 2.5f, 0f), new Vector3(0.3f, 5f, length), mirrorMat);
        mirror.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // A 5-tall wall running along x at depth z, from x0 to x1.
    static void WallX(Transform world, float z, float x0, float x1, Material material = null)
    {
        CreateBox("Wall", world, new Vector3((x0 + x1) * 0.5f, 2.5f, z), new Vector3(x1 - x0, 5f, 1f), material != null ? material : labWallMat, tile: 4f);
    }

    // A 5-tall wall running along z at x, from z0 to z1.
    static void WallZ(Transform world, float x, float z0, float z1, Material material = null)
    {
        CreateBox("Wall", world, new Vector3(x, 2.5f, (z0 + z1) * 0.5f), new Vector3(1f, 5f, z1 - z0), material != null ? material : labWallMat, tile: 4f);
    }

    // A tall wall across the level along x with a 4-wide gate (or just an opening) in it.
    static MovingPlatform BuildGateWall(Transform world, float z, float halfWidth, float gateX,
        Material wallMaterial = null, bool withGate = true, string gateName = "Gate")
    {
        const float wallHeight = 5f, gateWidth = 4f;
        float gateMin = gateX - gateWidth * 0.5f, gateMax = gateX + gateWidth * 0.5f;
        wallMaterial = wallMaterial != null ? wallMaterial : stoneMat;

        float westWidth = gateMin + halfWidth;
        float eastWidth = halfWidth - gateMax;
        if (westWidth > 0f)
            CreateBox("Wall", world, new Vector3(-halfWidth + westWidth * 0.5f, wallHeight * 0.5f, z), new Vector3(westWidth, wallHeight, 1f), wallMaterial, tile: 4f);
        if (eastWidth > 0f)
            CreateBox("Wall", world, new Vector3(halfWidth - eastWidth * 0.5f, wallHeight * 0.5f, z), new Vector3(eastWidth, wallHeight, 1f), wallMaterial, tile: 4f);

        if (!withGate) return null;
        return CreateGate(gateName, world, new Vector3(gateX, wallHeight * 0.5f, z), new Vector3(gateWidth, wallHeight, 1f));
    }

    // Glowing see-through volume that dissolves extras and gives them back.
    static void CreateField(string name, Transform parent, Vector3 position, Vector3 size)
    {
        var go = CreateDecor(PrimitiveType.Cube, name, parent, position, size, fieldMat);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<BoxCollider>().isTrigger = true;
        go.AddComponent<ExtraField>();
    }

    static void CreateJumpPad(string name, Transform parent, Vector3 position, float launchSpeed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;

        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.3f, 0f);
        trigger.size = new Vector3(2f, 0.6f, 2f);
        go.AddComponent<JumpPad>().launchSpeed = launchSpeed;

        CreateDecor(PrimitiveType.Cube, "Plate", go.transform, position, new Vector3(1.8f, 0.1f, 1.8f), padMat);
        var glow = new GameObject("Pad Light").AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.55f, 0.15f);
        glow.intensity = 2f;
        glow.range = 4f;
        glow.transform.SetParent(go.transform, false);
        glow.transform.localPosition = Vector3.up * 1f;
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

    // A floor button. Heavy buttons (requiredWeight > 1) are bigger and purple, with one dark stud per
    // weight they need, and their trigger reaches higher so a box stacked on a crate still counts.
    // size overrides the plate's width (e.g. 1 for a button exactly one box wide in an ice puzzle).
    static void CreateButton(string name, Transform parent, Vector3 position, MovingPlatform target, int requiredWeight = 1, float size = 0f)
    {
        bool heavy = requiredWeight > 1;
        if (size <= 0f) size = heavy ? 3f : 2f;
        var released = heavy ? heavyButtonMat : buttonMat;

        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;

        // Trigger volume above the button that notices anything standing on it.
        var trigger = go.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float height = heavy ? 2.5f : 1f;
        trigger.center = new Vector3(0f, height * 0.5f, 0f);
        trigger.size = new Vector3(size, height, size);

        // Thin plate with no collider, so it never trips up the boxes walking onto it.
        var visual = CreateDecor(PrimitiveType.Cube, "Plate", go.transform, position, new Vector3(size - 0.2f, 0.1f, size - 0.2f), released);
        for (int i = 0; heavy && i < requiredWeight; i++)
        {
            float x = (i - (requiredWeight - 1) * 0.5f) * 0.5f;
            CreateDecor(PrimitiveType.Cube, "Weight Stud", go.transform, position + new Vector3(x, 0.07f, -size * 0.5f + 0.35f),
                new Vector3(0.25f, 0.06f, 0.25f), studMat);
        }

        var button = go.AddComponent<PressureButton>();
        button.target = target;
        button.requiredWeight = requiredWeight;
        button.visual = visual.transform;
        button.releasedMaterial = released;
        button.pressedMaterial = buttonPressedMat;
    }

    static void CreateCrate(Transform parent, Vector3 position)
    {
        var crate = CreateBox("Crate", parent, position + Vector3.up * 0.5f, Vector3.one, crateMat);
        var body = crate.AddComponent<Rigidbody>();
        body.mass = 1f;
        crate.AddComponent<Crate>();
    }

    // Red laser grid: solid for you, open for extras.
    static void CreateLaser(Transform parent, Vector3 center, Vector3 size)
    {
        var go = CreateDecor(PrimitiveType.Cube, "Laser Grid", parent, center, size, laserMat);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<BoxCollider>();
        go.AddComponent<SelectiveBarrier>();
    }

    // A square of laser grids around a spot (e.g. a button or the goal) that only extras can enter.
    // Sides listed in skipSides ("N", "S", "E", "W") are left open, for cages built against a wall.
    static void CreateLaserCage(Transform parent, Vector2 center, float inner, string skipSides = "", float baseY = 0f)
    {
        const float height = 3f, thickness = 0.2f;
        float h = inner * 0.5f + thickness * 0.5f;
        float length = inner + thickness * 2f;
        float y = baseY + height * 0.5f;
        if (!skipSides.Contains("N")) CreateLaser(parent, new Vector3(center.x, y, center.y + h), new Vector3(length, height, thickness));
        if (!skipSides.Contains("S")) CreateLaser(parent, new Vector3(center.x, y, center.y - h), new Vector3(length, height, thickness));
        if (!skipSides.Contains("E")) CreateLaser(parent, new Vector3(center.x + h, y, center.y), new Vector3(thickness, height, length));
        if (!skipSides.Contains("W")) CreateLaser(parent, new Vector3(center.x - h, y, center.y), new Vector3(thickness, height, length));
    }

    // Walls along the edges of a raised area (on top of it, just inside its border), with gaps where runs join.
    // Each gap is (side, from, to): "S"/"N" measure along x, "W"/"E" along z.
    static void EdgeWalls(Transform world, Rect area, float baseY, float height, params (string side, float from, float to)[] gaps)
    {
        const float t = 0.5f;
        void Side(string side, float a0, float a1)
        {
            float a = a0;
            foreach (var gap in gaps.Where(g => g.side == side).OrderBy(g => g.from))
            {
                if (gap.from > a) Piece(side, a, gap.from);
                a = Mathf.Max(a, gap.to);
            }
            if (a < a1) Piece(side, a, a1);
        }
        void Piece(string side, float a, float b)
        {
            Rect r = side switch
            {
                "S" => Rect.MinMaxRect(a, area.yMin, b, area.yMin + t),
                "N" => Rect.MinMaxRect(a, area.yMax - t, b, area.yMax),
                "W" => Rect.MinMaxRect(area.xMin, a, area.xMin + t, b),
                _ => Rect.MinMaxRect(area.xMax - t, a, area.xMax, b),
            };
            Block(world, "Edge Wall", r, height, iceWallMat, baseY);
        }
        Side("S", area.xMin, area.xMax);
        Side("N", area.xMin, area.xMax);
        Side("W", area.yMin + t, area.yMax - t);
        Side("E", area.yMin + t, area.yMax - t);
    }

    // Orange field that flips extras passing through it.
    static void CreateInverter(Transform parent, Vector3 center, Vector3 size)
    {
        var go = CreateDecor(PrimitiveType.Cube, "Inverter Field", parent, center, size, inverterMat);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<BoxCollider>().isTrigger = true;
        go.AddComponent<InverterField>();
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

    // A snowy pine: a trunk and three shrinking tiers turned 45°, each with a dusting of snow on top.
    static void BuildPine(Transform parent, Vector3 foot, float height)
    {
        CreateDecor(PrimitiveType.Cylinder, "Trunk", parent, foot + Vector3.up * 0.4f, new Vector3(0.3f, 0.4f, 0.3f), barkMat);
        for (int tier = 0; tier < 3; tier++)
        {
            float width = height * (0.55f - tier * 0.14f);
            float y = 0.8f + tier * height * 0.25f;
            var layer = CreateDecor(PrimitiveType.Cube, "Pine Tier", parent, foot + Vector3.up * y, new Vector3(width, height * 0.3f, width), pineMat);
            layer.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            var cap = CreateDecor(PrimitiveType.Cube, "Snow Cap", parent, foot + Vector3.up * (y + height * 0.15f), new Vector3(width * 0.8f, 0.12f, width * 0.8f), snowMat);
            cap.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
        }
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
            bool iceWorld = def.world == 1;
            var rock = iceWorld ? iceCliffMat : cliffMat;
            CreateDecor(PrimitiveType.Cube, "Top", island, center + Vector3.down * 0.5f, size, iceWorld ? snowMat : grassMat, tile: 4f);
            CreateDecor(PrimitiveType.Cube, "Rock", island, center + Vector3.down * 2.5f, new Vector3(size.x * 0.9f, 3f, size.z * 0.9f), rock, tile: 4f);
            CreateDecor(PrimitiveType.Cube, "Rock", island, center + Vector3.down * 5f, new Vector3(size.x * 0.55f, 2f, size.z * 0.55f), rock, tile: 4f);

            int trees = random.Next(0, 4);
            for (int t = 0; t < trees; t++)
            {
                var spot = center + new Vector3(Range(-size.x, size.x) * 0.35f, 0f, Range(-size.z, size.z) * 0.35f);
                if (iceWorld)
                {
                    BuildPine(island, spot, Range(2.2f, 3.4f));
                    continue;
                }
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

    // Splits a rectangle into boxes that leave the given rectangular holes open.
    static List<Rect> SubtractHoles(Rect bounds, List<Rect> holes)
    {
        holes = holes.Where(h => h.Overlaps(bounds)).ToList();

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

        var solid = GetMaterial("Extra", new Color(0.3f, 0.6f, 1f), smoothness: 0.45f);
        var ghost = GetMaterial("ExtraGhost", new Color(0.45f, 0.72f, 1f, 0.4f), smoothness: 0.6f,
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

    // Sky, sun, ambient light, fog and post-processing for the open scene. The ice world is colder and hazier.
    static void SetUpEnvironment(bool ice)
    {
        RenderSettings.skybox = ice ? iceSkyMat : skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ice ? new Color(0.7f, 0.8f, 0.95f) : new Color(0.62f, 0.72f, 0.86f);
        RenderSettings.ambientEquatorColor = ice ? new Color(0.68f, 0.74f, 0.82f) : new Color(0.58f, 0.62f, 0.64f);
        RenderSettings.ambientGroundColor = ice ? new Color(0.45f, 0.5f, 0.58f) : new Color(0.32f, 0.3f, 0.28f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = ice ? new Color(0.84f, 0.9f, 0.97f) : new Color(0.7f, 0.8f, 0.9f);
        RenderSettings.fogStartDistance = ice ? 30f : 40f;
        RenderSettings.fogEndDistance = ice ? 120f : 150f;

        var sun = Object.FindAnyObjectByType<Light>();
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

    static Material GetSkyMaterial(string name, Color skyTint, Color groundColor, float atmosphere, float exposure)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Skybox/Procedural"));
        AssetDatabase.CreateAsset(mat, path);
        mat.SetFloat("_SunDisk", 2f);
        mat.SetFloat("_SunSize", 0.035f);
        mat.SetFloat("_SunSizeConvergence", 6f);
        mat.SetFloat("_AtmosphereThickness", atmosphere);
        mat.SetColor("_SkyTint", skyTint);
        mat.SetColor("_GroundColor", groundColor);
        mat.SetFloat("_Exposure", exposure);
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

    // A colour map and its normal map, downloaded from ambientCG (CC0) into Assets/Textures.
    public struct TextureSet
    {
        public Texture2D albedo;
        public Texture2D normal;
    }

    const string TextureFolder = "Assets/Textures";

    static TextureSet LoadTextures(string name)
    {
        return new TextureSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{name}.png"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{name}_Normal.png"),
        };
    }

    static Material GetMaterial(string name, Color color, TextureSet? textures = null,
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
