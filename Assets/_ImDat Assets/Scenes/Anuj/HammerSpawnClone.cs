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

    void OnTriggerEnter(Collider other)
    {
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(other.tag)) return;


        Vector3WorldOp op = other.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.SpawnClone();
            _cooldown = CooldownDuration;
            Debug.Log($"[HammerSpawnClone] SpawnClone() called on Op: '{op.name}'");
            return;
        }

        Vector3WorldBase wb = other.GetComponentInParent<Vector3WorldBase>();
        if (wb != null && wb.myOperation == null)
        {
            wb.SpawnClone();
            _cooldown = CooldownDuration;
            Debug.Log($"[HammerSpawnClone] SpawnClone() called on Base: '{wb.name}'");
        }
    }
}
