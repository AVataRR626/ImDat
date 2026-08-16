using System.Collections.Generic;
using UnityEngine;

public class HammerSpawnClone : MonoBehaviour
{
    [Tooltip("Tags on colliders that should be ignored.")]
    public List<string> excludeTags = new();
    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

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

        // --- Op cloning ---
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.CloneAllow();
            op.SpawnClone();
            _cooldown = CooldownDuration;
            Debug.Log($"[HammerSpawnClone] SpawnClone() on Op: '{op.name}', operands={op.operands.Count}");
            return;
        }

        // --- Base vector cloning ---
        // The handle is unparented at runtime, so GetComponentInParent won't work from the handle.
        // Instead we check the hit object directly and its children.
        Vector3WorldBase wb = hitObject.GetComponent<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInChildren<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInParent<Vector3WorldBase>();

        if (wb != null && wb.myOperation == null)
        {
            wb.SpawnClone();
            _cooldown = CooldownDuration;
            Debug.Log($"[HammerSpawnClone] SpawnClone() on Base: '{wb.name}'");
        }
    }
}
