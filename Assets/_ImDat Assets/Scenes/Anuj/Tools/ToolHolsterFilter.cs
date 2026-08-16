using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Interaction filter for holster sockets.
/// Only allows interactables whose GameObject is tagged with <see cref="acceptTag"/>.
/// Attach to the same GameObject as the XRSocketInteractor.
/// </summary>
public class ToolHolsterFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [Tooltip("Only GameObjects with this tag can enter the holster.")]
    public string acceptTag = "Tool";

    public bool canProcess => isActiveAndEnabled;

    // IXRHoverFilter
    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        if (interactable == null) return false;
        var mono = interactable as MonoBehaviour;
        return mono != null && mono.CompareTag(acceptTag);
    }

    // IXRSelectFilter
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (interactable == null) return false;
        var mono = interactable as MonoBehaviour;
        return mono != null && mono.CompareTag(acceptTag);
    }
}
