using System.Collections.Generic;
using UnityEngine;

public class HammerUnmerge : MonoBehaviour
{
    public List<string> excludeTags = new();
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

            Vector3[] offsets = {
                Vector3.left * separationDistance,
                Vector3.right * separationDistance,
                Vector3.up * separationDistance
            };

            for (int i = 0; i < op.operands.Count; i++)
            {
                Vector3WorldBase wb = op.operands[i];
                if (wb == null) continue;

                Collider col = wb.GetComponent<Collider>();
                if (col != null) col.enabled = true;

                if (wb.myHandle != null)
                {
                    wb.myHandle.SetActive(true);

                    Vector3 offset = i < offsets.Length ? offsets[i] : (Vector3.forward * separationDistance);
                    wb.myHandle.transform.position = op.transform.position + offset;
                }
                
                if (wb.myRenderer != null)
                {
                    wb.myRenderer.enabled = true;
                }

                wb.myOperation = null;
            }

            op.operands.Clear();

            _cooldown = CooldownDuration;
        }
    }
}
