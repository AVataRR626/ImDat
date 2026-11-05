using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Controls the MultiToolHammer's active mode directly from an in-world XR PokeButton (or any button).
/// 
/// When poked by a VR hand or clicked:
/// - Cycles the MultiToolHammer mode: Clone -> Swap -> Lock -> Separate -> Colour -> Delete.
/// - Sends tactile haptic feedback to the poking hand/controller.
/// - Updates a floating 3D TextMeshPro label above the button showing the active mode and its color glow.
/// - Automatically tints the button body with the active mode color.
/// - Stays synchronized with the hammer if its mode changes from any other source (e.g. controller trigger).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class HammerModePokeButton : MonoBehaviour
{
    [Header("Hammer Link")]
    [Tooltip("Target MultiToolHammer to control. Auto-detected in scene if left empty.")]
    public MultiToolHammer targetHammer;

    [Header("Interactable Source")]
    [Tooltip("XR Interactable (XRPokeInteractable or XRSimpleInteractable). Auto-detected if null.")]
    public XRBaseInteractable pokeInteractable;

    [Tooltip("Optional standard UI Button. Auto-detected if present.")]
    public Button uiButton;

    [Header("Visual Feedback")]
    [Tooltip("Floating 3D TextMeshPro text displaying the current mode. Auto-created if null.")]
    public TMP_Text modeLabel;

    [Tooltip("Local offset for the floating 3D mode label above the button.")]
    public Vector3 labelLocalOffset = new Vector3(0f, 0.055f, 0f);

    [Tooltip("MeshRenderer of the button body to tint with the active mode color. Auto-detected if null.")]
    public Renderer buttonRenderer;

    [Header("Audio & Haptics")]
    [Tooltip("Haptic feedback strength when poked in VR.")]
    [Range(0f, 1f)]
    public float hapticAmplitude = 0.5f;

    [Tooltip("Haptic feedback duration in seconds.")]
    public float hapticDuration = 0.06f;

    [Tooltip("Minimum time (in seconds) between mode switches to prevent double-poking.")]
    public float cooldownDuration = 0.25f;

    private float _lastPokeTime = -1f;

    private void Awake()
    {
        FindReferences();
    }

    private void Start()
    {
        FindReferences();
        EnsureModeLabel();
        UpdateVisuals();
    }

    private void OnEnable()
    {
        FindReferences();
        HookListeners();
        EnsureModeLabel();
        UpdateVisuals();

        MultiToolHammer.OnAnyModeChanged += HandleAnyHammerModeChanged;
    }

    private void OnDisable()
    {
        UnhookListeners();
        MultiToolHammer.OnAnyModeChanged -= HandleAnyHammerModeChanged;
    }

    private void LateUpdate()
    {
        // Keep 3D label facing the VR player headset if camera exists
        if (modeLabel != null && Camera.main != null)
        {
            Vector3 camPos = Camera.main.transform.position;
            Vector3 dir = modeLabel.transform.position - camPos;
            if (dir.sqrMagnitude > 0.001f)
            {
                modeLabel.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }
    }

    public void FindReferences()
    {
        if (targetHammer == null)
        {
            targetHammer = MultiToolHammer.Instance ?? FindAnyObjectByType<MultiToolHammer>();
        }

        if (pokeInteractable == null)
        {
            pokeInteractable = GetComponent<XRBaseInteractable>() ?? GetComponentInChildren<XRBaseInteractable>() ?? GetComponentInParent<XRBaseInteractable>();
        }

        if (uiButton == null)
        {
            uiButton = GetComponent<Button>() ?? GetComponentInChildren<Button>();
        }

        if (buttonRenderer == null)
        {
            Transform btnChild = transform.Find("Button");
            if (btnChild != null)
                buttonRenderer = btnChild.GetComponentInChildren<Renderer>();
            if (buttonRenderer == null)
                buttonRenderer = GetComponentInChildren<Renderer>();
        }
    }

    private void HookListeners()
    {
        if (pokeInteractable != null)
        {
            pokeInteractable.selectEntered.RemoveListener(OnPokeSelected);
            pokeInteractable.selectEntered.AddListener(OnPokeSelected);
        }

        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(OnUiButtonClicked);
            uiButton.onClick.AddListener(OnUiButtonClicked);
        }
    }

    private void UnhookListeners()
    {
        if (pokeInteractable != null)
        {
            pokeInteractable.selectEntered.RemoveListener(OnPokeSelected);
        }

        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(OnUiButtonClicked);
        }
    }

    private void OnPokeSelected(SelectEnterEventArgs args)
    {
        if (Time.unscaledTime - _lastPokeTime < cooldownDuration) return;
        _lastPokeTime = Time.unscaledTime;

        TriggerCycleMode();

        // Trigger tactile haptic impulse on the poking controller / hand
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
        {
            inputInteractor.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
    }

    private void OnUiButtonClicked()
    {
        if (Time.unscaledTime - _lastPokeTime < cooldownDuration) return;
        _lastPokeTime = Time.unscaledTime;

        TriggerCycleMode();
    }

    // Direct collision trigger fallback (e.g. physics fingertip touching the collider)
    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;
        string oName = other.name.ToLower();
        string oTag = other.tag;

        if (oTag == "Hand" || oTag == "Player" || oName.Contains("poke") || oName.Contains("index") || oName.Contains("finger") || oName.Contains("direct"))
        {
            if (Time.unscaledTime - _lastPokeTime < cooldownDuration) return;
            _lastPokeTime = Time.unscaledTime;

            TriggerCycleMode();
        }
    }

    /// <summary>
    /// Cycles the hammer mode and synchronizes all displays.
    /// </summary>
    [ContextMenu("Cycle Hammer Mode")]
    public void TriggerCycleMode()
    {
        if (targetHammer == null)
        {
            targetHammer = MultiToolHammer.Instance ?? FindAnyObjectByType<MultiToolHammer>();
        }

        if (targetHammer != null)
        {
            targetHammer.CycleNextMode();
            UpdateVisuals();
            Debug.Log($"[HammerModePokeButton] Poked! Switched Hammer Mode to: {targetHammer.currentMode}");
        }
        else
        {
            Debug.LogWarning("[HammerModePokeButton] PokeButton pressed but no MultiToolHammer found in scene!");
        }
    }

    private void HandleAnyHammerModeChanged(MultiToolHammer.HammerMode newMode)
    {
        UpdateVisuals();
    }

    /// <summary>
    /// Updates the 3D text label and button color tint based on the current hammer mode.
    /// </summary>
    public void UpdateVisuals()
    {
        MultiToolHammer.HammerMode mode = targetHammer != null ? targetHammer.currentMode : MultiToolHammer.HammerMode.Clone;
        string title = MultiToolHammer.GetTitleForMode(mode);
        Color col = MultiToolHammer.GetColorForMode(mode);
        string hex = ColorUtility.ToHtmlStringRGB(col);

        if (modeLabel != null)
        {
            modeLabel.text = $"<b><color=#{hex}>{title}</color></b>\n<size=65%><color=#94A3B8>Hammer Mode</color></size>";
        }

        if (buttonRenderer != null)
        {
            Material mat = Application.isPlaying ? buttonRenderer.material : buttonRenderer.sharedMaterial;
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor"))
                    mat.SetColor("_BaseColor", col);
                else if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", col);

                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", col * 0.7f);
                }
            }
        }
    }

    /// <summary>
    /// Ensures a clean floating 3D TextMeshPro mode label exists above the PokeButton.
    /// </summary>
    public void EnsureModeLabel()
    {
        if (modeLabel != null) return;

        Transform existing = transform.Find("HammerModeLabel");
        if (existing != null)
        {
            modeLabel = existing.GetComponent<TMP_Text>();
            if (modeLabel != null) return;
        }

        GameObject labelGo = new GameObject("HammerModeLabel", typeof(TextMeshPro));
        labelGo.transform.SetParent(transform, false);
        labelGo.transform.localPosition = labelLocalOffset;
        labelGo.transform.localRotation = Quaternion.identity;
        labelGo.transform.localScale = Vector3.one * 0.05f;

        TextMeshPro tmp = labelGo.GetComponent<TextMeshPro>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 7f;
        tmp.enableAutoSizing = false;
        tmp.raycastTarget = false;
        tmp.isOverlay = true;

        modeLabel = tmp;
    }

    /// <summary>
    /// Runtime bootstrapper: Auto-finds any 'PokeButton' in the loaded scene and hooks it.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoHookScenePokeButtons()
    {
        var pokeBtnGo = GameObject.Find("PokeButton");
        if (pokeBtnGo != null)
        {
            var comp = pokeBtnGo.GetComponent<HammerModePokeButton>();
            if (comp == null)
            {
                comp = pokeBtnGo.AddComponent<HammerModePokeButton>();
            }
            comp.FindReferences();
            comp.EnsureModeLabel();
            comp.UpdateVisuals();
        }
    }
}

