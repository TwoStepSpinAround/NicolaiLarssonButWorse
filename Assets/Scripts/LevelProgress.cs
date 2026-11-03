using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Remembers which levels have been completed and the best stars earned on each, saved between play
// sessions with PlayerPrefs. Levels unlock in order: finishing a level unlocks the next one.
// Saving is guarded so a storage failure is logged instead of breaking the game or the menu.
public static class LevelProgress
{
    const string CompletedKey = "LevelsCompleted";
    static string StarsKey(string scene) => $"Stars:{scene}";

    // Stars from before the last reset, so the reset can be undone.
    static readonly Dictionary<string, int> starsBeforeReset = new Dictionary<string, int>();

    public static int LevelCount => SceneManager.sceneCountInBuildSettings;

    // How many levels from the start have been completed (level 1 .. this number).
    public static int CompletedCount => Mathf.Clamp(ReadInt(CompletedKey), 0, LevelCount);

    public static bool IsCompleted(int levelIndex) => levelIndex < CompletedCount;
    public static bool IsUnlocked(int levelIndex) => levelIndex <= CompletedCount;

    public static void MarkCompleted(int levelIndex)
    {
        if (levelIndex + 1 <= CompletedCount) return;
        TrySave(CompletedKey, levelIndex + 1);
    }

    // Best stars (0-3) earned on a level scene.
    public static int GetStars(string scene) => Mathf.Clamp(ReadInt(StarsKey(scene)), 0, 3);

    // Keeps the best result: replaying a level with fewer stars never lowers it.
    public static void RecordStars(string scene, int stars)
    {
        if (stars > GetStars(scene)) TrySave(StarsKey(scene), Mathf.Clamp(stars, 0, 3));
    }

    // Clears progress and stars, and returns how many levels were completed, so the menu can offer to undo it.
    public static int ResetProgress()
    {
        int previous = CompletedCount;
        starsBeforeReset.Clear();
        foreach (var scene in AllScenes())
        {
            starsBeforeReset[scene] = GetStars(scene);
            TrySave(StarsKey(scene), 0);
        }
        TrySave(CompletedKey, 0);
        return previous;
    }

    public static void RestoreProgress(int completedCount)
    {
        TrySave(CompletedKey, Mathf.Clamp(completedCount, 0, LevelCount));
        foreach (var pair in starsBeforeReset) TrySave(StarsKey(pair.Key), pair.Value);
    }

    static IEnumerable<string> AllScenes()
    {
        for (int i = 0; i < LevelCount; i++)
            yield return System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
    }

    static int ReadInt(string key)
    {
        try
        {
            return PlayerPrefs.GetInt(key, 0);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"Could not read level progress: {e.Message}");
            return 0;
        }
    }

    static bool TrySave(string key, int value)
    {
        try
        {
            if (value <= 0) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"Could not save level progress: {e.Message}");
            return false;
        }
    }
}
