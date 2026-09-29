using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach this script to your Menu Canvas or Settings Panel.
/// Provides simple instance methods to wire Unity UI Toggles and Buttons directly in the Inspector.
/// </summary>
public class ContextUISettingsController : MonoBehaviour
{
    [Header("UI References (Optional)")]
    [Tooltip("Toggle for Context UI master switch. If assigned, its initial value will match the current setting.")]
    public Toggle contextToggle;

    [Tooltip("Toggle for Pin Mode switch. If assigned, its initial value will match the current setting.")]
    public Toggle pinToggle;

    private void Start()
    {
        // Sync UI toggle states to initial values if provided
        if (contextToggle != null)
        {
            contextToggle.isOn = VectorContextDisplay.GlobalContextEnabled;
            contextToggle.onValueChanged.AddListener(SetContextEnabled);
        }

        if (pinToggle != null)
        {
            pinToggle.isOn = VectorContextDisplay.GlobalPinMode;
            pinToggle.onValueChanged.AddListener(SetPinMode);
        }
    }

    /// <summary>
    /// Bind this to the Master Switch Toggle's 'On Value Changed (Boolean)' event.
    /// </summary>
    public void SetContextEnabled(bool enabled)
    {
        VectorContextDisplay.SetGlobalEnabled(enabled);
    }

    /// <summary>
    /// Bind this to the Pin Mode Toggle's 'On Value Changed (Boolean)' event.
    /// </summary>
    public void SetPinMode(bool enabled)
    {
        VectorContextDisplay.SetGlobalPinMode(enabled);
    }

    /// <summary>
    /// Can be wired to a Button's OnClick() to toggle the Context master switch.
    /// </summary>
    public void ToggleContextMaster()
    {
        bool newState = !VectorContextDisplay.GlobalContextEnabled;
        VectorContextDisplay.SetGlobalEnabled(newState);
        if (contextToggle != null)
            contextToggle.SetIsOnWithoutNotify(newState);
    }

    /// <summary>
    /// Can be wired to a Button's OnClick() to toggle Pin Mode.
    /// </summary>
    public void TogglePinMode()
    {
        bool newState = !VectorContextDisplay.GlobalPinMode;
        VectorContextDisplay.SetGlobalPinMode(newState);
        if (pinToggle != null)
            pinToggle.SetIsOnWithoutNotify(newState);
    }

    /// <summary>
    /// Can be wired to a 'Dismiss All' or 'Close All' button.
    /// </summary>
    public void DismissAllContextUIs()
    {
        VectorContextDisplay.HideAll();
    }
}
