using System.Collections.Generic;
using UnityEngine;

public class HammerLock : MonoBehaviour
{
    public List<string> excludeTags = new();
    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

    // Track which vectors are locked and their saved referenceValues
    private static HashSet<Vector3WorldBase> _lockedVectors = new();
    private static Dictionary<Vector3WorldBase, Vector3Relay> _savedRefs = new();

    void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
    }

    void OnCollisionEnter(Collision collision)
    {
        HandleHit(collision.gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        HandleHit(other.gameObject);
    }

    void HandleHit(GameObject hitObject)
    {
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(hitObject.tag)) return;

        // Try to find a Vector3WorldBase on the hit object
        Vector3WorldBase wb = hitObject.GetComponent<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInChildren<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInParent<Vector3WorldBase>();

        if (wb == null) return;

        bool isCurrentlyLocked = IsVectorLocked(wb);
        SetVectorLocked(wb, !isCurrentlyLocked);
        _cooldown = CooldownDuration;
    }

    public static bool IsVectorLocked(Vector3WorldBase wb)
    {
        return wb != null && _lockedVectors.Contains(wb);
    }

    public static bool HasSavedRef(Vector3WorldBase wb)
    {
        return wb != null && _savedRefs.ContainsKey(wb);
    }

    public static Vector3Relay GetSavedRef(Vector3WorldBase wb)
    {
        if (wb != null && _savedRefs.TryGetValue(wb, out Vector3Relay r))
            return r;
        return null;
    }

    public static void CleanupVector(Vector3WorldBase wb)
    {
        if (wb == null) return;
        _lockedVectors.Remove(wb);
        _savedRefs.Remove(wb);
    }

    public static void SetVectorLocked(Vector3WorldBase wb, bool locked)
    {
        if (wb == null) return;

        if (locked)
        {
            if (!_lockedVectors.Contains(wb))
                _lockedVectors.Add(wb);

            SetChildInteractable(wb, "Line", false);
            SetChildInteractable(wb, "VectorHead", false);
            if (wb.referenceValue != null)
            {
                _savedRefs[wb] = wb.referenceValue;
                wb.referenceValue = null;
            }
            Debug.Log($"[HammerLock] LOCKED '{wb.name}'");
        }
        else
        {
            _lockedVectors.Remove(wb);

            SetChildInteractable(wb, "Line", true);
            SetChildInteractable(wb, "VectorHead", true);

            if (_savedRefs.TryGetValue(wb, out Vector3Relay savedRef))
            {
                wb.referenceValue = savedRef;
                _savedRefs.Remove(wb);
            }
            Debug.Log($"[HammerLock] UNLOCKED '{wb.name}'");
        }
    }

    public static void SetChildInteractable(Vector3WorldBase wb, string childName, bool enabled)
    {
        Transform child = wb.transform.Find(childName);
        if (child == null) return;

        var grab = child.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (grab != null)
        {
            grab.enabled = enabled;
        }

        // Only disable collider if there is no simple interactable for hover/context menus
        var simple = child.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
        if (simple == null)
        {
            Collider col = child.GetComponent<Collider>();
            if (col != null) col.enabled = enabled;
        }
    }
}
