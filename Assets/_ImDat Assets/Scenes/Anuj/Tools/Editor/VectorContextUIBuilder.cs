#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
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

        // 4. Ensure TrackedDeviceGraphicRaycaster exists for XR Ray Interactor
        var raycaster = canvasGo.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        if (raycaster == null)
        {
            raycaster = canvasGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        }
        raycaster.checkFor3DOcclusion = false;
        raycaster.checkFor2DOcclusion = false;

        // 5. Configure Card Background (dark high-contrast slate + subtle rounded border)
        ConfigureCardBackground(canvasGo);

        // 6. Create or Update 'X' Close Button
        CreateOrUpdateCloseButton(canvasGo, display);

        // 7. Create or Update Option A Lock Button
        CreateOrUpdateLockButton(canvasGo, display);

        // 8. Wire XRGrabInteractable Hover Events
        WireHoverEvents(root, canvasGo);
    }

    private static void ConfigureCardBackground(GameObject canvasGo)
    {
        Transform panel = canvasGo.transform.childCount > 0 ? canvasGo.transform.GetChild(0) : canvasGo.transform;
        if (panel == null) return;

        Image bgImage = panel.GetComponent<Image>();
        if (bgImage == null)
        {
            bgImage = panel.gameObject.AddComponent<Image>();
        }

        // Use clean 9-sliced Round Radius 4 sprite for crisp rounded corners
        Sprite roundSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/DemoAssets/Sprites/Round Radius 4.png");
        if (roundSprite != null)
        {
            bgImage.sprite = roundSprite;
            bgImage.type = Image.Type.Sliced;
        }

        // 94% opacity rich dark slate (RGB: 20, 26, 36) to prevent 3D scene from bleeding through
        bgImage.color = new Color(0.08f, 0.10f, 0.14f, 0.94f);

        // Crisp border outline around the entire card
        Outline outline = panel.GetComponent<Outline>() ?? panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.38f, 0.48f, 0.62f, 0.40f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        outline.enabled = true;

        EditorUtility.SetDirty(panel.gameObject);
    }

    private static void CreateOrUpdateLockButton(GameObject canvasGo, VectorContextDisplay display)
    {
        Transform panel = canvasGo.transform.childCount > 0 ? canvasGo.transform.GetChild(0) : canvasGo.transform;
        Transform existingBtn = panel.Find("Lock Button");
        GameObject btnGo;

        if (existingBtn != null)
        {
            btnGo = existingBtn.gameObject;
        }
        else
        {
            btnGo = new GameObject("Lock Button", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(btnGo, "Create Lock Button");
        }

        // Configure RectTransform (anchored top-left below Title)
        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(12f, -38f);
        rt.sizeDelta = new Vector2(165f, 26f);

        // Configure Image
        Sprite circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/DemoAssets/Sprites/Circle_60x60_Horizontal.png");
        Image img = btnGo.GetComponent<Image>();
        if (circleSprite != null)
        {
            img.sprite = circleSprite;
            img.type = Image.Type.Simple;
        }
        img.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
        img.raycastTarget = true;
        img.raycastPadding = new Vector4(-10f, -10f, -10f, -10f); // Generous hit padding for easy VR clicks

        Outline outline = btnGo.GetComponent<Outline>() ?? btnGo.AddComponent<Outline>();
        outline.effectColor = new Color(0.2f, 0.8f, 0.6f, 0.5f);
        outline.effectDistance = new Vector2(1f, -1f);
        outline.enabled = true;

        Button btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        colors.pressedColor = new Color(0.08f, 0.11f, 0.16f, 1f);
        colors.selectedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        btn.colors = colors;

        // Wire persistent onClick to VectorContextDisplay.OnLockButtonClicked
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        }
        UnityEventTools.AddVoidPersistentListener(btn.onClick, display.OnLockButtonClicked);

        // Configure child Text (TMP)
        Transform existingText = btnGo.transform.Find("Text (TMP)");
        GameObject textGo;
        if (existingText != null)
        {
            textGo = existingText.gameObject;
        }
        else
        {
            textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(btnGo.transform, false);
        }

        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(8f, 0f);
        textRt.offsetMax = new Vector2(-8f, 0f);

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.text = "<b>Status:</b>  <color=#34D399>Unlocked</color>";
        tmp.fontSize = 12;
        tmp.fontStyle = FontStyles.Normal;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.color = Color.white;
        tmp.raycastTarget = false; // Never block raycast!

        display.lockButton = btn;
        display.lockButtonText = tmp;

        // Offset bodyText rect slightly to fit cleanly below the Lock Button
        Transform bodyTrans = panel.Find("BodyText");
        if (bodyTrans != null)
        {
            RectTransform bodyRt = bodyTrans.GetComponent<RectTransform>();
            if (bodyRt != null)
            {
                bodyRt.anchoredPosition = new Vector2(0f, -32f);
                bodyRt.sizeDelta = new Vector2(-20f, -74f);
            }
            TextMeshProUGUI bodyTmp = bodyTrans.GetComponent<TextMeshProUGUI>();
            if (bodyTmp != null) bodyTmp.raycastTarget = false;
        }

        Transform titleTrans = panel.Find("TitleText");
        if (titleTrans != null)
        {
            TextMeshProUGUI titleTmp = titleTrans.GetComponent<TextMeshProUGUI>();
            if (titleTmp != null) titleTmp.raycastTarget = false;
        }

        EditorUtility.SetDirty(btnGo);
        EditorUtility.SetDirty(display);
    }

    private static void CreateOrUpdateCloseButton(GameObject canvasGo, VectorContextDisplay display)
    {
        // Place close button inside panel or canvas root
        Transform panel = canvasGo.transform.childCount > 0 ? canvasGo.transform.GetChild(0) : canvasGo.transform;
        Transform existingBtn = panel.Find("Close Button");
        GameObject btnGo;

        if (existingBtn != null)
        {
            btnGo = existingBtn.gameObject;
        }
        else
        {
            btnGo = new GameObject("Close Button", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(btnGo, "Create Close Button");
        }

        // Configure RectTransform (anchored top-right of the card)
        RectTransform rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-6f, -6f);
        rt.sizeDelta = new Vector2(38f, 38f);

        // Load circular button sprite from XRI DemoAssets
        Sprite circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/DemoAssets/Sprites/Circle_60x60_Horizontal.png");

        // Configure Image (circular badge with generous raycast hit padding for VR)
        Image img = btnGo.GetComponent<Image>();
        if (circleSprite != null)
        {
            img.sprite = circleSprite;
            img.type = Image.Type.Simple;
        }
        img.color = new Color(0.24f, 0.27f, 0.35f, 0.95f);
        img.raycastTarget = true;
        img.raycastPadding = new Vector4(-10f, -10f, -10f, -10f); // Expands clickable hit zone for easy XR ray targeting

        // Add crisp border outline so it pops off the background like a 3D button
        Outline outline = btnGo.GetComponent<Outline>() ?? btnGo.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.4f);
        outline.effectDistance = new Vector2(1f, -1f);
        outline.enabled = true;

        // Configure Button colors (soft red hover in VR)
        Button btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.95f, 0.32f, 0.32f, 1f);
        colors.pressedColor = new Color(0.70f, 0.12f, 0.12f, 1f);
        colors.selectedColor = new Color(0.95f, 0.32f, 0.32f, 1f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        btn.colors = colors;

        // Wire persistent onClick to VectorContextDisplay.OnCloseButtonClicked
        for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(btn.onClick, i);
        }
        UnityEventTools.AddVoidPersistentListener(btn.onClick, display.OnCloseButtonClicked);

        // Configure child Text (TMP) for the "X"
        Transform existingText = btnGo.transform.Find("Text (TMP)");
        GameObject textGo;
        if (existingText != null)
        {
            textGo = existingText.gameObject;
        }
        else
        {
            textGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(btnGo.transform, false);
        }

        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.text = "X";
        tmp.fontSize = 20;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false; // The button's Image handles the raycast

        display.closeButton = btn;
        EditorUtility.SetDirty(btnGo);
        EditorUtility.SetDirty(display);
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
