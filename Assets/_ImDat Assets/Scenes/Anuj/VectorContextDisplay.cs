using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Displays capability information for a Vector block (Vector3WorldBase or Vector3WorldOp) when hovered in VR.
/// Shows in list form whether the block is:
/// - Locked / Unlocked
/// - Can be deleted
/// - Can be cloned
/// - Can be swapped (Normal base: No, Resultant base / 2-operand Op: Yes)
/// - Can be coloured
/// - Can be unmerged (Merged in Op: Yes, Standalone / Empty Op: No)
///
/// Attach this script directly to your duplicated 'Context Canvas'.
/// </summary>
[ExecuteAlways]
public class VectorContextDisplay : MonoBehaviour
{
    [Header("UI Text References")]
    [Tooltip("The TextMeshPro component that displays the 6 capability lines. Auto-detected if left empty.")]
    public TMP_Text bodyText;

    [Tooltip("Optional TextMeshPro component for the title. Auto-detected if you have a separate title.")]
    public TMP_Text titleText;

    [Tooltip("Optional 'X' close button to dismiss the context card. Auto-detected if present in children.")]
    public Button closeButton;

    [Header("Target References (Optional)")]
    [Tooltip("Target Vector3WorldBase. Auto-detected from parent if left empty.")]
    public Vector3WorldBase targetVectorBase;

    [Tooltip("Target Vector3WorldOp. Auto-detected from parent if left empty.")]
    public Vector3WorldOp targetVectorOp;

    [Header("Billboard & Rotation")]
    [Tooltip("If true, automatically rotates this canvas to face the player's VR headset.")]
    public bool billboardToCamera = true;

    [Tooltip("Flips the billboard 180 degrees if facing the opposite direction.")]
    public bool flip180 = false;

    [Header("Global Settings (Affects All Context UIs)")]
    [Tooltip("Master switch: If false, no context UIs will appear.")]
    public static bool GlobalContextEnabled = true;

    [Tooltip("If true, UI stays open when ray leaves. Hovering again toggles it off. If false, standard hover in/out.")]
    public static bool GlobalPinMode = false;

    [Header("Inspector Control (Syncs with Global Settings)")]
    [SerializeField]
    private bool contextEnabled = true;
    [SerializeField]
    private bool pinMode = false;

    [Header("Pin State")]
    [Tooltip("Whether this specific block's context UI is pinned open.")]
    [SerializeField]
    private bool isPinned = false;
    public bool IsPinned => isPinned;

    private Vector3WorldBase _vectorBase;
    private Vector3WorldOp _vectorOp;
    private Camera _mainCamera;

    private static readonly System.Collections.Generic.List<VectorContextDisplay> _activeDisplays = new();

    private void Awake()
    {
        FindReferences();
        HookInteractables();
    }

    private void Start()
    {
        FindReferences();
        HookInteractables();
        UpdateBillboardRotation();
        UpdateContextUI();
    }

    private void OnEnable()
    {
        if (!_activeDisplays.Contains(this))
            _activeDisplays.Add(this);

        FindReferences();
        HookInteractables();
        UpdateBillboardRotation();
        UpdateContextUI();
    }

    private void OnDisable()
    {
        _activeDisplays.Remove(this);
    }

    private void OnDestroy()
    {
        UnhookInteractables();
    }

    private readonly System.Collections.Generic.List<XRGrabInteractable> _hookedGrabs = new();

    private void HookInteractables()
    {
        UnhookInteractables();

        Transform rootTarget = transform.parent != null ? transform.parent : transform.root;
        if (rootTarget != null)
        {
            var grabs = rootTarget.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (var grab in grabs)
            {
                if (grab != null && !_hookedGrabs.Contains(grab))
                {
                    grab.selectEntered.AddListener(OnGrabSelectEntered);
                    grab.hoverEntered.AddListener(OnGrabHoverEntered);
                    grab.hoverExited.AddListener(OnGrabHoverExited);
                    _hookedGrabs.Add(grab);
                }
            }
        }
    }

    private void UnhookInteractables()
    {
        foreach (var grab in _hookedGrabs)
        {
            if (grab != null)
            {
                grab.selectEntered.RemoveListener(OnGrabSelectEntered);
                grab.hoverEntered.RemoveListener(OnGrabHoverEntered);
                grab.hoverExited.RemoveListener(OnGrabHoverExited);
            }
        }
        _hookedGrabs.Clear();
    }

    private void OnGrabSelectEntered(SelectEnterEventArgs args)
    {
        OnSelectEntered();
    }

    private void OnGrabHoverEntered(HoverEnterEventArgs args)
    {
        OnHoverEntered();
    }

    private void OnGrabHoverExited(HoverExitEventArgs args)
    {
        OnHoverExited();
    }

    private void LateUpdate()
    {
        UpdateBillboardRotation();
    }

    /// <summary>
    /// Updates the canvas rotation to face the active VR/main camera.
    /// </summary>
    [ContextMenu("Face Camera Now")]
    public void UpdateBillboardRotation()
    {
        if (!billboardToCamera) return;

        Camera cam = GetTargetCamera();
        if (cam == null) return;

        // Plane-parallel billboarding matches camera screen orientation
        Quaternion targetRotation = cam.transform.rotation;
        if (flip180)
            targetRotation *= Quaternion.Euler(0, 180f, 0);

        transform.rotation = targetRotation;
    }

    private Camera GetTargetCamera()
    {
        if (_mainCamera != null && _mainCamera.isActiveAndEnabled)
            return _mainCamera;

        _mainCamera = Camera.main;
#if UNITY_EDITOR
        if (_mainCamera == null && !Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
            _mainCamera = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
        if (_mainCamera == null)
            _mainCamera = FindFirstObjectByType<Camera>();

        return _mainCamera;
    }

    private void OnValidate()
    {
        // Keep Inspector fields synced with static properties
        GlobalContextEnabled = contextEnabled;
        GlobalPinMode = pinMode;

        FindReferences();
        UpdateBillboardRotation();
    }

    #region Public XR Interaction Methods

    private float _lastToggleTime = -1f;
    private float _closeCooldownUntil = -1f;

    /// <summary>
    /// Connect to XRGrabInteractable's "First Hover Entered" or "Hover Entered" event.
    /// Shows the context UI. If already pinned, ensures it is updated and visible.
    /// </summary>
    public void OnHoverEntered()
    {
        if (!GlobalContextEnabled)
        {
            Hide();
            return;
        }

        // If user recently dismissed via the 'X' button, don't immediately re-open while ray lingers
        if (Time.unscaledTime < _closeCooldownUntil)
            return;

        Debug.Log($"[VectorContextDisplay] HoverEntered on '{transform.parent?.name}' (isPinned={isPinned})");
        Show();
    }

    /// <summary>
    /// Called when the 'X' button is clicked.
    /// Unpins and closes the window with a short cooldown so it doesn't instantly re-open while ray is still pointing at the block.
    /// </summary>
    public void OnCloseButtonClicked()
    {
        Debug.Log($"[VectorContextDisplay] Close button 'X' clicked on '{transform.parent?.name}'");
        isPinned = false;
        _closeCooldownUntil = Time.unscaledTime + 0.6f;
        Hide();
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Last Hover Exited" or "Hover Exited" event.
    /// If pinned, the UI stays visible! If unpinned, the UI hides.
    /// </summary>
    public void OnHoverExited()
    {
        // Pinned UI does NOT disappear when hovering off
        if (isPinned)
        {
            Debug.Log($"[VectorContextDisplay] HoverExited on '{transform.parent?.name}' -> Keeping OPEN (Pinned)");
            return;
        }

        Debug.Log($"[VectorContextDisplay] HoverExited on '{transform.parent?.name}' -> HIDING (Unpinned)");
        Hide();
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Select Entered" (grip) or "Activated" (trigger) event.
    /// Toggles pinned state:
    /// - If unpinned -> pins it open so hovering off won't hide it.
    /// - If pinned -> unpins it and hides it until hovered again.
    /// </summary>
    public void TogglePin()
    {
        if (!GlobalContextEnabled) return;

        // Debounce to prevent multiple events (e.g. from multiple interactables or double calls) in the same instant
        if (Time.unscaledTime - _lastToggleTime < 0.25f)
        {
            Debug.Log($"[VectorContextDisplay] Ignored duplicate TogglePin on '{transform.parent?.name}' (debounce window active)");
            return;
        }
        _lastToggleTime = Time.unscaledTime;

        isPinned = !isPinned;
        Debug.Log($"[VectorContextDisplay] *** PIN TOGGLED on '{transform.parent?.name}' -> isPinned is now {isPinned} ***");

        if (isPinned)
        {
            Show();
        }
        else
        {
            // Unpinned: hide immediately; user must hover again to see it
            Hide();
        }
    }

    /// <summary>
    /// Alias for TogglePin, ideal for wiring directly to XR Select Entered (Grip).
    /// </summary>
    public void OnSelectEntered()
    {
        TogglePin();
    }

    /// <summary>
    /// Explicitly sets the pinned state for this block.
    /// </summary>
    public void SetPinned(bool pinned)
    {
        isPinned = pinned;
        if (isPinned)
            Show();
        else
            Hide();
    }

    /// <summary>
    /// Explicitly reveals the UI canvas and refreshes its capability values.
    /// </summary>
    public void Show()
    {
        if (!GlobalContextEnabled) return;
        gameObject.SetActive(true);
        UpdateBillboardRotation();
        UpdateContextUI();
    }

    /// <summary>
    /// Explicitly hides the UI canvas.
    /// </summary>
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    #endregion

    #region Global Settings API

    /// <summary>
    /// Global master toggle for Context UI across all blocks.
    /// </summary>
    public static void SetGlobalEnabled(bool enabled)
    {
        GlobalContextEnabled = enabled;
        if (!enabled)
        {
            HideAll();
        }
    }

    /// <summary>
    /// Global toggle between standard hover mode (false) and sticky pin mode (true).
    /// </summary>
    public static void SetGlobalPinMode(bool enabled)
    {
        GlobalPinMode = enabled;
    }

    /// <summary>
    /// Hides all currently active Context UIs in the scene.
    /// </summary>
    public static void HideAll()
    {
        for (int i = _activeDisplays.Count - 1; i >= 0; i--)
        {
            if (_activeDisplays[i] != null)
            {
                _activeDisplays[i].Hide();
            }
        }
    }

    #endregion

    private void FindReferences()
    {
        if (targetVectorBase != null) _vectorBase = targetVectorBase;
        if (targetVectorOp != null) _vectorOp = targetVectorOp;

        if (_vectorBase == null && _vectorOp == null)
        {
            _vectorBase = GetComponentInParent<Vector3WorldBase>();
            if (_vectorBase == null)
                _vectorBase = GetComponent<Vector3WorldBase>();

            if (_vectorBase == null)
            {
                _vectorOp = GetComponentInParent<Vector3WorldOp>();
                if (_vectorOp == null)
                    _vectorOp = GetComponent<Vector3WorldOp>();
            }
        }

        if (bodyText == null)
        {
            bodyText = GetComponentInChildren<TMP_Text>(true);
        }

        if (titleText == null)
        {
            TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
            foreach (var t in texts)
            {
                if (t != bodyText)
                {
                    titleText = t;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Evaluates the target vector/operation state and updates the list.
    /// Can also be tested by right-clicking the component in the Inspector.
    /// </summary>
    [ContextMenu("Refresh Context UI")]
    public void UpdateContextUI()
    {
        FindReferences();

        if (bodyText == null) return;

        if (_vectorOp != null)
        {
            UpdateContextUI_Op(_vectorOp);
        }
        else if (_vectorBase != null)
        {
            UpdateContextUI_Base(_vectorBase);
        }
    }

    private void UpdateContextUI_Op(Vector3WorldOp op)
    {
        // Operation Name & Title
        string opName = op.operation switch
        {
            Vector3WorldOp.Operation.Add => "ADD",
            Vector3WorldOp.Operation.Sub => "SUB",
            Vector3WorldOp.Operation.Cross => "CROSS",
            Vector3WorldOp.Operation.Proj => "PROJ",
            Vector3WorldOp.Operation.PlelPip => "PLELPIP",
            _ => op.operation.ToString().ToUpper()
        };

        if (op.name.IndexOf("span", System.StringComparison.OrdinalIgnoreCase) >= 0)
            opName = "SPAN";

        if (titleText != null)
        {
            string pinBadge = isPinned ? " <color=#FBBF24>[PINNED]</color>" : "";
            titleText.text = $"<b>OPERATION ({opName})</b>{pinBadge}";
        }

        // 1. Locked / Unlocked
        bool isLocked = CheckIsLockedOp(op);
        string lockStr = isLocked 
            ? "<color=#F87171>Locked</color>" 
            : "<color=#34D399>Unlocked</color>";

        // 2. Can be deleted
        string delStr = "<color=#34D399>Allowed</color>";

        // 3. Can be cloned
        // Simple blocks without operands cannot spawn clones until 2 vectors are merged
        int operandCount = op.operands != null ? op.operands.Count : 0;
        bool canClone = operandCount >= 2;
        string cloneStr = canClone 
            ? "<color=#34D399>Allowed (Result)</color>" 
            : "<color=#F87171>No (Needs 2 vectors)</color>";

        // 4. Can be swapped (Omitted for ADD since addition is commutative)
        bool isAdd = op.operation == Vector3WorldOp.Operation.Add;
        bool canSwap = operandCount >= 2;
        string swapStr = canSwap 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>No (Needs 2 vectors)</color>";

        // 5. Can be coloured
        Renderer rend = op.GetComponent<Renderer>() ?? op.GetComponentInChildren<Renderer>();
        bool canColour = rend != null;
        string colourStr = canColour 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>Blocked</color>";

        // 6. Can be unmerged
        // Can only unmerge if there are vectors inside the operation
        bool canUnmerge = operandCount > 0;
        string unmergeStr = canUnmerge 
            ? $"<color=#34D399>Allowed ({operandCount} vector{(operandCount > 1 ? "s" : "")})</color>" 
            : "<color=#F87171>No (Empty)</color>";

        // Formatted List
        string swapLine = isAdd ? "" : $"<b>Swap:</b>     {swapStr}\n";

        bodyText.text =
            $"<b>Status:</b>   {lockStr}\n" +
            $"<b>Delete:</b>   {delStr}\n" +
            $"<b>Clone:</b>    {cloneStr}\n" +
            swapLine +
            $"<b>Colour:</b>   {colourStr}\n" +
            $"<b>Unmerge:</b>  {unmergeStr}";
    }

    private void UpdateContextUI_Base(Vector3WorldBase wb)
    {
        // 1. Locked / Unlocked
        bool isLocked = CheckIsLockedBase(wb);
        string lockStr = isLocked 
            ? "<color=#F87171>Locked</color>" 
            : "<color=#34D399>Unlocked</color>";

        // 2. Can be deleted
        string delStr = "<color=#34D399>Allowed</color>";

        // 3. Can be cloned
        bool canClone = wb.clonePrefab != null || wb.referenceValue != null;
        string cloneStr = canClone 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>Blocked</color>";

        // 4. Can be swapped
        // Normal vector bases cannot be swapped, but resultant bases can!
        bool isResultant = (wb.myOperation != null) || 
                           (wb.referenceValue != null) ||
                           (wb.GetComponentInParent<Vector3WorldOp>() != null) ||
                           wb.name.IndexOf("result", System.StringComparison.OrdinalIgnoreCase) >= 0;

        string swapStr = isResultant
            ? "<color=#34D399>Allowed (Resultant)</color>"
            : "<color=#F87171>No (Normal base)</color>";

        // 5. Can be coloured
        bool canColour = wb.transform.Find("Graphics") != null || wb.myRenderer != null;
        string colourStr = canColour 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>Blocked</color>";

        // 6. Can be unmerged
        // Can only be unmerged if it is currently merged inside an operation block (myOperation != null)
        bool canUnmerge = wb.myOperation != null || (wb.GetComponentInParent<Vector3WorldOp>() != null);
        string unmergeStr = canUnmerge
            ? "<color=#34D399>Allowed (Merged)</color>"
            : "<color=#F87171>No (Standalone)</color>";

        // Optional Title
        if (titleText != null)
        {
            string baseTitle = isResultant ? "<b>RESULTANT VECTOR</b>" : "<b>VECTOR BASE</b>";
            string pinBadge = isPinned ? " <color=#FBBF24>[PINNED]</color>" : "";
            titleText.text = $"{baseTitle}{pinBadge}";
        }

        // Formatted List
        bodyText.text =
            $"<b>Status:</b>   {lockStr}\n" +
            $"<b>Delete:</b>   {delStr}\n" +
            $"<b>Clone:</b>    {cloneStr}\n" +
            $"<b>Swap:</b>     {swapStr}\n" +
            $"<b>Colour:</b>   {colourStr}\n" +
            $"<b>Unmerge:</b>  {unmergeStr}";
    }

    private bool CheckIsLockedBase(Vector3WorldBase wb)
    {
        Transform head = wb.transform.Find("VectorHead");
        if (head != null)
        {
            Collider col = head.GetComponent<Collider>();
            if (col != null && !col.enabled) return true;
        }

        Transform line = wb.transform.Find("Line");
        if (line != null)
        {
            Collider col = line.GetComponent<Collider>();
            if (col != null && !col.enabled) return true;
        }

        return false;
    }

    private bool CheckIsLockedOp(Vector3WorldOp op)
    {
        var grab = op.GetComponent<XRGrabInteractable>() ?? op.GetComponentInChildren<XRGrabInteractable>();
        if (grab != null && !grab.enabled) return true;

        var col = op.GetComponent<Collider>();
        if (col != null && !col.enabled) return true;

        return false;
    }
}

