using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static HudUI;

// Shows the level title, the extras counter (as text and icons) and the hint, wires up the reset level
// button, shows a cold meter while the player is chilled, and big messages like "YOU FROZE SOLID".
public class LevelHUD : MonoBehaviour
{
    public Text titleText;
    public Text extrasText;
    public Text hintText;
    public Button resetButton;

    public RectTransform extrasIconRoot;
    public Color iconAvailable = new Color(0.35f, 0.65f, 1f);
    public Color iconUsed = new Color(1f, 1f, 1f, 0.18f);

    readonly List<Image> icons = new List<Image>();
    GameObject coldMeter;
    RectTransform coldFill;
    Text message;
    Text messageDetail;
    Frost playerFrost;

    void Awake()
    {
        // Every HUD gets the level menu and win screen, so all levels have them without editing the prefab or scenes.
        if (GetComponent<LevelMenu>() == null) gameObject.AddComponent<LevelMenu>();
        if (GetComponent<WinScreen>() == null) gameObject.AddComponent<WinScreen>();
    }

    void Start()
    {
        var level = LevelManager.Instance;
        if (resetButton != null)
            resetButton.onClick.AddListener(() => LevelManager.Instance?.ResetLevel());
        BuildColdMeter();
        BuildMessage();
        if (level == null) return;

        if (hintText != null) hintText.text = level.hint;
        if (titleText != null) titleText.text = level.levelTitle;
        if (level.player != null) playerFrost = level.player.GetComponent<Frost>();

        if (extrasIconRoot != null)
        {
            for (int i = 0; i < level.MaxExtras; i++)
            {
                var icon = new GameObject($"Extra Icon {i + 1}", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(extrasIconRoot, false);
                icon.GetComponent<RectTransform>().sizeDelta = new Vector2(28f, 28f);
                icons.Add(icon.GetComponent<Image>());
            }
        }
    }

    void Update()
    {
        var level = LevelManager.Instance;
        if (level == null) return;

        // Icons show how many extras are still available.
        int remaining = level.MaxExtras - level.CurrentExtra;
        for (int i = 0; i < icons.Count; i++)
            icons[i].color = i < remaining ? iconAvailable : iconUsed;

        // Par: the fewest extras this level can be done with, for three stars.
        if (extrasText != null)
            extrasText.text = $"EXTRAS  {level.CurrentExtra} / {level.MaxExtras}     USED {level.ExtrasUsed}  ·  PAR {level.MinimumExtras()}";

        float cold = playerFrost != null ? playerFrost.Amount : 0f;
        coldMeter.SetActive(cold > 0.001f);
        coldFill.anchorMax = new Vector2(cold, 1f);
    }

    public void ShowMessage(string headline, string detail)
    {
        message.text = headline;
        messageDetail.text = detail;
        message.gameObject.SetActive(true);
        messageDetail.gameObject.SetActive(true);
    }

    // Shown while the elevator carries the player away: the stars earned this time.
    public void ShowLevelComplete(int stars, int used, int minimum)
    {
        ShowMessage("LEVEL COMPLETE", used <= minimum
            ? $"Used {used} extra{(used == 1 ? "" : "s")}: perfect!"
            : $"Used {used} extras  ·  {minimum} is possible");
        message.color = StarEarned;
        var row = CreateStars("Level Stars", transform, stars, 72f);
        Place(row, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(400f, 80f));
    }

    // A "COLD" bar under the level info, filling up as the player freezes.
    void BuildColdMeter()
    {
        coldMeter = new GameObject("Cold Meter", typeof(RectTransform), typeof(Image));
        coldMeter.transform.SetParent(transform, false);
        coldMeter.GetComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 0.7f);
        Place(coldMeter.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(30f, -186f), new Vector2(440f, 34f));

        var label = CreateText("Label", coldMeter.transform, "COLD", 20, FontStyle.Bold, TextAnchor.MiddleLeft);
        Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(80f, 30f));

        var track = new GameObject("Track", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        track.SetParent(coldMeter.transform, false);
        track.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
        Place(track, new Vector2(0f, 0.5f), new Vector2(90f, 0f), new Vector2(336f, 16f));

        coldFill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        coldFill.SetParent(track, false);
        coldFill.GetComponent<Image>().color = new Color(0.6f, 0.85f, 1f);
        coldFill.anchorMin = Vector2.zero;
        coldFill.anchorMax = new Vector2(0f, 1f);
        coldFill.offsetMin = coldFill.offsetMax = Vector2.zero;

        coldMeter.SetActive(false);
    }

    void BuildMessage()
    {
        message = CreateText("Message", transform, "", 72, FontStyle.Bold, TextAnchor.MiddleCenter);
        message.color = new Color(0.85f, 0.95f, 1f);
        Place(message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 100f));
        messageDetail = CreateText("Message Detail", transform, "", 30, FontStyle.Normal, TextAnchor.MiddleCenter);
        Place(messageDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1000f, 50f));
        message.gameObject.SetActive(false);
        messageDetail.gameObject.SetActive(false);
    }
}
