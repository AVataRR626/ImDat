using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// World-anchored tool rack.
/// Place this on a table/stand in the scene. Assign tool prefabs in the
/// Inspector and the rack will spawn them at evenly spaced socket slots.
///
/// Each slot is an XRSocketInteractor — tools snap back when returned,
/// and are grabbable directly from the rack.
/// </summary>
public class ToolRack : MonoBehaviour
{
    [Header("Tools")]
    [Tooltip("Prefabs to place on the rack. One slot per prefab.")]
    public List<GameObject> toolPrefabs = new();

    [Header("Layout")]
    [Tooltip("Spacing between tool slots along the rack's local X axis.")]
    public float slotSpacing = 0.25f;

    [Tooltip("Height offset above the rack's origin for the tool slots.")]
    public float heightOffset = 0.15f;

    [Header("Socket Settings")]
    [Tooltip("Interaction radius of each rack socket.")]
    public float socketRadius = 0.12f;

    [Tooltip("Time before the socket accepts a new tool after one is removed.")]
    public float recycleDelay = 0.5f;

    [Header("Labels")]
    [Tooltip("Show floating text labels above each tool slot.")]
    public bool showLabels = true;

    [Tooltip("Height of labels above the slot.")]
    public float labelHeight = 0.15f;

    // ── runtime state ────────────────────────────────────────────────────────
    private readonly List<RackSlot> _slots = new();

    struct RackSlot
    {
        public GameObject socketObj;
        public XRSocketInteractor socket;
        public GameObject spawnedTool;
    }

    // ── lifecycle ─────────────────────────────────────────────────────────────

    void Start()
    {
        BuildRack();
    }

    void OnDestroy()
    {
        foreach (var slot in _slots)
        {
            if (slot.socketObj != null) Destroy(slot.socketObj);
        }
        _slots.Clear();
    }

    // ── rack construction ─────────────────────────────────────────────────────

    void BuildRack()
    {
        if (toolPrefabs.Count == 0)
        {
            Debug.LogWarning("[ToolRack] No tool prefabs assigned.");
            return;
        }

        // Center the slots along local X
        float totalWidth = (toolPrefabs.Count - 1) * slotSpacing;
        float startX = -totalWidth * 0.5f;

        for (int i = 0; i < toolPrefabs.Count; i++)
        {
            if (toolPrefabs[i] == null) continue;

            Vector3 localPos = new Vector3(startX + i * slotSpacing, heightOffset, 0f);

            // Create socket
            var socketObj = new GameObject($"[RackSlot {i}] {toolPrefabs[i].name}");
            socketObj.transform.SetParent(transform, false);
            socketObj.transform.localPosition = localPos;

            var socket = socketObj.AddComponent<XRSocketInteractor>();
            socket.interactionLayers = InteractionLayerMask.GetMask("Default");
            socket.recycleDelayTime = recycleDelay;
            socket.showInteractableHoverMeshes = false;

            var col = socketObj.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = socketRadius;

            // Spawn the tool
            var tool = Instantiate(toolPrefabs[i], socketObj.transform.position, socketObj.transform.rotation);
            tool.name = toolPrefabs[i].name;

            // Ensure the tool has an XRGrabInteractable
            if (tool.GetComponent<XRGrabInteractable>() == null)
            {
                var grab = tool.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            }

            // Ensure the tool is tagged
            if (!tool.CompareTag("Tool"))
            {
                try { tool.tag = "Tool"; }
                catch { Debug.LogWarning($"[ToolRack] Tag 'Tool' not found. Create it in the Tag Manager."); }
            }

            // Create label
            if (showLabels)
                CreateLabel(socketObj.transform, toolPrefabs[i].name, localPos);

            _slots.Add(new RackSlot
            {
                socketObj = socketObj,
                socket = socket,
                spawnedTool = tool
            });
        }

        Debug.Log($"[ToolRack] Built rack with {_slots.Count} tool(s).");
    }

    void CreateLabel(Transform parent, string text, Vector3 slotLocalPos)
    {
        var labelObj = new GameObject($"Label_{text}");
        labelObj.transform.SetParent(parent, false);
        labelObj.transform.localPosition = Vector3.up * labelHeight;

        // Use TextMesh (built-in, no TMP dependency)
        var tm = labelObj.AddComponent<TextMesh>();
        tm.text = text;
        tm.characterSize = 0.02f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.9f, 0.9f, 0.9f, 1f);

        // Face forward (rack's forward direction)
        labelObj.transform.localRotation = Quaternion.identity;
    }
}
