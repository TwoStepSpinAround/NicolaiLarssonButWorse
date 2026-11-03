using UnityEngine;
using UnityEngine.UI;
using static HudUI;

// Shown when the last level of a world has carried the player out of view. For every world but the last
// it's a "World complete" screen with a button to the next world; after the final world it's the win screen.
// Built in code on the HUD canvas like the level menu, and hidden until needed.
[RequireComponent(typeof(LevelHUD))]
public class WinScreen : MonoBehaviour
{
    public static bool IsShown { get; private set; }

    static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
    static readonly Color PrimaryColor = new Color(0.3f, 0.55f, 0.95f);
    static readonly Color SecondaryColor = new Color(0.25f, 0.26f, 0.3f);

    GameObject screen;
    Text title;
    Text subtitle;
    Text thanks;
    Button primary;
    Text primaryLabel;
    int completedWorld;

    void Start()
    {
        var panel = CreateScreen("Win Screen", transform, new Vector2(900f, 560f), out screen);

        title = CreateText("Title", panel, "", 72, FontStyle.Bold, TextAnchor.UpperCenter);
        title.color = Gold;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(860f, 100f));

        subtitle = CreateText("Subtitle", panel, "", 30, FontStyle.Normal, TextAnchor.UpperCenter);
        Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(860f, 44f));

        thanks = CreateText("Thanks", panel, "", 24, FontStyle.Italic, TextAnchor.UpperCenter);
        thanks.color = new Color(1f, 1f, 1f, 0.7f);
        Place(thanks.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(860f, 36f));

        primary = CreateButton("Primary", panel, "", 26, PrimaryColor);
        Place(primary.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-280f, 60f), new Vector2(250f, 70f));
        primaryLabel = CreateText("Label", primary.transform, "", 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        Stretch(primaryLabel.rectTransform);
        primary.onClick.AddListener(OnPrimary);

        var levelSelect = CreateButton("Level Select", panel, "LEVEL SELECT", 26, SecondaryColor);
        Place(levelSelect.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(250f, 70f));
        levelSelect.onClick.AddListener(() => GetComponent<LevelMenu>()?.OpenAtWorld(NextWorld ?? completedWorld));

        var quit = CreateButton("Quit", panel, "QUIT", 26, SecondaryColor);
        Place(quit.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(280f, 60f), new Vector2(250f, 70f));
        quit.onClick.AddListener(Quit);

        screen.SetActive(false);
    }

    void OnDestroy()
    {
        if (IsShown) Time.timeScale = 1f;
        IsShown = false;
    }

    int? NextWorld => completedWorld + 1 < GameWorlds.All.Length && GameWorlds.All[completedWorld + 1].BuildIndex(0) >= 0
        ? completedWorld + 1 : (int?)null;

    // Shows the screen for having just finished the given world.
    public void Show(int world)
    {
        completedWorld = world;
        var finished = GameWorlds.All[world];
        if (NextWorld is int next)
        {
            title.text = "WORLD COMPLETE!";
            subtitle.text = $"{finished.name} cleared.";
            thanks.text = $"Next up: World {next + 1} · {GameWorlds.All[next].name}";
            primaryLabel.text = "NEXT WORLD";
        }
        else
        {
            title.text = "YOU DID IT!";
            subtitle.text = $"All {LevelProgress.LevelCount} levels completed.";
            thanks.text = "Thanks for playing.";
            primaryLabel.text = "PLAY AGAIN";
        }

        IsShown = true;
        screen.SetActive(true);
        screen.transform.SetAsLastSibling();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnPrimary()
    {
        if (NextWorld is int next) LevelManager.LoadLevel(GameWorlds.All[next].BuildIndex(0));
        else LevelManager.LoadLevel(0);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
