using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// XR grab transformer that provides live snap-to-grid movement during grab manipulation.
/// Instead of only snapping upon release, targetPose.position snaps discretely to grid cell
/// increments while held in the user's hand.
/// 
/// Honors global snap settings (SnapGridManager) and per-object Context UI snap toggles.
/// </summary>
public class GridSnapGrabTransformer : XRBaseGrabTransformer
{
    [SerializeField]
    private bool m_SnapPosition = true;

    [Tooltip("Optional explicit reference to the parent Vector3WorldBase.")]
    public Vector3WorldBase targetVectorBase;

    [Tooltip("Optional explicit reference to the parent Vector3WorldOp.")]
    public Vector3WorldOp targetVectorOp;

    /// <inheritdoc />
    protected override RegistrationMode registrationMode => RegistrationMode.SingleAndMultiple;

    public bool snapPosition
    {
        get => m_SnapPosition;
        set => m_SnapPosition = value;
    }

    /// <summary>
    /// Checks whether snapping is enabled globally and for this specific interactable object.
    /// </summary>
    public bool IsSnapEnabled(XRGrabInteractable grabInteractable)
    {
        if (!m_SnapPosition) return false;

        // Check global SnapGridManager setting
        if (!SnapGridManager.GlobalSnapEnabled) return false;

        // Check explicit target bindings
        if (targetVectorBase != null)
            return VectorContextDisplay.IsSnapEnabled(targetVectorBase);

        if (targetVectorOp != null)
            return VectorContextDisplay.IsSnapEnabled(targetVectorOp);

        // Fallback: check GameObject mapping via VectorContextDisplay
        if (grabInteractable != null)
            return VectorContextDisplay.IsSnapEnabledForGameObject(grabInteractable.gameObject);

        return true;
    }

    /// <inheritdoc />
    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
    {
        if (grabInteractable == null) return;
        if (!IsSnapEnabled(grabInteractable)) return;

        float gridSize = 0.1f;
        Vector3WorldBase wb = targetVectorBase ?? grabInteractable.GetComponentInParent<Vector3WorldBase>();
        if (wb != null)
        {
            var baseSnap = wb.GetComponent<BaseVectorGridSnap>();
            if (baseSnap != null)
                gridSize = baseSnap.GetEffectiveGridSize();
        }
        else if (SnapGridManager.Instance != null)
        {
            gridSize = SnapGridManager.CurrentGridSize;
        }

        if (gridSize <= 0.0001f) return;

        // If MovementGridVisualiser is active on this object, snap directly to its visual snap cell ("show position")
        var vis = grabInteractable.GetComponent<MovementGridVisualiser>();
        if (vis != null && vis.enabled && vis.IsGridActive)
        {
            targetPose.position = vis.GetSnapPositionFor(targetPose.position);
            return;
        }

        // Standard world-space snapping
        targetPose.position = new Vector3(
            Mathf.Round(targetPose.position.x / gridSize) * gridSize,
            Mathf.Round(targetPose.position.y / gridSize) * gridSize,
            Mathf.Round(targetPose.position.z / gridSize) * gridSize
        );
    }
}
