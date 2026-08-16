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

        bool isCurrentlyLocked = _lockedVectors.Contains(wb);

        if (!isCurrentlyLocked)
        {
            _lockedVectors.Add(wb);

            SetChildInteractable(wb, "Line", false);
            SetChildInteractable(wb, "VectorHead", false);
            if (wb.referenceValue != null)
            {
                _savedRefs[wb] = wb.referenceValue;
                wb.referenceValue = null;
            }

            _cooldown = CooldownDuration;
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

            _cooldown = CooldownDuration;
            Debug.Log($"[HammerLock] UNLOCKED '{wb.name}'");
        }
    }

    void SetChildInteractable(Vector3WorldBase wb, string childName, bool enabled)
    {
        Transform child = wb.transform.Find(childName);
        if (child == null) return;

        Collider col = child.GetComponent<Collider>();
        if (col != null) col.enabled = enabled;

        var grab = child.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (grab != null) grab.enabled = enabled;
    }
}
