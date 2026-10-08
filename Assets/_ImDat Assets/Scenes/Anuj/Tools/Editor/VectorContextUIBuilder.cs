#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEditor.Events;

/// <summary>
/// Editor utility to attach and configure Context Canvas on Vector Operation blocks and Vector Bases.
/// Menu items under "ImDat / Context UI".
/// </summary>
public static class VectorContextUIBuilder
{
    private static readonly string[] AllPrefabPaths = new string[]
    {
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Base.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op Add.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op Sub.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op Cross.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op Proj.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op Span.prefab",
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Op PlelPip.prefab"
    };

    [MenuItem("ImDat/Context UI/Setup All Vector Prefabs (Base & Ops)")]
    public static void SetupAllVectorPrefabs()
    {
        int count = 0;
        foreach (string path in AllPrefabPaths)
        {
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            if (prefab != null)
            {
                SetupContextCanvasOn(prefab);
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
                PrefabUtility.UnloadPrefabContents(prefab);
                count++;
                Debug.Log($"[VectorContextUIBuilder] Successfully updated {path}");
            }
            else
            {
                Debug.LogWarning($"[VectorContextUIBuilder] Could not load prefab at {path}");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[VectorContextUIBuilder] Finished configuring {count} Vector prefabs.");
    }

    [MenuItem("ImDat/Context UI/Add Context Canvas to Selected")]
    public static void AddContextCanvasToSelected()
    {
        if (Selection.gameObjects == null || Selection.gameObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("Context UI", "Please select one or more GameObjects in the Hierarchy or Project view.", "OK");
            return;
        }

        foreach (GameObject go in Selection.gameObjects)
        {
            SetupContextCanvasOn(go);
            EditorUtility.SetDirty(go);
        }

        Debug.Log($"[VectorContextUIBuilder] Applied Context Canvas to {Selection.gameObjects.Length} selected objects.");
    }

    public static void SetupContextCanvasOn(GameObject root)
    {
        if (root == null) return;

        // 1. Locate or Instantiate Context Canvas
        Transform existing = root.transform.Find("Context Canvas");
        GameObject canvasGo = null;

        if (existing != null)
        {
            canvasGo = existing.gameObject;
        }
        else
        {
            // Clone template from Vector3 World Base prefab
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Base.prefab");
            if (basePrefab != null)
            {
                Transform templateCanvas = basePrefab.transform.Find("Context Canvas");
                if (templateCanvas != null)
                {
                    canvasGo = Object.Instantiate(templateCanvas.gameObject, root.transform);
                    canvasGo.name = "Context Canvas";
                    Undo.RegisterCreatedObjectUndo(canvasGo, "Create Context Canvas");
                }
            }

            if (canvasGo == null)
            {
                Debug.LogError("[VectorContextUIBuilder] Could not find template 'Context Canvas' on Vector3 World Base.prefab.");
                return;
            }
        }

        // 2. Set Transform Properties
        RectTransform rt = canvasGo.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.localPosition = new Vector3(2.8f, 0.8f, 0f);
            rt.localRotation = Quaternion.identity;
            rt.localScale = new Vector3(0.015f, 0.015f, 0.015f);
            rt.sizeDelta = new Vector2(260f, 220f);
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        // Default to inactive so it only appears on ray hover
        canvasGo.SetActive(false);

        // 3. Configure VectorContextDisplay
        VectorContextDisplay display = canvasGo.GetComponent<VectorContextDisplay>();
        if (display == null)
        {
            display = canvasGo.AddComponent<VectorContextDisplay>();
        }

        display.targetVectorOp = root.GetComponent<Vector3WorldOp>();
        display.targetVectorBase = root.GetComponent<Vector3WorldBase>();
        display.billboardToCamera = true;
        display.flip180 = false;
        display.UpdateContextUI();
        display.UpdateBillboardRotation();

        // 4. Wire XRGrabInteractable Hover Events
        WireHoverEvents(root, canvasGo);
    }

    private static void WireHoverEvents(GameObject root, GameObject canvasGo)
    {
        XRGrabInteractable grab = root.GetComponent<XRGrabInteractable>() ?? root.GetComponentInChildren<XRGrabInteractable>();
        if (grab == null)
        {
            Debug.LogWarning($"[VectorContextUIBuilder] No XRGrabInteractable found on {root.name}. Hover events not wired.");
            return;
        }

        VectorContextDisplay display = canvasGo.GetComponent<VectorContextDisplay>();
        if (display == null)
        {
            Debug.LogWarning($"[VectorContextUIBuilder] No VectorContextDisplay found on {canvasGo.name}. Events not wired.");
            return;
        }

        // Clean out any old/stale listeners for canvasGo or display
        for (int i = grab.hoverEntered.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = grab.hoverEntered.GetPersistentTarget(i);
            if (target == canvasGo || target == display)
                UnityEventTools.RemovePersistentListener(grab.hoverEntered, i);
        }
        for (int i = grab.hoverExited.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = grab.hoverExited.GetPersistentTarget(i);
            if (target == canvasGo || target == display)
                UnityEventTools.RemovePersistentListener(grab.hoverExited, i);
        }
        for (int i = grab.selectEntered.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            var target = grab.selectEntered.GetPersistentTarget(i);
            if (target == canvasGo || target == display)
                UnityEventTools.RemovePersistentListener(grab.selectEntered, i);
        }

        // Wire to VectorContextDisplay methods:
        UnityEventTools.AddVoidPersistentListener(grab.hoverEntered, display.OnHoverEntered);
        UnityEventTools.AddVoidPersistentListener(grab.hoverExited, display.OnHoverExited);
        UnityEventTools.AddVoidPersistentListener(grab.selectEntered, display.OnSelectEntered);

        EditorUtility.SetDirty(grab);
    }
}
#endif
