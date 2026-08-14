using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Tints XRGrabInteractables when selected and restores their original colour
/// on release.  Wire nothing — it self-registers in Start().
/// </summary>
public class SelectionHighlightManager : MonoBehaviour
{
    [Header("Highlight Settings")]
    public Color selectedColour = Color.red;

    // Keyed by interactable; stores (renderer, originalColour) so we always
    // hit the exact same renderer that was discovered at registration time.
    private readonly Dictionary<XRGrabInteractable, (MeshRenderer rend, Color original)> _data = new();

    void Start()
    {
        XRGrabInteractable[] all = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var interactable in all)
            RegisterInteractable(interactable);

        Debug.Log($"[SelectionHighlightManager] Registered {all.Length} interactable(s), " +
                  $"found renderers on {_data.Count}.");
    }

    /// <summary>Call for XRGrabInteractables spawned at runtime.</summary>
    public void RegisterInteractable(XRGrabInteractable interactable)
    {
        // Use MeshRenderer specifically — Renderer base class also matches LineRenderer,
        // which would cause an invisible colour change.
        MeshRenderer rend = interactable.GetComponentInChildren<MeshRenderer>();
        if (rend != null)
        {
            Color original = GetMaterialColour(rend.material);
            _data[interactable] = (rend, original);
        }

        interactable.selectEntered.AddListener(OnSelected);
        interactable.selectExited.AddListener(OnDeselected);
    }

    void OnSelected(SelectEnterEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable &&
            _data.TryGetValue(interactable, out var entry))
        {
            SetMaterialColour(entry.rend.material, selectedColour);
            Debug.Log($"[SelectionHighlightManager] Highlighted '{interactable.name}'");
        }
        else if (args.interactableObject is XRGrabInteractable gi)
        {
            Debug.LogWarning($"[SelectionHighlightManager] No renderer cached for '{gi.name}'");
        }
    }

    void OnDeselected(SelectExitEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable interactable &&
            _data.TryGetValue(interactable, out var entry))
        {
            SetMaterialColour(entry.rend.material, entry.original);
        }
    }

    Color GetMaterialColour(Material mat)
    {
        if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
        if (mat.HasProperty("_Color"))     return mat.GetColor("_Color");
        return Color.white;
    }

    void SetMaterialColour(Material mat, Color colour)
    {
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
        else if (mat.HasProperty("_Color")) mat.SetColor("_Color", colour);
    }
}
