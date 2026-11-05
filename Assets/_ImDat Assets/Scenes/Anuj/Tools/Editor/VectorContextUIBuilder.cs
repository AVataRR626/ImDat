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
        "Assets/_ImDat Assets/Prefabs/Vector3 Prefabs/Vector3 World Result Relay.prefab",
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

    [MenuItem("ImDat/Context UI/Setup Scene Context Canvases (Fix Occlusion & Bleed-through)")]
    public static void SetupSceneContextCanvases()
    {
        VectorContextDisplay[] displays = Object.FindObjectsByType<VectorContextDisplay>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int count = 0;
        foreach (var disp in displays)
        {
            if (disp != null)
            {
                ConfigureCardBackground(disp.gameObject);
                ConfigureOverlayMaterialsAndSorting(disp.gameObject);
                disp.EnsureOverlayRendering();
                EditorUtility.SetDirty(disp.gameObject);
                count++;
            }
        }
        Debug.Log($"[VectorContextUIBuilder] Updated {count} Context Canvases in active scene with Overlay rendering.");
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
            bool isBase = root.GetComponent<Vector3WorldBase>() != null;
            rt.sizeDelta = new Vector2(260f, 260f);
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
        display.BaseLocalScale = new Vector3(0.015f, 0.015f, 0.015f);
        display.DynamicDistanceScaling = true;
        display.UpdateCanvasSortingOrder();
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
        raycaster.ignoreReversedGraphics = false;

        var stdRay = canvasGo.GetComponent<GraphicRaycaster>();
        if (stdRay != null && stdRay.GetType() == typeof(GraphicRaycaster))
        {
            stdRay.enabled = false;
        }

        // 5. Configure Card Background (dark high-contrast slate + subtle rounded border)
        ConfigureCardBackground(canvasGo);

        // 6. Remove 'X' Close Button (Step 2)
        RemoveCloseButton(canvasGo, display);

        // 7. Create or Update Option A Lock Buttons (Head vs Move) and Grid Snap Button
        CreateOrUpdateLockButtons(canvasGo, display);

        // 8. Step 4: Configure Overlay Materials and Sorting (Fix Occlusion & Bleed-through)
        ConfigureOverlayMaterialsAndSorting(canvasGo);

        // 9. Wire XRGrabInteractable Hover Events
        WireHoverEvents(root, canvasGo);

        // 10. Ensure live GridSnapGrabTransformer is present on grab handles
        EnsureGridSnapGrabTransformer(root);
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

        // 100% solid opacity rich dark slate (RGB: 20, 26, 36) to prevent 3D scene and background text from bleeding through
        bgImage.color = new Color(0.08f, 0.10f, 0.14f, 1.0f);

        // Apply NoZTest material so it renders in front of 3D objects and covers all background text
        Material noZTestMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Materials/UI-NoZTest.mat");
        if (noZTestMat != null)
        {
            bgImage.material = noZTestMat;
        }

        // Crisp border outline around the entire card
        Outline outline = panel.GetComponent<Outline>() ?? panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.38f, 0.48f, 0.62f, 0.40f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        outline.enabled = true;

        EditorUtility.SetDirty(panel.gameObject);
    }

    private static void CreateOrUpdateLockButtons(GameObject canvasGo, VectorContextDisplay display)
    {
        Transform panel = canvasGo.transform.childCount > 0 ? canvasGo.transform.GetChild(0) : canvasGo.transform;
        if (panel == null) return;

        // Clean up any legacy buttons overlapping body text (at y = -38f)
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Transform child = panel.GetChild(i);
            if (child == null) continue;
            string cName = child.name;
            if (cName == "TitleText" || cName == "BodyText" || cName == "Text" || cName == "Border")
                continue;
            RectTransform crt = child as RectTransform;
            if (crt != null && (crt.anchorMin.y >= 0.8f || crt.anchoredPosition.y < 0f))
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        // If this is an operation, remove legacy Lock Head Button and legacy Lock Button
        if (display != null && (display.targetVectorOp != null || canvasGo.GetComponentInParent<Vector3WorldOp>() != null))
        {
            Transform legHead = panel.Find("Lock Head Button");
            if (legHead != null) Object.DestroyImmediate(legHead.gameObject);
            Transform legLock = panel.Find("Lock Button");
            if (legLock != null) Object.DestroyImmediate(legLock.gameObject);
            display.lockHeadButton = null;
            display.lockButton = null;

            display.EnsureLockButtonsExist();
            EditorUtility.SetDirty(display);
            return;
        }

        // For Vector Bases: Ensure Lock Head, Lock Body, and Snap buttons exist in the interactive section
        if (display != null && (display.targetVectorBase != null || canvasGo.GetComponentInParent<Vector3WorldBase>() != null))
        {
            Transform bLeg = panel.Find("Lock Button");
            if (bLeg != null) Object.DestroyImmediate(bLeg.gameObject);
            display.lockButton = null;

            display.EnsureLockButtonsExist();
            EditorUtility.SetDirty(display);
            return;
        }

        if (display != null)
        {
            display.EnsureLockButtonsExist();
            EditorUtility.SetDirty(display);
            return;
        }

        // Backward compatibility: Rename existing "Lock Button" to "Lock Head Button"
        Transform legacyBtn = panel.Find("Lock Button");
        if (legacyBtn != null && panel.Find("Lock Head Button") == null)
        {
            legacyBtn.gameObject.name = "Lock Head Button";
        }

        Sprite circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/DemoAssets/Sprites/Circle_60x60_Horizontal.png");
        Material noZTestMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Materials/UI-NoZTest.mat");
        Material tmpOverlayMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/LiberationSans SDF - Overlay.mat");

        // 1. Create or Update Lock Head Button (Left, x=14, width=112)
        Transform existingHead = panel.Find("Lock Head Button");
        GameObject headGo;
        if (existingHead != null)
        {
            headGo = existingHead.gameObject;
        }
        else
        {
            headGo = new GameObject("Lock Head Button", typeof(RectTransform), typeof(Image), typeof(Button));
            headGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(headGo, "Create Lock Head Button");
        }

        RectTransform headRt = headGo.GetComponent<RectTransform>();
        headRt.anchorMin = new Vector2(0f, 1f);
        headRt.anchorMax = new Vector2(0f, 1f);
        headRt.pivot = new Vector2(0f, 1f);
        headRt.anchoredPosition = new Vector2(14f, -38f);
        headRt.sizeDelta = new Vector2(112f, 26f);

        Image headImg = headGo.GetComponent<Image>() ?? headGo.AddComponent<Image>();
        headImg.sprite = null; // Clean rectangular shape to match Move button
        headImg.type = Image.Type.Simple;
        headImg.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
        headImg.raycastTarget = true;
        headImg.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
        if (noZTestMat != null) headImg.material = noZTestMat;

        Outline headOutline = headGo.GetComponent<Outline>() ?? headGo.AddComponent<Outline>();
        headOutline.effectColor = new Color(0.2f, 0.8f, 0.6f, 0.5f);
        headOutline.effectDistance = new Vector2(1f, -1f);
        headOutline.enabled = true;

        Button headBtn = headGo.GetComponent<Button>() ?? headGo.AddComponent<Button>();
        headBtn.targetGraphic = headImg;
        var hColors = headBtn.colors;
        hColors.normalColor = Color.white;
        hColors.highlightedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        hColors.pressedColor = new Color(0.08f, 0.11f, 0.16f, 1f);
        hColors.selectedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        hColors.colorMultiplier = 1f;
        hColors.fadeDuration = 0.1f;
        headBtn.colors = hColors;

        for (int i = headBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(headBtn.onClick, i);
        UnityEventTools.AddVoidPersistentListener(headBtn.onClick, display.OnLockHeadButtonClicked);

        Transform headTextTrans = headGo.transform.Find("Text (TMP)");
        GameObject headTextGo = headTextTrans != null ? headTextTrans.gameObject : new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        if (headTextTrans == null) headTextGo.transform.SetParent(headGo.transform, false);

        RectTransform htRt = headTextGo.GetComponent<RectTransform>();
        htRt.anchorMin = Vector2.zero;
        htRt.anchorMax = Vector2.one;
        htRt.offsetMin = new Vector2(4f, 0f);
        htRt.offsetMax = new Vector2(-4f, 0f);

        TextMeshProUGUI headTmp = headTextGo.GetComponent<TextMeshProUGUI>() ?? headTextGo.AddComponent<TextMeshProUGUI>();
        headTmp.text = "<b>Head:</b> <color=#34D399>Unlocked</color>";
        headTmp.fontSize = 11;
        headTmp.enableAutoSizing = true;
        headTmp.fontSizeMin = 9;
        headTmp.fontSizeMax = 11;
        headTmp.alignment = TextAlignmentOptions.Center;
        headTmp.color = Color.white;
        headTmp.raycastTarget = false;
        if (tmpOverlayMat != null) headTmp.fontSharedMaterial = tmpOverlayMat;

        // 2. Create or Update Lock Move Button (Right, x=134, width=112)
        Transform existingMove = panel.Find("Lock Move Button");
        GameObject moveGo;
        if (existingMove != null)
        {
            moveGo = existingMove.gameObject;
        }
        else
        {
            moveGo = new GameObject("Lock Move Button", typeof(RectTransform), typeof(Image), typeof(Button));
            moveGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(moveGo, "Create Lock Move Button");
        }

        RectTransform moveRt = moveGo.GetComponent<RectTransform>();
        moveRt.anchorMin = new Vector2(0f, 1f);
        moveRt.anchorMax = new Vector2(0f, 1f);
        moveRt.pivot = new Vector2(0f, 1f);
        moveRt.anchoredPosition = new Vector2(134f, -38f);
        moveRt.sizeDelta = new Vector2(112f, 26f);

        Image moveImg = moveGo.GetComponent<Image>() ?? moveGo.AddComponent<Image>();
        moveImg.sprite = null; // Clean rectangular shape matching Head button
        moveImg.type = Image.Type.Simple;
        moveImg.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
        moveImg.raycastTarget = true;
        moveImg.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
        if (noZTestMat != null) moveImg.material = noZTestMat;

        Outline moveOutline = moveGo.GetComponent<Outline>() ?? moveGo.AddComponent<Outline>();
        moveOutline.effectColor = new Color(0.2f, 0.8f, 0.6f, 0.5f);
        moveOutline.effectDistance = new Vector2(1f, -1f);
        moveOutline.enabled = true;

        Button moveBtn = moveGo.GetComponent<Button>() ?? moveGo.AddComponent<Button>();
        moveBtn.targetGraphic = moveImg;
        var mColors = moveBtn.colors;
        mColors.normalColor = Color.white;
        mColors.highlightedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        mColors.pressedColor = new Color(0.08f, 0.11f, 0.16f, 1f);
        mColors.selectedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        mColors.colorMultiplier = 1f;
        mColors.fadeDuration = 0.1f;
        moveBtn.colors = mColors;

        for (int i = moveBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(moveBtn.onClick, i);
        UnityEventTools.AddVoidPersistentListener(moveBtn.onClick, display.OnLockMoveButtonClicked);

        Transform moveTextTrans = moveGo.transform.Find("Text (TMP)");
        GameObject moveTextGo = moveTextTrans != null ? moveTextTrans.gameObject : new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        if (moveTextTrans == null) moveTextGo.transform.SetParent(moveGo.transform, false);

        RectTransform mtRt = moveTextGo.GetComponent<RectTransform>();
        mtRt.anchorMin = Vector2.zero;
        mtRt.anchorMax = Vector2.one;
        mtRt.offsetMin = new Vector2(4f, 0f);
        mtRt.offsetMax = new Vector2(-4f, 0f);

        TextMeshProUGUI moveTmp = moveTextGo.GetComponent<TextMeshProUGUI>() ?? moveTextGo.AddComponent<TextMeshProUGUI>();
        moveTmp.text = "<b>Move:</b> <color=#34D399>Unlocked</color>";
        moveTmp.fontSize = 11;
        moveTmp.enableAutoSizing = true;
        moveTmp.fontSizeMin = 9;
        moveTmp.fontSizeMax = 11;
        moveTmp.alignment = TextAlignmentOptions.Center;
        moveTmp.color = Color.white;
        moveTmp.raycastTarget = false;
        if (tmpOverlayMat != null) moveTmp.fontSharedMaterial = tmpOverlayMat;

        display.lockHeadButton = headBtn;
        display.lockHeadButtonText = headTmp;
        display.lockMoveButton = moveBtn;
        display.lockMoveButtonText = moveTmp;
        display.lockButton = headBtn;
        display.lockButtonText = headTmp;

        // 3. Create or Update Snap Button (Row 2, Left: x=14, y=-68, w=112, h=26)
        Transform existingSnap = panel.Find("Snap Button");
        if (existingSnap == null) existingSnap = panel.Find("Grid Snap Button");
        GameObject snapGo;
        if (existingSnap != null)
        {
            snapGo = existingSnap.gameObject;
        }
        else
        {
            snapGo = new GameObject("Snap Button", typeof(RectTransform), typeof(Image), typeof(Button));
            snapGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(snapGo, "Create Snap Button");
        }

        RectTransform snapRt = snapGo.GetComponent<RectTransform>();
        snapRt.anchorMin = new Vector2(0f, 1f);
        snapRt.anchorMax = new Vector2(0f, 1f);
        snapRt.pivot = new Vector2(0f, 1f);
        snapRt.anchoredPosition = new Vector2(14f, -68f);
        snapRt.sizeDelta = new Vector2(112f, 26f);

        Image snapImg = snapGo.GetComponent<Image>() ?? snapGo.AddComponent<Image>();
        snapImg.sprite = null;
        snapImg.type = Image.Type.Simple;
        snapImg.color = new Color(0.12f, 0.16f, 0.23f, 0.95f);
        snapImg.raycastTarget = true;
        snapImg.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
        if (noZTestMat != null) snapImg.material = noZTestMat;

        Outline snapOutline = snapGo.GetComponent<Outline>() ?? snapGo.AddComponent<Outline>();
        snapOutline.effectColor = new Color(0.2f, 0.8f, 0.6f, 0.5f);
        snapOutline.effectDistance = new Vector2(1f, -1f);
        snapOutline.enabled = true;

        Button snapBtn = snapGo.GetComponent<Button>() ?? snapGo.AddComponent<Button>();
        snapBtn.targetGraphic = snapImg;
        var sColors = snapBtn.colors;
        sColors.normalColor = Color.white;
        sColors.highlightedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        sColors.pressedColor = new Color(0.08f, 0.11f, 0.16f, 1f);
        sColors.selectedColor = new Color(0.25f, 0.35f, 0.48f, 1f);
        sColors.colorMultiplier = 1f;
        sColors.fadeDuration = 0.1f;
        snapBtn.colors = sColors;

        for (int i = snapBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(snapBtn.onClick, i);
        UnityEventTools.AddVoidPersistentListener(snapBtn.onClick, display.OnSnapButtonClicked);

        Transform snapTextTrans = snapGo.transform.Find("Text (TMP)");
        GameObject snapTextGo = snapTextTrans != null ? snapTextTrans.gameObject : new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        if (snapTextTrans == null) snapTextGo.transform.SetParent(snapGo.transform, false);

        RectTransform stRt = snapTextGo.GetComponent<RectTransform>();
        stRt.anchorMin = Vector2.zero;
        stRt.anchorMax = Vector2.one;
        stRt.offsetMin = new Vector2(4f, 0f);
        stRt.offsetMax = new Vector2(-4f, 0f);

        TextMeshProUGUI snapTmp = snapTextGo.GetComponent<TextMeshProUGUI>() ?? snapTextGo.AddComponent<TextMeshProUGUI>();
        snapTmp.text = "<b>Snap:</b> <color=#34D399>On</color>";
        snapTmp.fontSize = 11;
        snapTmp.enableAutoSizing = true;
        snapTmp.fontSizeMin = 8;
        snapTmp.fontSizeMax = 11;
        snapTmp.alignment = TextAlignmentOptions.Center;
        snapTmp.color = Color.white;
        snapTmp.raycastTarget = false;
        if (tmpOverlayMat != null) snapTmp.fontSharedMaterial = tmpOverlayMat;

        display.snapButton = snapBtn;
        display.snapButtonText = snapTmp;

        // 4. Create or Update Delete Button (Row 2, Right: x=134, y=-68, w=112, h=26)
        Transform existingDel = panel.Find("Delete Button");
        GameObject delGo;
        if (existingDel != null)
        {
            delGo = existingDel.gameObject;
        }
        else
        {
            delGo = new GameObject("Delete Button", typeof(RectTransform), typeof(Image), typeof(Button));
            delGo.transform.SetParent(panel, false);
            Undo.RegisterCreatedObjectUndo(delGo, "Create Delete Button");
        }

        RectTransform delRt = delGo.GetComponent<RectTransform>();
        delRt.anchorMin = new Vector2(0f, 1f);
        delRt.anchorMax = new Vector2(0f, 1f);
        delRt.pivot = new Vector2(0f, 1f);
        delRt.anchoredPosition = new Vector2(134f, -68f);
        delRt.sizeDelta = new Vector2(112f, 26f);

        Image delImg = delGo.GetComponent<Image>() ?? delGo.AddComponent<Image>();
        delImg.sprite = null;
        delImg.type = Image.Type.Simple;
        delImg.color = new Color(0.20f, 0.08f, 0.08f, 0.90f);
        delImg.raycastTarget = true;
        delImg.raycastPadding = new Vector4(-6f, -6f, -6f, -6f);
        if (noZTestMat != null) delImg.material = noZTestMat;

        Outline delOutline = delGo.GetComponent<Outline>() ?? delGo.AddComponent<Outline>();
        delOutline.effectColor = new Color(0.85f, 0.28f, 0.28f, 0.55f);
        delOutline.effectDistance = new Vector2(1f, -1f);
        delOutline.enabled = true;

        Button delBtn = delGo.GetComponent<Button>() ?? delGo.AddComponent<Button>();
        delBtn.targetGraphic = delImg;
        var dColors = delBtn.colors;
        dColors.normalColor = Color.white;
        dColors.highlightedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
        dColors.pressedColor = new Color(0.12f, 0.05f, 0.05f, 1f);
        dColors.selectedColor = new Color(0.38f, 0.12f, 0.12f, 1f);
        dColors.colorMultiplier = 1f;
        dColors.fadeDuration = 0.1f;
        delBtn.colors = dColors;

        for (int i = delBtn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(delBtn.onClick, i);
        UnityEventTools.AddVoidPersistentListener(delBtn.onClick, display.OnDeleteButtonClicked);

        Transform delTextTrans = delGo.transform.Find("Text (TMP)");
        GameObject delTextGo = delTextTrans != null ? delTextTrans.gameObject : new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
        if (delTextTrans == null) delTextGo.transform.SetParent(delGo.transform, false);

        RectTransform dtRt = delTextGo.GetComponent<RectTransform>();
        dtRt.anchorMin = Vector2.zero;
        dtRt.anchorMax = Vector2.one;
        dtRt.offsetMin = new Vector2(4f, 0f);
        dtRt.offsetMax = new Vector2(-4f, 0f);

        TextMeshProUGUI delTmp = delTextGo.GetComponent<TextMeshProUGUI>() ?? delTextGo.AddComponent<TextMeshProUGUI>();
        delTmp.text = "<b><color=#F87171>Delete</color></b>";
        delTmp.fontSize = 11;
        delTmp.enableAutoSizing = true;
        delTmp.fontSizeMin = 9;
        delTmp.fontSizeMax = 11;
        delTmp.alignment = TextAlignmentOptions.Center;
        delTmp.color = Color.white;
        delTmp.raycastTarget = false;
        if (tmpOverlayMat != null) delTmp.fontSharedMaterial = tmpOverlayMat;

        display.deleteButton = delBtn;
        display.deleteButtonText = delTmp;

        // Offset bodyText rect slightly to fit cleanly below the Lock Buttons and Snap Button
        Transform bodyTrans = panel.Find("BodyText");
        if (bodyTrans != null)
        {
            RectTransform bodyRt = bodyTrans.GetComponent<RectTransform>();
            if (bodyRt != null)
            {
                bodyRt.anchoredPosition = new Vector2(0f, -47f);
                bodyRt.sizeDelta = new Vector2(-20f, -110f);
            }
            TextMeshProUGUI bodyTmp = bodyTrans.GetComponent<TextMeshProUGUI>();
            if (bodyTmp != null)
            {
                bodyTmp.raycastTarget = false;
                if (tmpOverlayMat != null) bodyTmp.fontSharedMaterial = tmpOverlayMat;
            }
        }

        Transform titleTrans = panel.Find("TitleText");
        if (titleTrans != null)
        {
            TextMeshProUGUI titleTmp = titleTrans.GetComponent<TextMeshProUGUI>();
            if (titleTmp != null)
            {
                titleTmp.raycastTarget = false;
                if (tmpOverlayMat != null) titleTmp.fontSharedMaterial = tmpOverlayMat;
            }
        }

        EditorUtility.SetDirty(headGo);
        EditorUtility.SetDirty(moveGo);
        EditorUtility.SetDirty(snapGo);
        EditorUtility.SetDirty(delGo);
        EditorUtility.SetDirty(display);
    }

    private static void EnsureGridSnapGrabTransformer(GameObject root)
    {
        Vector3WorldBase wb = root.GetComponent<Vector3WorldBase>();
        if (wb != null)
        {
            var snapComp = wb.GetComponent<BaseVectorGridSnap>() ?? wb.gameObject.AddComponent<BaseVectorGridSnap>();
            snapComp.gridSize = 0.1f;
            snapComp.isSnapEnabled = false;
            EditorUtility.SetDirty(wb.gameObject);
        }

        if (wb != null && wb.myHandle != null)
        {
            var grab = wb.myHandle.GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                var transformer = wb.myHandle.GetComponent<GridSnapGrabTransformer>() ?? wb.myHandle.AddComponent<GridSnapGrabTransformer>();
                transformer.targetVectorBase = wb;
                if (!grab.startingSingleGrabTransformers.Contains(transformer))
                    grab.startingSingleGrabTransformers.Add(transformer);
                if (!grab.startingMultipleGrabTransformers.Contains(transformer))
                    grab.startingMultipleGrabTransformers.Add(transformer);
                EditorUtility.SetDirty(wb.myHandle);
                EditorUtility.SetDirty(grab);
            }
        }

        Vector3WorldOp op = root.GetComponent<Vector3WorldOp>();
        if (op != null)
        {
            var grab = op.GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                var transformer = op.GetComponent<GridSnapGrabTransformer>() ?? op.gameObject.AddComponent<GridSnapGrabTransformer>();
                transformer.targetVectorOp = op;
                if (!grab.startingSingleGrabTransformers.Contains(transformer))
                    grab.startingSingleGrabTransformers.Add(transformer);
                if (!grab.startingMultipleGrabTransformers.Contains(transformer))
                    grab.startingMultipleGrabTransformers.Add(transformer);
                EditorUtility.SetDirty(op);
                EditorUtility.SetDirty(grab);
            }
        }
    }

    private static void ConfigureOverlayMaterialsAndSorting(GameObject canvasGo)
    {
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 30000;
            EditorUtility.SetDirty(canvas);
        }

        Material noZTestMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Samples/XR Interaction Toolkit/3.5.0/Starter Assets/Materials/UI-NoZTest.mat");
        Material tmpOverlayMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/LiberationSans SDF - Overlay.mat");

        if (noZTestMat != null)
        {
            foreach (var img in canvasGo.GetComponentsInChildren<Image>(true))
            {
                if (img != null)
                {
                    img.material = noZTestMat;
                    EditorUtility.SetDirty(img);
                }
            }
        }

        if (tmpOverlayMat != null)
        {
            foreach (var tmp in canvasGo.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp != null)
                {
                    tmp.fontSharedMaterial = tmpOverlayMat;
                    EditorUtility.SetDirty(tmp);
                }
            }
        }
    }

    private static void RemoveCloseButton(GameObject canvasGo, VectorContextDisplay display)
    {
        Transform panel = canvasGo.transform.childCount > 0 ? canvasGo.transform.GetChild(0) : canvasGo.transform;
        if (panel == null) return;

        Transform existingBtn = panel.Find("Close Button");
        if (existingBtn != null)
        {
            Undo.DestroyObjectImmediate(existingBtn.gameObject);
        }

        if (display != null && display.closeButton != null)
        {
            display.closeButton = null;
            EditorUtility.SetDirty(display);
        }
    }

    private static void WireHoverEvents(GameObject root, GameObject canvasGo)
    {
        VectorContextDisplay display = canvasGo.GetComponent<VectorContextDisplay>();
        if (display == null)
        {
            Debug.LogWarning($"[VectorContextUIBuilder] No VectorContextDisplay found on {canvasGo.name}. Events not wired.");
            return;
        }

        // Ensure VectorHead has an interactable so pointing ray at the arrowhead triggers hover
        Transform head = root.transform.Find("VectorHead");
        if (head != null)
        {
            if (head.GetComponent<Collider>() == null)
            {
                var sc = head.gameObject.AddComponent<SphereCollider>();
                sc.radius = 0.5f;
            }
            if (head.GetComponent<XRBaseInteractable>() == null)
            {
                head.gameObject.AddComponent<XRSimpleInteractable>();
            }
        }

        var interactables = root.GetComponentsInChildren<XRBaseInteractable>(true);
        if (interactables == null || interactables.Length == 0)
        {
            Debug.LogWarning($"[VectorContextUIBuilder] No XRBaseInteractable found on {root.name}. Hover events not wired.");
            return;
        }

        foreach (var inter in interactables)
        {
            if (inter == null) continue;

            // Clean out any old/stale listeners for canvasGo or display
            for (int i = inter.hoverEntered.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                var target = inter.hoverEntered.GetPersistentTarget(i);
                if (target == canvasGo || target == display)
                    UnityEventTools.RemovePersistentListener(inter.hoverEntered, i);
            }
            for (int i = inter.hoverExited.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                var target = inter.hoverExited.GetPersistentTarget(i);
                if (target == canvasGo || target == display)
                    UnityEventTools.RemovePersistentListener(inter.hoverExited, i);
            }

            if (inter is XRGrabInteractable grab)
            {
                for (int i = grab.selectEntered.GetPersistentEventCount() - 1; i >= 0; i--)
                {
                    var target = grab.selectEntered.GetPersistentTarget(i);
                    if (target == canvasGo || target == display)
                        UnityEventTools.RemovePersistentListener(grab.selectEntered, i);
                }
                UnityEventTools.AddVoidPersistentListener(grab.selectEntered, display.OnSelectEntered);
            }

            // Wire to VectorContextDisplay methods:
            UnityEventTools.AddVoidPersistentListener(inter.hoverEntered, display.OnHoverEntered);
            UnityEventTools.AddVoidPersistentListener(inter.hoverExited, display.OnHoverExited);

            EditorUtility.SetDirty(inter);
        }
    }
}
#endif
