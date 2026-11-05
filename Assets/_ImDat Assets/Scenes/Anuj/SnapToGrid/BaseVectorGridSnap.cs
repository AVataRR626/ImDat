using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Simple Grid Snapping component dedicated to Base Vectors.
/// When enabled via the Base Vector context menu, snaps the vector's position
/// to grid increments and activates the visual MovementGridVisualiser UI.
/// By default, snapping is disabled (false).
/// </summary>
public class BaseVectorGridSnap : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Size of each grid cell step in meters.")]
    public float gridSize = 0.1f;

    [Tooltip("Whether grid snapping is active for this vector. Default is false (off).")]
    public bool isSnapEnabled = false;

    private Vector3WorldBase _vectorBase;
    private XRGrabInteractable _handleGrab;
    private MovementGridVisualiser _gridVisualiser;
    private GridSnapGrabTransformer _grabTransformer;

    void Awake()
    {
        _vectorBase = GetComponent<Vector3WorldBase>() ?? GetComponentInParent<Vector3WorldBase>();
    }

    void Start()
    {
        InitHandle();
        ApplySnapState();
    }

    void OnEnable()
    {
        InitHandle();
        ApplySnapState();
    }

    private void InitHandle()
    {
        if (_vectorBase == null)
            _vectorBase = GetComponent<Vector3WorldBase>() ?? GetComponentInParent<Vector3WorldBase>();

        if (_vectorBase != null && _vectorBase.myHandle != null)
        {
            _handleGrab = _vectorBase.myHandle.GetComponent<XRGrabInteractable>();
            if (_handleGrab != null)
            {
                _handleGrab.selectExited.RemoveListener(OnDeselected);
                _handleGrab.selectExited.AddListener(OnDeselected);

                // Ensure visual grid UI script is attached
                _gridVisualiser = _vectorBase.myHandle.GetComponent<MovementGridVisualiser>()
                               ?? _vectorBase.myHandle.AddComponent<MovementGridVisualiser>();

                // Ensure grab transformer is attached for live snapping while holding
                _grabTransformer = _vectorBase.myHandle.GetComponent<GridSnapGrabTransformer>()
                                ?? _vectorBase.myHandle.AddComponent<GridSnapGrabTransformer>();

                _grabTransformer.targetVectorBase = _vectorBase;
                _handleGrab.AddSingleGrabTransformer(_grabTransformer);
                _handleGrab.AddMultipleGrabTransformer(_grabTransformer);
            }
        }
    }

    public void SetSnap(bool enabled)
    {
        isSnapEnabled = enabled;
        ApplySnapState();
    }

    public void ToggleSnap()
    {
        SetSnap(!isSnapEnabled);
    }

    public void ApplySnapState()
    {
        if (_vectorBase == null || _vectorBase.myHandle == null)
            InitHandle();

        float effectiveGridSize = GetEffectiveGridSize();

        if (_gridVisualiser != null)
        {
            _gridVisualiser.gridSize = effectiveGridSize;
            _gridVisualiser.enabled = isSnapEnabled;
        }

        if (_grabTransformer != null)
        {
            _grabTransformer.snapPosition = isSnapEnabled;
        }

        // If enabled, snap to nearest grid point
        if (isSnapEnabled && _vectorBase != null && _vectorBase.myHandle != null)
        {
            SnapHandleToGrid(_vectorBase.myHandle.transform, effectiveGridSize);
        }
    }

    public float GetEffectiveGridSize()
    {
        if (gridSize > 0.001f)
            return gridSize;

        if (SnapGridManager.Instance != null && SnapGridManager.Instance.gridSize > 0.001f)
            return SnapGridManager.Instance.gridSize;

        return 0.1f;
    }

    private void OnDeselected(SelectExitEventArgs args)
    {
        if (!isSnapEnabled) return;
        if (_vectorBase != null && _vectorBase.myHandle != null)
        {
            SnapHandleToGrid(_vectorBase.myHandle.transform, GetEffectiveGridSize());
        }
    }

    public static void SnapHandleToGrid(Transform t, float size)
    {
        if (t == null || size <= 0.0001f) return;

        Vector3 worldPos = t.position;
        worldPos.x = Mathf.Round(worldPos.x / size) * size;
        worldPos.y = Mathf.Round(worldPos.y / size) * size;
        worldPos.z = Mathf.Round(worldPos.z / size) * size;
        t.position = worldPos;

        Debug.Log($"[BaseVectorGridSnap] Snapped '{t.name}' to {t.position} (grid={size})");
    }

    void OnDestroy()
    {
        if (_handleGrab != null)
        {
            _handleGrab.selectExited.RemoveListener(OnDeselected);
        }
    }
}

