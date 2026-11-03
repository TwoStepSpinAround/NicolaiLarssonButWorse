using UnityEngine;
using UnityEngine.SceneManagement;

// The game's worlds (like Mario's worlds): each is a named group of level scenes, played in order.
// The worlds are listed in the same order as the scenes in Build Settings, so finishing the last level
// of a world unlocks the first level of the next one.
public static class GameWorlds
{
    public class World
    {
        public string name;
        public Color color;
        public string[] scenes;
        public string[] levelNames;
        // Fewest extras each level can be finished with: doing it on that many earns three stars.
        public int[] minimumExtras;

        public int LevelCount => scenes.Length;

        // Build index of this world's level, or -1 if that scene isn't in Build Settings.
        public int BuildIndex(int level) => BuildIndexOfScene(scenes[level]);

        public string LevelName(int level) => level < levelNames.Length ? levelNames[level] : scenes[level];
    }

    public static readonly World[] All =
    {
        new World
        {
            name = "Sky Islands",
            color = new Color(0.35f, 0.65f, 0.35f),
            scenes = new[] { "Level1", "Level2", "Level3", "Level4", "Level5", "Level6", "Level7", "Level8", "Level9", "Level10" },
            levelNames = new[] { "Extras", "Buttons", "Scales", "Fields", "Reflection", "Crates", "Swap", "Inverted", "Echo", "Mirror Swap" },
            //                  Extras Buttons Scales Fields Refl. Crates Swap Inverted Echo MirrorSwap
            minimumExtras = new[] { 1,     2,      1,     4,     2,    2,     2,   3,       2,   2 },
        },
        new World
        {
            name = "Ice World",
            color = new Color(0.45f, 0.75f, 0.95f),
            scenes = new[] { "Ice1", "Ice2", "Ice3", "Ice4", "Ice5", "Ice6", "Ice7", "Ice8", "Ice9", "Ice10" },
            levelNames = new[] { "Slippery", "Rose Ice", "Glacier", "Downhill", "Icicles", "Deep Freeze", "Avalanche", "Frostbite", "Frozen Mirror", "The Mountain" },
            //                  Slippery Rose Glacier Downhill Icicles Freeze Avalanche Frostbite Mirror Mountain
            minimumExtras = new[] { 1,     1,   1,      2,       2,      4,     1,        2,        0,     3 },
        },
    };

    // The minimum extras preset for a level scene, or 0 if it isn't listed.
    public static int MinimumExtrasFor(string sceneName)
    {
        foreach (var world in All)
        {
            int level = System.Array.IndexOf(world.scenes, sceneName);
            if (level >= 0) return world.minimumExtras != null && level < world.minimumExtras.Length ? world.minimumExtras[level] : 0;
        }
        return 0;
    }

    public static int StarsIn(int world)
    {
        int stars = 0;
        foreach (var scene in All[world].scenes) stars += LevelProgress.GetStars(scene);
        return stars;
    }

    // Finds a scene in Build Settings by its name, whatever folder it's in.
    public static int BuildIndexOfScene(string sceneName)
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            if (System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == sceneName) return i;
        }
        return -1;
    }

    // Finds which world (and which level in it) a build index belongs to.
    public static bool Locate(int buildIndex, out int world, out int level)
    {
        for (world = 0; world < All.Length; world++)
        {
            for (level = 0; level < All[world].LevelCount; level++)
                if (All[world].BuildIndex(level) == buildIndex) return true;
        }
        world = 0;
        level = 0;
        return false;
    }

    public static int CurrentWorld => Locate(SceneManager.GetActiveScene().buildIndex, out int world, out _) ? world : 0;

    // A world is open once its first level is unlocked.
    public static bool IsUnlocked(int world)
    {
        int first = All[world].BuildIndex(0);
        return first >= 0 && LevelProgress.IsUnlocked(first);
    }

    public static int CompletedIn(int world)
    {
        int completed = 0;
        for (int i = 0; i < All[world].LevelCount; i++)
        {
            int index = All[world].BuildIndex(i);
            if (index >= 0 && LevelProgress.IsCompleted(index)) completed++;
        }
        return completed;
    }
}
