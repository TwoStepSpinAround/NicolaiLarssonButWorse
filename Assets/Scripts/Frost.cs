using UnityEngine;

// How cold a box is. Freezing mist (FreezeZone) chills it, and it thaws slowly away from the mist or
// quickly by a fire (HeatZone). The box turns icy white as it chills. When it's fully frozen:
// the player (or a reflection) is stuck and has to restart; an extra becomes a solid block of ice.
[DisallowMultipleComponent]
public class Frost : MonoBehaviour
{
    // Seconds in freezing mist before freezing solid, and seconds to thaw completely outside it.
    public float freezeTime = 4f;
    public float thawTime = 4f;
    public Color frozenTint = new Color(0.8f, 0.92f, 1f);

    public float Amount { get; private set; }
    public bool Frozen { get; private set; }

    float lastChilled = -1f;
    float lastWarmed = -1f;
    float shownAmount = -1f;
    Renderer rend;
    MaterialPropertyBlock tint;

    void Awake()
    {
        rend = GetComponent<Renderer>();
    }

    // Called every physics step by freezing mist. A box has two colliders, so only count once per step.
    public void Chill()
    {
        if (Frozen || lastChilled == Time.fixedTime) return;
        lastChilled = Time.fixedTime;
        Amount = Mathf.Min(1f, Amount + Time.fixedDeltaTime / freezeTime);
        if (Amount >= 1f) Freeze();
    }

    // Called every physics step by a fire: thaws three times as fast as it freezes.
    public void Warm()
    {
        if (Frozen || lastWarmed == Time.fixedTime) return;
        lastWarmed = Time.fixedTime;
        Amount = Mathf.Max(0f, Amount - 3f * Time.fixedDeltaTime / freezeTime);
    }

    void FixedUpdate()
    {
        if (!Frozen && Time.fixedTime - lastChilled > 0.1f)
            Amount = Mathf.Max(0f, Amount - Time.fixedDeltaTime / thawTime);
    }

    void LateUpdate()
    {
        if (rend == null || Mathf.Abs(Amount - shownAmount) < 0.01f) return;
        shownAmount = Amount;

        var extra = GetComponent<Extra>();
        bool inverted = extra != null && extra.Inverted;
        Color baseColor = inverted ? extra.invertedTint : rend.sharedMaterial.GetColor("_BaseColor");

        tint ??= new MaterialPropertyBlock();
        rend.GetPropertyBlock(tint);
        if (Amount <= 0f && !inverted)
        {
            tint.Clear();
        }
        else
        {
            Color color = Color.Lerp(baseColor, frozenTint, Amount);
            color.a = baseColor.a;
            tint.SetColor("_BaseColor", color);
        }
        rend.SetPropertyBlock(tint);
    }

    void Freeze()
    {
        Frozen = true;
        Amount = 1f;
        LevelManager.Instance?.OnFrozen(this);
    }
}
