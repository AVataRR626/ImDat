using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Body-attached tool holster system.
/// Spawns XRSocketInteractor holster slots at configurable offsets relative
/// to the XR camera (approximating hip positions). Tools dropped near a
/// holster snap into it; grabbing from the holster pulls the tool out.
///
/// Only GameObjects tagged with <see cref="toolTag"/> can be holstered,
/// preventing vectors and other interactables from being swallowed.
///
/// Place this on any persistent GameObject in the scene.
/// It finds the XR camera automatically at Start.
/// </summary>
public class ToolBelt : MonoBehaviour
{
    [Header("Holster Slots")]
    [Tooltip("Offsets from the camera's XZ position (Y is world-space height). " +
             "One socket is created per entry.")]
    public List<Vector3> holsterOffsets = new()
    {
        new Vector3(-0.3f, -0.5f, 0.15f),   // left hip
        new Vector3( 0.3f, -0.5f, 0.15f),   // right hip
        new Vector3( 0f,   -0.3f, 0.3f),    // front / belt buckle
    };

    [Header("Filtering")]
    [Tooltip("Only objects with this tag can be placed in a holster.")]
    public string toolTag = "Tool";

    [Header("Socket Settings")]
    [Tooltip("Interaction radius of each holster socket.")]
    public float socketRadius = 0.15f;

    [Tooltip("Recycle delay — time before the socket accepts a new tool after one is removed.")]
    public float recycleDelay = 0.5f;

    [Header("Visuals")]
    [Tooltip("Show a wireframe sphere at each empty holster slot.")]
    public bool showEmptyIndicator = true;
    public Color emptyColour  = new Color(0.3f, 0.8f, 1f, 0.4f);
    public Color hoverColour  = new Color(1f, 1f, 0.3f, 0.7f);
    public float indicatorRadius = 0.06f;

    [Header("References (auto-found if null)")]
    [Tooltip("The XR camera transform. Found automatically if left empty.")]
    public Transform xrCamera;

    // ── runtime state ────────────────────────────────────────────────────────
    private readonly List<HolsterSlot> _slots = new();

    struct HolsterSlot
    {
        public GameObject root;
        public XRSocketInteractor socket;
        public GameObject indicator;
        public LineRenderer[] indicatorLines;
    }

    // ── lifecycle ─────────────────────────────────────────────────────────────

    void Start()
    {
        if (xrCamera == null)
        {
            Camera cam = Camera.main;
            if (cam != null)
                xrCamera = cam.transform;
            else
                Debug.LogError("[ToolBelt] No XR camera found. Assign manually or ensure Camera.main exists.");
        }

        for (int i = 0; i < holsterOffsets.Count; i++)
            CreateHolsterSlot(i);

        Debug.Log($"[ToolBelt] Created {_slots.Count} holster slot(s).");
    }

    void LateUpdate()
    {
        if (xrCamera == null) return;

        // Move each holster to follow the camera's XZ + forward,
        // but keep Y offset relative to camera Y (approximating body position).
        for (int i = 0; i < _slots.Count; i++)
        {
            Vector3 offset = holsterOffsets[i];
            Vector3 camPos = xrCamera.position;
            // Forward/right relative to camera's Y-rotation only (no tilt)
            float yaw = xrCamera.eulerAngles.y;
            Quaternion flatRot = Quaternion.Euler(0, yaw, 0);

            Vector3 worldOffset = flatRot * offset;
            _slots[i].root.transform.position = camPos + worldOffset;
            _slots[i].root.transform.rotation = flatRot;
        }
    }

    void OnDestroy()
    {
        foreach (var slot in _slots)
            if (slot.root != null) Destroy(slot.root);
        _slots.Clear();
    }

    // ── slot creation ─────────────────────────────────────────────────────────

    void CreateHolsterSlot(int index)
    {
        var slotGO = new GameObject($"[Holster {index}]");

        // Add XRSocketInteractor
        var socket = slotGO.AddComponent<XRSocketInteractor>();
        socket.interactionLayers = InteractionLayerMask.GetMask("Default");
        socket.recycleDelayTime = recycleDelay;
        socket.showInteractableHoverMeshes = false;

        // Add sphere collider as interaction volume
        var col = slotGO.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = socketRadius;

        // Add interaction filter to only accept tools
        var filter = slotGO.AddComponent<ToolHolsterFilter>();
        filter.acceptTag = toolTag;
        socket.hoverFilters.Add(filter);
        socket.selectFilters.Add(filter);

        // Build visual indicator
        GameObject indicator = null;
        LineRenderer[] indicatorLines = null;
        if (showEmptyIndicator)
        {
            indicator = BuildWireframeSphere(slotGO.transform, indicatorRadius, emptyColour);
            indicatorLines = indicator.GetComponentsInChildren<LineRenderer>();
        }

        var slot = new HolsterSlot
        {
            root = slotGO,
            socket = socket,
            indicator = indicator,
            indicatorLines = indicatorLines
        };
        _slots.Add(slot);

        // Listen for select events to toggle indicator
        socket.selectEntered.AddListener(args => OnToolHolstered(slot));
        socket.selectExited.AddListener(args => OnToolRemoved(slot));
        socket.hoverEntered.AddListener(args => OnToolHoverEnter(slot));
        socket.hoverExited.AddListener(args => OnToolHoverExit(slot));
    }

    // ── events ────────────────────────────────────────────────────────────────

    void OnToolHolstered(HolsterSlot slot)
    {
        if (slot.indicator != null)
            slot.indicator.SetActive(false);
        Debug.Log("[ToolBelt] Tool holstered.");
    }

    void OnToolRemoved(HolsterSlot slot)
    {
        if (slot.indicator != null)
            slot.indicator.SetActive(true);
        SetIndicatorColour(slot, emptyColour);
        Debug.Log("[ToolBelt] Tool removed from holster.");
    }

    void OnToolHoverEnter(HolsterSlot slot)
    {
        if (slot.indicator != null && slot.indicator.activeSelf)
            SetIndicatorColour(slot, hoverColour);
    }

    void OnToolHoverExit(HolsterSlot slot)
    {
        if (slot.indicator != null && slot.indicator.activeSelf)
            SetIndicatorColour(slot, emptyColour);
    }

    void SetIndicatorColour(HolsterSlot slot, Color colour)
    {
        if (slot.indicatorLines == null) return;
        foreach (var lr in slot.indicatorLines)
        {
            lr.startColor = lr.endColor = colour;
            if (lr.material != null) lr.material.color = colour;
        }
    }

    // ── wireframe sphere builder ──────────────────────────────────────────────

    GameObject BuildWireframeSphere(Transform parent, float radius, Color colour)
    {
        var root = new GameObject("Indicator");
        root.transform.SetParent(parent, false);

        // Draw 3 circles (XY, XZ, YZ planes)
        int segments = 24;
        DrawCircle(root.transform, radius, colour, Vector3.forward, Vector3.up);      // XY
        DrawCircle(root.transform, radius, colour, Vector3.up,      Vector3.right);   // XZ
        DrawCircle(root.transform, radius, colour, Vector3.right,   Vector3.forward); // YZ

        return root;
    }

    void DrawCircle(Transform parent, float radius, Color colour, Vector3 normal, Vector3 up)
    {
        int segments = 32;
        var go = new GameObject("Circle");
        go.transform.SetParent(parent, false);

        var lr = go.AddComponent<LineRenderer>();
        lr.material = CreateLineMaterial(colour);
        lr.startColor = lr.endColor = colour;
        lr.startWidth = lr.endWidth = 0.003f;
        lr.positionCount = segments + 1;
        lr.useWorldSpace = false;
        lr.loop = false;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;

        Quaternion rot = Quaternion.LookRotation(normal, up);
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * 360f * Mathf.Deg2Rad;
            Vector3 point = rot * new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
            lr.SetPosition(i, point);
        }
    }

    static Material CreateLineMaterial(Color colour)
    {
        Shader s = Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Universal Render Pipeline/Unlit");

        var mat = new Material(s != null ? s : Shader.Find("Hidden/InternalErrorShader"));
        mat.color = colour;
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        return mat;
    }
}
