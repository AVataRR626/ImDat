using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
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
public class VectorContextDisplay : MonoBehaviour
{
    [Header("UI Text References")]
    [Tooltip("The TextMeshPro component that displays the 6 capability lines. Auto-detected if left empty.")]
    public TMP_Text bodyText;

    [Tooltip("Optional TextMeshPro component for the title. Auto-detected if you have a separate title.")]
    public TMP_Text titleText;

    [Tooltip("Optional 'X' close button to dismiss the context card. Auto-detected if present in children.")]
    public Button closeButton;

    [Tooltip("Interactive button to lock/unlock the vector directly from the Context UI (Option A).")]
    public Button lockButton;

    [Tooltip("Optional text component inside the Lock button.")]
    public TMP_Text lockButtonText;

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
    private int _lastOperandCount = -1;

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

        if (_vectorOp != null)
        {
            _vectorOp.onMergeOperand.RemoveListener(OnOperandMerged);
            _vectorOp.onMergeOperand.AddListener(OnOperandMerged);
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
            UpdateContextUI();
        }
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

    private bool _lastLockedState = false;
    private float _lastLockClickTime = -1f;

    private void LateUpdate()
    {
        UpdateBillboardRotation();

        // If this base vector is merged into an operation, keep its UI permanently closed
        if (_vectorBase != null && IsMergedBase())
        {
            if (gameObject.activeSelf)
            {
                wasClosedByUser = true;
                isPinned = false;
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
                if (currentCount != _lastOperandCount)
                {
                    _lastOperandCount = currentCount;
                    UpdateContextUI();
                }
            }

            bool currentLocked = _vectorBase != null ? CheckIsLockedBase(_vectorBase) : (_vectorOp != null && CheckIsLockedOp(_vectorOp));
            if (currentLocked != _lastLockedState)
            {
                _lastLockedState = currentLocked;
                UpdateContextUI();
            }
        }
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
        Hide();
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
        Hide();
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Last Hover Exited" or "Hover Exited" event.
    /// If pinned, the UI stays visible! If unpinned, the UI hides.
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

        Debug.Log($"[VectorContextDisplay] HoverExited on '{transform.parent?.name}' -> HIDING (Unpinned)");
        Hide();
    }

    /// <summary>
    /// Connect to XRGrabInteractable's "Select Entered" (grip/grab).
    /// If the UI is closed (or was closed with 'X'), grabbing brings it back and pins it open.
    /// If the UI is already open and pinned, grabbing leaves it pinned (only the 'X' button closes it).
    /// If the vector is merged into an operand, UI remains permanently closed.
    /// </summary>
    public void OnSelectEntered()
    {
        if (!GlobalContextEnabled) return;

        // If merged into an operand, UI must remain permanently closed
        if (IsMergedBase())
        {
            return;
        }

        // If already open and pinned, grabbing does nothing — only the 'X' button can close it
        if (isPinned && gameObject.activeSelf) return;

        // Reset closed state, pin, and show
        wasClosedByUser = false;
        isPinned = true;
        Show();
        Debug.Log($"[VectorContextDisplay] Grabbed '{transform.parent?.name}' -> Brought UI back (Pinned)");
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
            Hide();
        }
        else
        {
            wasClosedByUser = false;
            isPinned = true;
            Show();
        }
    }

    /// <summary>
    /// Explicitly sets the pinned state for this block.
    /// </summary>
    public void SetPinned(bool pinned)
    {
        if (IsMergedBase()) return;

        isPinned = pinned;
        if (isPinned)
        {
            wasClosedByUser = false;
            Show();
        }
        else
        {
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

        gameObject.SetActive(true);
        EnsureRaycaster();
        EnsureLockButtonExists();
        UpdateBillboardRotation();
        _lastOperandCount = _vectorOp != null && _vectorOp.operands != null ? _vectorOp.operands.Count : -1;
        _lastLockedState = _vectorBase != null ? CheckIsLockedBase(_vectorBase) : (_vectorOp != null && CheckIsLockedOp(_vectorOp));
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
    /// Hides and unpins all currently active Context UIs in the scene.
    /// </summary>
    public static void HideAll()
    {
        for (int i = _activeDisplays.Count - 1; i >= 0; i--)
        {
            if (_activeDisplays[i] != null)
            {
                _activeDisplays[i].isPinned = false;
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

        if (closeButton == null && panel != null)
        {
            Transform cb = panel.Find("Close Button");
            if (cb != null) closeButton = cb.GetComponent<Button>();
        }
        if (closeButton == null)
        {
            Button[] allBtns = GetComponentsInChildren<Button>(true);
            foreach (var b in allBtns)
            {
                if (b.gameObject.name.IndexOf("Close", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    closeButton = b;
                    break;
                }
            }
        }
        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(OnCloseButtonClicked);
            closeButton.onClick.AddListener(OnCloseButtonClicked);
        }

        if (lockButton == null && panel != null)
        {
            Transform lb = panel.Find("Lock Button");
            if (lb != null) lockButton = lb.GetComponent<Button>();
        }
        if (lockButton == null)
        {
            Button[] allBtns = GetComponentsInChildren<Button>(true);
            foreach (var b in allBtns)
            {
                if (b.gameObject.name.IndexOf("Lock", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lockButton = b;
                    break;
                }
            }
        }

        EnsureRaycaster();
        EnsureBackgroundCardStyling();
        EnsureLockButtonExists();
    }

    /// <summary>
    /// Step 1: Ensures the Context UI card background is high contrast (94% opacity dark slate)
    /// with a subtle, crisp rounded border outline so it stands out cleanly against 3D objects in VR.
    /// </summary>
    private void EnsureBackgroundCardStyling()
    {
        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel == null) return;

        Image bgImage = panel.GetComponent<Image>();
        if (bgImage != null)
        {
            // 94% opacity dark slate (RGB: 20, 26, 36) prevents 3D scene from bleeding through
            bgImage.color = new Color(0.08f, 0.10f, 0.14f, 0.94f);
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
        var canvas = GetComponent<Canvas>() ?? GetComponentInParent<Canvas>() ?? GetComponentInChildren<Canvas>();
        if (canvas != null)
        {
            var raycaster = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
            if (raycaster == null)
            {
                raycaster = canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            raycaster.checkFor3DOcclusion = false; // Never let 3D block colliders block UI clicks
            raycaster.checkFor2DOcclusion = false;
        }
    }

    /// <summary>
    /// Automatically ensures the interactive Option A Lock Button exists and is fully wired.
    /// </summary>
    private void EnsureLockButtonExists()
    {
        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : transform;
        if (panel == null) return;

        if (lockButton == null)
        {
            Transform existingBtn = panel.Find("Lock Button");
            if (existingBtn != null)
            {
                lockButton = existingBtn.GetComponent<Button>();
            }
        }

        if (lockButton == null)
        {
            GameObject btnGo = new GameObject("Lock Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(panel, false);

            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(12f, -38f);
            rt.sizeDelta = new Vector2(165f, 26f);

            Image img = btnGo.GetComponent<Image>();
            img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
            img.raycastTarget = true;
            img.raycastPadding = new Vector4(-10f, -10f, -10f, -10f); // Generous hit padding for easy VR laser clicks!

            Outline outline = btnGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.2f, 0.8f, 0.6f, 0.5f);
            outline.effectDistance = new Vector2(1f, -1f);
            outline.enabled = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
            colors.pressedColor = new Color(0.08f, 0.11f, 0.16f, 1f);
            colors.selectedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            btn.colors = colors;

            GameObject textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(btnGo.transform, false);

            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 0f);
            textRt.offsetMax = new Vector2(-8f, 0f);

            TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b>Status:</b>  <color=#34D399>Unlocked</color>";
            tmp.fontSize = 12;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = Color.white;
            tmp.raycastTarget = false; // Never block raycast!

            if (bodyText != null)
            {
                tmp.font = bodyText.font;
                tmp.fontSharedMaterial = bodyText.fontSharedMaterial;
            }

            lockButton = btn;
            lockButtonText = tmp;

            // Offset bodyText rect slightly to fit cleanly below the Lock Button
            if (bodyText != null)
            {
                RectTransform bodyRt = bodyText.GetComponent<RectTransform>();
                if (bodyRt != null)
                {
                    bodyRt.anchoredPosition = new Vector2(0f, -32f);
                    bodyRt.sizeDelta = new Vector2(-20f, -74f);
                }
            }
        }

        if (lockButton != null)
        {
            lockButton.onClick.RemoveListener(OnLockButtonClicked);
            lockButton.onClick.AddListener(OnLockButtonClicked);

            if (lockButtonText == null)
                lockButtonText = lockButton.GetComponentInChildren<TMP_Text>(true);

            if (lockButtonText != null)
                lockButtonText.raycastTarget = false; // Always ensure child text never blocks raycasts
        }
    }

    /// <summary>
    /// Invoked when the interactive Option A Lock Button is clicked via XR Ray or direct interaction.
    /// </summary>
    public void OnLockButtonClicked()
    {
        if (!GlobalContextEnabled) return;
        if (IsMergedBase()) return; // Never allow interaction if merged into operand

        if (Time.unscaledTime - _lastLockClickTime < 0.2f) return; // Debounce
        _lastLockClickTime = Time.unscaledTime;

        if (_vectorBase != null)
        {
            bool isLocked = CheckIsLockedBase(_vectorBase);
            HammerLock.SetVectorLocked(_vectorBase, !isLocked);
            _lastLockedState = !isLocked;
            Debug.Log($"[VectorContextDisplay] Toggled lock on Base '{_vectorBase.name}' -> now {(!isLocked ? "LOCKED" : "UNLOCKED")}");
        }
        else if (_vectorOp != null)
        {
            bool isLocked = CheckIsLockedOp(_vectorOp);
            SetVectorOpLocked(_vectorOp, !isLocked);
            _lastLockedState = !isLocked;
            Debug.Log($"[VectorContextDisplay] Toggled lock on Op '{_vectorOp.name}' -> now {(!isLocked ? "LOCKED" : "UNLOCKED")}");
        }

        UpdateContextUI();
    }

    public static void SetVectorOpLocked(Vector3WorldOp op, bool locked)
    {
        if (op == null) return;

        var grabs = op.GetComponentsInChildren<XRGrabInteractable>(true);
        foreach (var g in grabs) g.enabled = !locked;

        var cols = op.GetComponentsInChildren<Collider>(true);
        foreach (var c in cols)
        {
            if (!c.isTrigger) c.enabled = !locked;
        }
    }

    private void UpdateLockButtonVisuals(bool isLocked)
    {
        if (lockButton == null) return;

        if (lockButtonText != null)
        {
            lockButtonText.text = isLocked
                ? "<b>Status:</b>  <color=#F87171>Locked</color>"
                : "<b>Status:</b>  <color=#34D399>Unlocked</color>";
        }

        Image img = lockButton.GetComponent<Image>();
        if (img != null)
        {
            img.color = isLocked
                ? new Color(0.28f, 0.10f, 0.10f, 0.95f) // Crimson tint
                : new Color(0.12f, 0.16f, 0.23f, 0.95f); // Slate tint
        }

        Outline outline = lockButton.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = isLocked
                ? new Color(0.95f, 0.32f, 0.32f, 0.6f) // Crimson glow
                : new Color(0.20f, 0.83f, 0.60f, 0.5f); // Emerald glow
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

        // 1. Merged Vectors (e.g. 0/2, 1/2, 2/2)
        int operandCount = op.operands != null ? op.operands.Count : 0;
        int maxOperands = op.maxSubjects > 0 ? op.maxSubjects : 2;

        string mergedColor = operandCount == 0 
            ? "#F87171" 
            : (operandCount < maxOperands ? "#FBBF24" : "#34D399");

        int remaining = maxOperands - operandCount;
        string needsStr = remaining == 1 ? "Needs 1 more" : $"Needs {remaining} more";
        string mergedStatus = operandCount == 0 
            ? "Empty" 
            : (operandCount < maxOperands ? needsStr : "Complete");

        string mergedStr = $"<color={mergedColor}>{operandCount}/{maxOperands} ({mergedStatus})</color>";

        // 2. Locked / Unlocked
        bool isLocked = CheckIsLockedOp(op);
        UpdateLockButtonVisuals(isLocked);

        string lockLine = lockButton != null ? "" : $"<b>Status:</b>   {(isLocked ? "<color=#F87171>Locked</color>" : "<color=#34D399>Unlocked</color>")}\n";

        // 3. Can be deleted
        string delStr = "<color=#34D399>Allowed</color>";

        // 4. Can be cloned
        // Simple blocks without operands cannot spawn clones until max operands are merged
        bool canClone = operandCount >= maxOperands;
        string cloneStr = canClone 
            ? "<color=#34D399>Allowed (Result)</color>" 
            : $"<color=#F87171>No (Needs {maxOperands} vectors)</color>";

        // 5. Can be swapped (Omitted for ADD since addition is commutative)
        bool isAdd = op.operation == Vector3WorldOp.Operation.Add;
        bool canSwap = operandCount >= 2;
        string swapStr = canSwap 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>No (Needs 2 vectors)</color>";

        // 6. Can be coloured
        Renderer rend = op.GetComponent<Renderer>() ?? op.GetComponentInChildren<Renderer>();
        bool canColour = rend != null;
        string colourStr = canColour 
            ? "<color=#34D399>Allowed</color>" 
            : "<color=#F87171>Blocked</color>";

        // 7. Can be unmerged
        // Can only unmerge if there are vectors inside the operation
        bool canUnmerge = operandCount > 0;
        string unmergeStr = canUnmerge 
            ? $"<color=#34D399>Allowed ({operandCount} vector{(operandCount > 1 ? "s" : "")})</color>" 
            : "<color=#F87171>No (Empty)</color>";

        // Formatted List
        string swapLine = isAdd ? "" : $"<b>Swap:</b>     {swapStr}\n";

        bodyText.text =
            $"<b>Merged:</b>   {mergedStr}\n" +
            lockLine +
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
        UpdateLockButtonVisuals(isLocked);

        string lockLine = lockButton != null ? "" : $"<b>Status:</b>   {(isLocked ? "<color=#F87171>Locked</color>" : "<color=#34D399>Unlocked</color>")}\n";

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
            lockLine +
            $"<b>Delete:</b>   {delStr}\n" +
            $"<b>Clone:</b>    {cloneStr}\n" +
            $"<b>Swap:</b>     {swapStr}\n" +
            $"<b>Colour:</b>   {colourStr}\n" +
            $"<b>Unmerge:</b>  {unmergeStr}";
    }

    private bool CheckIsLockedBase(Vector3WorldBase wb)
    {
        if (wb == null) return false;
        if (HammerLock.IsVectorLocked(wb)) return true;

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

