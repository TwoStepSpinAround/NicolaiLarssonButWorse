using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

// One per level scene. Tracks how many extras have been used, runs the elevator
// arrival and exit, and moves on to the next level.
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    public int CurrentExtra;
    public int MaxExtras = 3;
    // Fewest extras this level can be done with (three stars). -1 uses the preset in GameWorlds.
    public int minimumExtrasOverride = -1;
    // Every extra placed this attempt, including ones a blue field gave back or an icicle destroyed.
    public int ExtrasUsed { get; private set; }
    public Extra extraPrefab;
    // Level rules.
    // E swaps the player with their newest moving extra; Q swaps with the reflection.
    public bool allowSwap;
    // Above 0, extras are echoes: they replay the player's moves this many seconds late.
    public float echoDelay;
    // When false, Shift sends an extra off straight away instead of holding it in place.
    public bool holdExtras = true;

    public string levelTitle;
    [TextArea] public string hint;
    public float killHeight = -10f;
    // Above 0, landing after a drop higher than this kills the player (and extras). Off in most levels.
    public float fallDamageHeight;

    public PlayerController player;
    // Mirror copies of the player in this level, if any.
    public Reflection[] reflections = new Reflection[0];
    public ElevatorPlatform startPlatform;
    public CinemachineCamera playerCamera;
    public float arrivalDepth = 8f;

    // Carried over from the previous level so the camera and player continue exactly where they left off.
    struct ElevatorPose
    {
        public Vector3 playerOnPlatform;
        public Vector3 cameraFromPlayer;
        public Quaternion cameraRotation;
    }
    static ElevatorPose? carriedPose;

    readonly List<Extra> extras = new List<Extra>();
    bool exiting;
    bool dying;

    public IReadOnlyList<Extra> Extras => extras;
    public bool CanSpawnExtra => CurrentExtra < MaxExtras && extraPrefab != null && !exiting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearStatics()
    {
        carriedPose = null;
    }

    void Awake()
    {
        Instance = this;
        CurrentExtra = 0;
    }

    void Start()
    {
        StartCoroutine(Arrive());
    }

    void Update()
    {
        // Fell out of the world.
        if (!exiting && player.transform.position.y < killHeight) ResetLevel();

        // Without its reflection the level can't be finished, so start over.
        foreach (var reflection in reflections)
        {
            if (!exiting && reflection != null && reflection.transform.position.y < killHeight) ResetLevel();
        }

        // Extras that fall out of the world are given back.
        for (int i = extras.Count - 1; i >= 0; i--)
        {
            if (extras[i] != null && extras[i].transform.position.y < killHeight) RemoveExtra(extras[i]);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public Extra SpawnExtra(Vector3 position)
    {
        if (!CanSpawnExtra) return null;

        var extra = Instantiate(extraPrefab, position, Quaternion.identity);
        extra.name = $"Extra {CurrentExtra + 1}";
        extras.Add(extra);
        CurrentExtra++;
        ExtrasUsed++;
        return extra;
    }

    // Fewest extras this level can be finished with: the override if set, otherwise the preset.
    public int MinimumExtras()
    {
        return minimumExtrasOverride >= 0 ? minimumExtrasOverride : GameWorlds.MinimumExtrasFor(SceneManager.GetActiveScene().name);
    }

    // 3 stars on the minimum (or fewer), 2 with one extra more, 1 with two or more extra.
    public int StarsFor(int used)
    {
        return Mathf.Clamp(3 - (used - MinimumExtras()), 1, 3);
    }

    // Dissolves an extra and gives it back so it can be placed again.
    public void RemoveExtra(Extra extra)
    {
        if (!extras.Remove(extra)) return;
        Destroy(extra.gameObject);
        CurrentExtra = Mathf.Max(0, CurrentExtra - 1);
    }

    // Something lethal (an icicle) hit this object: the player or a reflection means a restart, an extra is lost for good.
    public void Crush(GameObject target)
    {
        var extra = target.GetComponentInParent<Extra>();
        if (extra != null)
        {
            KillExtra(extra);
            return;
        }
        if (target.GetComponentInParent<PlayerController>() != null || target.GetComponentInParent<Reflection>() != null)
            KillPlayer("CRUSHED BY AN ICICLE");
    }

    // Called by BoxMover when something lands after falling too far.
    public void OnFell(GameObject faller)
    {
        var extra = faller.GetComponent<Extra>();
        if (extra != null) KillExtra(extra);
        else KillPlayer("YOU FELL TOO FAR");
    }

    // Called by Frost when a box freezes solid.
    public void OnFrozen(Frost frost)
    {
        var extra = frost.GetComponent<Extra>();
        if (extra != null) extra.FreezeSolid();
        else if (frost.GetComponent<PlayerController>() != null || frost.GetComponent<Reflection>() != null)
            KillPlayer("YOU FROZE SOLID");
    }

    // Unlike RemoveExtra, a killed extra is not given back.
    public void KillExtra(Extra extra)
    {
        if (!extras.Remove(extra)) return;
        Destroy(extra.gameObject);
    }

    // The player can't go on: stop them, say why, and restart the level shortly after.
    public void KillPlayer(string reason)
    {
        if (exiting || dying) return;
        dying = true;
        player.Freeze();
        foreach (var reflection in reflections) if (reflection != null) reflection.Freeze();
        FindAnyObjectByType<LevelHUD>()?.ShowMessage(reason, "Restarting...");
        StartCoroutine(RestartAfter(1.8f));
    }

    IEnumerator RestartAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        ResetLevel();
    }

    public void ResetLevel()
    {
        LoadLevel(SceneManager.GetActiveScene().buildIndex);
    }

    // Starts a level fresh, e.g. from the level menu.
    public static void LoadLevel(int levelIndex)
    {
        carriedPose = null;
        Time.timeScale = 1f;
        SceneManager.LoadScene(levelIndex);
    }

    public void ReachExit(ElevatorPlatform platform)
    {
        if (exiting || dying) return;
        exiting = true;
        LevelProgress.MarkCompleted(SceneManager.GetActiveScene().buildIndex);
        int stars = StarsFor(ExtrasUsed);
        LevelProgress.RecordStars(SceneManager.GetActiveScene().name, stars);
        FindAnyObjectByType<LevelHUD>()?.ShowLevelComplete(stars, ExtrasUsed, MinimumExtras());
        StartCoroutine(Exit(platform));
    }

    // The start platform rises from below with the player on it while the camera holds still.
    IEnumerator Arrive()
    {
        var cam = Camera.main;
        var brain = cam.GetComponent<CinemachineBrain>();
        Transform platform = startPlatform.transform;
        Transform playerTransform = player.transform;
        Vector3 rest = platform.position;

        Vector3 playerOnPlatform = new Vector3(0f, 0.75f, 0f);
        if (carriedPose.HasValue)
        {
            playerOnPlatform = carriedPose.Value.playerOnPlatform;
            // Keep the player on this platform even if the previous one was a different size.
            Vector3 half = platform.localScale * 0.5f - new Vector3(0.5f, 0f, 0.5f);
            playerOnPlatform.x = Mathf.Clamp(playerOnPlatform.x, -half.x, half.x);
            playerOnPlatform.z = Mathf.Clamp(playerOnPlatform.z, -half.z, half.z);
        }

        // Freeze the camera where it will look at the player once the platform has arrived.
        brain.enabled = false;
        Vector3 playerRest = rest + playerOnPlatform;
        if (carriedPose.HasValue)
        {
            cam.transform.SetPositionAndRotation(playerRest + carriedPose.Value.cameraFromPlayer, carriedPose.Value.cameraRotation);
        }
        else
        {
            Vector3 camPos = playerRest + Quaternion.Euler(25f, 0f, 0f) * new Vector3(0f, 0f, -10f);
            cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(playerRest - camPos));
        }
        carriedPose = null;

        player.Freeze();
        foreach (var reflection in reflections) reflection.Freeze();
        platform.position = rest + Vector3.down * arrivalDepth;
        playerTransform.position = platform.position + playerOnPlatform;

        while (platform.position.y < rest.y)
        {
            float step = Mathf.Min(startPlatform.speed * Time.deltaTime, rest.y - platform.position.y);
            platform.position += Vector3.up * step;
            playerTransform.position += Vector3.up * step;
            yield return null;
        }
        platform.position = rest;
        playerTransform.position = playerRest;

        // Hand the camera back to Cinemachine from exactly where it is now.
        playerCamera.ForceCameraPosition(cam.transform.position, cam.transform.rotation);
        brain.enabled = true;
        player.Unfreeze();
        foreach (var reflection in reflections)
        {
            reflection.SnapToMirrorOf(playerTransform.position);
            reflection.Unfreeze();
        }
    }

    // The camera freezes and the end platform carries the player up out of view, then the next level loads.
    IEnumerator Exit(ElevatorPlatform exitPlatform)
    {
        var cam = Camera.main;
        cam.GetComponent<CinemachineBrain>().enabled = false;
        player.Freeze();
        foreach (var reflection in reflections) reflection.Freeze();

        Transform platform = exitPlatform.transform;
        Transform playerTransform = player.transform;
        carriedPose = new ElevatorPose
        {
            playerOnPlatform = playerTransform.position - platform.position,
            cameraFromPlayer = cam.transform.position - playerTransform.position,
            cameraRotation = cam.transform.rotation,
        };

        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        var platformRenderer = platform.GetComponent<Renderer>();
        var playerRenderer = player.GetComponent<Renderer>();
        float timeout = 20f;

        while (timeout > 0f)
        {
            Bounds bounds = platformRenderer.bounds;
            bounds.Encapsulate(playerRenderer.bounds);
            if (!GeometryUtility.TestPlanesAABB(planes, bounds)) break;

            Vector3 step = Vector3.up * exitPlatform.speed * Time.deltaTime;
            platform.position += step;
            playerTransform.position += step;
            timeout -= Time.deltaTime;
            yield return null;
        }

        // Within a world, ride on to the next level. The last level of a world ends on the
        // world-complete screen (or the win screen after the final world) instead.
        int current = SceneManager.GetActiveScene().buildIndex;
        bool inWorld = GameWorlds.Locate(current, out int world, out int level);
        bool lastOfWorld = inWorld && level == GameWorlds.All[world].LevelCount - 1;
        int next = current + 1;
        if (!lastOfWorld && next < SceneManager.sceneCountInBuildSettings)
        {
            SceneManager.LoadScene(next);
            yield break;
        }

        carriedPose = null;
        var winScreen = FindAnyObjectByType<WinScreen>();
        if (winScreen != null) winScreen.Show(world);
        else LoadLevel(0);
    }
}
