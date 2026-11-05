using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Auto-attached by SnapGridManager to every XRGrabInteractable.
///
/// V3 behaviour (active):
///   - Same as V2, but when the object moves beyond the marker radius,
///     the grid root jumps to recenter on the new snap position.
///   - The grid "pages" through space as the user drags further out.
///
/// V2 behaviour (archived below in #if false):
///   - On grab the grid anchors at the object's grab origin and STAYS THERE.
///   - Wireframe cubes sit at every nearby snap position (fixed in world space).
///   - The cube nearest to the object lights up yellow; all others dim grey.
///   - Grid never moves — highlight tracks the object.
///
/// V1 behaviour (archived below in #if false):
///   - Grid root slid to the nearest snap point every frame.
///   - Yellow cube was always the one at local (0,0,0) of the moving root.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class MovementGridVisualiser : MonoBehaviour
{
    [Header("Grid Dimensions")]
    public float gridSize   = 0.10f;

    [Tooltip("Fixed size of the wireframe snap cubes (representing vector bases and operations). The padding/gap between cubes changes as grid size changes.")]
    [Range(0.02f, 0.2f)]
    public float cubeSize   = 0.05f;

    public int   cellRadius = 4;   // cells in each direction for the reference grid lines
    public int markerRadius = 1;

    [Header("Visual Colours")]
    public Color xColour        = new Color(1f,    0.25f, 0.25f, 0.55f);  // red
    public Color yColour        = new Color(0.25f, 1f,    0.25f, 0.55f);  // green
    public Color zColour        = new Color(0.25f, 0.60f, 1f,    0.55f);  // blue
    public Color snapCubeColour = new Color(1f,    1f,    0.20f, 1f);      // bright yellow — active
    public Color dimCubeColour  = new Color(0.55f, 0.55f, 0.55f, 0.35f);  // grey — inactive

    [Header("Feedback")]
    public float holdShakeSpeed     = 4f;
    public float hapticAmplitude    = 0.25f;
    public float hapticDuration     = 0.08f;


    // private state
    private XRGrabInteractable _interactable;
    private GameObject         _gridRoot;
    private readonly List<LineRenderer> _lines = new();
    private float              _lastGridSize = -1f;
    private float              _lastCubeSize = -1f;

    // V2: per-cube line renderer lists, keyed by grid index (xi, yi, zi)
    private readonly Dictionary<(int, int, int), List<LineRenderer>> _cubeLines = new();
    // V2: last highlighted cell — used to skip redundant color updates
    private (int, int, int) _activeCell = (int.MaxValue, int.MaxValue, int.MaxValue);

    // Dynamic line widths proportioned to the cube size
    private float ActiveWidth => Mathf.Clamp(cubeSize * 0.07f, 0.002f, 0.008f);
    private float DimWidth    => Mathf.Clamp(cubeSize * 0.035f, 0.001f, 0.004f);

    void Awake()
    {
        if (cubeSize > 0.2f || cubeSize < 0.02f)
            cubeSize = 0.05f;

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

    public bool IsGridActive => _gridRoot != null;

    public bool IsSnapAllowed()
    {
        if (SnapGridManager.Instance != null && !SnapGridManager.Instance.snapEnabled)
            return false;
        return VectorContextDisplay.IsSnapEnabledForGameObject(gameObject);
    }

    void Update()
    {
        if (_gridRoot == null) return;

        if (!IsSnapAllowed())
        {
            DestroyGrid();
            return;
        }

        // If gridSize or cubeSize was modified while grabbed (e.g. via UI slider), rebuild grid
        if (!Mathf.Approximately(_lastGridSize, gridSize) || !Mathf.Approximately(_lastCubeSize, cubeSize))
        {
            RebuildGrid();
            return;
        }

        // V3: grid root stays fixed UNTIL the object leaves the marker radius,
        // then the grid recenters on the new snap position.
        Vector3 localPos = _gridRoot.transform.InverseTransformPoint(transform.position);

        int xi = Mathf.RoundToInt(localPos.x / gridSize);
        int yi = Mathf.RoundToInt(localPos.y / gridSize);
        int zi = Mathf.RoundToInt(localPos.z / gridSize);

        int mr = Mathf.Max(0, markerRadius);

        // If the object has moved beyond the snap cubes, recenter the grid
        if (Mathf.Abs(xi) > mr || Mathf.Abs(yi) > mr || Mathf.Abs(zi) > mr)
        {
            _gridRoot.transform.position = Snap(transform.position);
            _activeCell = (int.MaxValue, int.MaxValue, int.MaxValue);

            // Recalculate relative to the new grid root
            localPos = _gridRoot.transform.InverseTransformPoint(transform.position);
            xi = Mathf.RoundToInt(localPos.x / gridSize);
            yi = Mathf.RoundToInt(localPos.y / gridSize);
            zi = Mathf.RoundToInt(localPos.z / gridSize);
        }

        xi = Mathf.Clamp(xi, -mr, mr);
        yi = Mathf.Clamp(yi, -mr, mr);
        zi = Mathf.Clamp(zi, -mr, mr);

        var nearest = (xi, yi, zi);
        if (nearest == _activeCell) return;
        _activeCell = nearest;

        // Re-colour all cubes: light up the nearest, dim all others
        foreach (var kvp in _cubeLines)
        {
            bool  isActive = (kvp.Key == nearest);
            Color col      = isActive ? snapCubeColour : dimCubeColour;
            float width    = isActive ? ActiveWidth : DimWidth;

            foreach (var lr in kvp.Value)
            {
                lr.startColor = lr.endColor = col;
                lr.material.color = col;
                lr.startWidth = lr.endWidth = width;
            }
        }
    }

    void RebuildGrid()
    {
        if (_gridRoot == null) return;
        Vector3 curOrigin = _gridRoot.transform.position;
        DestroyGrid();
        BuildGridAt(curOrigin);
    }



    System.Collections.IEnumerator HoldFeedbackLoop(SelectEnterEventArgs grabArgs)
    {
        // Get the XR controller so we can send haptics
        UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor controller = null;
        if (grabArgs.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor xrInput)
            controller = xrInput;

        while (_gridRoot != null)
        {
            yield return null;   // one frame at a time (runs in Update order)
            if (_gridRoot == null) break;

            if (_cubeLines.Count > 0 && _cubeLines.TryGetValue(_activeCell, out var activeLRs))
            {
                // pulse 0→1→0 using sine, then remap to [ActiveWidth, ActiveWidth * 1.5f]
                float pulse      = (Mathf.Sin(Time.time * holdShakeSpeed * Mathf.PI) + 1f) * 0.5f;
                float lineWidth  = Mathf.Lerp(ActiveWidth, ActiveWidth * 1.5f, pulse);
                Color lineColour = Color.Lerp(snapCubeColour,
                                              new Color(1f, 1f, 1f, 1f), pulse * 0.4f);

                foreach (var lr in activeLRs)
                {
                    lr.startWidth  = lr.endWidth  = lineWidth;
                    lr.startColor  = lr.endColor  = lineColour;
                    lr.material.color              = lineColour;
                }
            }

            if (controller != null && hapticAmplitude > 0f)
            {
                controller.SendHapticImpulse(hapticAmplitude, hapticDuration);
            }
        }

        if (_cubeLines.TryGetValue(_activeCell, out var lrs))
        {
            foreach (var lr in lrs)
            {
                if (lr == null) continue;
                lr.startWidth = lr.endWidth = ActiveWidth;
                lr.startColor = lr.endColor = snapCubeColour;
                if (lr.material != null) lr.material.color = snapCubeColour;
            }
        }
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        if (!enabled) return;
        if (!IsSnapAllowed()) return;
        BuildGrid();
        StartCoroutine(HoldFeedbackLoop(args));
    }
    void OnRelease(SelectExitEventArgs _) => DestroyGrid();


    // grid construction 
    void BuildGrid()
    {
        if (_gridRoot != null) return;
        BuildGridAt(Snap(transform.position));
    }

    void BuildGridAt(Vector3 grabOrigin)
    {
        _lastGridSize = gridSize;
        _lastCubeSize = cubeSize;

        _gridRoot = new GameObject($"[Grid] {name}");
        _gridRoot.transform.position = grabOrigin;
        _gridRoot.transform.rotation = Quaternion.identity;

        _cubeLines.Clear();
        _activeCell = (int.MaxValue, int.MaxValue, int.MaxValue);

        float ext = cellRadius * gridSize;

        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float z    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(-ext, 0, z), new Vector3(ext, 0, z),
                    Fade(xColour, axis ? 0.9f : 0.45f), axis ? 0.007f : 0.003f);
        }
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float x    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(x, 0, -ext), new Vector3(x, 0, ext),
                    Fade(zColour, axis ? 0.9f : 0.45f), axis ? 0.007f : 0.003f);
        }

        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float y    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(-ext, y, 0), new Vector3(ext, y, 0),
                    Fade(xColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float x    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(x, -ext, 0), new Vector3(x, ext, 0),
                    Fade(yColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }

        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float y    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(0, y, -ext), new Vector3(0, y, ext),
                    Fade(zColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }
        for (int i = -cellRadius; i <= cellRadius; i++)
        {
            float z    = i * gridSize;
            bool  axis = (i == 0);
            AddLine(new Vector3(0, -ext, z), new Vector3(0, ext, z),
                    Fade(yColour, axis ? 0.9f : 0.28f), axis ? 0.007f : 0.002f);
        }

        BuildSnapCubes();
    }

    /// <summary>
    /// Places a wireframe cube at every grid point within markerRadius.
    /// The cubes stay a fixed size representing the vector bases and operations,
    /// meaning the gap/padding between them scales dynamically as gridSize increases or decreases.
    /// </summary>
    void BuildSnapCubes()
    {
        int   mr = Mathf.Max(0, markerRadius);
        // Fixed cube half-extent strictly representing the vector base / operation dimensions (~0.05m).
        // It does NOT change with gridSize — only the padding/gap between cubes changes.
        float effectiveSize = (cubeSize >= 0.02f && cubeSize <= 0.2f) ? cubeSize : 0.05f;
        float h  = effectiveSize * 0.5f;

        for (int xi = -mr; xi <= mr; xi++)
        for (int yi = -mr; yi <= mr; yi++)
        for (int zi = -mr; zi <= mr; zi++)
        {
            var key     = (xi, yi, zi);
            var cubeLRs = new List<LineRenderer>();
            Vector3 c   = new Vector3(xi, yi, zi) * gridSize;

            // 12 edges — all start dim; Update() will highlight the active cube
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h,-h,-h), c+new Vector3( h,-h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h,-h,-h), c+new Vector3( h,-h, h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h,-h, h), c+new Vector3(-h,-h, h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h,-h, h), c+new Vector3(-h,-h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h, h,-h), c+new Vector3( h, h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h, h,-h), c+new Vector3( h, h, h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h, h, h), c+new Vector3(-h, h, h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h, h, h), c+new Vector3(-h, h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h,-h,-h), c+new Vector3(-h, h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h,-h,-h), c+new Vector3( h, h,-h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3( h,-h, h), c+new Vector3( h, h, h)));
            cubeLRs.Add(AddCubeLine(c+new Vector3(-h,-h, h), c+new Vector3(-h, h, h)));

            _cubeLines[key] = cubeLRs;
        }
    }

    /// <summary>Adds a cube edge line (always starts dim; Update recolours it).</summary>
    LineRenderer AddCubeLine(Vector3 start, Vector3 end)
    {
        var go = new GameObject("CL");
        go.transform.SetParent(_gridRoot.transform, false);

        var lr           = go.AddComponent<LineRenderer>();
        lr.material      = LineMaterial(dimCubeColour);
        lr.startColor    = lr.endColor = dimCubeColour;
        lr.startWidth    = lr.endWidth = DimWidth;
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.useWorldSpace        = false;
        lr.shadowCastingMode    = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows       = false;
        lr.generateLightingData = false;

        _lines.Add(lr);
        return lr;
    }

    void AddLine(Vector3 start, Vector3 end, Color color, float width)
    {
        var go = new GameObject("L");
        go.transform.SetParent(_gridRoot.transform, false);

        var lr           = go.AddComponent<LineRenderer>();
        lr.material      = LineMaterial(color);
        lr.startColor    = lr.endColor = color;
        lr.startWidth    = lr.endWidth = width;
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
        Shader s = Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("HDRP/Unlit");

        var mat   = new Material(s != null ? s : Shader.Find("Hidden/InternalErrorShader"));
        mat.color = color;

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
        _cubeLines.Clear();
        _activeCell = (int.MaxValue, int.MaxValue, int.MaxValue);
    }

    /// <summary>
    /// Snaps a position to the nearest grid step in world space.
    /// </summary>
    public Vector3 Snap(Vector3 pos)
    {
        if (gridSize <= 0.0001f) return pos;
        return new Vector3(
            Mathf.Round(pos.x / gridSize) * gridSize,
            Mathf.Round(pos.y / gridSize) * gridSize,
            Mathf.Round(pos.z / gridSize) * gridSize);
    }

    /// <summary>
    /// Computes the exact world-space position of the wireframe snap cube (the visual "show position")
    /// that corresponds to the given world position.
    /// Perfectly mirrors the grid visualizer's active cell and recentering logic,
    /// guaranteeing the physical cube snaps exactly inside the yellow wireframe cube.
    /// </summary>
    public Vector3 GetSnapPositionFor(Vector3 worldPos)
    {
        if (_gridRoot == null || gridSize <= 0.0001f)
            return Snap(worldPos);

        Vector3 localPos = _gridRoot.transform.InverseTransformPoint(worldPos);
        int xi = Mathf.RoundToInt(localPos.x / gridSize);
        int yi = Mathf.RoundToInt(localPos.y / gridSize);
        int zi = Mathf.RoundToInt(localPos.z / gridSize);

        int mr = Mathf.Max(0, markerRadius);

        // If beyond marker radius, recenter root like in Update()
        if (Mathf.Abs(xi) > mr || Mathf.Abs(yi) > mr || Mathf.Abs(zi) > mr)
        {
            _gridRoot.transform.position = Snap(worldPos);
            _activeCell = (int.MaxValue, int.MaxValue, int.MaxValue);

            localPos = _gridRoot.transform.InverseTransformPoint(worldPos);
            xi = Mathf.RoundToInt(localPos.x / gridSize);
            yi = Mathf.RoundToInt(localPos.y / gridSize);
            zi = Mathf.RoundToInt(localPos.z / gridSize);
        }

        xi = Mathf.Clamp(xi, -mr, mr);
        yi = Mathf.Clamp(yi, -mr, mr);
        zi = Mathf.Clamp(zi, -mr, mr);

        return _gridRoot.transform.TransformPoint(new Vector3(xi, yi, zi) * gridSize);
    }

    static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
}


// ═══════════════════════════════════════════════════════════════════════════════
// V2 — ARCHIVED (grid root was completely fixed at grab origin, never moved)
// ═══════════════════════════════════════════════════════════════════════════════
// V3 improves on this by recentering the grid when the object leaves the
// marker radius, so the user always sees valid snap positions around them.
//
// V2 Update was identical to V3 but without the recenter check:
//   int mr = Mathf.Max(0, markerRadius);
//   xi = Mathf.Clamp(xi, -mr, mr);  // ← just clamped, never recentered
//   yi = Mathf.Clamp(yi, -mr, mr);
//   zi = Mathf.Clamp(zi, -mr, mr);

// ═══════════════════════════════════════════════════════════════════════════════
// V1 — ARCHIVED (grid root followed the nearest snap point each frame)
// ═══════════════════════════════════════════════════════════════════════════════
#if false

/*
    void Update_V1()
    {
        if (_gridRoot == null) return;

        // Slide the whole grid root to the nearest snap position every frame.
        // All children (lines + markers) are in local space, so only the root
        // needs to move — no rebuilding required.
        // This also means the marker at local (0,0,0) is always the current
        // snap target: it follows the "winning" grid point as the user moves.
        _gridRoot.transform.position = Snap(transform.position);
    }

    // In V1 BuildGrid(), the grid root was also snapped on construction:
    //   _gridRoot.transform.position = Snap(transform.position);
    // and moved in Update, so the (0,0,0) cube was always the active target.

    void BuildSnapCubes_V1()
    {
        int   mr = Mathf.Max(0, markerRadius);
        float h  = gridSize * 0.35f;

        for (int xi = -mr; xi <= mr; xi++)
        for (int yi = -mr; yi <= mr; yi++)
        for (int zi = -mr; zi <= mr; zi++)
        {
            bool  isTarget = (xi == 0 && yi == 0 && zi == 0);
            Color col      = isTarget ? snapCubeColour : dimCubeColour;
            float width    = isTarget ? 0.008f : 0.003f;

            Vector3 c = new Vector3(xi, yi, zi) * gridSize;

            AddLine(c+new Vector3(-h,-h,-h), c+new Vector3( h,-h,-h), col, width);
            AddLine(c+new Vector3( h,-h,-h), c+new Vector3( h,-h, h), col, width);
            AddLine(c+new Vector3( h,-h, h), c+new Vector3(-h,-h, h), col, width);
            AddLine(c+new Vector3(-h,-h, h), c+new Vector3(-h,-h,-h), col, width);
            AddLine(c+new Vector3(-h, h,-h), c+new Vector3( h, h,-h), col, width);
            AddLine(c+new Vector3( h, h,-h), c+new Vector3( h, h, h), col, width);
            AddLine(c+new Vector3( h, h, h), c+new Vector3(-h, h, h), col, width);
            AddLine(c+new Vector3(-h, h, h), c+new Vector3(-h, h,-h), col, width);
            AddLine(c+new Vector3(-h,-h,-h), c+new Vector3(-h, h,-h), col, width);
            AddLine(c+new Vector3( h,-h,-h), c+new Vector3( h, h,-h), col, width);
            AddLine(c+new Vector3( h,-h, h), c+new Vector3( h, h, h), col, width);
            AddLine(c+new Vector3(-h,-h, h), c+new Vector3(-h, h, h), col, width);
        }
    }
*/

#endif
