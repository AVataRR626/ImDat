using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.UI;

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
public class VectorContextDisplay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI Text References")]
    [Tooltip("The TextMeshPro component that displays the 6 capability lines. Auto-detected if left empty.")]
    public TMP_Text bodyText;

    [Tooltip("Optional TextMeshPro component for the title. Auto-detected if you have a separate title.")]
    public TMP_Text titleText;

    [Tooltip("Optional 'X' close button to dismiss the context card. Auto-detected if present in children.")]
    public Button closeButton;

    [Header("Option A Lock Buttons (Head vs Move)")]
    [Tooltip("Button to lock/unlock vector head (values cannot be manipulated).")]
    public Button lockHeadButton;
    public TMP_Text lockHeadButtonText;

    [Tooltip("Button to lock/unlock vector movement (entire vector cannot be moved).")]
    public Button lockMoveButton;
    public TMP_Text lockMoveButtonText;

    [Header("Grid Snap Controls")]
    [Tooltip("Button to toggle snap-to-grid on/off for this specific vector/operation.")]
    public Button snapButton;
    public TMP_Text snapButtonText;

    [Header("Delete Vector Controls")]
    [Tooltip("Button to permanently delete this vector from the scene and retire its name from the session.")]
    public Button deleteButton;
    public TMP_Text deleteButtonText;

    [Header("Mirror Vector Controls")]
    [Tooltip("Button to instantiate a dynamic mirror / resultant relay of this base vector.")]
    public Button mirrorButton;
    public TMP_Text mirrorButtonText;

    [Header("Base Vector Action Buttons")]
    [Tooltip("Button to cycle colour of this base vector.")]
    public Button colourButton;
    public TMP_Text colourButtonText;

    [Header("Operation Action Buttons")]
    [Tooltip("Button to swap operands in an operation block (e.g. a × b -> b × a).")]
    public Button swapButton;
    public TMP_Text swapButtonText;

    [Tooltip("Button to unmerge and separate all operands out of this operation block.")]
    public Button separateButton;
    public TMP_Text separateButtonText;

    [HideInInspector] public Button lockButton;
    [HideInInspector] public TMP_Text lockButtonText;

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

    [Header("Rendering & Layering (Step 4 & Precedence)")]
    [Tooltip("If true, Canvas overrides sorting (order 30000) and uses NoZTest / Overlay materials to prevent 3D object obstruction and text bleed-through.")]
    [SerializeField]
    private bool forceOverlayRendering = true;

    [Tooltip("Sorting order for this Context Canvas. Overrides other scene canvases (default 30000).")]
    [SerializeField]
    private int canvasSortingOrder = 30000;

    [Tooltip("Sorting order boost applied when this UI is pinned, ensuring it always renders and raycasts in front of hovered UIs.")]
    [SerializeField]
    private int pinnedSortingOrderBoost = 100;

    [Header("Distance Scaling (Step 5)")]
    [Tooltip("If true, UI scales dynamically with camera distance so it stays readable and easy to click with ray interactor from afar.")]
    [SerializeField]
    private bool dynamicDistanceScaling = true;
    public bool DynamicDistanceScaling
    {
        get => dynamicDistanceScaling;
        set => dynamicDistanceScaling = value;
    }

    [Tooltip("Reference distance (in meters) where UI scale is 1.0x (normal size).")]
    [Range(0.3f, 2.0f)]
    [SerializeField]
    private float referenceDistance = 1.0f;

    [Tooltip("Minimum scale multiplier when player is very close.")]
    [Range(0.5f, 2.0f)]
    [SerializeField]
    private float minScaleMultiplier = 0.85f;

    [Tooltip("Maximum scale multiplier when player is far away.")]
    [Range(1.0f, 3.0f)]
    [SerializeField]
    private float maxScaleMultiplier = 1.6f;

    [Tooltip("How fast scale adjusts when moving (smooth lerp speed).")]
    [Range(5f, 30f)]
    [SerializeField]
    private float scaleLerpSpeed = 15f;

    [Tooltip("World clearance distance (in meters) to keep between the vector center and the left edge of the Context UI.")]
    [Range(0.02f, 0.3f)]
    [SerializeField]
    private float screenClearance = 0.08f;

    [Tooltip("Vertical offset (in meters) along camera-up for Context UI.")]
    [Range(-0.2f, 0.3f)]
    [SerializeField]
    private float screenVerticalOffset = 0.05f;

    [Tooltip("Base local scale of the canvas before distance multiplier is applied.")]
    [SerializeField]
    private Vector3 baseLocalScale = new Vector3(0.015f, 0.015f, 0.015f);
    public Vector3 BaseLocalScale
    {
        get => baseLocalScale;
        set => baseLocalScale = value;
    }

    private float _currentScaleMultiplier = 1.0f;

    private Vector3WorldBase _vectorBase;
    private Vector3WorldOp _vectorOp;
    private Camera _mainCamera;

    private static readonly System.Collections.Generic.List<VectorContextDisplay> _activeDisplays = new();
    private static VectorContextDisplay _currentlyPinnedDisplay;

    private static readonly System.Collections.Generic.Dictionary<Vector3WorldBase, string> _baseVectorNames = new();
    private static int _nextBaseVectorIndex = 0;
    private static readonly System.Collections.Generic.HashSet<string> _deletedVectorNames = new(System.StringComparer.OrdinalIgnoreCase);
    private float _lastDeleteClickTime = 0f;

    /// <summary>
    /// Retires a vector name for the duration of this session so it will never be reused for newly spawned vectors.
    /// Stores the exact name as well as variations (e.g. "Base Vector A", "Vector A", "A").
    /// </summary>
    public static void RetireVectorName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        if (name.StartsWith("Base Mirror", System.StringComparison.OrdinalIgnoreCase) || name.IndexOf("Mirror", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return; // Do not retire base names when a mirror is deleted

        string cleanName = name.Replace("(Clone)", "").Replace("(Deleted)", "").Trim();
        _deletedVectorNames.Add(cleanName);
        _deletedVectorNames.Add(name.Trim());

        string letter = cleanName.Replace("Base Vector", "").Replace("Vector", "").Trim();
        if (!string.IsNullOrEmpty(letter))
        {
            _deletedVectorNames.Add(letter);
            _deletedVectorNames.Add($"Vector {letter}");
            _deletedVectorNames.Add($"Base Vector {letter}");
        }
    }

    /// <summary>
    /// Returns true if the given candidate name or letter has been retired/deleted in this session.
    /// </summary>
    public static bool IsVectorNameRetired(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string clean = name.Replace("(Clone)", "").Replace("(Deleted)", "").Trim();
        if (_deletedVectorNames.Contains(clean) || _deletedVectorNames.Contains(name.Trim()))
            return true;

        string letter = clean.Replace("Base Vector", "").Replace("Vector", "").Trim();
        if (!string.IsNullOrEmpty(letter))
        {
            if (_deletedVectorNames.Contains(letter) ||
                _deletedVectorNames.Contains($"Vector {letter}") ||
                _deletedVectorNames.Contains($"Base Vector {letter}"))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Resets the retired vector names set (useful for new tests/sessions).
    /// </summary>
    public static void ClearRetiredVectorNames()
    {
        _deletedVectorNames.Clear();
    }


    /// <summary>
    /// Step 3: Unpins and closes any other currently pinned context UI,
    /// ensuring that only one context UI is pinned at any given time.
    /// </summary>
    private void UnpinOtherDisplays()
    {
        if (_currentlyPinnedDisplay != null && _currentlyPinnedDisplay != this)
        {
            _currentlyPinnedDisplay.isPinned = false;
            _currentlyPinnedDisplay.UpdateCanvasSortingOrder();
            _currentlyPinnedDisplay.Hide();
        }

        for (int i = _activeDisplays.Count - 1; i >= 0; i--)
        {
            if (i < _activeDisplays.Count)
            {
                var display = _activeDisplays[i];
                if (display != null && display != this && display.isPinned)
                {
                    display.isPinned = false;
                    display.UpdateCanvasSortingOrder();
                    display.Hide();
                }
            }
        }

        _currentlyPinnedDisplay = this;
        UpdateCanvasSortingOrder();
    }

    private static string GetExcelColumnName(int index)
{
    string name = "";
    index += 1; // 1-based indexing for standard Excel logic
    while (index > 0)
    {
        index--;
        name = (char)('A' + (index % 26)) + name;
        index /= 26;
    }
    return name;
}

    private void Awake()
    {
        if (baseLocalScale == Vector3.zero)
            baseLocalScale = transform.localScale != Vector3.zero ? transform.localScale : new Vector3(0.015f, 0.015f, 0.015f);

        FindReferences();
        HookInteractables();
    }

    private void Start()
    {
        FindReferences();
        HookInteractables();
        UpdateCanvasSortingOrder();
        SnapDistanceScaling();
        UpdateBillboardRotation();
        UpdateContextUI();
    }

    private void OnEnable()
    {
        if (!_activeDisplays.Contains(this))
            _activeDisplays.Add(this);

        HammerColour.OnAnyColourChanged += HandleAnyColourChanged;
        HammerUnmerge.OnAnyVectorsSeparated += HandleAnyVectorsSeparated;

        if (isPinned)
        {
            UnpinOtherDisplays();
        }

        UpdateCanvasSortingOrder();
        FindReferences();
        HookInteractables();
        SnapDistanceScaling();
        UpdateBillboardRotation();
        UpdateContextUI();
    }

    private bool _isPointerOverMenu = false;
    private Coroutine _delayedHideCoroutine;

    private void OnDisable()
    {
        HammerColour.OnAnyColourChanged -= HandleAnyColourChanged;
        HammerUnmerge.OnAnyVectorsSeparated -= HandleAnyVectorsSeparated;

        _isPointerOverMenu = false;
        if (_delayedHideCoroutine != null)
        {
            StopCoroutine(_delayedHideCoroutine);
            _delayedHideCoroutine = null;
        }

        _activeDisplays.Remove(this);
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
    }

    private void HandleAnyColourChanged(Vector3WorldBase wb, string colourName)
    {
        if (_vectorBase != null && _vectorBase == wb)
        {
            UpdateBaseColourButtonVisuals(colourName);
        }
    }

    private void HandleAnyVectorsSeparated(Vector3WorldOp op)
    {
        if (_vectorOp != null && _vectorOp == op)
        {
            UpdateContextUI();
        }
    }

    private void OnDestroy()
    {
        UnhookInteractables();
    }

    private readonly System.Collections.Generic.List<XRBaseInteractable> _hookedInteractables = new();
    private int _lastOperandCount = -1;
    private Vector3WorldBase _lastOp0 = null;
    private Vector3WorldBase _lastOp1 = null;
    private string _lastDisplayName = null;
    private Vector3 _lastVectorValue = Vector3.negativeInfinity;
    private string _lastColourName = null;

    [Header("Vector Head Sleep Settings")]
    [Tooltip("Whether the context menu is temporarily sleeping because the vector head is being manipulated.")]
    [SerializeField]
    private bool _isSleepingForHeadManipulation = false;
    private bool _wasOpenBeforeHeadSleep = false;
    private bool _wasPinnedBeforeHeadSleep = false;

    private bool IsVectorHeadTransform(Transform t)
    {
        if (t == null) return false;
        string nameLower = t.name.ToLower();
        if (nameLower.Contains("head"))
        {
            if (_vectorBase != null)
            {
                if (t.IsChildOf(_vectorBase.transform)) return true;
                if (_vectorBase.myHandle != null && t.IsChildOf(_vectorBase.myHandle.transform)) return true;
            }
            if (_vectorOp != null && t.IsChildOf(_vectorOp.transform)) return true;
            if (transform.parent != null && t.IsChildOf(transform.parent)) return true;
        }
        return false;
    }

    private bool IsVectorHeadInteractable(UnityEngine.XR.Interaction.Toolkit.Interactables.IXRInteractable interactable)
    {
        if (interactable == null) return false;
        if (interactable is Component comp)
        {
            return IsVectorHeadTransform(comp.transform);
        }
        return false;
    }

    public bool IsAnyVectorHeadSelected()
    {
        if (_vectorBase != null)
        {
            Transform head = _vectorBase.transform.Find("VectorHead");
            if (head != null)
            {
                var inter = head.GetComponent<XRBaseInteractable>();
                if (inter != null && inter.isSelected) return true;
            }
        }

        if (_vectorOp != null)
        {
            if (_vectorOp.resultDisplay != null)
            {
                Transform head = _vectorOp.resultDisplay.transform.Find("VectorHead");
                if (head != null)
                {
                    var inter = head.GetComponent<XRBaseInteractable>();
                    if (inter != null && inter.isSelected) return true;
                }
            }
        }

        foreach (var inter in _hookedInteractables)
        {
            if (inter != null && inter.isSelected && IsVectorHeadInteractable(inter))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Puts the context menu temporarily to sleep while the vector head is being manipulated.
    /// Preserves pinned/open state so it can be restored when manipulation ends.
    /// </summary>
    public void SleepForHeadManipulation()
    {
        if (_isSleepingForHeadManipulation) return;

        _wasPinnedBeforeHeadSleep = isPinned;
        _wasOpenBeforeHeadSleep = gameObject.activeSelf || isPinned;
        _isSleepingForHeadManipulation = true;

        if (_delayedHideCoroutine != null)
        {
            StopCoroutine(_delayedHideCoroutine);
            _delayedHideCoroutine = null;
        }

        _isPointerOverMenu = false;

        // Keep Context Canvas GameObject active so LateUpdate can track release, but hide visuals completely
        gameObject.SetActive(true);
        SetVisualsActive(false);

        Debug.Log($"[VectorContextDisplay] Context menu put to SLEEP for head manipulation on '{transform.parent?.name ?? name}'. (WasPinned={_wasPinnedBeforeHeadSleep}, WasOpen={_wasOpenBeforeHeadSleep})");
    }

    /// <summary>
    /// Wakes the context menu from temporary sleep after vector head manipulation ends.
    /// Restores pinned/open state, updates new coordinates, and refreshes the display.
    /// </summary>
    public void WakeFromHeadSleep()
    {
        if (!_isSleepingForHeadManipulation) return;
        _isSleepingForHeadManipulation = false;

        Debug.Log($"[VectorContextDisplay] Waking context menu on '{transform.parent?.name ?? name}'. WasOpen={_wasOpenBeforeHeadSleep}, WasPinned={_wasPinnedBeforeHeadSleep}");

        SetVisualsActive(true);

        if (_wasOpenBeforeHeadSleep || _wasPinnedBeforeHeadSleep)
        {
            isPinned = _wasPinnedBeforeHeadSleep;
            if (isPinned)
            {
                _currentlyPinnedDisplay = this;
                UpdateCanvasSortingOrder();
            }
            wasClosedByUser = false;
            Show();
        }
        else
        {
            Hide();
        }

        _wasOpenBeforeHeadSleep = false;
        _wasPinnedBeforeHeadSleep = false;
    }

    private void SetVisualsActive(bool active)
    {
        var canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>() ?? GetComponentInChildren<Canvas>();
        if (canvas != null)
        {
            canvas.enabled = active;
        }

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (panel != null && panel != transform)
        {
            panel.gameObject.SetActive(active);
        }

        var group = GetComponent<CanvasGroup>();
        if (group != null)
        {
            group.alpha = active ? 1f : 0f;
            group.blocksRaycasts = active;
            group.interactable = active;
        }
    }

    private void EnsureVectorHeadInteractable()
    {
        if (_vectorBase == null) return;
        Transform head = _vectorBase.transform.Find("VectorHead");
        if (head != null)
        {
            var interactable = head.GetComponent<XRBaseInteractable>();
            if (interactable == null)
            {
                var col = head.GetComponent<Collider>();
                if (col == null) head.gameObject.AddComponent<SphereCollider>();
                head.gameObject.AddComponent<XRSimpleInteractable>();
            }
        }
    }

    public void HookInteractables()
    {
        UnhookInteractables();

        EnsureVectorHeadInteractable();

        if (_vectorBase != null)
        {
            Transform head = _vectorBase.transform.Find("VectorHead");
            if (head != null)
            {
                var headInter = head.GetComponent<XRBaseInteractable>();
                if (headInter != null)
                    HookSingleInteractable(headInter);
            }
        }

        Transform rootTarget = transform.parent != null ? transform.parent : transform.root;
        if (rootTarget != null)
        {
            var interactables = rootTarget.GetComponentsInChildren<XRBaseInteractable>(true);
            foreach (var inter in interactables)
            {
                HookSingleInteractable(inter);
            }
        }

        // Explicitly hook _vectorBase and _vectorBase.myHandle in case handle was reparented in Vector3WorldBase.Start()
        if (_vectorBase != null)
        {
            var baseInteractables = _vectorBase.GetComponentsInChildren<XRBaseInteractable>(true);
            foreach (var inter in baseInteractables)
            {
                HookSingleInteractable(inter);
            }

            if (_vectorBase.myHandle != null)
            {
                var handleInteractables = _vectorBase.myHandle.GetComponentsInChildren<XRBaseInteractable>(true);
                foreach (var inter in handleInteractables)
                {
                    HookSingleInteractable(inter);
                }
            }
        }

        if (_vectorOp != null)
        {
            _vectorOp.onMergeOperand.RemoveListener(OnOperandMerged);
            _vectorOp.onMergeOperand.AddListener(OnOperandMerged);
        }
    }

    private void HookSingleInteractable(XRBaseInteractable inter)
    {
        if (inter == null || _hookedInteractables.Contains(inter)) return;

        inter.selectEntered.RemoveListener(OnGrabSelectEntered);
        inter.selectEntered.AddListener(OnGrabSelectEntered);

        inter.selectExited.RemoveListener(OnGrabSelectExited);
        inter.selectExited.AddListener(OnGrabSelectExited);

        inter.hoverEntered.RemoveListener(OnGrabHoverEntered);
        inter.hoverEntered.AddListener(OnGrabHoverEntered);

        inter.hoverExited.RemoveListener(OnGrabHoverExited);
        inter.hoverExited.AddListener(OnGrabHoverExited);

        _hookedInteractables.Add(inter);
    }

    private void UnhookInteractables()
    {
        foreach (var inter in _hookedInteractables)
        {
            if (inter != null)
            {
                inter.selectEntered.RemoveListener(OnGrabSelectEntered);
                inter.selectExited.RemoveListener(OnGrabSelectExited);
                inter.hoverEntered.RemoveListener(OnGrabHoverEntered);
                inter.hoverExited.RemoveListener(OnGrabHoverExited);
            }
        }
        _hookedInteractables.Clear();

        if (_vectorOp != null)
        {
            _vectorOp.onMergeOperand.RemoveListener(OnOperandMerged);
        }
    }

    private void OnOperandMerged()
    {
        if (gameObject.activeSelf)
        {
            _lastOperandCount = _vectorOp != null && _vectorOp.operands != null ? _vectorOp.operands.Count : -1;
            _lastOp0 = _vectorOp != null && _vectorOp.operands != null && _vectorOp.operands.Count > 0 ? _vectorOp.operands[0] : null;
            _lastOp1 = _vectorOp != null && _vectorOp.operands != null && _vectorOp.operands.Count > 1 ? _vectorOp.operands[1] : null;
            UpdateContextUI();
        }
    }

    private void OnGrabSelectEntered(SelectEnterEventArgs args)
    {
        if (args != null && IsVectorHeadInteractable(args.interactableObject))
        {
            SleepForHeadManipulation();
            return;
        }

        if (IsAnyVectorHeadSelected())
        {
            SleepForHeadManipulation();
            return;
        }

        OnSelectEntered();
    }

    private void OnGrabSelectExited(SelectExitEventArgs args)
    {
        if (args != null && IsVectorHeadInteractable(args.interactableObject))
        {
            if (!IsAnyVectorHeadSelected())
            {
                WakeFromHeadSleep();
            }
            return;
        }

        if (_isSleepingForHeadManipulation && !IsAnyVectorHeadSelected())
        {
            WakeFromHeadSleep();
        }
    }

    private void OnGrabHoverEntered(HoverEnterEventArgs args)
    {
        OnHoverEntered();
    }

    private void OnGrabHoverExited(HoverExitEventArgs args)
    {
        OnHoverExited();
    }

    private bool _lastHeadLockedState = false;
    private bool _lastMoveLockedState = false;
    private float _lastHeadLockClickTime = -1f;
    private float _lastMoveLockClickTime = -1f;

    private void LateUpdate()
    {
        // Vector head sleep management: sleep context menu while head is being manipulated
        if (_isSleepingForHeadManipulation)
        {
            if (!IsAnyVectorHeadSelected())
            {
                WakeFromHeadSleep();
            }
            else
            {
                SetVisualsActive(false);
                return;
            }
        }
        else if (IsAnyVectorHeadSelected())
        {
            SleepForHeadManipulation();
            return;
        }

        EnforceMoveLocks();
        UpdateDistanceScaling();
        UpdateBillboardPlacement();

        // If this base vector is merged into an operation, keep its UI permanently closed
        if (_vectorBase != null && IsMergedBase())
        {
            if (gameObject.activeSelf)
            {
                wasClosedByUser = true;
                isPinned = false;
                if (_currentlyPinnedDisplay == this)
                    _currentlyPinnedDisplay = null;
                Hide();
            }
            return;
        }

        // Dynamically update UI if the operand count or locked state changes while open (e.g. pinned)
        if (gameObject.activeSelf)
        {
            if (_vectorOp != null)
            {
                int currentCount = _vectorOp.operands != null ? _vectorOp.operands.Count : 0;
                Vector3WorldBase firstOp = (_vectorOp.operands != null && _vectorOp.operands.Count > 0) ? _vectorOp.operands[0] : null;
                Vector3WorldBase secondOp = (_vectorOp.operands != null && _vectorOp.operands.Count > 1) ? _vectorOp.operands[1] : null;
                if (currentCount != _lastOperandCount || firstOp != _lastOp0 || secondOp != _lastOp1)
                {
                    _lastOperandCount = currentCount;
                    _lastOp0 = firstOp;
                    _lastOp1 = secondOp;
                    UpdateContextUI();
                }
            }

            bool currentHeadLocked = _vectorBase != null ? CheckIsHeadLockedBase(_vectorBase) : (_vectorOp != null && CheckIsHeadLockedOp(_vectorOp));
            bool currentMoveLocked = _vectorBase != null ? CheckIsMoveLockedBase(_vectorBase) : (_vectorOp != null && CheckIsMoveLockedOp(_vectorOp));
            Vector3 currentVectorVal = _vectorBase != null && _vectorBase.value != null ? _vectorBase.value.value : Vector3.zero;
            bool valueChanged = _vectorBase != null && (currentVectorVal != _lastVectorValue);

            string currentDisplayName = _vectorBase != null ? GetBaseVectorDisplayName(_vectorBase) : null;
            bool nameChanged = _vectorBase != null && (currentDisplayName != _lastDisplayName);

            string currentColour = _vectorBase != null ? HammerColour.GetCurrentColourName(_vectorBase) : null;
            bool colourChanged = _vectorBase != null && (currentColour != _lastColourName);

            if (currentHeadLocked != _lastHeadLockedState || currentMoveLocked != _lastMoveLockedState || valueChanged || nameChanged || colourChanged)
            {
                _lastHeadLockedState = currentHeadLocked;
                _lastMoveLockedState = currentMoveLocked;
                _lastVectorValue = currentVectorVal;
                _lastDisplayName = currentDisplayName;
                _lastColourName = currentColour;
                UpdateContextUI();
            }
        }
    }

    private static readonly System.Collections.Generic.Dictionary<Vector3WorldBase, string> _mirrorVectorNames = new();

    public static void SetMirrorVectorName(Vector3WorldBase mirrorWb, string name)
    {
        if (mirrorWb == null || string.IsNullOrEmpty(name)) return;
        _mirrorVectorNames[mirrorWb] = name;
    }

    private static readonly System.Collections.Generic.HashSet<Vector3WorldOp> _opTitleBuildingStack = new();

    public static string ExtractVectorTag(string displayName)
    {
        if (string.IsNullOrEmpty(displayName)) return "A";

        string clean = displayName.Replace("(Clone)", "").Trim();

        if (clean.StartsWith("Base Vector ", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring("Base Vector ".Length).Trim();

        if (clean.StartsWith("Base Mirror ", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring("Base Mirror ".Length).Trim();

        if (clean.StartsWith("Base Locked Clone ", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring("Base Locked Clone ".Length).Trim();

        if (clean.StartsWith("Vector ", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring("Vector ".Length).Trim();

        if (clean.EndsWith(" Locked Clone", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring(0, clean.Length - " Locked Clone".Length).Trim();

        if (clean.EndsWith(" Mirror", System.StringComparison.OrdinalIgnoreCase))
            return clean.Substring(0, clean.Length - " Mirror".Length).Trim();

        // If it contains mathematical symbols or expressions, keep as-is
        if (clean.IndexOfAny(new char[] { '+', '-', '×', '*', '(', ')' }) >= 0)
            return clean;

        int lastSpace = clean.LastIndexOf(' ');
        if (lastSpace >= 0 && lastSpace < clean.Length - 1)
            return clean.Substring(lastSpace + 1).Trim();

        return clean.Trim();
    }

    public static string FormatOperandTag(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return "A";
        tag = tag.Trim();
        if (tag.IndexOfAny(new char[] { '+', '-', '×', '*' }) >= 0)
        {
            if (!tag.StartsWith("(") || !tag.EndsWith(")"))
            {
                return $"({tag})";
            }
        }
        return tag;
    }

    public static string GetOperationMergedTitle(Vector3WorldOp op)
    {
        if (op == null) return "Operation";

        if (_opTitleBuildingStack.Contains(op))
        {
            return $"{op.operation} Operation";
        }

        int operandCount = op.operands != null ? op.operands.Count : 0;

        if (operandCount < 2)
        {
            if (op.operation == Vector3WorldOp.Operation.Cross)
                return "Cross Product Operation";
            if (op.name.IndexOf("span", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return "Span Operation";

            return op.operation switch
            {
                Vector3WorldOp.Operation.Add => "Addition Operation",
                Vector3WorldOp.Operation.Sub => "Subtraction Operation",
                Vector3WorldOp.Operation.Proj => "Projection Operation",
                Vector3WorldOp.Operation.PlelPip => "Parallelepiped Operation",
                _ => $"{op.operation} Operation"
            };
        }

        try
        {
            _opTitleBuildingStack.Add(op);

            Vector3WorldBase opA = op.operands[0];
            Vector3WorldBase opB = op.operands[1];

            string nameA = opA != null ? GetBaseVectorDisplayName(opA) : "A";
            string nameB = opB != null ? GetBaseVectorDisplayName(opB) : "B";

            string tagA = FormatOperandTag(ExtractVectorTag(nameA));
            string tagB = FormatOperandTag(ExtractVectorTag(nameB));

            if (op.name.IndexOf("span", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return $"Span({tagA}, {tagB})";
            }

            switch (op.operation)
            {
                case Vector3WorldOp.Operation.Add:
                    return $"{tagA} + {tagB}";

                case Vector3WorldOp.Operation.Sub:
                    return $"{tagA} - {tagB}";

                case Vector3WorldOp.Operation.Cross:
                    return $"{tagA} × {tagB}";

                case Vector3WorldOp.Operation.Proj:
                    return $"Proj({tagA}, {tagB})";

                case Vector3WorldOp.Operation.PlelPip:
                    if (operandCount >= 3)
                    {
                        Vector3WorldBase opC = op.operands[2];
                        string nameC = opC != null ? GetBaseVectorDisplayName(opC) : "C";
                        string tagC = FormatOperandTag(ExtractVectorTag(nameC));
                        return $"Vol({tagA}, {tagB}, {tagC})";
                    }
                    return $"PlelPip({tagA}, {tagB})";

                default:
                    return $"{op.operation}({tagA}, {tagB})";
            }
        }
        finally
        {
            _opTitleBuildingStack.Remove(op);
        }
    }

    public static string GetOperationDisplayName(Vector3WorldOp op)
    {
        if (op == null) return "Operation";
        string opName = op.operation switch
        {
            Vector3WorldOp.Operation.Add => "Add",
            Vector3WorldOp.Operation.Sub => "Sub",
            Vector3WorldOp.Operation.Cross => "Cross",
            Vector3WorldOp.Operation.Proj => "Proj",
            Vector3WorldOp.Operation.PlelPip => "PlelPip",
            _ => op.operation.ToString()
        };

        if (op.name.IndexOf("span", System.StringComparison.OrdinalIgnoreCase) >= 0)
            opName = "Span";

        return opName;
    }

    public static string GetBaseVectorDisplayName(Vector3WorldBase wb)
    {
        if (wb == null) return "Base Vector";

        Vector3Relay refRelay = wb.referenceValue != null ? wb.referenceValue : HammerLock.GetSavedRef(wb);
        bool isHeadLocked = CheckIsHeadLockedBase(wb);
        bool isMirror = refRelay != null || _mirrorVectorNames.ContainsKey(wb) ||
                        wb.gameObject.name.IndexOf("Mirror", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        wb.gameObject.name.IndexOf("Locked Clone", System.StringComparison.OrdinalIgnoreCase) >= 0;

        // 1. If this is a mirror vector (linked via referenceValue, saved ref from head lock, or tracked mirror)
        if (isMirror)
        {
            if (refRelay != null)
            {
                // Match against known operation results first so dynamic merged title is always up to date
                var allOps = Object.FindObjectsByType<Vector3WorldOp>(FindObjectsSortMode.None);
                foreach (var op in allOps)
                {
                    if (op != null && op.result == refRelay)
                    {
                        string expr = GetOperationMergedTitle(op);
                        string displayName = isHeadLocked ? $"{expr} Locked Clone" : $"{expr} Mirror";
                        _mirrorVectorNames[wb] = displayName;
                        wb.gameObject.name = displayName;
                        return displayName;
                    }
                }

                // Match against known base vectors in cache
                foreach (var kvp in _baseVectorNames)
                {
                    if (kvp.Key != null && kvp.Key.value == refRelay)
                    {
                        string tag = ExtractVectorTag(kvp.Value);
                        string displayName = isHeadLocked ? $"Base Locked Clone {tag}" : $"Base Mirror {tag}";
                        _mirrorVectorNames[wb] = displayName;
                        wb.gameObject.name = displayName;
                        return displayName;
                    }
                }

                // Search scene for source vector if not yet cached in _baseVectorNames
                var allBases = Object.FindObjectsByType<Vector3WorldBase>(FindObjectsSortMode.None);
                foreach (var b in allBases)
                {
                    if (b != null && b != wb && b.referenceValue == null && b.value == refRelay)
                    {
                        string srcName = GetBaseVectorDisplayName(b);
                        string tag = ExtractVectorTag(srcName);
                        string displayName = isHeadLocked ? $"Base Locked Clone {tag}" : $"Base Mirror {tag}";
                        _mirrorVectorNames[wb] = displayName;
                        wb.gameObject.name = displayName;
                        return displayName;
                    }
                }
            }

            if (_mirrorVectorNames.TryGetValue(wb, out string cachedName) && !string.IsNullOrEmpty(cachedName))
            {
                if (isHeadLocked && cachedName.EndsWith(" Mirror", System.StringComparison.OrdinalIgnoreCase))
                {
                    string updated = cachedName.Substring(0, cachedName.Length - " Mirror".Length) + " Locked Clone";
                    _mirrorVectorNames[wb] = updated;
                    wb.gameObject.name = updated;
                    return updated;
                }
                else if (!isHeadLocked && cachedName.EndsWith(" Locked Clone", System.StringComparison.OrdinalIgnoreCase))
                {
                    string updated = cachedName.Substring(0, cachedName.Length - " Locked Clone".Length) + " Mirror";
                    _mirrorVectorNames[wb] = updated;
                    wb.gameObject.name = updated;
                    return updated;
                }
                return cachedName;
            }

            // Check if GameObject name already has "Base Mirror" or "Mirror"
            if (wb.gameObject.name.IndexOf("Base Mirror", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                wb.gameObject.name.IndexOf("Base Locked Clone", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string tag = ExtractVectorTag(wb.gameObject.name);
                string displayName = isHeadLocked ? $"Base Locked Clone {tag}" : $"Base Mirror {tag}";
                _mirrorVectorNames[wb] = displayName;
                wb.gameObject.name = displayName;
                return displayName;
            }

            if (wb.gameObject.name.IndexOf("Mirror", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                wb.gameObject.name.IndexOf("Locked Clone", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string clean = wb.gameObject.name.Replace("(Clone)", "").Trim();
                if (isHeadLocked && clean.EndsWith(" Mirror", System.StringComparison.OrdinalIgnoreCase))
                {
                    clean = clean.Substring(0, clean.Length - " Mirror".Length) + " Locked Clone";
                }
                else if (!isHeadLocked && clean.EndsWith(" Locked Clone", System.StringComparison.OrdinalIgnoreCase))
                {
                    clean = clean.Substring(0, clean.Length - " Locked Clone".Length) + " Mirror";
                }
                _mirrorVectorNames[wb] = clean;
                wb.gameObject.name = clean;
                return clean;
            }

            return isHeadLocked ? "Locked Clone" : "Base Mirror";
        }

        // 2. Normal Base Vector naming (Base Vector A, Base Vector B, etc.)
        if (!_baseVectorNames.TryGetValue(wb, out string name))
        {
            while (true)
            {
                string col = GetExcelColumnName(_nextBaseVectorIndex++);
                string candidate = $"Base Vector {col}";
                if (!IsVectorNameRetired(candidate) && !IsVectorNameRetired(col))
                {
                    name = candidate;
                    break;
                }
            }
            _baseVectorNames[wb] = name;
        }
        return name;
    }


    /// <summary>
    /// Updates billboard rotation and dynamically positions the Context UI card
    /// to the right of the vector in camera screen space with clearance margin,
    /// guaranteeing the Context UI NEVER covers or obstructs the vector, handle, or head.
    /// </summary>
    [ContextMenu("Update Billboard Placement Now")]
    public void UpdateBillboardPlacement()
    {
        if (!billboardToCamera) return;

        Camera cam = GetTargetCamera();
        if (cam == null) return;

        // 1. Plane-parallel billboarding matches camera screen orientation
        Quaternion targetRotation = cam.transform.rotation;
        if (flip180)
            targetRotation *= Quaternion.Euler(0, 180f, 0);

        transform.rotation = targetRotation;

        // 2. Dynamic placement: Always keep the UI card to the right of the vector
        // from the player camera's viewpoint, so it never covers the vector even when scaled up.
        Vector3 anchorPos = transform.parent != null ? transform.parent.position : transform.position;
        if (_vectorBase != null)
        {
            anchorPos = _vectorBase.transform.position;
        }
        else if (_vectorOp != null)
        {
            anchorPos = _vectorOp.transform.position;
        }

        RectTransform rt = GetComponent<RectTransform>();
        float halfWidth = rt != null ? (rt.rect.width * transform.lossyScale.x) * 0.5f : 0.1f;

        Vector3 targetWorldPos = anchorPos + cam.transform.right * (halfWidth + screenClearance) + cam.transform.up * screenVerticalOffset;
        transform.position = targetWorldPos;
    }

    /// <summary>
    /// Updates the canvas rotation to face the active VR/main camera.
    /// </summary>
    [ContextMenu("Face Camera Now")]
    public void UpdateBillboardRotation()
    {
        UpdateBillboardPlacement();
    }

    /// <summary>
    /// Step 5: Dynamically scales the Context UI depending on distance from the player's camera.
    /// Keeps text readable and buttons easy to click with the ray interactor even from far away.
    /// </summary>
    [ContextMenu("Update Distance Scale Now")]
    public void UpdateDistanceScaling()
    {
        if (!dynamicDistanceScaling) return;

        Camera cam = GetTargetCamera();
        if (cam == null) return;

        if (baseLocalScale == Vector3.zero)
            baseLocalScale = new Vector3(0.015f, 0.015f, 0.015f);

        float dist = Vector3.Distance(cam.transform.position, transform.position);
        float rawMultiplier = dist / Mathf.Max(0.01f, referenceDistance);
        float targetMultiplier = Mathf.Clamp(rawMultiplier, minScaleMultiplier, maxScaleMultiplier);

        if (Application.isPlaying && scaleLerpSpeed > 0f)
        {
            _currentScaleMultiplier = Mathf.Lerp(_currentScaleMultiplier, targetMultiplier, Time.deltaTime * scaleLerpSpeed);
        }
        else
        {
            _currentScaleMultiplier = targetMultiplier;
        }

        transform.localScale = baseLocalScale * _currentScaleMultiplier;
    }

    /// <summary>
    /// Immediately snaps the distance scaling to the target camera distance without lerping.
    /// Called when the UI is first shown so it doesn't pop or zoom in from an old size.
    /// </summary>
    public void SnapDistanceScaling()
    {
        if (!dynamicDistanceScaling) return;

        Camera cam = GetTargetCamera();
        if (cam == null) return;

        if (baseLocalScale == Vector3.zero)
            baseLocalScale = new Vector3(0.015f, 0.015f, 0.015f);

        float dist = Vector3.Distance(cam.transform.position, transform.position);
        float rawMultiplier = dist / Mathf.Max(0.01f, referenceDistance);
        _currentScaleMultiplier = Mathf.Clamp(rawMultiplier, minScaleMultiplier, maxScaleMultiplier);
        transform.localScale = baseLocalScale * _currentScaleMultiplier;
        UpdateBillboardPlacement();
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

#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            return;
#endif
        if (!gameObject.scene.IsValid() || gameObject.scene.rootCount == 0)
            return;

        FindReferences();
        EnsureOverlayRendering();
        UpdateBillboardRotation();
        UpdateDistanceScaling();
    }

    #region Public XR Interaction Methods

    [Header("Hover & Grab Options")]
    [Tooltip("If true, hovering over the block can reveal the UI when it has not been dismissed. If closed with 'X', only grabbing brings it back.")]
    [SerializeField]
    private bool showOnHover = true;
    public bool ShowOnHover
    {
        get => showOnHover;
        set => showOnHover = value;
    }

    [Tooltip("Whether the user has closed this UI using the 'X' button. If true, hovering will not reopen it until grabbed.")]
    [SerializeField]
    private bool wasClosedByUser = false;
    public bool WasClosedByUser => wasClosedByUser;

    private float _lastToggleTime = -1f;

    /// <summary>
    /// Returns true if this display belongs to a base vector that is currently merged inside an operation.
    /// When merged into an operand, the base vector's context UI must remain permanently closed.
    /// </summary>
    public bool IsMergedBase()
    {
        return _vectorBase != null && (_vectorBase.myOperation != null || _vectorBase.GetComponentInParent<Vector3WorldOp>() != null);
    }

    /// <summary>
    /// Explicitly closes this context display when its base vector is merged into an operation block.
    /// </summary>
    public void CloseForMerge()
    {
        wasClosedByUser = true;
        isPinned = false;
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
        Hide();
    }

    /// <summary>
    /// Resets the closed-for-merge flag so the vector context UI can be hovered and interacted with again after unmerging.
    /// </summary>
    public void ResetMergeClosedState()
    {
        wasClosedByUser = false;
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "First Hover Entered" or "Hover Entered" event.
    /// Initial hovering reveals the UI. If the user previously closed it with 'X', hovering does nothing.
    /// If the vector is merged into an operand, UI remains permanently closed.
    /// </summary>
    public void OnHoverEntered()
    {
        if (!GlobalContextEnabled || !showOnHover)
        {
            return;
        }

        // If merged into an operand, UI must remain permanently closed
        if (IsMergedBase())
        {
            return;
        }

        if (_isSleepingForHeadManipulation)
        {
            return;
        }

        // If the user closed it with 'X', hovering will NOT bring it back — only grabbing will.
        if (wasClosedByUser)
        {
            return;
        }

        Debug.Log($"[VectorContextDisplay] HoverEntered on '{transform.parent?.name}' (isPinned={isPinned})");
        Show();
    }

    /// <summary>
    /// Called when the 'X' button is clicked.
    /// Unpins, marks as closed by user, and hides the UI canvas.
    /// Once closed, hovering will never reopen it — only grabbing will.
    /// </summary>
    public void OnCloseButtonClicked()
    {
        Debug.Log($"[VectorContextDisplay] Close button 'X' clicked on '{transform.parent?.name}'");
        wasClosedByUser = true;
        isPinned = false;
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
        Hide();
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Last Hover Exited" or "Hover Exited" event.
    /// If pinned, the UI stays visible! If unpinned, the UI hides after a short grace period
    /// unless the user has moved their pointer over the menu card.
    /// </summary>
    public void OnHoverExited()
    {
        if (!gameObject.activeSelf) return;

        // Pinned UI does NOT disappear when hovering off
        if (isPinned)
        {
            Debug.Log($"[VectorContextDisplay] HoverExited on '{transform.parent?.name}' -> Keeping OPEN (Pinned)");
            return;
        }

        // If pointer has already moved over the context menu card, stay open!
        if (_isPointerOverMenu)
        {
            return;
        }

        if (Application.isPlaying)
        {
            if (_delayedHideCoroutine != null) StopCoroutine(_delayedHideCoroutine);
            _delayedHideCoroutine = StartCoroutine(DelayedHideRoutine(0.45f));
        }
        else
        {
            Hide();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _isPointerOverMenu = true;
        if (_delayedHideCoroutine != null)
        {
            StopCoroutine(_delayedHideCoroutine);
            _delayedHideCoroutine = null;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _isPointerOverMenu = false;
        if (gameObject.activeSelf && !isPinned && !wasClosedByUser && Application.isPlaying)
        {
            if (_delayedHideCoroutine != null) StopCoroutine(_delayedHideCoroutine);
            _delayedHideCoroutine = StartCoroutine(DelayedHideRoutine(0.45f));
        }
    }

    private System.Collections.IEnumerator DelayedHideRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!_isPointerOverMenu && !isPinned && gameObject.activeSelf)
        {
            Debug.Log($"[VectorContextDisplay] HoverExited on '{transform.parent?.name}' -> HIDING (Unpinned)");
            Hide();
        }
        _delayedHideCoroutine = null;
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Select Entered" (grip/grab).
    /// Grabbing pins the UI open. If the UI is already open and pinned, grabbing leaves it pinned.
    /// When another object is pinned, any previously pinned context UI is closed.
    /// If the vector is merged into an operand, UI remains permanently closed.
    /// If manipulating the vector head, sleeps the context menu instead.
    /// </summary>
    public void OnSelectEntered()
    {
        if (!GlobalContextEnabled) return;

        // If merged into an operand, UI must remain permanently closed
        if (IsMergedBase())
        {
            return;
        }

        // If the vector head is being manipulated, sleep instead of showing/pinning!
        if (IsAnyVectorHeadSelected())
        {
            SleepForHeadManipulation();
            return;
        }

        if (_isSleepingForHeadManipulation)
        {
            return;
        }

        // If already open and pinned, grabbing leaves it pinned
        if (isPinned && gameObject.activeSelf)
        {
            _currentlyPinnedDisplay = this;
            UpdateCanvasSortingOrder();
            return;
        }

        // Step 3: When this object is pinned, close any previously pinned context UI
        UnpinOtherDisplays();

        // Reset closed state, pin, and show
        wasClosedByUser = false;
        isPinned = true;
        UpdateCanvasSortingOrder();
        Show();
        Debug.Log($"[VectorContextDisplay] Grabbed '{transform.parent?.name}' -> Brought UI back (Pinned)");
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Select Exited" (drop/release).
    /// </summary>
    public void OnSelectExited()
    {
        if (_isSleepingForHeadManipulation && !IsAnyVectorHeadSelected())
        {
            WakeFromHeadSleep();
        }
    }

    /// <summary>
    /// Toggles the pinned/open state of the context UI.
    /// </summary>
    public void TogglePin()
    {
        if (IsMergedBase()) return;

        if (isPinned && gameObject.activeSelf)
        {
            wasClosedByUser = true;
            isPinned = false;
            UpdateCanvasSortingOrder();
            if (_currentlyPinnedDisplay == this)
                _currentlyPinnedDisplay = null;
            Hide();
        }
        else
        {
            UnpinOtherDisplays();
            wasClosedByUser = false;
            isPinned = true;
            UpdateCanvasSortingOrder();
            Show();
        }
    }

    /// <summary>
    /// Explicitly sets the pinned state for this block.
    /// </summary>
    public void SetPinned(bool pinned)
    {
        if (IsMergedBase()) return;

        if (pinned)
        {
            UnpinOtherDisplays();
            isPinned = true;
            UpdateCanvasSortingOrder();
            wasClosedByUser = false;
            Show();
        }
        else
        {
            isPinned = false;
            UpdateCanvasSortingOrder();
            if (_currentlyPinnedDisplay == this)
                _currentlyPinnedDisplay = null;
            wasClosedByUser = true;
            Hide();
        }
    }

    /// <summary>
    /// Explicitly reveals the UI canvas and refreshes its capability values.
    /// </summary>
    public void Show()
    {
        if (!GlobalContextEnabled) return;

        // If merged into an operand, never show
        if (IsMergedBase())
        {
            Hide();
            return;
        }

        if (_isSleepingForHeadManipulation)
        {
            _wasOpenBeforeHeadSleep = true;
            return;
        }

        gameObject.SetActive(true);
        SetVisualsActive(true);
        EnsureRaycaster();
        EnsureLockButtonsExist();
        EnsureOverlayRendering();
        SnapDistanceScaling();
        UpdateBillboardRotation();
        _lastOperandCount = _vectorOp != null && _vectorOp.operands != null ? _vectorOp.operands.Count : -1;
        _lastOp0 = _vectorOp != null && _vectorOp.operands != null && _vectorOp.operands.Count > 0 ? _vectorOp.operands[0] : null;
        _lastOp1 = _vectorOp != null && _vectorOp.operands != null && _vectorOp.operands.Count > 1 ? _vectorOp.operands[1] : null;
        _lastDisplayName = _vectorBase != null ? GetBaseVectorDisplayName(_vectorBase) : null;
        _lastHeadLockedState = _vectorBase != null ? CheckIsHeadLockedBase(_vectorBase) : (_vectorOp != null && CheckIsHeadLockedOp(_vectorOp));
        _lastMoveLockedState = _vectorBase != null ? CheckIsMoveLockedBase(_vectorBase) : (_vectorOp != null && CheckIsMoveLockedOp(_vectorOp));
        UpdateContextUI();
    }

    /// <summary>
    /// Explicitly hides the UI canvas.
    /// </summary>
    public void Hide()
    {
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
        SetVisualsActive(false);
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
    /// Hides and unpins all currently active Context UIs in the scene.
    /// </summary>
    public static void HideAll()
    {
        _currentlyPinnedDisplay = null;
        for (int i = _activeDisplays.Count - 1; i >= 0; i--)
        {
            if (i < _activeDisplays.Count && _activeDisplays[i] != null)
            {
                _activeDisplays[i].isPinned = false;
                _activeDisplays[i].UpdateCanvasSortingOrder();
                _activeDisplays[i].Hide();
            }
        }
    }

    #endregion

    /// <summary>
    /// Ensures that the specified Vector3WorldBase has an active Context Canvas child with VectorContextDisplay,
    /// and that its interactive points (head and handle) are wired to open the context UI on ray hover.
    /// </summary>
    public static VectorContextDisplay EnsureContextDisplayFor(Vector3WorldBase target, Vector3WorldBase templateSource = null)
    {
        if (target == null) return null;

        VectorContextDisplay cloneDisplay = target.GetComponentInChildren<VectorContextDisplay>(true);
        if (cloneDisplay == null)
        {
            VectorContextDisplay sourceDisplay = templateSource != null ? templateSource.GetComponentInChildren<VectorContextDisplay>(true) : null;
            if (sourceDisplay == null)
            {
                // Prefer an existing Vector3WorldBase's context canvas as template so buttons match base vector layout
                var allBases = Object.FindObjectsByType<Vector3WorldBase>(FindObjectsSortMode.None);
                foreach (var b in allBases)
                {
                    if (b != null && b != target)
                    {
                        var d = b.GetComponentInChildren<VectorContextDisplay>(true);
                        if (d != null)
                        {
                            sourceDisplay = d;
                            break;
                        }
                    }
                }
            }
            if (sourceDisplay == null)
                sourceDisplay = Object.FindAnyObjectByType<VectorContextDisplay>();

            if (sourceDisplay != null)
            {
                GameObject canvasGo = Object.Instantiate(sourceDisplay.gameObject, target.transform);
                canvasGo.name = "Context Canvas";
                canvasGo.transform.localPosition = new Vector3(2.8f, 0.8f, 0f);
                canvasGo.transform.localRotation = Quaternion.identity;
                canvasGo.transform.localScale = sourceDisplay.BaseLocalScale;
                canvasGo.SetActive(false); // starts inactive until hovered
                cloneDisplay = canvasGo.GetComponent<VectorContextDisplay>();
            }
        }

        // Ensure VectorHead has an interactable so ray hovering over arrow head opens menu
        Transform headTrans = target.transform.Find("VectorHead");
        if (headTrans != null && headTrans.GetComponent<XRBaseInteractable>() == null)
        {
            if (headTrans.GetComponent<Collider>() == null)
                headTrans.gameObject.AddComponent<SphereCollider>();
            headTrans.gameObject.AddComponent<XRSimpleInteractable>();
        }

        if (cloneDisplay != null)
        {
            cloneDisplay.targetVectorBase = target;
            cloneDisplay.targetVectorOp = null;
            cloneDisplay.FindReferences();
            cloneDisplay.HookInteractables();
            cloneDisplay.UpdateContextUI();
        }

        return cloneDisplay;
    }

    public void FindReferences()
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

        if (_vectorBase != null && _vectorBase.myHandle != null)
        {
            var oldSimple = _vectorBase.myHandle.GetComponent<XRSimpleInteractable>();
            if (oldSimple != null)
            {
                oldSimple.enabled = false;
                if (Application.isPlaying) Destroy(oldSimple);
                else DestroyImmediate(oldSimple);
            }
        }
        if (_vectorOp != null)
        {
            var oldSimple = _vectorOp.GetComponent<XRSimpleInteractable>();
            if (oldSimple != null)
            {
                oldSimple.enabled = false;
                if (Application.isPlaying) Destroy(oldSimple);
                else DestroyImmediate(oldSimple);
            }
        }

        if (bodyText == null)
        {
            bodyText = GetComponentInChildren<TMP_Text>(true);
        }
        if (bodyText != null)
        {
            bodyText.raycastTarget = false; // Never block button raycasts!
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
        if (titleText != null)
        {
            titleText.raycastTarget = false; // Never block button raycasts!
        }

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;

        // Step 2: Remove the 'X' Close Button
        if (panel != null)
        {
            Transform cb = panel.Find("Close Button");
            if (cb != null)
            {
                if (Application.isPlaying)
                {
                    cb.gameObject.SetActive(false);
                    Destroy(cb.gameObject);
                }
                else
                {
                    cb.gameObject.SetActive(false);
                }
            }
        }
        if (closeButton != null)
        {
            closeButton.gameObject.SetActive(false);
            closeButton = null;
        }

        if (panel != null)
        {
            RemoveOverlappingBodyButtons(panel);

            if (lockHeadButton == null)
            {
                Transform lhb = panel.Find("Lock Head Button");
                if (lhb != null && lhb.gameObject.activeSelf) lockHeadButton = lhb.GetComponent<Button>();
            }

            // Check if current lockMoveButton was referencing an overlapping top button
            if (lockMoveButton != null)
            {
                RectTransform mrt = lockMoveButton.GetComponent<RectTransform>();
                if (mrt != null && (mrt.anchorMin.y > 0.5f || mrt.anchoredPosition.y < 0f))
                {
                    lockMoveButton.gameObject.SetActive(false);
                    lockMoveButton = null;
                    lockMoveButtonText = null;
                }
            }

            if (lockMoveButton == null)
            {
                // Find active Move/Body button in the bottom row (anchorMin.y == 0f)
                foreach (Transform child in panel)
                {
                    if (child == null || !child.gameObject.activeSelf) continue;
                    if (child.name.Contains("Move") || child.name.Contains("Body"))
                    {
                        RectTransform crt = child as RectTransform;
                        if (crt != null && crt.anchorMin.y == 0f)
                        {
                            lockMoveButton = child.GetComponent<Button>();
                            if (lockMoveButton != null) break;
                        }
                    }
                }
            }
            if (lockButton == null)
            {
                Transform lb = panel.Find("Lock Button");
                if (lb != null) lockButton = lb.GetComponent<Button>();
            }
            if (snapButton == null)
            {
                Transform sb = panel.Find("Snap Button");
                if (sb == null) sb = panel.Find("Grid Snap Button");
                if (sb != null) snapButton = sb.GetComponent<Button>();
            }
            if (deleteButton == null)
            {
                Transform db = panel.Find("Delete Button");
                if (db != null) deleteButton = db.GetComponent<Button>();
            }
            if (mirrorButton == null)
            {
                Transform mb = panel.Find("Mirror Button");
                if (mb == null) mb = panel.Find("Create Mirror Button");
                if (mb != null) mirrorButton = mb.GetComponent<Button>();
            }
            if (colourButton == null)
            {
                Transform cb = panel.Find("Colour Button");
                if (cb == null) cb = panel.Find("Color Button");
                if (cb != null) colourButton = cb.GetComponent<Button>();
            }
            if (separateButton == null)
            {
                Transform sb = panel.Find("Separate Button");
                if (sb == null) sb = panel.Find("Unmerge Button");
                if (sb != null) separateButton = sb.GetComponent<Button>();
            }
        }
        if (lockHeadButton == null || lockMoveButton == null || snapButton == null || deleteButton == null || mirrorButton == null || colourButton == null || separateButton == null)
        {
            Button[] allBtns = GetComponentsInChildren<Button>(true);
            foreach (var b in allBtns)
            {
                if (lockHeadButton == null && b.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lockHeadButton = b;
                }
                else if (lockMoveButton == null && b.gameObject.name.IndexOf("Move", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lockMoveButton = b;
                }
                else if (snapButton == null && b.gameObject.name.IndexOf("Snap", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    snapButton = b;
                }
                else if (deleteButton == null && b.gameObject.name.IndexOf("Delete", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    deleteButton = b;
                }
                else if (mirrorButton == null && (b.gameObject.name.IndexOf("Mirror", System.StringComparison.OrdinalIgnoreCase) >= 0 || b.gameObject.name.IndexOf("Clone", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    mirrorButton = b;
                }
                else if (colourButton == null && (b.gameObject.name.IndexOf("Colour", System.StringComparison.OrdinalIgnoreCase) >= 0 || b.gameObject.name.IndexOf("Color", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    colourButton = b;
                }
                else if (separateButton == null && (b.gameObject.name.IndexOf("Separate", System.StringComparison.OrdinalIgnoreCase) >= 0 || b.gameObject.name.IndexOf("Unmerge", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    separateButton = b;
                }
                else if (lockButton == null && b.gameObject.name.IndexOf("Lock", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lockButton = b;
                }
            }
        }

        if (lockHeadButton != null && lockHeadButtonText == null)
            lockHeadButtonText = lockHeadButton.GetComponentInChildren<TMP_Text>(true);
        if (lockMoveButton != null && lockMoveButtonText == null)
            lockMoveButtonText = lockMoveButton.GetComponentInChildren<TMP_Text>(true);
        if (snapButton != null && snapButtonText == null)
            snapButtonText = snapButton.GetComponentInChildren<TMP_Text>(true);
        if (deleteButton != null && deleteButtonText == null)
            deleteButtonText = deleteButton.GetComponentInChildren<TMP_Text>(true);
        if (mirrorButton != null && mirrorButtonText == null)
            mirrorButtonText = mirrorButton.GetComponentInChildren<TMP_Text>(true);
        if (colourButton != null && colourButtonText == null)
            colourButtonText = colourButton.GetComponentInChildren<TMP_Text>(true);
        if (separateButton != null && separateButtonText == null)
            separateButtonText = separateButton.GetComponentInChildren<TMP_Text>(true);
        if (swapButton == null && panel != null)
        {
            Transform sb = panel.Find("Swap Button");
            if (sb != null) swapButton = sb.GetComponent<Button>();
        }
        if (swapButton != null && swapButtonText == null)
            swapButtonText = swapButton.GetComponentInChildren<TMP_Text>(true);

        if (_vectorOp != null)
        {
            // Operations never have a Lock Head Button or Colour Button
            if (lockHeadButton != null)
            {
                lockHeadButton.gameObject.SetActive(false);
                lockHeadButton = null;
                lockHeadButtonText = null;
            }
            if (colourButton != null)
            {
                colourButton.gameObject.SetActive(false);
                colourButton = null;
                colourButtonText = null;
            }
            if (lockButton != null)
            {
                lockButton = null;
                lockButtonText = null;
            }
        }
        else
        {
            // Base vectors never have a Separate Button or Swap Button
            if (separateButton != null)
            {
                separateButton.gameObject.SetActive(false);
                separateButton = null;
                separateButtonText = null;
            }
            if (swapButton != null)
            {
                swapButton.gameObject.SetActive(false);
                swapButton = null;
                swapButtonText = null;
            }
            if (lockButton == null)
                lockButton = lockHeadButton;
            if (lockButtonText == null)
                lockButtonText = lockHeadButtonText;
        }

        EnsureRaycaster();
        EnsureBackgroundCardStyling();
        EnsureLockButtonsExist();
        EnsureOverlayRendering();
    }

    private static Material _cachedNoZTestMaterial;
    private static Material _cachedTmpOverlayMaterial;

    public static Material GetOrCreateNoZTestMaterial()
    {
        if (_cachedNoZTestMaterial != null) return _cachedNoZTestMaterial;

#if UNITY_EDITOR
        _cachedNoZTestMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Materials/UI-NoZTest.mat");
        if (_cachedNoZTestMaterial != null) return _cachedNoZTestMaterial;
#endif
        Shader s = Shader.Find("UI/NoZTest");
        if (s != null)
        {
            _cachedNoZTestMaterial = new Material(s) { name = "UI-NoZTest (Runtime Instance)" };
        }
        return _cachedNoZTestMaterial;
    }

    public static Material GetOrCreateTmpOverlayMaterial()
    {
        if (_cachedTmpOverlayMaterial != null) return _cachedTmpOverlayMaterial;

#if UNITY_EDITOR
        _cachedTmpOverlayMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/LiberationSans SDF - Overlay.mat");
        if (_cachedTmpOverlayMaterial != null) return _cachedTmpOverlayMaterial;
#endif
        _cachedTmpOverlayMaterial = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Overlay");
        if (_cachedTmpOverlayMaterial != null) return _cachedTmpOverlayMaterial;

        Shader overlayShader = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay") ?? Shader.Find("TextMeshPro/Distance Field Overlay");
        if (overlayShader != null)
        {
            _cachedTmpOverlayMaterial = new Material(overlayShader) { name = "LiberationSans SDF - Overlay (Runtime Instance)" };
        }
        return _cachedTmpOverlayMaterial;
    }

    /// <summary>
    /// Updates the canvas sorting order so that a pinned UI has absolute precedence
    /// (renders in front and takes raycast priority) over any transient hovered UI.
    /// Pinned = canvasSortingOrder + pinnedSortingOrderBoost (30100), Hovered = canvasSortingOrder (30000).
    /// </summary>
    public void UpdateCanvasSortingOrder()
    {
        if (!forceOverlayRendering) return;

        var canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>() ?? GetComponentInChildren<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = isPinned ? (canvasSortingOrder + pinnedSortingOrderBoost) : canvasSortingOrder;
        }
    }

    /// <summary>
    /// Step 4: Ensures the Context UI canvas renders on top of all 3D scene objects (never obstructed)
    /// and uses a solid background + overlay shaders so text from other objects cannot bleed through.
    /// </summary>
    public void EnsureOverlayRendering()
    {
        if (!forceOverlayRendering) return;

        // 1. Force Canvas sorting order and apply pinned precedence boost
        UpdateCanvasSortingOrder();

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel == null) return;

        Material noZTestMat = GetOrCreateNoZTestMaterial();
        Material tmpOverlayMat = GetOrCreateTmpOverlayMaterial();

        // 2. Ensure solid 100% opacity dark slate card background with NoZTest material
        Image bgImage = panel.GetComponent<Image>();
        if (bgImage != null)
        {
            bgImage.color = new Color(0.08f, 0.10f, 0.14f, 1.0f);
            if (bgImage.sprite != null)
            {
                bgImage.type = Image.Type.Sliced;
            }
            if (noZTestMat != null)
            {
                bgImage.material = noZTestMat;
            }
        }

        // 3. Apply NoZTest material to all other Images inside this Canvas (e.g. Lock Button)
        if (noZTestMat != null)
        {
            Image[] allImages = GetComponentsInChildren<Image>(true);
            foreach (var img in allImages)
            {
                if (img != null && img != bgImage)
                {
                    img.material = noZTestMat;
                }
            }
        }

        // 4. Apply TMP Overlay material (ZTest Always) to all TMP text components
        if (tmpOverlayMat != null)
        {
            TMP_Text[] allTmps = GetComponentsInChildren<TMP_Text>(true);
            foreach (var t in allTmps)
            {
                if (t != null)
                {
                    t.fontSharedMaterial = tmpOverlayMat;
                }
            }
        }
    }

    /// <summary>
    /// Step 1: Ensures the Context UI card background is high contrast (100% solid opacity dark slate)
    /// with a subtle, crisp rounded border outline so it stands out cleanly against 3D objects in VR.
    /// </summary>
    private void EnsureBackgroundCardStyling()
    {
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            return;
#endif
        if (!gameObject.scene.IsValid() || gameObject.scene.rootCount == 0)
            return;

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel == null) return;

        Image bgImage = panel.GetComponent<Image>();
        if (bgImage != null)
        {
            // 100% solid opacity dark slate (RGB: 20, 26, 36) prevents 3D scene from bleeding through
            bgImage.color = new Color(0.08f, 0.10f, 0.14f, 1.0f);
            bgImage.raycastTarget = true;
            if (bgImage.sprite != null)
            {
                bgImage.type = Image.Type.Sliced;
            }
        }

        // Crisp rounded border outline framing the card in VR space
        Outline outline = panel.GetComponent<Outline>();
        if (outline == null)
        {
            outline = panel.gameObject.AddComponent<Outline>();
        }
        outline.effectColor = new Color(0.38f, 0.48f, 0.62f, 0.40f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        outline.enabled = true;
    }

    private void EnsureRaycaster()
    {
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            return;
#endif
        if (!gameObject.scene.IsValid() || gameObject.scene.rootCount == 0)
            return;

        UpdateCanvasSortingOrder();

        var canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>() ?? GetComponentInChildren<Canvas>();
        if (canvas != null)
        {
            if (canvas.worldCamera == null)
            {
                canvas.worldCamera = GetTargetCamera();
            }

            var raycaster = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
            if (raycaster == null)
            {
                raycaster = canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            raycaster.checkFor3DOcclusion = false; // Never let 3D block colliders block UI clicks
            raycaster.checkFor2DOcclusion = false;
            raycaster.ignoreReversedGraphics = false;

            // Disable standard GraphicRaycaster if present so it does not conflict with TrackedDeviceGraphicRaycaster
            var stdRaycaster = canvas.GetComponent<GraphicRaycaster>();
            if (stdRaycaster != null && stdRaycaster.GetType() == typeof(GraphicRaycaster))
            {
                stdRaycaster.enabled = false;
            }
        }
    }

    private static readonly System.Collections.Generic.HashSet<Vector3WorldBase> _moveLockedBases = new();
    private static readonly System.Collections.Generic.HashSet<Vector3WorldOp> _moveLockedOps = new();

    private static readonly System.Collections.Generic.HashSet<Vector3WorldBase> _snapEnabledBases = new();
    private static readonly System.Collections.Generic.HashSet<Vector3WorldOp> _snapDisabledOps = new();

    private static readonly System.Collections.Generic.Dictionary<Vector3WorldBase, Vector3> _lockedBasePositions = new();
    private static readonly System.Collections.Generic.Dictionary<Vector3WorldBase, Quaternion> _lockedBaseRotations = new();
    private static readonly System.Collections.Generic.Dictionary<GameObject, Vector3> _lockedHandlePositions = new();
    private static readonly System.Collections.Generic.Dictionary<GameObject, Quaternion> _lockedHandleRotations = new();

    private static readonly System.Collections.Generic.Dictionary<Vector3WorldOp, Vector3> _lockedOpPositions = new();
    private static readonly System.Collections.Generic.Dictionary<Vector3WorldOp, Quaternion> _lockedOpRotations = new();

    /// <summary>
    /// Enforces frozen position and rotation on all move-locked bases and operation blocks.
    /// Called every frame in LateUpdate to guarantee immovability even under physics or hand forces.
    /// </summary>
    public static void EnforceMoveLocks()
    {
        if (_moveLockedBases.Count > 0)
        {
            foreach (var wb in _moveLockedBases)
            {
                if (wb == null) continue;

                if (_lockedBasePositions.TryGetValue(wb, out Vector3 basePos))
                    wb.transform.position = basePos;
                if (_lockedBaseRotations.TryGetValue(wb, out Quaternion baseRot))
                    wb.transform.rotation = baseRot;

                if (wb.myHandle != null)
                {
                    if (_lockedHandlePositions.TryGetValue(wb.myHandle, out Vector3 handlePos))
                        wb.myHandle.transform.position = handlePos;
                    if (_lockedHandleRotations.TryGetValue(wb.myHandle, out Quaternion handleRot))
                        wb.myHandle.transform.rotation = handleRot;

                    var handleRbs = wb.myHandle.GetComponentsInChildren<Rigidbody>(true);
                    foreach (var rb in handleRbs)
                    {
                        if (rb != null)
                        {
                            rb.linearVelocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }
                    }
                }

                var rootRbs = wb.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in rootRbs)
                {
                    if (rb != null && rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }
            }
        }

        if (_moveLockedOps.Count > 0)
        {
            foreach (var op in _moveLockedOps)
            {
                if (op == null) continue;

                if (_lockedOpPositions.TryGetValue(op, out Vector3 opPos))
                    op.transform.position = opPos;
                if (_lockedOpRotations.TryGetValue(op, out Quaternion opRot))
                    op.transform.rotation = opRot;

                var rbs = op.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in rbs)
                {
                    if (rb != null && rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }

                op.TrackOperands();
            }
        }
    }

    /// <summary>
    /// Returns true if the vector base's head (values) is locked.
    /// </summary>
    public static bool CheckIsHeadLockedBase(Vector3WorldBase wb)
    {
        return HammerLock.IsVectorLocked(wb);
    }

    /// <summary>
    /// Returns true if the vector base's movement (handle) is locked.
    /// </summary>
    public static bool CheckIsMoveLockedBase(Vector3WorldBase wb)
    {
        return wb != null && _moveLockedBases.Contains(wb);
    }

    /// <summary>
    /// Returns true if either head or movement is locked.
    /// </summary>
    public static bool CheckIsLockedBase(Vector3WorldBase wb)
    {
        return CheckIsHeadLockedBase(wb) || CheckIsMoveLockedBase(wb);
    }

    /// <summary>
    /// Returns true if all operands in the operation block have their heads locked.
    /// </summary>
    public static bool CheckIsHeadLockedOp(Vector3WorldOp op)
    {
        if (op == null || op.operands == null || op.operands.Count == 0) return false;
        foreach (var operand in op.operands)
        {
            if (operand != null && !CheckIsHeadLockedBase(operand))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Returns true if the operation block's movement is locked.
    /// </summary>
    public static bool CheckIsMoveLockedOp(Vector3WorldOp op)
    {
        return op != null && _moveLockedOps.Contains(op);
    }

    /// <summary>
    /// Returns true if the operation block is locked.
    /// </summary>
    public static bool CheckIsLockedOp(Vector3WorldOp op)
    {
        return CheckIsMoveLockedOp(op);
    }

    /// <summary>
    /// Returns true if snap-to-grid is enabled for this specific Vector3WorldBase.
    /// Defaults to false (off).
    /// </summary>
    public static bool IsSnapEnabled(Vector3WorldBase wb)
    {
        if (wb == null) return false;
        var snapComp = wb.GetComponent<BaseVectorGridSnap>();
        if (snapComp != null) return snapComp.isSnapEnabled;
        return _snapEnabledBases.Contains(wb);
    }

    /// <summary>
    /// Returns true if snap-to-grid is enabled for this specific Vector3WorldOp.
    /// Defaults to true.
    /// </summary>
    public static bool IsSnapEnabled(Vector3WorldOp op)
    {
        if (op == null) return false;
        return !_snapDisabledOps.Contains(op);
    }

    /// <summary>
    /// Toggles snap-to-grid on/off for this specific Vector3WorldBase.
    /// </summary>
    public static void SetSnapEnabled(Vector3WorldBase wb, bool enabled)
    {
        if (wb == null) return;
        if (enabled) _snapEnabledBases.Add(wb);
        else _snapEnabledBases.Remove(wb);

        var snapComp = wb.GetComponent<BaseVectorGridSnap>() ?? wb.gameObject.AddComponent<BaseVectorGridSnap>();
        snapComp.SetSnap(enabled);

        ApplySnapState(wb);
    }

    /// <summary>
    /// Toggles snap-to-grid on/off for this specific Vector3WorldOp.
    /// </summary>
    public static void SetSnapEnabled(Vector3WorldOp op, bool enabled)
    {
        if (op == null) return;
        if (enabled) _snapDisabledOps.Remove(op);
        else _snapDisabledOps.Add(op);

        ApplySnapState(op);
    }

    private static void ApplySnapState(Vector3WorldBase wb)
    {
        if (wb == null) return;
        bool enabled = IsSnapEnabled(wb);

        var snapComp = wb.GetComponent<BaseVectorGridSnap>() ?? wb.gameObject.AddComponent<BaseVectorGridSnap>();
        snapComp.SetSnap(enabled);

        if (wb.myHandle != null)
        {
            var vis = wb.myHandle.GetComponent<MovementGridVisualiser>();
            if (vis != null)
            {
                vis.enabled = enabled;
            }

            var transformer = wb.myHandle.GetComponent<GridSnapGrabTransformer>();
            if (transformer != null)
            {
                transformer.snapPosition = enabled;
            }
        }
    }

    private static void ApplySnapState(Vector3WorldOp op)
    {
        if (op == null) return;
        bool enabled = IsSnapEnabled(op);

        var vis = op.GetComponent<MovementGridVisualiser>();
        if (vis != null)
        {
            vis.enabled = enabled && SnapGridManager.GlobalSnapEnabled;
        }

        var transformer = op.GetComponent<GridSnapGrabTransformer>();
        if (transformer != null)
        {
            transformer.snapPosition = enabled;
        }
    }

    /// <summary>
    /// Checks whether snapping is enabled for the vector base/op associated with this GameObject.
    /// </summary>
    public static bool IsSnapEnabledForGameObject(GameObject go)
    {
        if (go == null) return true;

        var op = go.GetComponent<Vector3WorldOp>() ?? go.GetComponentInParent<Vector3WorldOp>();
        if (op != null) return IsSnapEnabled(op);

        var wb = go.GetComponent<Vector3WorldBase>() ?? go.GetComponentInParent<Vector3WorldBase>();
        if (wb != null) return IsSnapEnabled(wb);

        foreach (var display in _activeDisplays)
        {
            if (display != null && display._vectorBase != null && display._vectorBase.myHandle == go)
                return IsSnapEnabled(display._vectorBase);
            if (display != null && display._vectorOp != null && display._vectorOp.gameObject == go)
                return IsSnapEnabled(display._vectorOp);
        }

        var allBases = Object.FindObjectsByType<Vector3WorldBase>(FindObjectsSortMode.None);
        foreach (var b in allBases)
        {
            if (b != null && b.myHandle == go)
                return IsSnapEnabled(b);
        }

        return true;
    }

    /// <summary>
    /// Locks or unlocks the vector head (values cannot be manipulated).
    /// </summary>
    public static void SetHeadLockedBase(Vector3WorldBase wb, bool locked)
    {
        if (wb == null) return;
        HammerLock.SetVectorLocked(wb, locked);
        Debug.Log($"[VectorContextDisplay] Set Head Lock on Base '{wb.name}' -> {(locked ? "LOCKED" : "UNLOCKED")}");
    }

    private class PreventSelectFilter : IXRSelectFilter
    {
        public static readonly PreventSelectFilter Instance = new();
        public bool canProcess => true;
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => false;
    }

    /// <summary>
    /// Locks or unlocks the vector movement (entire vector cannot be moved).
    /// </summary>
    public static void SetMoveLockedBase(Vector3WorldBase wb, bool locked)
    {
        if (wb == null) return;

        if (locked)
        {
            if (!_moveLockedBases.Contains(wb))
                _moveLockedBases.Add(wb);

            _lockedBasePositions[wb] = wb.transform.position;
            _lockedBaseRotations[wb] = wb.transform.rotation;

            // 1. Prevent grabbing on VectorBase Handle so it cannot be moved
            if (wb.myHandle != null)
            {
                // Clean up any stray XRSimpleInteractable from previous bug
                var oldSimple = wb.myHandle.GetComponent<XRSimpleInteractable>();
                if (oldSimple != null)
                {
                    oldSimple.enabled = false;
                    if (Application.isPlaying) Destroy(oldSimple);
                    else DestroyImmediate(oldSimple);
                }

                _lockedHandlePositions[wb.myHandle] = wb.myHandle.transform.position;
                _lockedHandleRotations[wb.myHandle] = wb.myHandle.transform.rotation;

                var handleGrabs = wb.myHandle.GetComponentsInChildren<XRGrabInteractable>(true);
                foreach (var grab in handleGrabs)
                {
                    if (grab != null)
                    {
                        if (grab.isSelected && grab.interactionManager != null)
                        {
                            grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
                        }

                        // Keep grab enabled so colliders stay permanently registered in XRInteractionManager
                        grab.enabled = true;
                        grab.trackPosition = false;
                        grab.trackRotation = false;
                        grab.trackScale = false;
                        grab.throwOnDetach = false;

                        grab.selectFilters.Remove(PreventSelectFilter.Instance);
                        grab.selectFilters.Add(PreventSelectFilter.Instance);
                    }
                }

                var handleRbs = wb.myHandle.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in handleRbs)
                {
                    if (rb != null)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = true;
                        rb.constraints = RigidbodyConstraints.FreezeAll;
                    }
                }
            }

            // 2. Also prevent grab on root wb and children (except Head)
            var rootGrabs = wb.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (var grab in rootGrabs)
            {
                if (grab != null)
                {
                    if (grab.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (grab.isSelected && grab.interactionManager != null)
                    {
                        grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
                    }

                    grab.enabled = true;
                    grab.trackPosition = false;
                    grab.trackRotation = false;
                    grab.trackScale = false;
                    grab.throwOnDetach = false;

                    grab.selectFilters.Remove(PreventSelectFilter.Instance);
                    grab.selectFilters.Add(PreventSelectFilter.Instance);
                }
            }

            var rootRbs = wb.GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in rootRbs)
            {
                if (rb != null)
                {
                    if (rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                    rb.constraints = RigidbodyConstraints.FreezeAll;
                }
            }

            Debug.Log($"[VectorContextDisplay] Set Move Lock on Base '{wb.name}' -> LOCKED at pos {_lockedBasePositions[wb]}");
        }
        else
        {
            _moveLockedBases.Remove(wb);
            _lockedBasePositions.Remove(wb);
            _lockedBaseRotations.Remove(wb);

            if (wb.myHandle != null)
            {
                // Clean up any stray XRSimpleInteractable from previous bug
                var oldSimple = wb.myHandle.GetComponent<XRSimpleInteractable>();
                if (oldSimple != null)
                {
                    oldSimple.enabled = false;
                    if (Application.isPlaying) Destroy(oldSimple);
                    else DestroyImmediate(oldSimple);
                }

                _lockedHandlePositions.Remove(wb.myHandle);
                _lockedHandleRotations.Remove(wb.myHandle);

                var handleGrabs = wb.myHandle.GetComponentsInChildren<XRGrabInteractable>(true);
                foreach (var grab in handleGrabs)
                {
                    if (grab != null)
                    {
                        // Ensure fresh registration with XRInteractionManager in case collider was unregistered
                        if (grab.interactionManager != null)
                        {
                            grab.interactionManager.UnregisterInteractable((IXRInteractable)grab);
                            grab.enabled = true;
                            grab.interactionManager.RegisterInteractable((IXRInteractable)grab);
                        }
                        else
                        {
                            grab.enabled = true;
                        }

                        grab.trackPosition = true;
                        grab.trackRotation = true;
                        grab.trackScale = true;
                        grab.throwOnDetach = false;

                        grab.selectFilters.Remove(PreventSelectFilter.Instance);
                    }
                }

                var handleRbs = wb.myHandle.GetComponentsInChildren<Rigidbody>(true);
                foreach (var rb in handleRbs)
                {
                    if (rb != null)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.isKinematic = false;
                        rb.constraints = RigidbodyConstraints.FreezeRotation;
                    }
                }
            }

            var rootGrabs = wb.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (var grab in rootGrabs)
            {
                if (grab != null)
                {
                    if (grab.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (grab.interactionManager != null)
                    {
                        grab.interactionManager.UnregisterInteractable((IXRInteractable)grab);
                        grab.enabled = true;
                        grab.interactionManager.RegisterInteractable((IXRInteractable)grab);
                    }
                    else
                    {
                        grab.enabled = true;
                    }

                    grab.trackPosition = true;
                    grab.trackRotation = true;
                    grab.trackScale = true;
                    grab.throwOnDetach = false;

                    grab.selectFilters.Remove(PreventSelectFilter.Instance);
                }
            }

            var rootRbs = wb.GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in rootRbs)
            {
                if (rb != null)
                {
                    if (rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = false;
                    rb.constraints = RigidbodyConstraints.None;
                }
            }

            Debug.Log($"[VectorContextDisplay] Set Move Lock on Base '{wb.name}' -> UNLOCKED");
        }
    }

    /// <summary>
    /// Locks or unlocks movement on an operation block.
    /// </summary>
    public static void SetMoveLockedOp(Vector3WorldOp op, bool locked)
    {
        if (op == null) return;

        // Clean up any stray XRSimpleInteractable from previous bug
        var oldSimple = op.GetComponent<XRSimpleInteractable>();
        if (oldSimple != null)
        {
            oldSimple.enabled = false;
            if (Application.isPlaying) Destroy(oldSimple);
            else DestroyImmediate(oldSimple);
        }

        if (locked)
        {
            if (!_moveLockedOps.Contains(op))
                _moveLockedOps.Add(op);

            _lockedOpPositions[op] = op.transform.position;
            _lockedOpRotations[op] = op.transform.rotation;

            var grabs = op.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (var g in grabs)
            {
                if (g != null)
                {
                    if (g.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (g.isSelected && g.interactionManager != null)
                    {
                        g.interactionManager.CancelInteractableSelection((IXRSelectInteractable)g);
                    }

                    g.enabled = true;
                    g.trackPosition = false;
                    g.trackRotation = false;
                    g.trackScale = false;
                    g.throwOnDetach = false;

                    g.selectFilters.Remove(PreventSelectFilter.Instance);
                    g.selectFilters.Add(PreventSelectFilter.Instance);
                }
            }

            var rbs = op.GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in rbs)
            {
                if (rb != null)
                {
                    if (rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                    rb.constraints = RigidbodyConstraints.FreezeAll;
                }
            }

            Debug.Log($"[VectorContextDisplay] Set Move Lock on Op '{op.name}' -> LOCKED at pos {_lockedOpPositions[op]}");
        }
        else
        {
            _moveLockedOps.Remove(op);
            _lockedOpPositions.Remove(op);
            _lockedOpRotations.Remove(op);

            var grabs = op.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (var g in grabs)
            {
                if (g != null)
                {
                    if (g.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (g.interactionManager != null)
                    {
                        g.interactionManager.UnregisterInteractable((IXRInteractable)g);
                        g.enabled = true;
                        g.interactionManager.RegisterInteractable((IXRInteractable)g);
                    }
                    else
                    {
                        g.enabled = true;
                    }

                    g.trackPosition = true;
                    g.trackRotation = true;
                    g.trackScale = true;
                    g.throwOnDetach = false;

                    g.selectFilters.Remove(PreventSelectFilter.Instance);
                }
            }

            var rbs = op.GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in rbs)
            {
                if (rb != null)
                {
                    if (rb.gameObject.name.IndexOf("Head", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = false;
                    rb.constraints = RigidbodyConstraints.FreezeRotation;
                }
            }

            Debug.Log($"[VectorContextDisplay] Set Move Lock on Op '{op.name}' -> UNLOCKED");
        }
    }

    /// <summary>
    /// Locks or unlocks heads of all merged operands inside an operation block.
    /// </summary>
    public static void SetHeadLockedOp(Vector3WorldOp op, bool locked)
    {
        if (op == null || op.operands == null) return;
        foreach (var operand in op.operands)
        {
            if (operand != null)
                SetHeadLockedBase(operand, locked);
        }
    }

    public static void SetVectorOpLocked(Vector3WorldOp op, bool locked)
    {
        SetMoveLockedOp(op, locked);
    }

    private static void SafeDestroyButton(Transform panel, string buttonName)
    {
        if (panel == null) return;
        Transform btn = panel.Find(buttonName);
        if (btn == null) return;

        if (Application.isPlaying)
        {
            Destroy(btn.gameObject);
        }
        else
        {
#if UNITY_EDITOR
            // Schedule destruction outside of OnValidate callback
            GameObject go = btn.gameObject;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (go != null)
                {
                    UnityEditor.Undo.DestroyObjectImmediate(go);
                }
            };
#else
            DestroyImmediate(btn.gameObject);
#endif
        }
    }

    /// <summary>
    /// Removes any legacy buttons overlapping with the top body text area (y = -38f),
    /// ensuring only the modern bottom-row action buttons remain.
    /// </summary>
    private static void RemoveOverlappingBodyButtons(Transform panel)
    {
        if (panel == null) return;

        var toDestroy = new System.Collections.Generic.List<GameObject>();
        for (int i = 0; i < panel.childCount; i++)
        {
            Transform child = panel.GetChild(i);
            if (child == null) continue;

            string cName = child.name;
            if (cName == "TitleText" || cName == "BodyText" || cName == "Text" || cName == "Border")
                continue;

            RectTransform rt = child as RectTransform;
            if (rt == null) continue;

            // Check if this button is positioned in the upper text region (anchor top or negative y offset from top)
            bool isTopAnchored = rt.anchorMin.y >= 0.8f && rt.anchorMax.y >= 0.8f;
            bool isLegacyTopPosition = rt.anchoredPosition.y <= -20f && rt.anchoredPosition.y >= -60f;
            bool isButtonLike = child.GetComponent<Button>() != null || cName.Contains("Lock") || cName.Contains("Move") || cName.Contains("Head") || cName.Contains("Button");

            if ((isTopAnchored && isLegacyTopPosition) || (isButtonLike && rt.anchoredPosition.y < 0f && isTopAnchored))
            {
                toDestroy.Add(child.gameObject);
            }
        }

        foreach (var go in toDestroy)
        {
            if (go != null)
            {
                go.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.delayCall += () =>
                    {
                        if (go != null)
                        {
                            UnityEditor.Undo.DestroyObjectImmediate(go);
                        }
                    };
#else
                    DestroyImmediate(go);
#endif
                }
            }
        }
    }

    /// <summary>
    /// Automatically ensures both interactive Lock buttons (Head vs Move) exist side-by-side and are fully wired.
    /// </summary>
    public void EnsureLockButtonsExist()
    {
#if UNITY_EDITOR
        if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject))
            return;
#endif
        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel == null) return;

        RemoveOverlappingBodyButtons(panel);

        // If this context display is for a Vector Base, ensure Lock Head, Lock Body, Snap, Delete, Colour, and Mirror buttons exist in the interactive section
        if (_vectorBase != null || GetComponentInParent<Vector3WorldBase>() != null)
        {
            SafeDestroyButton(panel, "Lock Button");
            SafeDestroyButton(panel, "Separate Button");
            SafeDestroyButton(panel, "Swap Button");
            lockButton = null;
            if (separateButton != null)
            {
                separateButton.gameObject.SetActive(false);
                separateButton = null;
                separateButtonText = null;
            }
            if (swapButton != null)
            {
                swapButton.gameObject.SetActive(false);
                swapButton = null;
                swapButtonText = null;
            }

            EnsureBaseLockHeadButton(panel);
            EnsureBaseLockBodyButton(panel);
            EnsureBaseSnapButton(panel);
            EnsureBaseDeleteButton(panel);
            EnsureBaseColourButton(panel);
            EnsureBaseMirrorButton(panel);
            return;
        }

        // For Vector Operations (e.g. Cross Product Operation):
        // STRICT REQUIREMENT: DO NOT INCLUDE LOCK HEAD BUTTON OR COLOUR BUTTON!
        SafeDestroyButton(panel, "Lock Head Button");
        SafeDestroyButton(panel, "Lock Button");
        SafeDestroyButton(panel, "Colour Button");
        if (lockHeadButton != null)
        {
            lockHeadButton.gameObject.SetActive(false);
            lockHeadButton = null;
            lockHeadButtonText = null;
        }
        if (colourButton != null)
        {
            colourButton.gameObject.SetActive(false);
            colourButton = null;
            colourButtonText = null;
        }
        if (lockButton != null)
        {
            lockButton = null;
            lockButtonText = null;
        }

        // Adjust Canvas size for 260x260 card
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        EnsureOpLockBodyButton(panel);
        EnsureOpSnapButton(panel);
        EnsureOpSwapButton(panel);
        EnsureOpDeleteButton(panel);
        EnsureOpSeparateButton(panel);
        EnsureOpMirrorButton(panel);

        if (titleText != null)
        {
            RectTransform tRt = titleText.GetComponent<RectTransform>();
            if (tRt != null)
            {
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.anchoredPosition = new Vector2(0f, -12f);
                tRt.sizeDelta = new Vector2(-24f, 26f);
            }
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.fontSize = 13f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.raycastTarget = false;
        }

        if (bodyText != null)
        {
            RectTransform bodyRt = bodyText.GetComponent<RectTransform>();
            if (bodyRt != null)
            {
                bodyRt.anchorMin = new Vector2(0f, 1f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.pivot = new Vector2(0.5f, 1f);
                bodyRt.anchoredPosition = new Vector2(0f, -38f);
                bodyRt.sizeDelta = new Vector2(-24f, 85f);
            }
            bodyText.fontSize = 11.5f;
            bodyText.enableAutoSizing = false;
            bodyText.lineSpacing = 4f;
            bodyText.raycastTarget = false;
        }
    }

    private void EnsureLockButtonExists()
    {
        EnsureLockButtonsExist();
    }

    private void EnsureBaseLockHeadButton(Transform panel)
    {
        if (lockHeadButton == null)
        {
            Transform existing = panel.Find("Lock Head Button");
            if (existing != null) lockHeadButton = existing.GetComponent<Button>();
        }

        // Adjust Canvas size for Base Vector card with 3 button rows
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.sizeDelta.y < 260f)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        if (lockHeadButton == null)
        {
            GameObject btnGo = new GameObject("Lock Head Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 82f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.20f, 0.83f, 0.60f, 0.6f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Head:</b> <color=#34D399>Unlocked</color>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            lockHeadButton = btn;
            lockHeadButtonText = tmp;
        }
        else
        {
            lockHeadButton.gameObject.name = "Lock Head Button";
            RectTransform rt = lockHeadButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = lockHeadButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }

            Outline outline = lockHeadButton.GetComponent<Outline>() ?? lockHeadButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            var colors = lockHeadButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            lockHeadButton.colors = colors;
        }

        if (lockHeadButton != null)
        {
            lockHeadButton.onClick.RemoveListener(OnLockHeadButtonClicked);
            lockHeadButton.onClick.AddListener(OnLockHeadButtonClicked);
            if (lockHeadButtonText == null) lockHeadButtonText = lockHeadButton.GetComponentInChildren<TMP_Text>(true);
            if (lockHeadButtonText != null)
            {
                lockHeadButtonText.raycastTarget = false;
                lockHeadButtonText.alignment = TextAlignmentOptions.Center;
                lockHeadButtonText.enableAutoSizing = true;
                lockHeadButtonText.fontSizeMin = 9f;
                lockHeadButtonText.fontSizeMax = 12f;
            }
        }

        bool isHeadLocked = _vectorBase != null && CheckIsHeadLockedBase(_vectorBase);
        UpdateBaseLockHeadVisuals(isHeadLocked);
    }

    private void EnsureBaseLockBodyButton(Transform panel)
    {
        if (lockMoveButton == null)
        {
            Transform existing = panel.Find("Lock Body Button");
            if (existing == null) existing = panel.Find("Lock Move Button");
            if (existing != null) lockMoveButton = existing.GetComponent<Button>();
        }

        // Adjust Canvas size for Base Vector card with 3 button rows
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.sizeDelta.y < 260f)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        if (lockMoveButton == null)
        {
            GameObject btnGo = new GameObject("Lock Body Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 82f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.20f, 0.83f, 0.60f, 0.6f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Body:</b> <color=#34D399>Unlocked</color>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            lockMoveButton = btn;
            lockMoveButtonText = tmp;
        }
        else
        {
            lockMoveButton.gameObject.name = "Lock Body Button";
            RectTransform rt = lockMoveButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = lockMoveButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }

            Outline outline = lockMoveButton.GetComponent<Outline>() ?? lockMoveButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            var colors = lockMoveButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            lockMoveButton.colors = colors;
        }

        if (lockMoveButton != null)
        {
            lockMoveButton.onClick.RemoveListener(OnLockBodyButtonClicked);
            lockMoveButton.onClick.AddListener(OnLockBodyButtonClicked);
            if (lockMoveButtonText == null) lockMoveButtonText = lockMoveButton.GetComponentInChildren<TMP_Text>(true);
            if (lockMoveButtonText != null)
            {
                lockMoveButtonText.raycastTarget = false;
                lockMoveButtonText.alignment = TextAlignmentOptions.Center;
                lockMoveButtonText.enableAutoSizing = true;
                lockMoveButtonText.fontSizeMin = 9f;
                lockMoveButtonText.fontSizeMax = 12f;
            }
        }

        bool isMoveLocked = _vectorBase != null && CheckIsMoveLockedBase(_vectorBase);
        UpdateBaseLockBodyVisuals(isMoveLocked);
    }

    private void EnsureBaseSnapButton(Transform panel)
    {
        if (snapButton == null)
        {
            Transform existing = panel.Find("Snap Button");
            if (existing == null) existing = panel.Find("Grid Snap Button");
            if (existing != null) snapButton = existing.GetComponent<Button>();
        }

        // Adjust Canvas size for Base Vector card with 3 button rows
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.sizeDelta.y < 260f)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        if (snapButton == null)
        {
            GameObject btnGo = new GameObject("Snap Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 48f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.10f, 0.12f, 0.16f, 0.85f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.40f, 0.50f, 0.4f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Snap:</b> <color=#94A3B8>Off</color>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 11f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            snapButton = btn;
            snapButtonText = tmp;
        }
        else
        {
            snapButton.gameObject.name = "Snap Button";
            RectTransform rt = snapButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        if (snapButton != null)
        {
            snapButton.onClick.RemoveListener(OnSnapButtonClicked);
            snapButton.onClick.AddListener(OnSnapButtonClicked);
            if (snapButtonText == null) snapButtonText = snapButton.GetComponentInChildren<TMP_Text>(true);
            if (snapButtonText != null)
            {
                snapButtonText.raycastTarget = false;
                snapButtonText.alignment = TextAlignmentOptions.Center;
                snapButtonText.enableAutoSizing = true;
                snapButtonText.fontSizeMin = 8f;
                snapButtonText.fontSizeMax = 11f;
            }
        }

        bool isSnapOn = _vectorBase != null && IsSnapEnabled(_vectorBase);
        UpdateBaseSnapButtonVisuals(isSnapOn);
    }

    private void EnsureBaseDeleteButton(Transform panel)
    {
        if (deleteButton == null)
        {
            Transform existing = panel.Find("Delete Button");
            if (existing != null) deleteButton = existing.GetComponent<Button>();
        }

        // Adjust Canvas size for Base Vector card with 3 button rows
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.sizeDelta.y < 260f)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        if (deleteButton == null)
        {
            GameObject btnGo = new GameObject("Delete Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 48f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.20f, 0.08f, 0.08f, 0.90f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.85f, 0.28f, 0.28f, 0.55f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
            colors.pressedColor = new Color(0.12f, 0.05f, 0.05f, 1f);
            colors.selectedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b><color=#F87171>Delete</color></b>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            deleteButton = btn;
            deleteButtonText = tmp;
        }
        else
        {
            deleteButton.gameObject.name = "Delete Button";
            RectTransform rt = deleteButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        if (deleteButton != null)
        {
            deleteButton.onClick.RemoveListener(OnDeleteButtonClicked);
            deleteButton.onClick.AddListener(OnDeleteButtonClicked);
            if (deleteButtonText == null) deleteButtonText = deleteButton.GetComponentInChildren<TMP_Text>(true);
            if (deleteButtonText != null)
            {
                deleteButtonText.raycastTarget = false;
                deleteButtonText.alignment = TextAlignmentOptions.Center;
                deleteButtonText.enableAutoSizing = true;
                deleteButtonText.fontSizeMin = 9f;
                deleteButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureBaseColourButton(Transform panel)
    {
        if (colourButton == null)
        {
            Transform existing = panel.Find("Colour Button");
            if (existing == null) existing = panel.Find("Color Button");
            if (existing != null) colourButton = existing.GetComponent<Button>();
        }

        if (colourButton == null)
        {
            GameObject btnGo = new GameObject("Colour Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 14f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.45f, 0.65f, 0.55f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Colour:</b> Default";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            colourButton = btn;
            colourButtonText = tmp;
        }
        else
        {
            colourButton.gameObject.name = "Colour Button";
            RectTransform rt = colourButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = colourButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = colourButton.GetComponent<Outline>() ?? colourButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (colourButton != null)
        {
            colourButton.onClick.RemoveListener(OnColourButtonClicked);
            colourButton.onClick.AddListener(OnColourButtonClicked);
            if (colourButtonText == null) colourButtonText = colourButton.GetComponentInChildren<TMP_Text>(true);
            if (colourButtonText != null)
            {
                colourButtonText.raycastTarget = false;
                colourButtonText.alignment = TextAlignmentOptions.Center;
                colourButtonText.enableAutoSizing = true;
                colourButtonText.fontSizeMin = 8f;
                colourButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureBaseMirrorButton(Transform panel)
    {
        if (mirrorButton == null)
        {
            Transform existing = panel.Find("Mirror Button");
            if (existing == null) existing = panel.Find("Create Mirror Button");
            if (existing != null) mirrorButton = existing.GetComponent<Button>();
        }

        // Adjust Canvas size for Base Vector card with 3 button rows
        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null && canvasRt.sizeDelta.y < 260f)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        RectTransform panelRt = panel as RectTransform;
        if (panelRt != null && panelRt != canvasRt)
        {
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.sizeDelta = Vector2.zero;
            panelRt.anchoredPosition = Vector2.zero;
        }

        if (mirrorButton == null)
        {
            GameObject btnGo = new GameObject("Mirror Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 14f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.10f, 0.18f, 0.28f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.74f, 0.97f, 0.65f); // #38BDF8 vibrant cyan
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.18f, 0.32f, 0.50f, 1f);
            colors.pressedColor = new Color(0.06f, 0.12f, 0.20f, 1f);
            colors.selectedColor = new Color(0.18f, 0.32f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b><color=#38BDF8>✦ Mirror</color></b>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            mirrorButton = btn;
            mirrorButtonText = tmp;
        }
        else
        {
            mirrorButton.gameObject.name = "Mirror Button";
            RectTransform rt = mirrorButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        if (mirrorButton != null)
        {
            mirrorButton.onClick.RemoveListener(OnMirrorButtonClicked);
            mirrorButton.onClick.AddListener(OnMirrorButtonClicked);
            if (mirrorButtonText == null) mirrorButtonText = mirrorButton.GetComponentInChildren<TMP_Text>(true);
            if (mirrorButtonText != null)
            {
                mirrorButtonText.raycastTarget = false;
                mirrorButtonText.alignment = TextAlignmentOptions.Center;
                mirrorButtonText.enableAutoSizing = true;
                mirrorButtonText.fontSizeMin = 8f;
                mirrorButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureOpLockBodyButton(Transform panel)
    {
        // If current reference points to an overlapping button in the top text area, clear it
        if (lockMoveButton != null)
        {
            RectTransform mrt = lockMoveButton.GetComponent<RectTransform>();
            if (mrt != null && (mrt.anchorMin.y > 0.5f || mrt.anchoredPosition.y < 0f))
            {
                lockMoveButton.gameObject.SetActive(false);
                lockMoveButton = null;
                lockMoveButtonText = null;
            }
        }

        RemoveOverlappingBodyButtons(panel);

        if (lockMoveButton == null)
        {
            // Search for an active button already at row 1 left (anchorMin.y == 0, x approx 14)
            foreach (Transform child in panel)
            {
                if (child == null || !child.gameObject.activeSelf) continue;
                if (child.name.Contains("Move") || child.name.Contains("Body"))
                {
                    RectTransform crt = child as RectTransform;
                    if (crt != null && crt.anchorMin.y == 0f && Mathf.Abs(crt.anchoredPosition.x - 14f) < 10f)
                    {
                        lockMoveButton = child.GetComponent<Button>();
                        if (lockMoveButton != null)
                        {
                            lockMoveButtonText = child.GetComponentInChildren<TMP_Text>(true);
                            break;
                        }
                    }
                }
            }
        }

        if (lockMoveButton == null)
        {
            Transform existing = panel.Find("Lock Body Button");
            if (existing == null) existing = panel.Find("Lock Move Button");
            if (existing != null && existing.gameObject.activeSelf)
            {
                RectTransform ert = existing as RectTransform;
                if (ert != null && ert.anchorMin.y == 0f)
                {
                    lockMoveButton = existing.GetComponent<Button>();
                }
            }
        }

        if (lockMoveButton == null)
        {
            GameObject btnGo = new GameObject("Lock Move Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 82f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.20f, 0.83f, 0.60f, 0.6f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Move:</b> <color=#34D399>Unlocked</color>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            lockMoveButton = btn;
            lockMoveButtonText = tmp;
        }
        else
        {
            lockMoveButton.gameObject.name = "Lock Move Button";
            RectTransform rt = lockMoveButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = lockMoveButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = lockMoveButton.GetComponent<Outline>() ?? lockMoveButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        // Remove any other duplicate Move/Body buttons in panel
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Transform child = panel.GetChild(i);
            if (child == null) continue;
            if (lockMoveButton != null && child == lockMoveButton.transform) continue;
            if (child.name == "Lock Move Button" || child.name == "Lock Body Button")
            {
                child.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.delayCall += () =>
                    {
                        if (child != null) UnityEditor.Undo.DestroyObjectImmediate(child.gameObject);
                    };
#else
                    DestroyImmediate(child.gameObject);
#endif
                }
            }
        }

        if (lockMoveButton != null)
        {
            lockMoveButton.onClick.RemoveListener(OnLockMoveButtonClicked);
            lockMoveButton.onClick.AddListener(OnLockMoveButtonClicked);
            if (lockMoveButtonText == null) lockMoveButtonText = lockMoveButton.GetComponentInChildren<TMP_Text>(true);
            if (lockMoveButtonText != null)
            {
                lockMoveButtonText.raycastTarget = false;
                lockMoveButtonText.alignment = TextAlignmentOptions.Center;
                lockMoveButtonText.enableAutoSizing = true;
                lockMoveButtonText.fontSizeMin = 9f;
                lockMoveButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureOpSnapButton(Transform panel)
    {
        if (snapButton == null)
        {
            Transform existing = panel.Find("Snap Button");
            if (existing == null) existing = panel.Find("Grid Snap Button");
            if (existing != null) snapButton = existing.GetComponent<Button>();
        }

        if (snapButton == null)
        {
            GameObject btnGo = new GameObject("Snap Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 82f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.10f, 0.12f, 0.16f, 0.85f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.35f, 0.40f, 0.50f, 0.4f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Snap:</b> <color=#94A3B8>Off</color>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 11f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            snapButton = btn;
            snapButtonText = tmp;
        }
        else
        {
            snapButton.gameObject.name = "Snap Button";
            RectTransform rt = snapButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = snapButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = snapButton.GetComponent<Outline>() ?? snapButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (snapButton != null)
        {
            snapButton.onClick.RemoveListener(OnSnapButtonClicked);
            snapButton.onClick.AddListener(OnSnapButtonClicked);
            if (snapButtonText == null) snapButtonText = snapButton.GetComponentInChildren<TMP_Text>(true);
            if (snapButtonText != null)
            {
                snapButtonText.raycastTarget = false;
                snapButtonText.alignment = TextAlignmentOptions.Center;
                snapButtonText.enableAutoSizing = true;
                snapButtonText.fontSizeMin = 8f;
                snapButtonText.fontSizeMax = 11f;
            }
        }
    }

    private void EnsureOpSwapButton(Transform panel)
    {
        if (swapButton == null)
        {
            Transform existing = panel.Find("Swap Button");
            if (existing != null) swapButton = existing.GetComponent<Button>();
        }

        if (swapButton == null)
        {
            GameObject btnGo = new GameObject("Swap Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 48f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.74f, 0.97f, 0.55f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Swap A ⇄ B</b>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            swapButton = btn;
            swapButtonText = tmp;
        }
        else
        {
            swapButton.gameObject.name = "Swap Button";
            RectTransform rt = swapButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = swapButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = swapButton.GetComponent<Outline>() ?? swapButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (swapButton != null)
        {
            swapButton.onClick.RemoveListener(OnSwapButtonClicked);
            swapButton.onClick.AddListener(OnSwapButtonClicked);
            if (swapButtonText == null) swapButtonText = swapButton.GetComponentInChildren<TMP_Text>(true);
            if (swapButtonText != null)
            {
                swapButtonText.raycastTarget = false;
                swapButtonText.alignment = TextAlignmentOptions.Center;
                swapButtonText.enableAutoSizing = true;
                swapButtonText.fontSizeMin = 9f;
                swapButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureOpDeleteButton(Transform panel)
    {
        if (deleteButton == null)
        {
            Transform existing = panel.Find("Delete Button");
            if (existing != null) deleteButton = existing.GetComponent<Button>();
        }

        if (deleteButton == null)
        {
            GameObject btnGo = new GameObject("Delete Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 48f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.20f, 0.08f, 0.08f, 0.90f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.85f, 0.28f, 0.28f, 0.55f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
            colors.pressedColor = new Color(0.12f, 0.05f, 0.05f, 1f);
            colors.selectedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b><color=#F87171>Delete</color></b>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            deleteButton = btn;
            deleteButtonText = tmp;
        }
        else
        {
            deleteButton.gameObject.name = "Delete Button";
            RectTransform rt = deleteButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = deleteButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = deleteButton.GetComponent<Outline>() ?? deleteButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (deleteButton != null)
        {
            deleteButton.onClick.RemoveListener(OnDeleteButtonClicked);
            deleteButton.onClick.AddListener(OnDeleteButtonClicked);
            if (deleteButtonText == null) deleteButtonText = deleteButton.GetComponentInChildren<TMP_Text>(true);
            if (deleteButtonText != null)
            {
                deleteButtonText.raycastTarget = false;
                deleteButtonText.alignment = TextAlignmentOptions.Center;
                deleteButtonText.enableAutoSizing = true;
                deleteButtonText.fontSizeMin = 9f;
                deleteButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureOpSeparateButton(Transform panel)
    {
        if (separateButton == null)
        {
            Transform existing = panel.Find("Separate Button");
            if (existing == null) existing = panel.Find("Unmerge Button");
            if (existing != null) separateButton = existing.GetComponent<Button>();
        }

        if (separateButton == null)
        {
            GameObject btnGo = new GameObject("Separate Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(14f, 14f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.96f, 0.62f, 0.15f, 0.55f); // #F59E0B amber
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.50f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Separate:</b> N/A";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            separateButton = btn;
            separateButtonText = tmp;
        }
        else
        {
            separateButton.gameObject.name = "Separate Button";
            RectTransform rt = separateButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = separateButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = separateButton.GetComponent<Outline>() ?? separateButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (separateButton != null)
        {
            separateButton.onClick.RemoveListener(OnSeparateButtonClicked);
            separateButton.onClick.AddListener(OnSeparateButtonClicked);
            if (separateButtonText == null) separateButtonText = separateButton.GetComponentInChildren<TMP_Text>(true);
            if (separateButtonText != null)
            {
                separateButtonText.raycastTarget = false;
                separateButtonText.alignment = TextAlignmentOptions.Center;
                separateButtonText.enableAutoSizing = true;
                separateButtonText.fontSizeMin = 8f;
                separateButtonText.fontSizeMax = 12f;
            }
        }
    }

    private void EnsureOpMirrorButton(Transform panel)
    {
        if (mirrorButton == null)
        {
            Transform existing = panel.Find("Mirror Button");
            if (existing == null) existing = panel.Find("Create Mirror Button");
            if (existing != null) mirrorButton = existing.GetComponent<Button>();
        }

        if (mirrorButton == null)
        {
            GameObject btnGo = new GameObject("Mirror Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.layer = panel.gameObject.layer;
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(134f, 14f);
            rt.sizeDelta = new Vector2(112f, 28f);

            Vector3 lp = rt.localPosition;
            lp.z = -0.02f;
            rt.localPosition = lp;

            Image img = btnGo.GetComponent<Image>();
            img.sprite = null;
            img.type = Image.Type.Simple;
            img.color = new Color(0.10f, 0.16f, 0.25f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.74f, 0.97f, 0.6f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.20f, 0.35f, 0.55f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            colors.selectedColor = new Color(0.20f, 0.35f, 0.55f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.layer = panel.gameObject.layer;
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(4f, 0f);
            textRt.offsetMax = new Vector2(-4f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b><color=#38BDF8>✦ Mirror</color></b>";
            tmp.fontSize = 11f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 8f;
            tmp.fontSizeMax = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            mirrorButton = btn;
            mirrorButtonText = tmp;
        }
        else
        {
            mirrorButton.gameObject.name = "Mirror Button";
            RectTransform rt = mirrorButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            Image img = mirrorButton.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
            }
            Outline outline = mirrorButton.GetComponent<Outline>() ?? mirrorButton.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            outline.enabled = true;
        }

        if (mirrorButton != null)
        {
            mirrorButton.onClick.RemoveListener(OnMirrorButtonClicked);
            mirrorButton.onClick.AddListener(OnMirrorButtonClicked);
            if (mirrorButtonText == null) mirrorButtonText = mirrorButton.GetComponentInChildren<TMP_Text>(true);
            if (mirrorButtonText != null)
            {
                mirrorButtonText.raycastTarget = false;
                mirrorButtonText.alignment = TextAlignmentOptions.Center;
                mirrorButtonText.enableAutoSizing = true;
                mirrorButtonText.fontSizeMin = 9f;
                mirrorButtonText.fontSizeMax = 12f;
            }
        }
    }

    public void UpdateOpLockBodyVisuals(bool isMoveLocked)
    {
        if (lockMoveButton == null) return;
        if (lockMoveButtonText != null)
        {
            lockMoveButtonText.text = isMoveLocked
                ? "<b>Move:</b> <color=#F87171>Locked</color>"
                : "<b>Move:</b> <color=#34D399>Unlocked</color>";
        }

        Image img = lockMoveButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isMoveLocked
                ? new Color(0.20f, 0.10f, 0.12f, 0.95f)
                : new Color(0.12f, 0.16f, 0.23f, 0.95f);
        }

        Outline outline = lockMoveButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isMoveLocked
                ? new Color(0.97f, 0.44f, 0.44f, 0.6f)
                : new Color(0.20f, 0.83f, 0.60f, 0.6f);
        }
    }

    public void UpdateOpSnapButtonVisuals(bool isSnapOn)
    {
        if (snapButton == null) return;
        if (snapButtonText != null)
        {
            snapButtonText.text = isSnapOn
                ? "<b>Snap:</b> <color=#34D399>On</color>"
                : "<b>Snap:</b> <color=#94A3B8>Off</color>";
        }

        Image img = snapButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isSnapOn
                ? new Color(0.10f, 0.22f, 0.18f, 0.95f)
                : new Color(0.10f, 0.12f, 0.16f, 0.85f);
        }

        Outline outline = snapButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isSnapOn
                ? new Color(0.20f, 0.83f, 0.60f, 0.6f)
                : new Color(0.35f, 0.40f, 0.50f, 0.4f);
        }
    }

    public void UpdateOpSwapButtonVisuals(bool canSwap, string tagA = "A", string tagB = "B")
    {
        if (swapButton == null) return;
        swapButton.interactable = canSwap;

        if (swapButtonText != null)
        {
            swapButtonText.text = canSwap
                ? $"<b>Swap {tagA} ⇄ {tagB}</b>"
                : "<b>Swap:</b> <color=#94A3B8>N/A</color>";
        }

        Image img = swapButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = canSwap
                ? new Color(0.12f, 0.16f, 0.23f, 0.95f)
                : new Color(0.08f, 0.10f, 0.14f, 0.5f);
        }

        Outline outline = swapButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = canSwap
                ? new Color(0.22f, 0.74f, 0.97f, 0.55f)
                : new Color(0.30f, 0.35f, 0.45f, 0.25f);
        }
    }

    public void UpdateOpMirrorButtonVisuals(bool canMirror)
    {
        if (mirrorButton == null) return;
        mirrorButton.interactable = canMirror;

        if (mirrorButtonText != null)
        {
            mirrorButtonText.text = canMirror
                ? "<b><color=#38BDF8>✦ Mirror</color></b>"
                : "<b><color=#64748B>Mirror: N/A</color></b>";
        }

        Image img = mirrorButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = canMirror
                ? new Color(0.10f, 0.16f, 0.25f, 0.95f)
                : new Color(0.08f, 0.10f, 0.14f, 0.5f);
        }

        Outline outline = mirrorButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = canMirror
                ? new Color(0.22f, 0.74f, 0.97f, 0.6f)
                : new Color(0.30f, 0.35f, 0.45f, 0.25f);
        }
    }

    public void UpdateOpSeparateButtonVisuals(int operandCount)
    {
        if (separateButton == null) return;

        bool hasOperands = operandCount > 0;
        separateButton.interactable = hasOperands;

        if (separateButtonText != null)
        {
            separateButtonText.text = hasOperands
                ? $"<b><color=#F59E0B>Separate ({operandCount})</color></b>"
                : "<b><color=#64748B>Separate: N/A</color></b>";
        }

        Image img = separateButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = hasOperands
                ? new Color(0.20f, 0.14f, 0.08f, 0.95f)
                : new Color(0.08f, 0.10f, 0.14f, 0.5f);
        }

        Outline outline = separateButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = hasOperands
                ? new Color(0.96f, 0.62f, 0.15f, 0.6f)
                : new Color(0.30f, 0.35f, 0.45f, 0.25f);
        }
    }

    public void UpdateBaseColourButtonVisuals(string colourName)
    {
        if (colourButton == null) return;

        string colTag = "#94A3B8";
        switch (colourName)
        {
            case "Red":    colTag = "#EF4444"; break;
            case "Green":  colTag = "#22C55E"; break;
            case "Blue":   colTag = "#3B82F6"; break;
            case "Yellow": colTag = "#EAB308"; break;
            case "White":  colTag = "#F8FAFC"; break;
            case "Black":  colTag = "#94A3B8"; break;
            default:       colTag = "#38BDF8"; break;
        }

        string displayLabel = colourName == "Original" ? "Default" : colourName;

        if (colourButtonText != null)
        {
            colourButtonText.text = $"<b>Colour:</b> <color={colTag}>{displayLabel}</color>";
        }

        Image img = colourButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
        }

        Outline outline = colourButton.GetComponent<Outline>();
        if (outline != null)
        {
            if (ColorUtility.TryParseHtmlString(colTag, out Color c))
            {
                c.a = 0.65f;
                outline.effectColor = c;
            }
        }
    }

    public void UpdateBaseLockHeadVisuals(bool isHeadLocked)
    {
        if (lockHeadButton == null) return;

        lockHeadButton.interactable = true;
        if (lockHeadButtonText != null)
        {
            lockHeadButtonText.text = isHeadLocked
                ? "<b>Head:</b> <color=#F87171>Locked</color>"
                : "<b>Head:</b> <color=#34D399>Unlocked</color>";
        }

        Image img = lockHeadButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isHeadLocked
                ? new Color(0.28f, 0.10f, 0.10f, 0.95f)
                : new Color(0.12f, 0.16f, 0.23f, 0.95f);
        }

        Outline outline = lockHeadButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isHeadLocked
                ? new Color(0.95f, 0.32f, 0.32f, 0.7f)
                : new Color(0.20f, 0.83f, 0.60f, 0.6f);
        }
    }

    public void UpdateBaseLockBodyVisuals(bool isMoveLocked)
    {
        if (lockMoveButton == null) return;

        lockMoveButton.interactable = true;
        if (lockMoveButtonText != null)
        {
            lockMoveButtonText.text = isMoveLocked
                ? "<b>Body:</b> <color=#F87171>Locked</color>"
                : "<b>Body:</b> <color=#34D399>Unlocked</color>";
        }

        Image img = lockMoveButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isMoveLocked
                ? new Color(0.28f, 0.10f, 0.10f, 0.95f)
                : new Color(0.12f, 0.16f, 0.23f, 0.95f);
        }

        Outline outline = lockMoveButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isMoveLocked
                ? new Color(0.95f, 0.32f, 0.32f, 0.7f)
                : new Color(0.20f, 0.83f, 0.60f, 0.6f);
        }
    }

    public void UpdateBaseSnapButtonVisuals(bool isSnapOn)
    {
        if (snapButton == null) return;

        snapButton.interactable = true;
        if (snapButtonText != null)
        {
            snapButtonText.text = isSnapOn
                ? "<b>Snap:</b> <color=#34D399>On</color>"
                : "<b>Snap:</b> <color=#94A3B8>Off</color>";
        }

        Image img = snapButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isSnapOn
                ? new Color(0.12f, 0.16f, 0.23f, 0.95f)
                : new Color(0.10f, 0.12f, 0.16f, 0.85f);
        }

        Outline outline = snapButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isSnapOn
                ? new Color(0.20f, 0.83f, 0.60f, 0.6f)
                : new Color(0.35f, 0.40f, 0.50f, 0.4f);
        }
    }

    public void OnLockBodyButtonClicked()
    {
        OnLockMoveButtonClicked();
    }

    private float _lastSnapClickTime = 0f;

    /// <summary>
    /// Invoked when the Snap Button is clicked via XR Ray or direct interaction.
    /// Toggles snap-to-grid on/off for this specific vector/operation block.
    /// </summary>
    public void OnSnapButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (IsMergedBase()) return;

        if (Time.unscaledTime - _lastSnapClickTime < 0.2f) return;
        _lastSnapClickTime = Time.unscaledTime;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            bool isSnap = IsSnapEnabled(_vectorBase);
            SetSnapEnabled(_vectorBase, !isSnap);

            isPinned = true;
            _currentlyPinnedDisplay = this;
            UpdateCanvasSortingOrder();

            UpdateBaseSnapButtonVisuals(!isSnap);
            Debug.Log($"[VectorContextDisplay] Snap button clicked on Base '{_vectorBase.name}' -> isSnap={!isSnap}");
        }
        else if (_vectorOp != null)
        {
            bool isSnap = IsSnapEnabled(_vectorOp);
            SetSnapEnabled(_vectorOp, !isSnap);
            Debug.Log($"[VectorContextDisplay] Snap button clicked on Op '{_vectorOp.name}' -> isSnap={!isSnap}");
        }

        UpdateContextUI();
    }

    /// <summary>
    /// Invoked when the Delete Button is clicked via XR Ray or direct interaction.
    /// Deletes the vector using the DelHammer logic and permanently retires its name from this session.
    /// </summary>
    public void OnDeleteButtonClicked()
    {
        if (!GlobalContextEnabled) return;

        if (Time.unscaledTime - _lastDeleteClickTime < 0.2f) return;
        _lastDeleteClickTime = Time.unscaledTime;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            DeleteVectorBase(_vectorBase);
        }
        else if (_vectorOp != null)
        {
            DeleteVectorOp(_vectorOp);
        }
    }

    /// <summary>
    /// Deletes a Vector3WorldBase using the DelHammer logic, disables its handle and visuals,
    /// hides and cleans up the context UI, and permanently retires its name so newly spawned vectors skip it.
    /// </summary>
    public void DeleteVectorBase(Vector3WorldBase wb)
    {
        if (wb == null) return;

        string displayName = GetBaseVectorDisplayName(wb);
        RetireVectorName(displayName);
        RetireVectorName(wb.gameObject.name);
        _mirrorVectorNames.Remove(wb);
        _baseVectorNames.Remove(wb);
        HammerLock.CleanupVector(wb);

        Debug.Log($"[VectorContextDisplay] Deleting vector '{displayName}' (GameObject: '{wb.gameObject.name}'). Retiring name from session.");

        // 1. Invoke DelHammer events if a DelHammer component exists on this vector, child, or parent
        DelHammer delHammer = wb.GetComponentInChildren<DelHammer>(true) ?? wb.GetComponentInParent<DelHammer>();
        if (delHammer != null)
        {
            delHammer.onHit?.Invoke();
            delHammer.onClientHit?.Invoke();
        }

        // 2. Safely unlink from operation if merged
        if (wb.myOperation != null)
        {
            if (wb.myOperation.operands != null && wb.myOperation.operands.Contains(wb))
            {
                wb.myOperation.operands.Remove(wb);
            }
            wb.myOperation = null;
        }

        // 3. Deactivate handle
        if (wb.myHandle != null)
        {
            wb.myHandle.gameObject.SetActive(false);
        }

        // 4. Close, unpin, and deactivate this context UI
        isPinned = false;
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
        Hide();
        gameObject.SetActive(false);

        // 5. Delete / deactivate the base vector using standard DelHammer mechanism
        wb.DelHammer();

        // 6. Rename GameObject for hierarchy clarity
        wb.gameObject.name = $"{displayName} (Deleted)";
    }

    /// <summary>
    /// Deletes a Vector3WorldOp using DelHammer logic, deactivates it,
    /// hides and cleans up the context UI, and retires its name from the session.
    /// </summary>
    public void DeleteVectorOp(Vector3WorldOp op)
    {
        if (op == null) return;

        string opName = op.gameObject.name;
        RetireVectorName(opName);

        Debug.Log($"[VectorContextDisplay] Deleting Vector Op '{opName}'. Retiring name from session.");

        DelHammer delHammer = op.GetComponentInChildren<DelHammer>(true) ?? op.GetComponentInParent<DelHammer>();
        if (delHammer != null)
        {
            delHammer.onHit?.Invoke();
            delHammer.onClientHit?.Invoke();
        }

        // Close and deactivate this context UI
        isPinned = false;
        if (_currentlyPinnedDisplay == this)
            _currentlyPinnedDisplay = null;
        Hide();
        gameObject.SetActive(false);

        op.gameObject.SetActive(false);
        op.gameObject.name = $"{opName} (Deleted)";
    }

    private float _lastMirrorClickTime = 0f;

    /// <summary>
    /// Invoked when the Create Mirror Object button is clicked via XR Ray or direct interaction.
    /// Spawns a mirror object (Vector3 World Result Relay) that dynamically links referenceValue to the original vector.
    /// Follows the clone vector script (CloneTool.cs) and clone hammer script (HammerSpawnClone.cs).
    /// </summary>
    public void OnMirrorButtonClicked()
    {
        if (!GlobalContextEnabled) return;

        if (Time.unscaledTime - _lastMirrorClickTime < 0.3f) return;
        _lastMirrorClickTime = Time.unscaledTime;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            CreateMirrorObjectBase(_vectorBase);
        }
        else if (_vectorOp != null)
        {
            CreateMirrorObjectOp(_vectorOp);
        }
    }

    /// <summary>
    /// Creates a mirror object referencing this operation block's result vector.
    /// Follows the clone vector script (CloneTool.cs) and clone hammer script (HammerSpawnClone.cs).
    /// </summary>
    public void CreateMirrorObjectOp(Vector3WorldOp op)
    {
        if (op == null) return;

        int maxOperands = op.maxSubjects > 0 ? op.maxSubjects : 2;
        if (op.operands == null || op.operands.Count < maxOperands)
        {
            Debug.LogWarning($"[VectorContextDisplay] Cannot mirror operation '{op.name}' - needs {maxOperands} operands.");
            return;
        }

        op.CloneAllow();
        op.SpawnClone();

        string expr = GetOperationMergedTitle(op);
        Debug.Log($"[VectorContextDisplay] Created result mirror for Op '{op.name}' ({expr} Mirror).");

        if (mirrorButtonText != null && gameObject.activeInHierarchy)
        {
            StartCoroutine(FlashMirrorButtonFeedback($"<b><color=#38BDF8>✓ Created {expr} Mirror!</color></b>"));
        }
    }

    public void OnSwapButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (_vectorOp == null) FindReferences();

        if (_vectorOp != null && _vectorOp.operands != null && _vectorOp.operands.Count >= 2)
        {
            _vectorOp.SwapOperands();
            UpdateContextUI();
            Debug.Log($"[VectorContextDisplay] Swapped operands on Op '{_vectorOp.name}'");
        }
    }

    public void OnSeparateButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (_vectorOp == null) FindReferences();

        if (_vectorOp != null)
        {
            HammerUnmerge.SeparateVectors(_vectorOp);
            UpdateContextUI();
            Debug.Log($"[VectorContextDisplay] Separated operands from Op '{_vectorOp.name}'");
        }
    }

    private string GetOpStudentContext(Vector3WorldOp op)
    {
        if (op == null) return "";

        int operandCount = op.operands != null ? op.operands.Count : 0;
        int maxOperands = op.maxSubjects > 0 ? op.maxSubjects : 2;

        if (op.operation == Vector3WorldOp.Operation.Cross)
        {
            if (operandCount < 2)
            {
                return $"<b>Formula:</b>   <color=#38BDF8>a × b = c</color>\n" +
                       $"<color=#94A3B8>Merge 2 base vectors into block to compute</color>";
            }

            Vector3WorldBase opA = op.operands[0];
            Vector3WorldBase opB = op.operands[1];
            string nameA = GetBaseVectorDisplayName(opA);
            string nameB = GetBaseVectorDisplayName(opB);

            Vector3 c = op.result != null ? op.result.value : Vector3.zero;
            float mag = c.magnitude;

            string cLine = $"<b>c</b> = ({c.x:F1}, {c.y:F1}, {c.z:F1})   |<b>c</b>| = <color=#38BDF8>{mag:F2}</color>";
            string hintLine = $"<color=#94A3B8>Result is perpendicular to {nameA} and {nameB}</color>";

            return $"{cLine}\n{hintLine}";
        }

        // For other operations, provide clean mathematical formatting
        if (operandCount < maxOperands)
        {
            string formula = op.operation switch
            {
                Vector3WorldOp.Operation.Add => "a + b = c",
                Vector3WorldOp.Operation.Sub => "a - b = c",
                Vector3WorldOp.Operation.Proj => "proj(a onto b)",
                Vector3WorldOp.Operation.PlelPip => "a · (b × c)",
                _ => ""
            };
            string formulaLine = !string.IsNullOrEmpty(formula) ? $"<b>Formula:</b>   <color=#38BDF8>{formula}</color>\n" : "";
            return $"{formulaLine}<color=#94A3B8>Merge {maxOperands} base vectors into block to compute</color>";
        }

        Vector3 res = op.result != null ? op.result.value : Vector3.zero;
        string resLine = $"<b>Result:</b>   ({res.x:F1}, {res.y:F1}, {res.z:F1})   |<b>r</b>| = <color=#38BDF8>{res.magnitude:F2}</color>";
        string hLine = $"<color=#94A3B8>Dynamic result updates with operand changes</color>";
        return $"{resLine}\n{hLine}";
    }

    /// <summary>
    /// Creates a mirror object (Resultant Relay vector) referencing the source base vector.
    /// Follows the clone vector script (CloneTool.cs) and clone hammer script (HammerSpawnClone.cs).
    /// </summary>
    public void CreateMirrorObjectBase(Vector3WorldBase wb)
    {
        if (wb == null) return;

        if (wb.myOperation != null)
        {
            Debug.LogWarning($"[VectorContextDisplay] Cannot mirror base vector '{wb.name}' because it is part of an operation.");
            return;
        }

        if (wb.referenceValue != null || HammerLock.HasSavedRef(wb) || _mirrorVectorNames.ContainsKey(wb))
        {
            Debug.LogWarning($"[VectorContextDisplay] Vector '{wb.name}' is already a mirror or clone object.");
            return;
        }

        if (wb.clonePrefab == null)
        {
#if UNITY_EDITOR
            wb.clonePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<Vector3WorldBase>("Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Result Relay.prefab");
#endif
        }

        if (wb.clonePrefab == null)
        {
            Debug.LogError($"[VectorContextDisplay] Cannot mirror vector '{wb.name}' - clonePrefab is null.");
            return;
        }

        if (wb.clonePoint == null)
        {
            Transform foundPt = wb.transform.Find("ClonePoint");
            if (foundPt != null)
                wb.clonePoint = foundPt;
        }

        // Determine spawn point and position following CloneTool & HammerSpawnClone logic
        Transform spawnAt = wb.clonePoint != null ? wb.clonePoint : wb.transform;
        Vector3 spawnOffset = new Vector3(0.1f, 0f, 0f); // 10cm offset matching CloneTool
        Vector3 spawnPos = spawnAt.position + spawnOffset;

        // Instantiate clone prefab
        Vector3WorldBase newClone = Instantiate(wb.clonePrefab, spawnPos, Quaternion.identity);

        // Link dynamic reference value so newClone mirrors wb in real time
        newClone.referenceValue = wb.value;
        if (newClone.value != null && wb.value != null)
        {
            newClone.value.value = wb.value.value;
        }

        // Parent newClone to match wb's parent (e.g. Table) so they stay synchronized
        if (wb.transform.parent != null)
        {
            newClone.transform.SetParent(wb.transform.parent, true);
        }

        if (newClone.myHandle != null && wb.myHandle != null && wb.myHandle.transform.parent != null)
        {
            newClone.myHandle.transform.parent = wb.myHandle.transform.parent;
        }

        // Match cooldown logic from CloneTool and HammerSpawnClone
        wb.spawnClock = 0.5f;

        // Name mirror vector "Base Mirror {tag}" (e.g. Base Vector A -> Base Mirror A)
        string sourceDisplayName = GetBaseVectorDisplayName(wb);
        string tag = ExtractVectorTag(sourceDisplayName);
        string mirrorDisplayName = $"Base Mirror {tag}";
        newClone.gameObject.name = mirrorDisplayName;
        SetMirrorVectorName(newClone, mirrorDisplayName);

        // Ensure Context Canvas and interactables exist on newClone
        EnsureContextDisplayFor(newClone, wb);

        Debug.Log($"[VectorContextDisplay] Created mirror object '{mirrorDisplayName}' for '{sourceDisplayName}' at {spawnPos}. referenceValue dynamically linked.");

        // Visual feedback on the button
        if (mirrorButtonText != null && gameObject.activeInHierarchy)
        {
            StartCoroutine(FlashMirrorButtonFeedback("<b><color=#38BDF8>✓ Created Mirror!</color></b>"));
        }
    }

    private System.Collections.IEnumerator FlashMirrorButtonFeedback(string feedbackText)
    {
        if (mirrorButtonText == null) yield break;
        string original = "<b><color=#38BDF8>✦ Mirror</color></b>";
        mirrorButtonText.text = feedbackText;
        yield return new WaitForSeconds(1.2f);
        if (mirrorButtonText != null)
        {
            mirrorButtonText.text = original;
        }
    }

    /// <summary>
    /// Invoked when the Colour button is clicked on a Base Vector.
    /// Cycles through standard colors: Red -> Green -> Blue -> Yellow -> White -> Black -> Default.
    /// </summary>
    public void OnColourButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (IsMergedBase()) return;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            string nextColour = HammerColour.CycleColour(_vectorBase);
            _lastColourName = nextColour;
            UpdateBaseColourButtonVisuals(nextColour);
            Debug.Log($"[VectorContextDisplay] Cycled colour of '{_vectorBase.name}' to {nextColour}");
        }
    }

    /// <summary>
    /// Invoked when the Head Lock button is clicked via XR Ray or direct interaction.
    /// Toggles whether vector values can be manipulated.
    /// </summary>
    public void OnLockHeadButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (IsMergedBase()) return;

        if (Time.unscaledTime - _lastHeadLockClickTime < 0.2f) return;
        _lastHeadLockClickTime = Time.unscaledTime;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            bool isLocked = CheckIsHeadLockedBase(_vectorBase);
            SetHeadLockedBase(_vectorBase, !isLocked);
            _lastHeadLockedState = !isLocked;
            HookInteractables();

            isPinned = true;
            _currentlyPinnedDisplay = this;
            UpdateCanvasSortingOrder();

            UpdateBaseLockHeadVisuals(!isLocked);
            Debug.Log($"[VectorContextDisplay] Head Lock button clicked on Base '{_vectorBase.name}' -> isLocked={!isLocked}");
        }
        else if (_vectorOp != null)
        {
            if (_vectorOp.operands != null && _vectorOp.operands.Count > 0)
            {
                bool isLocked = CheckIsHeadLockedOp(_vectorOp);
                SetHeadLockedOp(_vectorOp, !isLocked);
                _lastHeadLockedState = !isLocked;
                HookInteractables();
                Debug.Log($"[VectorContextDisplay] Head Lock button clicked on Op '{_vectorOp.name}' -> isLocked={!isLocked}");
            }
        }

        UpdateContextUI();
    }

    /// <summary>
    /// Invoked when the Move Lock button is clicked via XR Ray or direct interaction.
    /// Toggles whether the entire vector can be moved in space.
    /// </summary>
    public void OnLockMoveButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (IsMergedBase()) return;

        if (Time.unscaledTime - _lastMoveLockClickTime < 0.2f) return;
        _lastMoveLockClickTime = Time.unscaledTime;

        if (_vectorBase == null && _vectorOp == null)
            FindReferences();

        if (_vectorBase != null)
        {
            bool isLocked = CheckIsMoveLockedBase(_vectorBase);
            SetMoveLockedBase(_vectorBase, !isLocked);
            _lastMoveLockedState = !isLocked;
            HookInteractables();

            isPinned = true;
            _currentlyPinnedDisplay = this;
            UpdateCanvasSortingOrder();

            UpdateBaseLockBodyVisuals(!isLocked);
            Debug.Log($"[VectorContextDisplay] Lock Body button clicked on Base '{_vectorBase.name}' -> isLocked={!isLocked}");
        }
        else if (_vectorOp != null)
        {
            bool isLocked = CheckIsMoveLockedOp(_vectorOp);
            SetMoveLockedOp(_vectorOp, !isLocked);
            _lastMoveLockedState = !isLocked;
            HookInteractables();
            Debug.Log($"[VectorContextDisplay] Move Lock button clicked on Op '{_vectorOp.name}' -> isLocked={!isLocked}");
        }

        UpdateContextUI();
    }

    public void OnLockButtonClicked()
    {
        OnLockHeadButtonClicked();
    }

    private void UpdateLockButtonsVisuals(bool isHeadLocked, bool isMoveLocked, bool hasHead)
    {
        // 1. Head Button Visuals
        if (lockHeadButton != null)
        {
            if (!hasHead)
            {
                lockHeadButton.interactable = false;
                if (lockHeadButtonText != null)
                    lockHeadButtonText.text = "<b>Head:</b> <color=#94A3B8>N/A</color>";

                Image img = lockHeadButton.GetComponent<Image>();
                if (img != null) img.color = new Color(0.10f, 0.12f, 0.16f, 0.6f);

                Outline outline = lockHeadButton.GetComponent<Outline>();
                if (outline != null) outline.effectColor = new Color(0.3f, 0.35f, 0.45f, 0.2f);
            }
            else
            {
                lockHeadButton.interactable = true;
                if (lockHeadButtonText != null)
                {
                    lockHeadButtonText.text = isHeadLocked
                        ? "<b>Head:</b> <color=#F87171>Locked</color>"
                        : "<b>Head:</b> <color=#34D399>Unlocked</color>";
                }

                Image img = lockHeadButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = isHeadLocked
                        ? new Color(0.28f, 0.10f, 0.10f, 0.95f)
                        : new Color(0.12f, 0.16f, 0.23f, 0.95f);
                }

                Outline outline = lockHeadButton.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = isHeadLocked
                        ? new Color(0.95f, 0.32f, 0.32f, 0.6f)
                        : new Color(0.20f, 0.83f, 0.60f, 0.5f);
                }
            }
        }

        // 2. Move Button Visuals
        if (lockMoveButton != null)
        {
            lockMoveButton.interactable = true;
            if (lockMoveButtonText != null)
            {
                lockMoveButtonText.text = isMoveLocked
                    ? "<b>Move:</b> <color=#F87171>Locked</color>"
                    : "<b>Move:</b> <color=#34D399>Unlocked</color>";
            }

            Image img = lockMoveButton.GetComponent<Image>();
            if (img != null)
            {
                img.color = isMoveLocked
                    ? new Color(0.28f, 0.10f, 0.10f, 0.95f)
                    : new Color(0.12f, 0.16f, 0.23f, 0.95f);
            }

            Outline outline = lockMoveButton.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = isMoveLocked
                    ? new Color(0.95f, 0.32f, 0.32f, 0.6f)
                    : new Color(0.20f, 0.83f, 0.60f, 0.5f);
            }
        }

        // 3. Snap Button Visuals
        if (snapButton != null)
        {
            if (_vectorBase == null && _vectorOp == null)
            {
                snapButton.interactable = false;
                if (snapButtonText != null)
                    snapButtonText.text = "<b>Grid Snap:</b> <color=#94A3B8>N/A</color>";

                Image img = snapButton.GetComponent<Image>();
                if (img != null) img.color = new Color(0.10f, 0.12f, 0.16f, 0.6f);

                Outline outline = snapButton.GetComponent<Outline>();
                if (outline != null) outline.effectColor = new Color(0.3f, 0.35f, 0.45f, 0.2f);
            }
            else
            {
                bool isSnapOn = _vectorBase != null ? IsSnapEnabled(_vectorBase) : IsSnapEnabled(_vectorOp);
                snapButton.interactable = true;
                if (snapButtonText != null)
                {
                    snapButtonText.text = isSnapOn
                        ? "<b>Grid Snap:</b> <color=#34D399>On</color>"
                        : "<b>Grid Snap:</b> <color=#94A3B8>Off</color>";
                }

                Image img = snapButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = isSnapOn
                        ? new Color(0.12f, 0.16f, 0.23f, 0.95f)
                        : new Color(0.10f, 0.12f, 0.16f, 0.85f);
                }

                Outline outline = snapButton.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = isSnapOn
                        ? new Color(0.20f, 0.83f, 0.60f, 0.5f)
                        : new Color(0.40f, 0.45f, 0.55f, 0.4f);
                }
            }
        }
    }

    private void UpdateLockButtonVisuals(bool isLocked)
    {
        UpdateLockButtonsVisuals(isLocked, isLocked, true);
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
        string title = GetOperationMergedTitle(op);

        if (titleText != null)
        {
            titleText.text = $"<b>{title}</b>";
        }

        if (bodyText != null)
        {
            RectTransform bodyRt = bodyText.GetComponent<RectTransform>();
            if (bodyRt != null)
            {
                bodyRt.anchorMin = new Vector2(0f, 1f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.pivot = new Vector2(0.5f, 1f);
                bodyRt.anchoredPosition = new Vector2(0f, -38f);
                bodyRt.sizeDelta = new Vector2(-24f, 85f);
            }

            bodyText.fontSize = 11.5f;
            bodyText.enableAutoSizing = false;
            bodyText.lineSpacing = 4f;
            bodyText.text = GetOpStudentContext(op);
        }

        Transform panel = transform.Find("Background");
        if (panel == null && transform.childCount > 0) panel = transform.GetChild(0);
        if (panel != null)
        {
            RemoveOverlappingBodyButtons(panel);
        }

        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        // Strictly exclude Lock Head Button and Colour Button on operations
        if (lockHeadButton != null)
        {
            lockHeadButton.gameObject.SetActive(false);
            lockHeadButton = null;
            lockHeadButtonText = null;
        }
        if (colourButton != null)
        {
            colourButton.gameObject.SetActive(false);
            colourButton = null;
            colourButtonText = null;
        }
        if (lockButton != null && lockButton == lockHeadButton)
        {
            lockButton = null;
        }

        // Row 1 Left: Lock Move Button (14, 82)
        if (lockMoveButton != null)
        {
            RectTransform mrt = lockMoveButton.GetComponent<RectTransform>();
            if (mrt != null && (mrt.anchorMin.y > 0.5f || mrt.anchoredPosition.y < 0f))
            {
                lockMoveButton.gameObject.SetActive(false);
                lockMoveButton = null;
                lockMoveButtonText = null;
            }
        }
        if (lockMoveButton == null && panel != null)
        {
            EnsureOpLockBodyButton(panel);
        }
        if (lockMoveButton != null)
        {
            RectTransform rt = lockMoveButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != 82f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        // Row 1 Right: Snap Button (134, 82)
        if (snapButton == null && panel != null)
        {
            EnsureOpSnapButton(panel);
        }
        if (snapButton != null)
        {
            RectTransform rt = snapButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != 82f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 82f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        // Row 2 Left: Swap Button (14, 48)
        if (swapButton == null && panel != null)
        {
            EnsureOpSwapButton(panel);
        }
        if (swapButton != null)
        {
            RectTransform rt = swapButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != 48f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        // Row 2 Right: Delete Button (134, 48)
        if (deleteButton == null && panel != null)
        {
            EnsureOpDeleteButton(panel);
        }
        if (deleteButton != null)
        {
            RectTransform rt = deleteButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != 48f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 48f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
        }

        // Row 3 Left: Separate Button (14, 14)
        if (separateButton == null && panel != null)
        {
            EnsureOpSeparateButton(panel);
        }
        if (separateButton != null)
        {
            RectTransform rt = separateButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != 14f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(14f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            separateButton.gameObject.SetActive(true);
        }

        // Row 3 Right: Mirror Button (134, 14)
        if (mirrorButton == null && panel != null)
        {
            EnsureOpMirrorButton(panel);
        }
        if (mirrorButton != null)
        {
            RectTransform rt = mirrorButton.GetComponent<RectTransform>();
            if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != 14f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 0f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(134f, 14f);
                rt.sizeDelta = new Vector2(112f, 28f);

                Vector3 lp = rt.localPosition;
                lp.z = -0.02f;
                rt.localPosition = lp;
            }
            mirrorButton.gameObject.SetActive(true);
        }

        bool isMoveLocked = CheckIsMoveLockedOp(op);
        UpdateOpLockBodyVisuals(isMoveLocked);

        bool isSnapOn = IsSnapEnabled(op);
        UpdateOpSnapButtonVisuals(isSnapOn);

        int operandCount = op.operands != null ? op.operands.Count : 0;
        int maxOperands = op.maxSubjects > 0 ? op.maxSubjects : 2;
        bool canSwap = operandCount >= 2;
        string tagA = "A";
        string tagB = "B";
        if (operandCount >= 2)
        {
            tagA = ExtractVectorTag(GetBaseVectorDisplayName(op.operands[0]));
            tagB = ExtractVectorTag(GetBaseVectorDisplayName(op.operands[1]));
        }
        UpdateOpSwapButtonVisuals(canSwap, tagA, tagB);

        UpdateOpSeparateButtonVisuals(operandCount);

        bool canClone = operandCount >= maxOperands;
        UpdateOpMirrorButtonVisuals(canClone);
    }

    private string GetBaseVectorStudentContext(Vector3WorldBase wb)
    {
        if (wb == null) return "";

        Vector3 v = wb.value != null ? wb.value.value : Vector3.zero;
        float mag = v.magnitude;
        Vector3 u = mag > 0.0001f ? (v / mag) : Vector3.zero;

        // Line 1: Vector components & magnitude in standard engineering notation
        string vLine = $"<b>v</b> = ({v.x:F1}, {v.y:F1}, {v.z:F1})   |<b>v</b>| = <color=#38BDF8>{mag:F2}</color>";

        // Line 2: Normalized direction (unit vector v̂)
        string uLine = $"<b>v̂</b> = ({u.x:F2}, {u.y:F2}, {u.z:F2})";

        // Line 3: Direct VR manipulation context for first-year students
        string hintLine;
        bool isMirror = wb.referenceValue != null || HammerLock.HasSavedRef(wb) || _mirrorVectorNames.ContainsKey(wb);
        bool isHeadLocked = CheckIsHeadLockedBase(wb);

        if (isMirror)
        {
            string displayName = GetBaseVectorDisplayName(wb);
            if (isHeadLocked)
            {
                string src = displayName;
                if (src.EndsWith(" Locked Clone", System.StringComparison.OrdinalIgnoreCase))
                    src = src.Substring(0, src.Length - " Locked Clone".Length).Trim();
                else if (src.StartsWith("Base Locked Clone ", System.StringComparison.OrdinalIgnoreCase))
                    src = "Base Vector " + ExtractVectorTag(src);

                hintLine = $"<color=#94A3B8>Frozen snapshot of {src} (Head locked)</color>";
            }
            else
            {
                if (displayName.StartsWith("Base Mirror ", System.StringComparison.OrdinalIgnoreCase))
                {
                    string tag = ExtractVectorTag(displayName);
                    hintLine = $"<color=#94A3B8>Mirrors Base Vector {tag} in real time</color>";
                }
                else if (displayName.EndsWith(" Mirror", System.StringComparison.OrdinalIgnoreCase))
                {
                    string src = displayName.Substring(0, displayName.Length - " Mirror".Length).Trim();
                    hintLine = $"<color=#94A3B8>Mirrors {src} in real time</color>";
                }
                else
                {
                    hintLine = $"<color=#94A3B8>Mirrors {displayName} in real time</color>";
                }
            }
        }
        else
        {
            hintLine = "<color=#94A3B8>Drag base = Move origin | Drag head = Resize</color>";
        }

        return $"{vLine}\n{uLine}\n{hintLine}";
    }

    private void UpdateContextUI_Base(Vector3WorldBase wb)
    {
        if (titleText != null)
        {
            titleText.text = $"<b>{GetBaseVectorDisplayName(wb)}</b>";
        }

        if (bodyText != null)
        {
            // Position bodyText in the upper section of the card, leaving the bottom for interactive elements
            RectTransform bodyRt = bodyText.GetComponent<RectTransform>();
            if (bodyRt != null)
            {
                bodyRt.anchorMin = new Vector2(0f, 1f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.pivot = new Vector2(0.5f, 1f);
                bodyRt.anchoredPosition = new Vector2(0f, -36f);
                bodyRt.sizeDelta = new Vector2(-24f, 80f);
            }

            bodyText.fontSize = 11.5f;
            bodyText.enableAutoSizing = false;
            bodyText.alignment = TextAlignmentOptions.TopLeft;
            bodyText.lineSpacing = 15f;
            bodyText.text = GetBaseVectorStudentContext(wb);
        }

        bool isMirror = wb != null && (wb.referenceValue != null || HammerLock.HasSavedRef(wb) || _mirrorVectorNames.ContainsKey(wb));
        float row1Y = 82f;
        float row2Y = 48f;

        RectTransform canvasRt = GetComponent<RectTransform>();
        if (canvasRt != null)
        {
            canvasRt.sizeDelta = new Vector2(260f, 260f);
        }

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel != null)
        {
            if (lockHeadButton == null)
            {
                EnsureBaseLockHeadButton(panel);
            }
            if (lockHeadButton != null)
            {
                RectTransform rt = lockHeadButton.GetComponent<RectTransform>();
                if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != row1Y || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(14f, row1Y);
                    rt.sizeDelta = new Vector2(112f, 28f);

                    Vector3 lp = rt.localPosition;
                    lp.z = -0.02f;
                    rt.localPosition = lp;
                }
            }

            if (lockMoveButton == null)
            {
                EnsureBaseLockBodyButton(panel);
            }
            if (lockMoveButton != null)
            {
                RectTransform rt = lockMoveButton.GetComponent<RectTransform>();
                if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != row1Y || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(134f, row1Y);
                    rt.sizeDelta = new Vector2(112f, 28f);

                    Vector3 lp = rt.localPosition;
                    lp.z = -0.02f;
                    rt.localPosition = lp;
                }
            }

            if (snapButton == null)
            {
                EnsureBaseSnapButton(panel);
            }
            if (snapButton != null)
            {
                RectTransform rt = snapButton.GetComponent<RectTransform>();
                if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != row2Y || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(14f, row2Y);
                    rt.sizeDelta = new Vector2(112f, 28f);

                    Vector3 lp = rt.localPosition;
                    lp.z = -0.02f;
                    rt.localPosition = lp;
                }
            }

            if (deleteButton == null)
            {
                EnsureBaseDeleteButton(panel);
            }
            if (deleteButton != null)
            {
                RectTransform rt = deleteButton.GetComponent<RectTransform>();
                if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != row2Y || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(134f, row2Y);
                    rt.sizeDelta = new Vector2(112f, 28f);

                    Vector3 lp = rt.localPosition;
                    lp.z = -0.02f;
                    rt.localPosition = lp;
                }
            }

            if (mirrorButton == null)
            {
                EnsureBaseMirrorButton(panel);
            }
            if (mirrorButton != null)
            {
                bool canMirror = !isMirror && wb != null && wb.myOperation == null && wb.referenceValue == null && !HammerLock.HasSavedRef(wb) && !_mirrorVectorNames.ContainsKey(wb);
                mirrorButton.gameObject.SetActive(canMirror);

                if (canMirror)
                {
                    RectTransform rt = mirrorButton.GetComponent<RectTransform>();
                    if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 134f || rt.anchoredPosition.y != 14f || rt.sizeDelta.x != 112f || rt.sizeDelta.y != 28f))
                    {
                        rt.anchorMin = new Vector2(0f, 0f);
                        rt.anchorMax = new Vector2(0f, 0f);
                        rt.pivot = new Vector2(0f, 0f);
                        rt.anchoredPosition = new Vector2(134f, 14f);
                        rt.sizeDelta = new Vector2(112f, 28f);

                        Vector3 lp = rt.localPosition;
                        lp.z = -0.02f;
                        rt.localPosition = lp;
                    }
                }
            }

            if (colourButton == null)
            {
                EnsureBaseColourButton(panel);
            }
            if (colourButton != null)
            {
                bool showMirror = mirrorButton != null && mirrorButton.gameObject.activeSelf;
                float btnWidth = showMirror ? 112f : 232f;

                RectTransform rt = colourButton.GetComponent<RectTransform>();
                if (rt != null && (rt.anchorMin.x != 0f || rt.anchoredPosition.x != 14f || rt.anchoredPosition.y != 14f || rt.sizeDelta.x != btnWidth || rt.sizeDelta.y != 28f))
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(14f, 14f);
                    rt.sizeDelta = new Vector2(btnWidth, 28f);

                    Vector3 lp = rt.localPosition;
                    lp.z = -0.02f;
                    rt.localPosition = lp;
                }
                // Colour button is active on both standalone base vectors and mirror vectors
                colourButton.gameObject.SetActive(wb != null && wb.myOperation == null);
            }
        }

        bool isHeadLocked = CheckIsHeadLockedBase(wb);
        UpdateBaseLockHeadVisuals(isHeadLocked);

        bool isMoveLocked = CheckIsMoveLockedBase(wb);
        UpdateBaseLockBodyVisuals(isMoveLocked);

        bool isSnapOn = IsSnapEnabled(wb);
        UpdateBaseSnapButtonVisuals(isSnapOn);

        if (wb != null && wb.myOperation == null)
        {
            string colName = HammerColour.GetCurrentColourName(wb);
            UpdateBaseColourButtonVisuals(colName);
        }
    }
}

