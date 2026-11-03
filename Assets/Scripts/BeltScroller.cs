using UnityEngine;

// Scrolls a surface's texture so it looks like a moving belt (e.g. a ski lift).
[RequireComponent(typeof(Renderer))]
public class BeltScroller : MonoBehaviour
{
    // Texture repeats per second, in the surface's UV directions.
    public Vector2 speed = new Vector2(0f, 0.25f);

    Renderer rend;
    MaterialPropertyBlock block;
    Vector2 offset;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
    }

    void Update()
    {
        offset += speed * Time.deltaTime;
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);
        rend.GetPropertyBlock(block);
        block.SetVector("_BaseMap_ST", new Vector4(1f, 1f, offset.x, offset.y));
        rend.SetPropertyBlock(block);
    }
}
