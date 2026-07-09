using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Auto-attached by InteractionManager to every XRGrabInteractable.
/// Shows a 3-axis grid (XZ, XY, YZ planes) while the object is held.
/// The grid root tracks the nearest snap position each frame so the
/// bright wireframe highlight always sits exactly on the target cell.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class MovementGridVisualiser : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Grid Settings")]
    public float gridSize  = 1f;
    public int   cellRadius = 4;          // cells in each direction per axis

    [Header("Axis Colours  (RGBA, keep alpha ≤ 0.6 for readability)")]
    public Color xColour    = new Color(1f,    0.25f, 0.25f, 0.55f);  // red
    public Color yColour    = new Color(0.25f, 1f,    0.25f, 0.55f);  // green
    public Color zColour    = new Color(0.25f, 0.60f, 1f,    0.55f);  // blue
    public Color snapColour = new Color(1f,    1f,    0.25f, 1f);     // yellow

    // ── private state ─────────────────────────────────────────────────────────
    private XRGrabInteractable _interactable;
    private GameObject         _gridRoot;
    private readonly List<LineRenderer> _lines = new();

    // ── lifecycle ─────────────────────────────────────────────────────────────
    void Awake()
    {
        _interactable = GetComponent<XRGrabInteractable>();
        _interactable.selectEntered.AddListener(OnGrab);
        _interactable.selectExited.AddListener(OnRelease);
    }

    void OnDestroy()
    {
        if (_interactable != null)
        {
            _interactable.selectEntered.RemoveListener(OnGrab);
            _interactable.selectExited.RemoveListener(OnRelease);
        }
        DestroyGrid();
    }

    void Update()
    {
        if (_gridRoot == null) return;

        // Slide the whole grid root to the nearest snap position every frame.
        // All line positions are defined in local space, so moving the root
        // is all that is needed — no line rebuilding required.
        _gridRoot.transform.position = Snap(transform.position);
    }

    // ── grab / release ────────────────────────────────────────────────────────
    void OnGrab(SelectEnterEventArgs _)   { if (enabled) BuildGrid(); }
    void OnRelease(SelectExitEventArgs _) => DestroyGrid();

    // ── grid construction ─────────────────────────────────────────────────────
    void BuildGrid()
    {
        if (_gridRoot != null) return;

        _gridRoot = new GameObject($"[Grid] {name}");
        _gridRoot.transform.position = Snap(transform.position);
        _gridRoot.transform.rotation = Quaternion.identity;   // always world-axis aligned

        float ext = cellRadius * gridSize;

        // ── XZ plane (horizontal) ────────────────────────────────────────────
        // Rows along X (varying Z)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float z = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(-ext, 0, z), new Vector3(ext, 0, z),
                    Fade(xColour, axis ? 0.9f : 0.45f), axis ? 0.007f : 0.003f);
        }
        // Columns along Z (varying X)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float x = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(x, 0, -ext), new Vector3(x, 0, ext),
                    Fade(zColour, axis ? 0.9f : 0.45f), axis ? 0.007f : 0.003f);
        }

        // ── XY plane (vertical front) ────────────────────────────────────────
        // Horizontal rows (varying Y)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float y = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(-ext, y, 0), new Vector3(ext, y, 0),
                    Fade(xColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }
        // Vertical columns (varying X)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float x = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(x, -ext, 0), new Vector3(x, ext, 0),
                    Fade(yColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }

        // ── YZ plane (vertical side) ─────────────────────────────────────────
        // Horizontal rows (varying Y)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float y = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(0, y, -ext), new Vector3(0, y, ext),
                    Fade(zColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }
        // Depth columns (varying Z)
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float z = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(0, -ext, z), new Vector3(0, ext, z),
                    Fade(yColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }

        // ── Snap-target wireframe cube ────────────────────────────────────────
        BuildSnapCube();
    }

    /// <summary>Draws a wireframe box at the snap origin (local zero of the grid root).</summary>
    void BuildSnapCube()
    {
        float h = gridSize * 0.5f;

        // Bottom face
        AddLine(new Vector3(-h,-h,-h), new Vector3( h,-h,-h), snapColour, 0.007f);
        AddLine(new Vector3( h,-h,-h), new Vector3( h,-h, h), snapColour, 0.007f);
        AddLine(new Vector3( h,-h, h), new Vector3(-h,-h, h), snapColour, 0.007f);
        AddLine(new Vector3(-h,-h, h), new Vector3(-h,-h,-h), snapColour, 0.007f);
        // Top face
        AddLine(new Vector3(-h, h,-h), new Vector3( h, h,-h), snapColour, 0.007f);
        AddLine(new Vector3( h, h,-h), new Vector3( h, h, h), snapColour, 0.007f);
        AddLine(new Vector3( h, h, h), new Vector3(-h, h, h), snapColour, 0.007f);
        AddLine(new Vector3(-h, h, h), new Vector3(-h, h,-h), snapColour, 0.007f);
        // Verticals
        AddLine(new Vector3(-h,-h,-h), new Vector3(-h, h,-h), snapColour, 0.007f);
        AddLine(new Vector3( h,-h,-h), new Vector3( h, h,-h), snapColour, 0.007f);
        AddLine(new Vector3( h,-h, h), new Vector3( h, h, h), snapColour, 0.007f);
        AddLine(new Vector3(-h,-h, h), new Vector3(-h, h, h), snapColour, 0.007f);
    }

    // ── helpers ───────────────────────────────────────────────────────────────
    void AddLine(Vector3 start, Vector3 end, Color color, float width)
    {
        var go = new GameObject("L");
        go.transform.SetParent(_gridRoot.transform, false);

        var lr         = go.AddComponent<LineRenderer>();
        lr.material    = LineMaterial(color);
        lr.startColor  = lr.endColor = color;
        lr.startWidth  = lr.endWidth = width;
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.useWorldSpace        = false;
        lr.shadowCastingMode    = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows       = false;
        lr.generateLightingData = false;

        _lines.Add(lr);
    }

    static Material LineMaterial(Color color)
    {
        // Try shaders in order; covers Built-in RP, URP, and HDRP projects.
        Shader s = Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("HDRP/Unlit");

        var mat   = new Material(s != null ? s : Shader.Find("Hidden/InternalErrorShader"));
        mat.color = color;

        // Enable alpha blending if the shader supports it
        mat.SetInt("_SrcBlend",  (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend",  (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite",    0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        return mat;
    }

    void DestroyGrid()
    {
        if (_gridRoot == null) return;
        Destroy(_gridRoot);
        _gridRoot = null;
        _lines.Clear();
    }

    Vector3 Snap(Vector3 pos)
    {
        if (gridSize == 0f) return pos;
        return new Vector3(
            Mathf.Round(pos.x / gridSize) * gridSize,
            Mathf.Round(pos.y / gridSize) * gridSize,
            Mathf.Round(pos.z / gridSize) * gridSize);
    }

    static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
}
