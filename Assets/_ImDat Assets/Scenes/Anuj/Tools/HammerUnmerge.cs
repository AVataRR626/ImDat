using System.Collections.Generic;
using UnityEngine;

public class HammerUnmerge : MonoBehaviour
{
    public List<string> excludeTags = new();
    public float separationDistance = 0.35f;

    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

    public static System.Action<Vector3WorldOp> OnAnyVectorsSeparated;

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
        
        if (op != null && op.operands != null && op.operands.Count > 0)
        {
            if (SeparateVectors(op, separationDistance))
            {
                _cooldown = CooldownDuration;
            }
        }
    }

    public static bool SeparateVectors(Vector3WorldOp op, float separationDistance = 0.35f)
    {
        if (op == null || op.operands == null || op.operands.Count == 0) return false;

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

            // Re-enable colliders on base vector and all its children
            Collider[] colliders = wb.GetComponentsInChildren<Collider>(true);
            foreach (var col in colliders)
            {
                if (col != null) col.enabled = true;
            }
            Collider rootCol = wb.GetComponent<Collider>();
            if (rootCol != null) rootCol.enabled = true;

            // Re-enable handle and position offset around op block
            Vector3 offset = i < offsets.Length ? offsets[i] : (Vector3.forward * separationDistance);
            Vector3 targetPos = op.transform.position + offset;

            if (wb.myHandle != null)
            {
                wb.myHandle.SetActive(true);
                wb.myHandle.transform.position = targetPos;
            }
            wb.transform.position = targetPos;

            // Re-enable renderers
            if (wb.myRenderer != null)
            {
                wb.myRenderer.enabled = true;
            }
            Renderer[] rends = wb.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                if (r != null) r.enabled = true;
            }

            wb.myOperation = null;

            // Restore context display hover interactivity
            VectorContextDisplay baseDisplay = wb.GetComponentInChildren<VectorContextDisplay>(true);
            if (baseDisplay != null)
            {
                baseDisplay.ResetMergeClosedState();
                baseDisplay.UpdateContextUI();
            }
        }

        // Reset guidelines connecting to operands
        if (op.guideLines != null)
        {
            foreach (var gl in op.guideLines)
            {
                if (gl != null)
                {
                    gl.linkPoint = null;
                    if (gl.lr != null) gl.lr.positionCount = 0;
                }
            }
        }

        op.operands.Clear();

        if (op.resultDisplay != null)
        {
            op.resultDisplay.SetActive(false);
        }

        VectorContextDisplay opDisplay = op.GetComponentInChildren<VectorContextDisplay>(true);
        if (opDisplay != null)
        {
            opDisplay.UpdateContextUI();
        }

        OnAnyVectorsSeparated?.Invoke(op);
        return true;
    }
}
