using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to the Table GameObject.
/// Draws a permanent flat XZ grid on the table surface using LineRenderers.
/// All lines are children of this object in local space, so the grid moves/
/// rotates with the table automatically.
/// </summary>
public class TableGridRenderer : MonoBehaviour
{
    [Header("Grid Settings")]
    [Tooltip("Should match the gridSize set on InteractionManager.")]
    public float gridSize = 1f;

    [Tooltip("Number of cells in each direction along X.")]
    public int cellCountX = 4;

    [Tooltip("Number of cells in each direction along Z.")]
    public int cellCountZ = 4;

    [Tooltip("Y offset above the table's local origin (put it just above the surface).")]
    public float surfaceOffsetY = 0.01f;

    [Header("Visual")]
    public Color gridColour  = new Color(0.4f, 0.8f, 1f,  0.55f);
    public Color edgeColour  = new Color(0.4f, 0.8f, 1f,  0.9f);
    public float lineWidth   = 0.004f;
    public float edgeWidth   = 0.007f;

    private readonly List<GameObject> _lineObjects = new();

    // ── lifecycle ─────────────────────────────────────────────────────────────

    void Start() => BuildGrid();

    void OnValidate()
    {
        // Rebuild in the Editor whenever an Inspector value changes.
        RebuildGrid();
    }

    /// <summary>Clears and rebuilds the table grid at runtime when properties change.</summary>
    public void RebuildGrid()
    {
        ClearGrid();
        BuildGrid();
    }

    void OnDestroy() => ClearGrid();

    // ── grid construction ──────────────────────────────────────────────────────

    void BuildGrid()
    {
        float halfX = cellCountX * gridSize * 0.5f;
        float halfZ = cellCountZ * gridSize * 0.5f;
        float y     = surfaceOffsetY;

        // Lines running along X (one per Z step)
        for (int i = 0; i <= cellCountZ; i++)
        {
            float z    = -halfZ + i * gridSize;
            bool  edge = (i == 0 || i == cellCountZ);
            AddLine(
                new Vector3(-halfX, y, z),
                new Vector3( halfX, y, z),
                edge ? edgeColour : gridColour,
                edge ? edgeWidth  : lineWidth);
        }

        // Lines running along Z (one per X step)
        for (int i = 0; i <= cellCountX; i++)
        {
            float x    = -halfX + i * gridSize;
            bool  edge = (i == 0 || i == cellCountX);
            AddLine(
                new Vector3(x, y, -halfZ),
                new Vector3(x, y,  halfZ),
                edge ? edgeColour : gridColour,
                edge ? edgeWidth  : lineWidth);
        }
    }

    void ClearGrid()
    {
        foreach (var go in _lineObjects)
            if (go != null) DestroyImmediate(go);
        _lineObjects.Clear();
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    void AddLine(Vector3 start, Vector3 end, Color color, float width)
    {
        var go = new GameObject("GridLine");
        go.transform.SetParent(transform, false);   // local space — grid follows table

        var lr               = go.AddComponent<LineRenderer>();
        lr.material          = LineMaterial(color);
        lr.startColor        = lr.endColor = color;
        lr.startWidth        = lr.endWidth = width;
        lr.positionCount     = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.useWorldSpace          = false;           // positions are in local space
        lr.shadowCastingMode      = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows         = false;
        lr.generateLightingData   = false;

        _lineObjects.Add(go);
    }

    static Material LineMaterial(Color color)
    {
        Shader s = Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("HDRP/Unlit");

        var mat   = new Material(s != null ? s : Shader.Find("Hidden/InternalErrorShader"));
        mat.color = color;

        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite",   0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        return mat;
    }
}
