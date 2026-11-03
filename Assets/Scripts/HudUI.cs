using UnityEngine;
using UnityEngine.UI;

// Small helpers for building HUD screens (level menu, win screen) in code, all in the same style.
public static class HudUI
{
    public static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.1f, 0.92f);

    static Font font;
    public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    // A full-screen dimmed backdrop with a centered panel on it. Returns the panel.
    public static RectTransform CreateScreen(string name, Transform parent, Vector2 panelSize, out GameObject screen)
    {
        screen = new GameObject(name, typeof(RectTransform), typeof(Image));
        screen.transform.SetParent(parent, false);
        screen.transform.SetAsLastSibling();
        screen.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
        Stretch(screen.GetComponent<RectTransform>());

        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        panel.SetParent(screen.transform, false);
        panel.GetComponent<Image>().color = PanelColor;
        Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, panelSize);
        return panel;
    }

    public static Button CreateButton(string name, Transform parent, string label, int fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;

        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);
        button.colors = colors;

        if (!string.IsNullOrEmpty(label))
        {
            var text = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
        }
        return button;
    }

    public static Text CreateText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = Font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = content;
        text.raycastTarget = false;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public static readonly Color StarEarned = new Color(1f, 0.82f, 0.25f);
    public static readonly Color StarMissing = new Color(1f, 1f, 1f, 0.18f);

    // A five-pointed star, drawn once in code (the built-in font has no star character).
    static Sprite star;
    public static Sprite Star
    {
        get
        {
            if (star != null) return star;
            const int size = 64, samples = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? 0.48f : 0.2f;
                points[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius, 0.47f + Mathf.Sin(angle) * radius);
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Supersample the edge so it's smooth.
                    int inside = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                            if (InPolygon(new Vector2((x + (sx + 0.5f) / samples) / size, (y + (sy + 0.5f) / samples) / size), points)) inside++;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, inside / (float)(samples * samples)));
                }
            }
            tex.Apply();
            star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return star;
        }
    }

    static bool InPolygon(Vector2 p, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if ((polygon[i].y > p.y) != (polygon[j].y > p.y) &&
                p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                inside = !inside;
        }
        return inside;
    }

    // A centered row of three stars, the first `earned` of them gold.
    public static RectTransform CreateStars(string name, Transform parent, int earned, float starSize)
    {
        var row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
        row.SetParent(parent, false);
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = starSize * 0.2f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        for (int i = 0; i < 3; i++)
        {
            var image = new GameObject($"Star {i + 1}", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(row, false);
            image.sprite = Star;
            image.color = i < earned ? StarEarned : StarMissing;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(starSize, starSize);
        }
        return row;
    }

    // Any full-screen HUD screen that needs the cursor and pauses play.
    public static bool ScreenOpen => LevelMenu.IsOpen || WinScreen.IsShown;
}
