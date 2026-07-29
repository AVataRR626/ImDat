using UnityEngine;

/// <summary>
/// Globally controls whether Vector3Relay components show their UI value text.
/// Toggle from the Inspector checkbox or wire SetShowVectorValues to a UI Toggle.
/// </summary>
public class VectorDisplayManager : MonoBehaviour
{
    [Header("Vector Value Display")]
    [SerializeField] private bool _showVectorValues = true;
    public bool showVectorValues
    {
        get => _showVectorValues;
        set { _showVectorValues = value; ApplyToggle(); }
    }

    void Start()  => ApplyToggle();
    void OnValidate() => ApplyToggle();

    /// <summary>Wire to a UI Toggle's OnValueChanged event.</summary>
    public void SetShowVectorValues(bool value) => showVectorValues = value;

    void ApplyToggle()
    {
        Vector3Relay[] relays = FindObjectsByType<Vector3Relay>(FindObjectsSortMode.None);
        foreach (var relay in relays)
            if (relay != null) relay.showValue = _showVectorValues;
    }
}
