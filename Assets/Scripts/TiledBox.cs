using UnityEngine;

// Replaces a cube's mesh with one whose UVs follow world size, so textures tile evenly
// on boxes of any scale instead of stretching.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class TiledBox : MonoBehaviour
{
    public float tileSize = 4f;

    Mesh mesh;
    Vector3 builtScale;
    float builtTileSize;

    // Face normal and the right/up directions seen when looking at that face from outside.
    static readonly (Vector3 n, Vector3 u, Vector3 v)[] Faces =
    {
        (Vector3.right, Vector3.forward, Vector3.up),
        (Vector3.left, Vector3.back, Vector3.up),
        (Vector3.forward, Vector3.left, Vector3.up),
        (Vector3.back, Vector3.right, Vector3.up),
        (Vector3.up, Vector3.right, Vector3.forward),
        (Vector3.down, Vector3.left, Vector3.forward),
    };

    void OnEnable()
    {
        Rebuild();
    }

    void Update()
    {
        if (!Application.isPlaying && (transform.lossyScale != builtScale || tileSize != builtTileSize))
            Rebuild();
    }

    void OnDestroy()
    {
        DestroyMesh();
    }

    void Rebuild()
    {
        DestroyMesh();

        mesh = BuildMesh(transform.lossyScale, tileSize);
        mesh.hideFlags = HideFlags.HideAndDontSave;
        GetComponent<MeshFilter>().sharedMesh = mesh;
        builtScale = transform.lossyScale;
        builtTileSize = tileSize;
    }

    // A unit cube whose UVs repeat every tileSize world units at the given scale.
    // Also used by the editor to bake fixed meshes for prefabs.
    public static Mesh BuildMesh(Vector3 scale, float tileSize)
    {
        float tile = Mathf.Max(0.01f, tileSize);
        var vertices = new Vector3[24];
        var normals = new Vector3[24];
        var uvs = new Vector2[24];
        var triangles = new int[36];

        for (int f = 0; f < Faces.Length; f++)
        {
            var (n, u, v) = Faces[f];
            float su = Mathf.Abs(Vector3.Dot(u, scale)) / tile;
            float sv = Mathf.Abs(Vector3.Dot(v, scale)) / tile;
            Vector3 c = n * 0.5f;
            int i = f * 4;

            vertices[i] = c - u * 0.5f - v * 0.5f;
            vertices[i + 1] = c + u * 0.5f - v * 0.5f;
            vertices[i + 2] = c + u * 0.5f + v * 0.5f;
            vertices[i + 3] = c - u * 0.5f + v * 0.5f;
            uvs[i] = new Vector2(0f, 0f);
            uvs[i + 1] = new Vector2(su, 0f);
            uvs[i + 2] = new Vector2(su, sv);
            uvs[i + 3] = new Vector2(0f, sv);
            for (int k = 0; k < 4; k++) normals[i + k] = n;

            int t = f * 6;
            triangles[t] = i; triangles[t + 1] = i + 3; triangles[t + 2] = i + 2;
            triangles[t + 3] = i; triangles[t + 4] = i + 2; triangles[t + 5] = i + 1;
        }

        var result = new Mesh { name = "TiledBox" };
        result.vertices = vertices;
        result.normals = normals;
        result.uv = uvs;
        result.triangles = triangles;
        result.RecalculateTangents();
        result.RecalculateBounds();
        return result;
    }

    void DestroyMesh()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
        mesh = null;
    }
}
