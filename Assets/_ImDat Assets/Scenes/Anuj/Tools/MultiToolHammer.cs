using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Universal Multi-Tool Hammer that combines all individual tool functions into one:
/// - Clone (spawns clones of vectors or operation results)
/// - Swap (swaps operands on operation blocks)
/// - Lock (freezes/locks vector values & handles)
/// - Separate (unmerges vectors from operation blocks)
/// - Colour (cycles vector colors)
/// - Delete (safely removes/deactivates vectors or operations)
///
/// Can be switched:
/// 1. Directly in the Unity Inspector (via the 'Current Mode' dropdown or right-click Context Menu)
/// 2. Via VR Controller Trigger ('Activate' action) when enableControllerToggle is enabled.
/// </summary>
[DisallowMultipleComponent]
public class MultiToolHammer : MonoBehaviour
{
    public enum HammerMode
    {
        Clone,
        Swap,
        Lock,
        Separate,
        Colour,
        Delete
    }

    [Header("Mode Configuration")]
    [Tooltip("The currently active tool mode. Can be changed live in the Inspector during play or edit mode.")]
    public HammerMode currentMode = HammerMode.Clone;

    [Header("Controller Toggle")]
    [Tooltip("If true, squeezing the trigger (Activate) while holding the hammer in VR cycles the mode.")]
    public bool enableControllerToggle = false;

    [Header("Visual Components")]
    [Tooltip("MeshRenderer of the hammer head to tint with mode colors. Auto-detected if null.")]
    public Renderer hammerHeadRenderer;

    [Tooltip("3D TextMeshPro text on the hammer displaying the active mode. Auto-detected if null.")]
    public TMP_Text modeLabelText;

    [Tooltip("Emission intensity for the hammer head color glow.")]
    [Range(0f, 3f)]
    public float emissionIntensity = 1.0f;

    [Header("Hit Configuration")]
    public List<string> excludeTags = new() { "Player", "Hand", "Table" };
    public float cooldownDuration = 0.5f;
    public float separateOffsetDistance = 0.3f;

    // Cooldown timer
    private float _cooldown = 0f;

    // XR Grab Interactable reference for controller trigger input
    private XRGrabInteractable _grabInteractable;

    // --- State Storage for Lock Mode ---
    private static readonly HashSet<Vector3WorldBase> _lockedVectors = new();
    private static readonly Dictionary<Vector3WorldBase, Vector3Relay> _savedLockRefs = new();

    // --- State Storage for Colour Mode ---
    private static readonly Color[] _colourPalette = {
        Color.red,
        Color.green,
        Color.blue,
        Color.yellow,
        Color.white,
        Color.black
    };
    private static readonly Dictionary<Vector3WorldBase, int> _vectorColourIndices = new();
    private static readonly Dictionary<Vector3WorldBase, (Color baseCol, Color emissionCol)> _originalVectorColours = new();

    private void Awake()
    {
        FindReferences();
    }

    private void Start()
    {
        FindReferences();
        UpdateVisuals();
    }

    private void OnEnable()
    {
        if (_grabInteractable == null)
            _grabInteractable = GetComponentInParent<XRGrabInteractable>() ?? GetComponentInChildren<XRGrabInteractable>();

        if (_grabInteractable != null)
        {
            _grabInteractable.activated.AddListener(OnGrabActivated);
        }
    }

    private void OnDisable()
    {
        if (_grabInteractable != null)
        {
            _grabInteractable.activated.RemoveListener(OnGrabActivated);
        }
    }

    private void Update()
    {
        if (_cooldown > 0f)
            _cooldown -= Time.deltaTime;
    }

    private void OnValidate()
    {
        // Updates visuals in the scene immediately when changed in the Inspector
        FindReferences();
        UpdateVisuals();
    }

    /// <summary>
    /// Auto-detects the hammer head renderer and mode label text if not manually linked in the Inspector.
    /// </summary>
    private void FindReferences()
    {
        if (hammerHeadRenderer == null)
        {
            Transform headTrans = transform.Find("HammerHead");
            if (headTrans == null) headTrans = transform.Find("Hammer Head");
            if (headTrans != null)
                hammerHeadRenderer = headTrans.GetComponent<Renderer>();
            if (hammerHeadRenderer == null)
                hammerHeadRenderer = GetComponentInChildren<Renderer>();
        }

        if (modeLabelText == null)
        {
            modeLabelText = GetComponentInChildren<TMP_Text>(true);
        }

        if (_grabInteractable == null)
        {
            _grabInteractable = GetComponentInParent<XRGrabInteractable>() ?? GetComponentInChildren<XRGrabInteractable>();
        }
    }

    /// <summary>
    /// Switches to the next available tool mode in sequence.
    /// </summary>
    [ContextMenu("Cycle Next Mode")]
    public void CycleNextMode()
    {
        int totalModes = Enum.GetValues(typeof(HammerMode)).Length;
        int nextModeIndex = ((int)currentMode + 1) % totalModes;
        SetMode((HammerMode)nextModeIndex);
    }

    /// <summary>
    /// Switches to the previous tool mode in sequence.
    /// </summary>
    [ContextMenu("Cycle Previous Mode")]
    public void CyclePreviousMode()
    {
        int totalModes = Enum.GetValues(typeof(HammerMode)).Length;
        int prevModeIndex = ((int)currentMode - 1 + totalModes) % totalModes;
        SetMode((HammerMode)prevModeIndex);
    }

    /// <summary>
    /// Explicitly sets the active tool mode and updates visuals.
    /// </summary>
    public void SetMode(HammerMode newMode)
    {
        currentMode = newMode;
        UpdateVisuals();
        Debug.Log($"[MultiToolHammer] Mode switched to: <b>{currentMode}</b>");
    }

    /// <summary>
    /// Called when the XR Grab Interactable fires an activate event (controller trigger squeeze while held).
    /// </summary>
    private void OnGrabActivated(ActivateEventArgs args)
    {
        if (!enableControllerToggle) return;

        CycleNextMode();

        // Send tactile haptic feedback to the controller
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
        {
            inputInteractor.SendHapticImpulse(0.5f, 0.08f);
        }
    }

    /// <summary>
    /// Updates the hammer head material color and floating 3D TextMeshPro label.
    /// </summary>
    public void UpdateVisuals()
    {
        Color modeColor = GetColorForMode(currentMode);
        string modeTitle = GetTitleForMode(currentMode);

        // 1. Update TMP Label
        if (modeLabelText != null)
        {
            modeLabelText.text = modeTitle;
            modeLabelText.color = Color.white;
        }

        // 2. Update Hammer Head Material
        if (hammerHeadRenderer != null)
        {
            Material mat = Application.isPlaying ? hammerHeadRenderer.material : hammerHeadRenderer.sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", modeColor);
                else if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", modeColor);

                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", modeColor * emissionIntensity);
                }
            }
        }
    }

    private Color GetColorForMode(HammerMode mode)
    {
        return mode switch
        {
            HammerMode.Clone    => new Color(0.15f, 0.95f, 0.25f), // Vibrant Green
            HammerMode.Swap     => new Color(1.0f, 0.85f, 0.1f),   // Bright Gold / Yellow
            HammerMode.Lock     => new Color(0.1f, 0.75f, 1.0f),   // Electric Cyan
            HammerMode.Separate => new Color(0.85f, 0.25f, 1.0f),  // Purple / Violet
            HammerMode.Colour   => new Color(0.95f, 0.95f, 0.95f), // Pure White
            HammerMode.Delete   => new Color(1.0f, 0.2f, 0.2f),    // Bright Crimson Red
            _                   => Color.white
        };
    }

    private string GetTitleForMode(HammerMode mode)
    {
        return mode switch
        {
            HammerMode.Clone    => "CLONE",
            HammerMode.Swap     => "SWAP",
            HammerMode.Lock     => "LOCK",
            HammerMode.Separate => "SEPARATE",
            HammerMode.Colour   => "COLOUR",
            HammerMode.Delete   => "DELETE",
            _                   => mode.ToString().ToUpper()
        };
    }

    // --- Collision & Trigger Dispatching ---

    private void OnCollisionEnter(Collision collision)
    {
        HandleHit(collision.gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        HandleHit(other.gameObject);
    }

    private void HandleHit(GameObject hitObject)
    {
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(hitObject.tag)) return;

        switch (currentMode)
        {
            case HammerMode.Clone:
                ExecuteClone(hitObject);
                break;
            case HammerMode.Swap:
                ExecuteSwap(hitObject);
                break;
            case HammerMode.Lock:
                ExecuteLock(hitObject);
                break;
            case HammerMode.Separate:
                ExecuteSeparate(hitObject);
                break;
            case HammerMode.Colour:
                ExecuteColour(hitObject);
                break;
            case HammerMode.Delete:
                ExecuteDelete(hitObject);
                break;
        }
    }

    // =========================================================================
    //  MODE ACTIONS
    // =========================================================================

    private void ExecuteClone(GameObject hitObject)
    {
        // 1. Try Vector3WorldOp first
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.CloneAllow();
            op.SpawnClone();
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Clone] Cloned Op: '{op.name}'");
            return;
        }

        // 2. Check Vector3WorldBase
        Vector3WorldBase wb = FindVectorBase(hitObject);
        if (wb != null && wb.myOperation == null)
        {
            wb.SpawnClone();
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Clone] Cloned VectorBase: '{wb.name}'");
        }
    }

    private void ExecuteSwap(GameObject hitObject)
    {
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.SwapOperands();
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Swap] Swapped operands on Op: '{op.name}'");
        }
    }

    private void ExecuteLock(GameObject hitObject)
    {
        Vector3WorldBase wb = FindVectorBase(hitObject);
        if (wb == null) return;

        bool isLocked = _lockedVectors.Contains(wb);

        if (!isLocked)
        {
            _lockedVectors.Add(wb);
            SetChildInteractable(wb, "Line", false);
            SetChildInteractable(wb, "VectorHead", false);

            if (wb.referenceValue != null)
            {
                _savedLockRefs[wb] = wb.referenceValue;
                wb.referenceValue = null;
            }

            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Lock] LOCKED: '{wb.name}'");
        }
        else
        {
            _lockedVectors.Remove(wb);
            SetChildInteractable(wb, "Line", true);
            SetChildInteractable(wb, "VectorHead", true);

            if (_savedLockRefs.TryGetValue(wb, out Vector3Relay savedRef))
            {
                wb.referenceValue = savedRef;
                _savedLockRefs.Remove(wb);
            }

            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Lock] UNLOCKED: '{wb.name}'");
        }
    }

    private void ExecuteSeparate(GameObject hitObject)
    {
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null && op.operands.Count > 0)
        {
            Debug.Log($"[MultiToolHammer:Separate] Unmerging {op.operands.Count} vectors from '{op.name}'");

            Vector3[] offsets = {
                Vector3.left * separateOffsetDistance,
                Vector3.right * separateOffsetDistance,
                Vector3.up * separateOffsetDistance
            };

            for (int i = 0; i < op.operands.Count; i++)
            {
                Vector3WorldBase wb = op.operands[i];
                if (wb == null) continue;

                Collider col = wb.GetComponent<Collider>();
                if (col != null) col.enabled = true;

                if (wb.myHandle != null)
                {
                    wb.myHandle.SetActive(true);
                    Vector3 offset = i < offsets.Length ? offsets[i] : (Vector3.forward * separateOffsetDistance);
                    wb.myHandle.transform.position = op.transform.position + offset;
                }

                if (wb.myRenderer != null)
                    wb.myRenderer.enabled = true;

                wb.myOperation = null;
            }

            op.operands.Clear();
            _cooldown = cooldownDuration;
        }
    }

    private void ExecuteColour(GameObject hitObject)
    {
        Vector3WorldBase wb = FindVectorBase(hitObject);
        if (wb == null) return;

        Transform graphics = wb.transform.Find("Graphics");
        if (graphics == null) return;

        Renderer rend = graphics.GetComponent<Renderer>();
        if (rend == null) return;

        Material mat = rend.material;

        // Cache original colors on first hit
        if (!_originalVectorColours.ContainsKey(wb))
        {
            Color origBase = Color.white;
            Color origEmission = Color.black;

            if (mat.HasProperty("_BaseColor"))
                origBase = mat.GetColor("_BaseColor");
            else if (mat.HasProperty("_Color"))
                origBase = mat.GetColor("_Color");

            if (mat.HasProperty("_EmissionColor"))
                origEmission = mat.GetColor("_EmissionColor");

            _originalVectorColours[wb] = (origBase, origEmission);
        }

        int index = _vectorColourIndices.ContainsKey(wb) ? _vectorColourIndices[wb] : -1;
        index = (index + 1) % (_colourPalette.Length + 1);
        _vectorColourIndices[wb] = index;

        if (index < _colourPalette.Length)
        {
            Color chosenColor = _colourPalette[index];
            ApplyMatColor(mat, chosenColor);
            Debug.Log($"[MultiToolHammer:Colour] Painted '{wb.name}' to index {index}");
        }
        else
        {
            // Restore original
            var orig = _originalVectorColours[wb];
            ApplyMatColor(mat, orig.baseCol);
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", orig.emissionCol);
            Debug.Log($"[MultiToolHammer:Colour] Restored original colour on '{wb.name}'");
        }

        _cooldown = cooldownDuration;
    }

    private void ExecuteDelete(GameObject hitObject)
    {
        // 1. Check Vector3WorldBase
        Vector3WorldBase wb = FindVectorBase(hitObject);
        if (wb != null)
        {
            wb.DelHammer();
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Delete] Deleted Vector3WorldBase '{wb.name}'");
            return;
        }

        // 2. Check Vector3WorldOp
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.gameObject.SetActive(false);
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Delete] Deactivated Vector3WorldOp '{op.name}'");
            return;
        }

        // 3. Check DelHammer trigger
        DelHammer delHammer = hitObject.GetComponentInParent<DelHammer>() ?? hitObject.GetComponent<DelHammer>();
        if (delHammer != null)
        {
            delHammer.onHit?.Invoke();
            delHammer.onClientHit?.Invoke();
            hitObject.SetActive(false);
            _cooldown = cooldownDuration;
            Debug.Log($"[MultiToolHammer:Delete] Triggered DelHammer on '{hitObject.name}'");
            return;
        }

        // 4. Fallback for spawned clones or tools
        hitObject.SetActive(false);
        _cooldown = cooldownDuration;
    }

    // =========================================================================
    //  HELPERS
    // =========================================================================

    private Vector3WorldBase FindVectorBase(GameObject obj)
    {
        Vector3WorldBase wb = obj.GetComponent<Vector3WorldBase>();
        if (wb == null) wb = obj.GetComponentInChildren<Vector3WorldBase>();
        if (wb == null) wb = obj.GetComponentInParent<Vector3WorldBase>();
        return wb;
    }

    private void SetChildInteractable(Vector3WorldBase wb, string childName, bool isEnabled)
    {
        Transform child = wb.transform.Find(childName);
        if (child == null) return;

        Collider col = child.GetComponent<Collider>();
        if (col != null) col.enabled = isEnabled;

        var grab = child.GetComponent<XRGrabInteractable>();
        if (grab != null) grab.enabled = isEnabled;
    }

    private void ApplyMatColor(Material mat, Color color)
    {
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        else if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);

        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * emissionIntensity);
        }
    }
}
