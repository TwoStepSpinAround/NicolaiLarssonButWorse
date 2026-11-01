using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shows the level title, the extras counter (as text and icons) and the hint,
// and wires up the reset level button.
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

    void Start()
    {
        var level = LevelManager.Instance;
        if (resetButton != null)
            resetButton.onClick.AddListener(() => LevelManager.Instance?.ResetLevel());
        if (level == null) return;

        if (hintText != null) hintText.text = level.hint;
        if (titleText != null) titleText.text = level.levelTitle;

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

        if (extrasText != null)
            extrasText.text = $"EXTRAS  {level.CurrentExtra} / {level.MaxExtras}";
    }
}
