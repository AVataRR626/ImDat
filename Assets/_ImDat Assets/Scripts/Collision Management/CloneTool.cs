using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CloneOnCollide : MonoBehaviour
{
    public bool armed = true;
    public List<string> excludeTags;

    // cooldown so one touch doesn't spam clones
    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

    public void Arm(bool newState) => armed = newState;

    void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!armed) return;
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(other.tag)) return;

        // Try Vector3WorldOp first (Op Add, Sub, Proj, Span, Cross, PlelPip etc.)
        Vector3WorldOp op = other.GetComponentInParent<Vector3WorldOp>();
        if (op != null)
        {
            TryCloneOp(op);
            return;
        }

        Vector3WorldBase wb = other.GetComponentInParent<Vector3WorldBase>();
        if (wb != null && wb.myOperation == null) 
        {
            TryCloneBase(wb);
        }
    }

    private void TryCloneOp(Vector3WorldOp op)
    {
        if (op.clonePrefab == null)
        {
            Debug.LogWarning($"[CloneOnCollide] {op.name} has no clonePrefab assigned — cannot clone.");
            return;
        }

        Transform spawnAt = op.clonePoint != null ? op.clonePoint : op.transform;
        Vector3 offset = new Vector3(0.1f, 0f, 0f); // 10 cm offset so clone isn't on top
        Vector3WorldBase newClone = Object.Instantiate(op.clonePrefab, spawnAt.position + offset, Quaternion.identity);
        newClone.referenceValue = op.result;

        _cooldown = CooldownDuration;
        Debug.Log($"[CloneOnCollide] Cloned op: {op.name}");
    }

    private void TryCloneBase(Vector3WorldBase wb)
    {
        if (wb.clonePrefab == null)
        {
            Debug.LogWarning($"[CloneOnCollide] {wb.name} has no clonePrefab assigned — cannot clone.");
            return;
        }

        Transform spawnAt = wb.clonePoint != null ? wb.clonePoint : wb.transform;
        Vector3 offset = new Vector3(0.1f, 0f, 0f);
        Vector3WorldBase newClone = Object.Instantiate(wb.clonePrefab, spawnAt.position + offset, Quaternion.identity);
        newClone.referenceValue = wb.value;

        _cooldown = CooldownDuration;
        Debug.Log($"[CloneOnCollide] Cloned base: {wb.name}");
    }
}
