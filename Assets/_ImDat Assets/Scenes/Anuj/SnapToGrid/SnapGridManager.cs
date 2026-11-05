using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Controls snap-to-grid behaviour for all XRGrabInteractables in the scene.
/// - Toggles snapping on/off
/// - Controls grid size and cell radius
/// - Manages the per-object MovementGridVisualiser components
/// - Snaps each object to the nearest grid point when released
///
/// Wire UI toggles / sliders to SetSnapEnabled and SetGridSize.
/// </summary>
public class SnapGridManager : MonoBehaviour
{
    public static SnapGridManager Instance { get; private set; }
    public static float CurrentGridSize => Instance != null ? Instance.gridSize : 0.10f;
    public static bool GlobalSnapEnabled => Instance == null || Instance.snapEnabled;

    [SerializeField] private bool _snapEnabled = true;
    public bool snapEnabled
    {
        get => _snapEnabled;
        set { _snapEnabled = value; ApplySnapToggle(); }
    }
    public float gridSize = 0.10f;

    [Tooltip("Fixed size of each wireframe snap cube (representing vector bases and operations). The padding/gap between cubes changes with gridSize.")]
    [Range(0.02f, 0.2f)]
    public float cubeSize = 0.05f;

    public int gridCellRadius = 4;
    public TableGridRenderer tableGrid;

    private readonly List<MovementGridVisualiser> _visualisers = new();
    private LevelManager _levelManager;

    void Awake()
    {
        if (Instance == null) Instance = this;

        // Enforce the 0.02 - 0.2 range (default 0.05m) if an outdated/uninitialized serialized value is present
        if (cubeSize > 0.2f || cubeSize < 0.02f)
            cubeSize = 0.05f;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        if (Instance == null) Instance = this;

        if (cubeSize > 0.2f || cubeSize < 0.02f)
            cubeSize = 0.05f;

        _levelManager = FindFirstObjectByType<LevelManager>();

        XRGrabInteractable[] all = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var interactable in all)
            RegisterInteractable(interactable);

        ApplySnapToggle();
        Debug.Log($"[SnapGridManager] Registered {_visualisers.Count} snappable interactable(s). Snap={_snapEnabled}, GridSize={gridSize}, CubeSize={cubeSize}");
    }

    void OnValidate()
    {
        cubeSize = Mathf.Clamp(cubeSize, 0.02f, 0.2f);
        ApplySnapToggle();
        foreach (var vis in _visualisers)
        {
            if (vis != null)
            {
                vis.gridSize   = gridSize;
                vis.cubeSize   = cubeSize;
                vis.cellRadius = gridCellRadius;
            }
        }
    }

    /// <summary>Wire to a UI Toggle's OnValueChanged event.</summary>
    public void SetSnapEnabled(bool value) => snapEnabled = value;

    /// <summary>Wire to an XR Slider's OnValueChanged event.</summary>
    public void SetGridSize(float value)
    {
        gridSize = Mathf.Max(0.01f, value);
        if (tableGrid != null)
        {
            tableGrid.gridSize = gridSize;
            tableGrid.RebuildGrid();
        }
        foreach (var vis in _visualisers)
            if (vis != null) vis.gridSize = gridSize;
        Debug.Log($"[SnapGridManager] Grid size → {gridSize}");
    }

    /// <summary>Wire to an XR Slider's OnValueChanged event to change cube size.</summary>
    public void SetCubeSize(float value)
    {
        cubeSize = Mathf.Clamp(value, 0.02f, 0.2f);
        foreach (var vis in _visualisers)
        {
            if (vis != null)
                vis.cubeSize = cubeSize;
        }
        Debug.Log($"[SnapGridManager] Cube size → {cubeSize}");
    }

    /// <summary>
    /// Checks whether an interactable is eligible for grid snapping.
    /// Excludes vector heads/targets so value manipulation is never snapped.
    /// </summary>
    public static bool IsSnappableInteractable(XRGrabInteractable interactable)
    {
        if (interactable == null) return false;

        string n = interactable.gameObject.name;
        // Strictly exclude vector head / target / line interactables
        if (n.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Target", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Line", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        return true;
    }

    /// <summary>Call this for XRGrabInteractables spawned at runtime (e.g. clones).</summary>
    public void RegisterInteractable(XRGrabInteractable interactable)
    {
        if (interactable == null) return;
        if (!IsSnappableInteractable(interactable)) return;

        interactable.selectExited.RemoveListener(OnDeselected);
        interactable.selectExited.AddListener(OnDeselected);

        // Attach MovementGridVisualiser if not present
        var vis = interactable.GetComponent<MovementGridVisualiser>()
               ?? interactable.gameObject.AddComponent<MovementGridVisualiser>();
        vis.gridSize   = gridSize;
        vis.cubeSize   = cubeSize;
        vis.cellRadius = gridCellRadius;
        vis.enabled    = _snapEnabled && VectorContextDisplay.IsSnapEnabledForGameObject(interactable.gameObject);
        if (!_visualisers.Contains(vis)) _visualisers.Add(vis);

        // Attach and link live GridSnapGrabTransformer
        var transformer = interactable.GetComponent<GridSnapGrabTransformer>()
                       ?? interactable.gameObject.AddComponent<GridSnapGrabTransformer>();
        interactable.AddSingleGrabTransformer(transformer);
        interactable.AddMultipleGrabTransformer(transformer);
    }

    void ApplySnapToggle()
    {
        if (tableGrid != null) tableGrid.enabled = _snapEnabled;
        foreach (var vis in _visualisers)
        {
            if (vis != null)
                vis.enabled = _snapEnabled && VectorContextDisplay.IsSnapEnabledForGameObject(vis.gameObject);
        }
    }

    void OnDeselected(SelectExitEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable)
            StartCoroutine(SnapOnRelease(interactable.transform));
    }

    IEnumerator SnapOnRelease(Transform t)
    {
        yield return null;   // release object

        if (t == null) yield break;
        if (!_snapEnabled || gridSize <= 0.0001f) yield break;

        // Check if per-object snap was disabled in Context UI
        if (!VectorContextDisplay.IsSnapEnabledForGameObject(t.gameObject))
            yield break;

        // If BaseVectorGridSnap is present on this object or parent, let it handle snapping with its dedicated grid
        if (t.GetComponent<BaseVectorGridSnap>() != null || t.GetComponentInParent<BaseVectorGridSnap>() != null)
            yield break;

        Vector3 snapPos;
        if (t.parent != null)
        {
            Vector3 localPos = t.localPosition;
            localPos.x = Mathf.Round(localPos.x / gridSize) * gridSize;
            localPos.y = Mathf.Round(localPos.y / gridSize) * gridSize;
            localPos.z = Mathf.Round(localPos.z / gridSize) * gridSize;
            t.localPosition = localPos;
            snapPos = localPos;
        }
        else
        {
            Vector3 worldPos = t.position;
            worldPos.x = Mathf.Round(worldPos.x / gridSize) * gridSize;
            worldPos.y = Mathf.Round(worldPos.y / gridSize) * gridSize;
            worldPos.z = Mathf.Round(worldPos.z / gridSize) * gridSize;
            t.position = worldPos;
            snapPos = worldPos;
        }

        if (t.localRotation != Quaternion.identity)
            t.localRotation = Quaternion.identity;

        Debug.Log($"[SnapGridManager] Snapped '{t.name}' → {snapPos}");

        _levelManager?.CheckWin(t);
    }
}

