using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Handles win detection, win UI display, and next-scene loading.
/// Also provides ResetScene() for a reset button.
///
/// Call CheckWin(transform) from SnapGridManager (or anywhere) after an
/// object is placed.  Returns true if the win condition was met.
/// </summary>
public class LevelManager : MonoBehaviour
{
    [Header("Win Condition")]
    [Tooltip("World position that triggers the win when any snapped object lands there.")]
    public Vector3 targetPosition = new Vector3(1f, 1f, 1f);

    [Header("Scene Flow")]
    public string nextSceneName  = "";
    public float  nextLevelDelay = 2f;

    [Header("Win UI")]
    [Tooltip("Assign a UI panel. Leave empty to auto-create one in front of the camera.")]
    public GameObject winMessagePanel;

    private GameObject _createdPanel;
    private bool _winTriggered = false;

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Called after an object snaps. Returns true if this object triggered the win.
    /// </summary>
    public bool CheckWin(Transform t)
    {
        if (_winTriggered) return false;
        if (t.position != targetPosition) return false;

        _winTriggered = true;
        Debug.Log($"[LevelManager] Win! '{t.name}' reached {targetPosition}");
        ShowWinMessage();
        StartCoroutine(LoadNextLevel());
        return true;
    }

    /// <summary>Wire to a reset button's click/poke event.</summary>
    public void ResetScene()
    {
        Debug.Log("[LevelManager] Resetting scene...");
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // ── Win UI ────────────────────────────────────────────────────────────────

    void ShowWinMessage()
    {
        if (winMessagePanel != null)
        {
            winMessagePanel.SetActive(true);
            Debug.Log("[LevelManager] Showing assigned winMessagePanel.");
            return;
        }

        Camera cam = Camera.main ?? FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            Debug.LogWarning("[LevelManager] No camera found — cannot show win UI.");
            return;
        }

        _createdPanel = new GameObject("WinMessagePanel");

        Canvas canvas = _createdPanel.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        _createdPanel.AddComponent<CanvasScaler>();
        _createdPanel.AddComponent<GraphicRaycaster>();

        // 0.5 m in front of camera
        _createdPanel.transform.position   = cam.transform.position + cam.transform.forward * 0.5f;
        _createdPanel.transform.rotation   = cam.transform.rotation;
        _createdPanel.transform.localScale = Vector3.one * 0.0015f;

        // Background
        GameObject bg  = new GameObject("Background");
        bg.transform.SetParent(_createdPanel.transform, false);
        Image img = bg.AddComponent<Image>();
        img.color = new Color(0.1f, 0.1f, 0.1f, 0.85f);
        bg.GetComponent<RectTransform>().sizeDelta = new Vector2(700, 220);

        // Text
        GameObject textObj = new GameObject("WinText");
        textObj.transform.SetParent(bg.transform, false);
        Text text        = textObj.AddComponent<Text>();
        text.text        = "Good Job!";
        text.fontSize    = 48;
        text.fontStyle   = FontStyle.Bold;
        text.alignment   = TextAnchor.MiddleCenter;
        text.color       = Color.white;
        text.font = Font.CreateDynamicFontFromOSFont("Arial", 80)
                 ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textObj.GetComponent<RectTransform>().sizeDelta       = new Vector2(700, 220);
        textObj.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;

        Debug.Log("[LevelManager] Win UI created.");
    }

    void HideWinMessage()
    {
        if (winMessagePanel != null) winMessagePanel.SetActive(false);
        if (_createdPanel   != null) Destroy(_createdPanel);
    }

    IEnumerator LoadNextLevel()
    {
        yield return new WaitForSeconds(nextLevelDelay);
        HideWinMessage();

        if (!string.IsNullOrEmpty(nextSceneName))
            SceneManager.LoadScene(nextSceneName);
        else
            Debug.Log("[LevelManager] No next scene configured — session complete.");
    }
}
