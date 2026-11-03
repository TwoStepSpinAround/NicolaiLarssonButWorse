using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static HudUI;

// The level menu: a Menu button next to Reset Level (or Esc) opens it. A world switcher at the top flips
// between worlds (see GameWorlds); below it are that world's levels, which ones are completed, and any
// unlocked level can be replayed. The game is paused while it's open.
// The UI is built in code on the HUD canvas, so every level gets it without editing the scenes.
[RequireComponent(typeof(LevelHUD))]
public class LevelMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    public int levelsPerPage = 5;
    // Seconds the Reset Progress button waits for a second click, and how long Undo stays available.
    public float confirmTime = 3f;
    public float undoTime = 8f;

    static readonly Color CompletedColor = new Color(0.25f, 0.75f, 0.4f);
    static readonly Color UnlockedColor = new Color(0.3f, 0.55f, 0.95f);
    static readonly Color LockedColor = new Color(0.25f, 0.26f, 0.3f);
    static readonly Color DangerColor = new Color(0.85f, 0.25f, 0.2f);
    static readonly Color UndoColor = new Color(0.9f, 0.6f, 0.15f);

    GameObject screen;
    Image worldBanner;
    Text worldNumberText;
    Text worldNameText;
    Button previousWorld;
    Button nextWorld;
    Text progressText;
    Text pageText;
    RectTransform grid;
    Button previousPage;
    Button nextPage;
    Button resetButton;
    Text resetLabel;
    int world;
    int page;

    // Reset Progress safety: first click arms it, a second click within confirmTime resets,
    // and the previous progress can be restored within undoTime.
    float confirmUntil = -1f;
    float undoUntil = -1f;
    int progressBeforeReset;

    GameWorlds.World ShownWorld => GameWorlds.All[world];
    int PageCount => Mathf.Max(1, Mathf.CeilToInt(ShownWorld.LevelCount / (float)levelsPerPage));

    void Start()
    {
        BuildMenuButton();
        BuildScreen();
        SetOpen(false);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) SetOpen(!IsOpen);
        if (IsOpen) UpdateResetButton();
    }

    void OnDestroy()
    {
        if (IsOpen) Time.timeScale = 1f;
        IsOpen = false;
    }

    public void SetOpen(bool open)
    {
        IsOpen = open;
        screen.SetActive(open);

        // The win screen stays paused, with the cursor, underneath the menu.
        bool paused = open || WinScreen.IsShown;
        Time.timeScale = paused ? 0f : 1f;
        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;

        if (open)
        {
            // Above everything else, including the win screen.
            screen.transform.SetAsLastSibling();
            // Open on the world and page of the current level.
            GameWorlds.Locate(SceneManager.GetActiveScene().buildIndex, out world, out int level);
            page = level / levelsPerPage;
            confirmUntil = -1f;
            Refresh();
        }
    }

    // Opens the menu showing a particular world, e.g. from the world-complete screen.
    public void OpenAtWorld(int worldIndex)
    {
        SetOpen(true);
        world = Mathf.Clamp(worldIndex, 0, GameWorlds.All.Length - 1);
        page = 0;
        Refresh();
    }

    void BuildMenuButton()
    {
        // Same style as the Reset Level button, placed just to its left.
        var reset = GetComponent<LevelHUD>().resetButton;
        var resetRect = reset != null ? reset.GetComponent<RectTransform>() : null;
        Vector2 size = new Vector2(200f, 64f);
        Vector2 position = resetRect != null
            ? resetRect.anchoredPosition - new Vector2(resetRect.sizeDelta.x + 16f, 0f)
            : new Vector2(-290f, -30f);
        Color color = reset != null ? reset.GetComponent<Image>().color : PanelColor;

        var button = CreateButton("Menu Button", transform, "MENU  [Esc]", 24, color);
        Place(button.GetComponent<RectTransform>(), new Vector2(1f, 1f), position, size);
        button.onClick.AddListener(() => SetOpen(true));
    }

    void BuildScreen()
    {
        var panel = CreateScreen("Level Menu", transform, new Vector2(1040f, 780f), out screen);

        // World switcher: a banner in the world's colour with arrows on either side.
        var banner = new GameObject("World Banner", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        banner.SetParent(panel, false);
        Place(banner, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(992f, 120f));
        worldBanner = banner.GetComponent<Image>();

        worldNumberText = CreateText("World Number", banner, "", 22, FontStyle.Bold, TextAnchor.UpperCenter);
        worldNumberText.color = new Color(1f, 1f, 1f, 0.85f);
        Place(worldNumberText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(600f, 30f));
        worldNameText = CreateText("World Name", banner, "", 48, FontStyle.Bold, TextAnchor.UpperCenter);
        Place(worldNameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(700f, 60f));

        previousWorld = CreateButton("Previous World", banner, "<", 44, new Color(0f, 0f, 0f, 0.3f));
        Place(previousWorld.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(90f, 90f));
        previousWorld.onClick.AddListener(() => ChangeWorld(-1));
        nextWorld = CreateButton("Next World", banner, ">", 44, new Color(0f, 0f, 0f, 0.3f));
        Place(nextWorld.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(90f, 90f));
        nextWorld.onClick.AddListener(() => ChangeWorld(1));

        progressText = CreateText("Progress", panel, "", 24, FontStyle.Normal, TextAnchor.UpperCenter);
        progressText.color = new Color(1f, 1f, 1f, 0.8f);
        Place(progressText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(900f, 34f));

        grid = new GameObject("Levels", typeof(RectTransform), typeof(GridLayoutGroup)).GetComponent<RectTransform>();
        grid.SetParent(panel, false);
        Place(grid, new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(980f, 360f));
        var layout = grid.GetComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(300f, 160f);
        layout.spacing = new Vector2(20f, 20f);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 3;

        // Page controls, for worlds with more levels than fit on one page.
        previousPage = CreateButton("Previous Page", panel, "<  PREV", 22, LockedColor);
        Place(previousPage.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-260f, 116f), new Vector2(180f, 52f));
        previousPage.onClick.AddListener(() => ChangePage(-1));
        nextPage = CreateButton("Next Page", panel, "NEXT  >", 22, LockedColor);
        Place(nextPage.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(260f, 116f), new Vector2(180f, 52f));
        nextPage.onClick.AddListener(() => ChangePage(1));
        pageText = CreateText("Page", panel, "", 22, FontStyle.Normal, TextAnchor.MiddleCenter);
        Place(pageText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 116f), new Vector2(300f, 52f));

        var resume = CreateButton("Resume", panel, "RESUME", 26, UnlockedColor);
        Place(resume.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-140f, 30f), new Vector2(260f, 64f));
        resume.onClick.AddListener(() => SetOpen(false));

        resetButton = CreateButton("Reset Progress", panel, "RESET PROGRESS", 20, LockedColor);
        Place(resetButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(140f, 30f), new Vector2(260f, 64f));
        resetLabel = resetButton.GetComponentInChildren<Text>();
        resetButton.onClick.AddListener(OnResetClicked);
    }

    void ChangeWorld(int delta)
    {
        world = Mathf.Clamp(world + delta, 0, GameWorlds.All.Length - 1);
        page = 0;
        Refresh();
    }

    void ChangePage(int delta)
    {
        page = Mathf.Clamp(page + delta, 0, PageCount - 1);
        Refresh();
    }

    void OnResetClicked()
    {
        float now = Time.unscaledTime;
        if (now < undoUntil)
        {
            // Undo: put the progress back exactly as it was.
            LevelProgress.RestoreProgress(progressBeforeReset);
            undoUntil = -1f;
        }
        else if (now < confirmUntil)
        {
            progressBeforeReset = LevelProgress.ResetProgress();
            confirmUntil = -1f;
            undoUntil = now + undoTime;
        }
        else
        {
            // First click only arms the button.
            confirmUntil = now + confirmTime;
        }
        UpdateResetButton();
        Refresh();
    }

    void UpdateResetButton()
    {
        float now = Time.unscaledTime;
        if (now < undoUntil)
        {
            resetLabel.text = $"UNDO RESET  ({Mathf.CeilToInt(undoUntil - now)})";
            resetButton.image.color = UndoColor;
        }
        else if (now < confirmUntil)
        {
            resetLabel.text = "CLICK AGAIN TO RESET";
            resetButton.image.color = DangerColor;
        }
        else
        {
            resetLabel.text = "RESET PROGRESS";
            resetButton.image.color = LockedColor;
        }
    }

    // Redraws the world banner and the level cards for the current world and page from the saved progress.
    void Refresh()
    {
        var shown = ShownWorld;
        bool worldOpen = GameWorlds.IsUnlocked(world);
        page = Mathf.Clamp(page, 0, PageCount - 1);

        worldBanner.color = worldOpen ? shown.color : LockedColor;
        worldNumberText.text = $"WORLD {world + 1} OF {GameWorlds.All.Length}";
        worldNameText.text = shown.name.ToUpperInvariant();
        previousWorld.interactable = world > 0;
        nextWorld.interactable = world < GameWorlds.All.Length - 1;

        progressText.text = worldOpen
            ? $"Completed {GameWorlds.CompletedIn(world)} of {shown.LevelCount} levels   ·   Stars {GameWorlds.StarsIn(world)} / {shown.LevelCount * 3}"
            : world > 0 ? $"LOCKED  ·  Finish {GameWorlds.All[world - 1].name} to unlock this world" : "LOCKED";

        bool paged = PageCount > 1;
        previousPage.gameObject.SetActive(paged);
        nextPage.gameObject.SetActive(paged);
        pageText.gameObject.SetActive(paged);
        pageText.text = $"PAGE {page + 1} / {PageCount}";
        previousPage.interactable = page > 0;
        nextPage.interactable = page < PageCount - 1;

        foreach (Transform child in grid) Destroy(child.gameObject);

        int current = SceneManager.GetActiveScene().buildIndex;
        int first = page * levelsPerPage;
        int last = Mathf.Min(shown.LevelCount, first + levelsPerPage);
        for (int i = first; i < last; i++)
        {
            int buildIndex = shown.BuildIndex(i);
            bool exists = buildIndex >= 0;
            bool completed = exists && LevelProgress.IsCompleted(buildIndex);
            bool unlocked = exists && LevelProgress.IsUnlocked(buildIndex);
            Color color = completed ? CompletedColor : unlocked ? UnlockedColor : LockedColor;
            string status = !exists ? "COMING SOON" : completed ? "COMPLETED" : unlocked ? "PLAY" : "LOCKED";
            if (buildIndex == current) status += "  ·  YOU ARE HERE";

            var card = CreateButton($"Level {i + 1}", grid, "", 0, color);
            card.interactable = unlocked;
            card.onClick.AddListener(() => LevelManager.LoadLevel(buildIndex));

            var number = CreateText("Number", card.transform, $"LEVEL {i + 1}", 34, FontStyle.Bold, TextAnchor.UpperCenter);
            Place(number.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(280f, 44f));
            var levelName = CreateText("Name", card.transform, shown.LevelName(i).ToUpperInvariant(), 22, FontStyle.Normal, TextAnchor.UpperCenter);
            Place(levelName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(280f, 30f));
            var state = CreateText("Status", card.transform, status, 18, FontStyle.Bold, TextAnchor.LowerCenter);
            state.color = new Color(1f, 1f, 1f, unlocked ? 0.9f : 0.5f);
            Place(state.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(280f, 26f));

            // Best stars for completed levels.
            if (completed)
            {
                var stars = CreateStars("Stars", card.transform, LevelProgress.GetStars(shown.scenes[i]), 26f);
                Place(stars, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(280f, 30f));
            }
        }
    }
}
