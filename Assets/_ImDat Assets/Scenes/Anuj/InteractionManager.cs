using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Place this on a single GameObject in the scene.
/// Automatically applies colour-on-select and snap-to-grid-on-deselect to all
/// XRGrabInteractables, and shows a win message + loads the next scene on win.
/// </summary>
public class InteractionManager : MonoBehaviour
{
    [Header("Colour Settings")]
    public Color selectedColour = Color.red;

    [Header("Snap-to-Grid Settings")]
    [SerializeField] private bool _snapEnabled = true;
    public bool snapEnabled
    {
        get => _snapEnabled;
        set { _snapEnabled = value; ApplySnapToggle(); }
    }
    public float gridSize = 1f;

    [Header("Vector Settings")]
    [SerializeField] private bool _showVectorValues = true;
    public bool showVectorValues
    {
        get => _showVectorValues;
        set { _showVectorValues = value; ApplyVectorValuesToggle(); }
    }

    [Header("Grid Visualiser")]
    [Tooltip("How many grid cells to draw in each direction while an object is held.")]
    public int gridCellRadius = 4;

    [Header("Grid References")]
    [Tooltip("Optional: assign the TableGridRenderer in the scene. When snap is toggled off, the table grid hides too.")]
    public TableGridRenderer tableGrid;

    [Header("Win Condition")]
    public Vector3 targetPosition = new Vector3(1f, 1f, 1f);
    public string nextSceneName = "DemoScene 2";
    public float nextLevelDelay = 2f;

    [Header("Win UI")]
    [Tooltip("Assign a UI panel from the scene. Leave empty to auto-create one.")]
    public GameObject winMessagePanel;

    private Dictionary<XRGrabInteractable, Color> originalColours = new();
    private readonly List<MovementGridVisualiser>  _visualisers    = new();
    private GameObject _createdPanel;

    void Start()
    {
        XRGrabInteractable[] allInteractables = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var interactable in allInteractables)
            RegisterInteractable(interactable);

        ApplySnapToggle(); // seed initial state
        ApplyVectorValuesToggle(); // seed initial vector display state
        Debug.Log($"[InteractionManager] Registered {allInteractables.Length} interactable(s).");
    }

    // Called by the property setter AND OnValidate so both runtime and
    // Editor Inspector changes propagate to all visualiser components.
    void ApplySnapToggle()
    {
        // Table permanent grid
        if (tableGrid != null)
            tableGrid.enabled = _snapEnabled;

        // Per-object movement grid (shown while held)
        foreach (var vis in _visualisers)
            if (vis != null) vis.enabled = _snapEnabled;
    }

    // Fired by Unity whenever an Inspector field changes in the Editor.
    void OnValidate() 
    { 
        ApplySnapToggle(); 
        ApplyVectorValuesToggle(); 
    }

    void ApplyVectorValuesToggle()
    {
        Vector3Relay[] relays = FindObjectsByType<Vector3Relay>(FindObjectsSortMode.None);
        foreach (var relay in relays)
        {
            if (relay != null) relay.showValue = _showVectorValues;
        }
    }

    /// <summary>
    /// Called by a UI Toggle's OnValueChanged event to toggle snapping at runtime.
    /// </summary>
    public void SetSnapEnabled(bool value)
    {
        snapEnabled = value;
    }

    /// <summary>
    /// Called by a UI Toggle's OnValueChanged event to show/hide vector values at runtime.
    /// </summary>
    public void SetShowVectorValues(bool value)
    {
        showVectorValues = value;
    }

    /// <summary>
    /// Called by an XR Slider's OnValueChanged event to change the snap grid size at runtime.
    /// </summary>
    public void SetGridSize(float value)
    {
        gridSize = Mathf.Max(0.01f, value); // guard against 0 which would break snap maths

        // Propagate the new grid size to all registered visualisers
        foreach (var vis in _visualisers)
            if (vis != null) vis.gridSize = gridSize;

        Debug.Log($"[InteractionManager] Grid size set to {gridSize}");
    }

    /// <summary>
    /// Reloads the current scene, resetting everything back to its original saved state.
    /// Wire this to the reset button's click/poke event.
    /// </summary>
    public void ResetScene()
    {
        Debug.Log("[InteractionManager] Resetting scene...");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>Call this to register XRGrabInteractables spawned at runtime.</summary>
    public void RegisterInteractable(XRGrabInteractable interactable)
    {
        Renderer rend = interactable.GetComponent<Renderer>();
        if (rend != null)
            originalColours[interactable] = rend.material.color;

        interactable.selectEntered.AddListener(OnSelected);
        interactable.selectExited.AddListener(OnDeselected);

        // Attach (or refresh) the grid visualiser
        var vis = interactable.GetComponent<MovementGridVisualiser>()
               ?? interactable.gameObject.AddComponent<MovementGridVisualiser>();
        vis.gridSize   = gridSize;
        vis.cellRadius = gridCellRadius;
        vis.enabled    = _snapEnabled;
        if (!_visualisers.Contains(vis)) _visualisers.Add(vis);
    }

    void OnSelected(SelectEnterEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable)
        {
            Renderer rend = interactable.GetComponent<Renderer>();
            if (rend != null)
                rend.material.color = selectedColour;
        }
    }

    void OnDeselected(SelectExitEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable)
        {
            Renderer rend = interactable.GetComponent<Renderer>();
            if (rend != null && originalColours.TryGetValue(interactable, out Color original))
                rend.material.color = original;

            StartCoroutine(SnapNextFrame(interactable.transform));
        }
    }

    IEnumerator SnapNextFrame(Transform t)
    {
        yield return null;

        if (!snapEnabled || gridSize == 0f) yield break;

        Vector3 pos = t.localPosition;
        pos.x = Mathf.Round(pos.x / gridSize) * gridSize;
        pos.y = Mathf.Round(pos.y / gridSize) * gridSize;
        pos.z = Mathf.Round(pos.z / gridSize) * gridSize;

        if (t.localPosition != pos) t.localPosition = pos;
        if (t.localRotation != Quaternion.identity) t.localRotation = Quaternion.identity;

        Debug.Log($"[InteractionManager] Snapped {t.name} to {pos}");

        if (t.position == targetPosition)
        {
            Debug.Log($"[InteractionManager] Win! {t.name} reached {targetPosition}");
            ShowWinMessage();
            StartCoroutine(LoadNextLevel());
        }
    }

    // ── Win UI ────────────────────────────────────────────────────────────────

    void ShowWinMessage()
    {
        if (winMessagePanel != null)
        {
            winMessagePanel.SetActive(true);
            Debug.Log("[InteractionManager] Showing assigned winMessagePanel.");
            return;
        }

        // Robust camera lookup — XR cameras are sometimes not tagged MainCamera
        Camera cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            Debug.LogWarning("[InteractionManager] No camera found — cannot show win UI.");
            return;
        }

        Debug.Log($"[InteractionManager] Creating win UI in front of camera: {cam.name}");

        _createdPanel = new GameObject("WinMessagePanel");

        Canvas canvas = _createdPanel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        _createdPanel.AddComponent<CanvasScaler>();
        _createdPanel.AddComponent<GraphicRaycaster>();

        // Place 0.5m in front of camera at eye level
        _createdPanel.transform.position = cam.transform.position + cam.transform.forward * 0.5f;
        _createdPanel.transform.rotation = cam.transform.rotation;
        _createdPanel.transform.localScale = Vector3.one * 0.0015f;

        // Dark background
        GameObject bg = new GameObject("Background");
        bg.transform.SetParent(_createdPanel.transform, false);
        Image img = bg.AddComponent<Image>();
        img.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        bg.GetComponent<RectTransform>().sizeDelta = new Vector2(700, 220);

        // Text — no custom font, uses Unity default
        GameObject textObj = new GameObject("WinText");
        textObj.transform.SetParent(bg.transform, false);
        Text text = textObj.AddComponent<Text>();
        text.text = "Good Job!";
        text.fontSize = 48;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.resizeTextForBestFit = false;
        // Let Unity use its built-in default font (no ttf resource dependency)
        text.font = Font.CreateDynamicFontFromOSFont("Arial", 80);
        if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.sizeDelta = new Vector2(700, 220);
        textRect.anchoredPosition = Vector2.zero;

        Debug.Log("[InteractionManager] Win UI created successfully.");
    }


    void HideWinMessage()
    {
        if (winMessagePanel != null) winMessagePanel.SetActive(false);
        if (_createdPanel != null) Destroy(_createdPanel);
    }

    // ── Scene Loading ─────────────────────────────────────────────────────────

    IEnumerator LoadNextLevel()
    {
        yield return new WaitForSeconds(nextLevelDelay);
        HideWinMessage();

        if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
        else
            Debug.Log("[InteractionManager] No next scene set — all levels complete!");
    }
}
