using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Globally controls whether Vector3Relay components show their UI value text
/// and their parent Display Canvas.
/// Toggle from the Inspector checkbox or wire SetShowVectorValues to a UI Toggle.
/// </summary>
public class VectorDisplayManager : MonoBehaviour
{
    [Header("Vector Value Display")]
    [SerializeField] private bool _showVectorValues = true;
    public bool showVectorValues
    {
        get => _showVectorValues;
        set { _showVectorValues = value; _dirty = true; }
    }

    private bool _dirty = true;
    private int _lastRelayCount = 0;

    // Cache canvas references so we can re-enable them even when inactive
    private readonly Dictionary<Vector3Relay, Canvas> _canvasCache = new();

    void Start()  => _dirty = true;
    void OnValidate() => _dirty = true;

    void LateUpdate()
    {
        // Detect newly spawned clones by checking if relay count changed
        int currentCount = FindObjectsByType<Vector3Relay>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        if (currentCount != _lastRelayCount)
        {
            _dirty = true;
            _lastRelayCount = currentCount;
        }

        if (_dirty)
        {
            ApplyToggle();
            _dirty = false;
        }
    }

    /// <summary>Wire to a UI Toggle's OnValueChanged event.</summary>
    public void SetShowVectorValues(bool value) => showVectorValues = value;

    void ApplyToggle()
    {
        // FindObjectsByType with includeInactive to catch disabled objects too
        Vector3Relay[] relays = FindObjectsByType<Vector3Relay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var relay in relays)
        {
            if (relay == null) continue;

            relay.showValue = _showVectorValues;

            // Cache the canvas on first discovery (while it's still active)
            if (!_canvasCache.ContainsKey(relay) && relay.display != null)
            {
                Canvas canvas = relay.display.GetComponentInParent<Canvas>(true); // true = include inactive
                if (canvas != null)
                    _canvasCache[relay] = canvas;
            }

            // Use cached canvas to toggle
            if (_canvasCache.TryGetValue(relay, out Canvas cached) && cached != null)
            {
                cached.gameObject.SetActive(_showVectorValues);
            }
        }
    }
}
