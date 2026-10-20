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
    [SerializeField] private bool _snapEnabled = true;
    public bool snapEnabled
    {
        get => _snapEnabled;
        set { _snapEnabled = value; ApplySnapToggle(); }
    }
    public float gridSize = 1f;

    [Tooltip("Fixed size of each wireframe snap cube (representing vector bases and operations). The padding/gap between cubes changes with gridSize.")]
    [Range(0.02f, 0.2f)]
    public float cubeSize = 0.05f;

    public int gridCellRadius = 4;
    public TableGridRenderer tableGrid;

    private readonly List<MovementGridVisualiser> _visualisers = new();
    private LevelManager _levelManager;

    void Awake()
    {
        // Enforce the 0.02 - 0.2 range (default 0.05m) if an outdated/uninitialized serialized value is present
        if (cubeSize > 0.2f || cubeSize < 0.02f)
            cubeSize = 0.05f;
    }

    void Start()
    {
        if (cubeSize > 0.2f || cubeSize < 0.02f)
            cubeSize = 0.05f;

        _levelManager = FindFirstObjectByType<LevelManager>();

        XRGrabInteractable[] all = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var interactable in all)
            RegisterInteractable(interactable);

        ApplySnapToggle();
        Debug.Log($"[SnapGridManager] Registered {all.Length} interactable(s). Snap={_snapEnabled}, GridSize={gridSize}, CubeSize={cubeSize}");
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

    /// <summary>Call this for XRGrabInteractables spawned at runtime (e.g. clones).</summary>
    public void RegisterInteractable(XRGrabInteractable interactable)
    {
        interactable.selectExited.AddListener(OnDeselected);

        var vis = interactable.GetComponent<MovementGridVisualiser>()
               ?? interactable.gameObject.AddComponent<MovementGridVisualiser>();
        vis.gridSize   = gridSize;
        vis.cubeSize   = cubeSize;
        vis.cellRadius = gridCellRadius;
        vis.enabled    = _snapEnabled;
        if (!_visualisers.Contains(vis)) _visualisers.Add(vis);
    }

    void ApplySnapToggle()
    {
        if (tableGrid != null) tableGrid.enabled = _snapEnabled;
        foreach (var vis in _visualisers)
            if (vis != null) vis.enabled = _snapEnabled;
    }

    void OnDeselected(SelectExitEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable)
            StartCoroutine(SnapOnRelease(interactable.transform));
    }

    IEnumerator SnapOnRelease(Transform t)
    {
        yield return null;   // release object

        if (!_snapEnabled || gridSize == 0f) yield break;

        Vector3 snapPos = t.localPosition;
        snapPos.x = Mathf.Round(snapPos.x / gridSize) * gridSize;
        snapPos.y = Mathf.Round(snapPos.y / gridSize) * gridSize;
        snapPos.z = Mathf.Round(snapPos.z / gridSize) * gridSize;

        t.localPosition = snapPos;
        if (t.localRotation != Quaternion.identity)
            t.localRotation = Quaternion.identity;

        Debug.Log($"[SnapGridManager] Snapped '{t.name}' → {snapPos}");

        _levelManager?.CheckWin(t);
    }
}
