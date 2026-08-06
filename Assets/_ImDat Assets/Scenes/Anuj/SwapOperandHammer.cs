using System.Collections.Generic;
using UnityEngine;

public class SwapOperandHammer : MonoBehaviour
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
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(collision.gameObject.tag)) return;

        Vector3WorldOp op = collision.gameObject.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            op.SwapOperands();
            _cooldown = CooldownDuration;
            Debug.Log($"[SwapOperandHammer] SwapOperands() called on Op: '{op.name}'");
        }
    }
}
