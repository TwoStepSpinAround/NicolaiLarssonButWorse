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
    public Extra extraPrefab;
    public string levelTitle;
    [TextArea] public string hint;
    public float killHeight = -10f;

    public PlayerController player;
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
        return extra;
    }

    public void ResetLevel()
    {
        carriedPose = null;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ReachExit(ElevatorPlatform platform)
    {
        if (exiting) return;
        exiting = true;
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
    }

    // The camera freezes and the end platform carries the player up out of view, then the next level loads.
    IEnumerator Exit(ElevatorPlatform exitPlatform)
    {
        var cam = Camera.main;
        cam.GetComponent<CinemachineBrain>().enabled = false;
        player.Freeze();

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

        int next = (SceneManager.GetActiveScene().buildIndex + 1) % SceneManager.sceneCountInBuildSettings;
        SceneManager.LoadScene(next);
    }
}
