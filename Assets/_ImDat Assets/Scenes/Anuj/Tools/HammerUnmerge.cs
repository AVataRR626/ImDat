using System.Collections.Generic;
using UnityEngine;

public class HammerUnmerge : MonoBehaviour
{
    [Tooltip("Tags on colliders that should be ignored.")]
    public List<string> excludeTags = new();

    [Tooltip("How far apart to push the separated vectors so they don't immediately re-merge.")]
    public float separationDistance = 0.3f;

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

        // Try to find an Op block
        Vector3WorldOp op = hitObject.GetComponentInParent<Vector3WorldOp>();
        
        if (op != null && op.operands.Count > 0)
        {
            Debug.Log($"[HammerUnmerge] Unmerging {op.operands.Count} vectors from '{op.name}'");

            // Define separation offsets so they don't overlap and re-merge instantly
            Vector3[] offsets = {
                Vector3.left * separationDistance,
                Vector3.right * separationDistance,
                Vector3.up * separationDistance
            };

            for (int i = 0; i < op.operands.Count; i++)
            {
                Vector3WorldBase wb = op.operands[i];
                if (wb == null) continue;

                // 1. Re-enable the collider
                Collider col = wb.GetComponent<Collider>();
                if (col != null) col.enabled = true;

                // 2. Re-enable the handle and renderer (undo DetachHandle)
                if (wb.myHandle != null)
                {
                    wb.myHandle.SetActive(true);
                    
                    // Move the handle slightly away so it physically separates
                    Vector3 offset = i < offsets.Length ? offsets[i] : (Vector3.forward * separationDistance);
                    wb.myHandle.transform.position = op.transform.position + offset;
                }
                
                if (wb.myRenderer != null)
                {
                    wb.myRenderer.enabled = true;
                }

                // 3. Clear the operation reference
                wb.myOperation = null;
            }

            // 4. Clear the Op block's operand list
            op.operands.Clear();

            _cooldown = CooldownDuration;
        }
    }
}
