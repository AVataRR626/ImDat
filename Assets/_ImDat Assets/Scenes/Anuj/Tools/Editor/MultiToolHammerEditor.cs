#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MultiToolHammer))]
public class MultiToolHammerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        MultiToolHammer hammer = (MultiToolHammer)target;

        // Draw default fields
        DrawDefaultInspector();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Quick Mode Switcher (Inspector Trial)", EditorStyles.boldLabel);

        // Highlight box for current mode
        GUIStyle bannerStyle = new GUIStyle(EditorStyles.helpBox)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        Color originalColor = GUI.color;
        GUI.color = GetEditorColor(hammer.currentMode);
        EditorGUILayout.LabelField($"ACTIVE: [ {hammer.currentMode.ToString().ToUpper()} ]", bannerStyle, GUILayout.Height(30));
        GUI.color = originalColor;

        EditorGUILayout.Space(5);

        // Big Next Mode Button
        if (GUILayout.Button("🔄 Cycle Next Mode", GUILayout.Height(32)))
        {
            Undo.RecordObject(hammer, "Cycle Next Mode");
            hammer.CycleNextMode();
            EditorUtility.SetDirty(hammer);
        }

        EditorGUILayout.Space(5);

        // 2x3 Grid for Direct Mode Selection
        EditorGUILayout.BeginHorizontal();
        if (DrawModeButton("Clone", MultiToolHammer.HammerMode.Clone, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Clone);
        if (DrawModeButton("Swap", MultiToolHammer.HammerMode.Swap, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Swap);
        if (DrawModeButton("Lock", MultiToolHammer.HammerMode.Lock, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Lock);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (DrawModeButton("Separate", MultiToolHammer.HammerMode.Separate, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Separate);
        if (DrawModeButton("Colour", MultiToolHammer.HammerMode.Colour, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Colour);
        if (DrawModeButton("Delete", MultiToolHammer.HammerMode.Delete, hammer)) SetMode(hammer, MultiToolHammer.HammerMode.Delete);
        EditorGUILayout.EndHorizontal();
    }

    private bool DrawModeButton(string label, MultiToolHammer.HammerMode mode, MultiToolHammer hammer)
    {
        bool isCurrent = hammer.currentMode == mode;
        GUIStyle style = new GUIStyle(GUI.skin.button)
        {
            fontStyle = isCurrent ? FontStyle.Bold : FontStyle.Normal
        };

        Color orig = GUI.backgroundColor;
        if (isCurrent)
        {
            GUI.backgroundColor = GetEditorColor(mode);
        }

        bool clicked = GUILayout.Button(label, style, GUILayout.Height(28));
        GUI.backgroundColor = orig;
        return clicked;
    }

    private void SetMode(MultiToolHammer hammer, MultiToolHammer.HammerMode mode)
    {
        Undo.RecordObject(hammer, $"Set Mode to {mode}");
        hammer.SetMode(mode);
        EditorUtility.SetDirty(hammer);
    }

    private Color GetEditorColor(MultiToolHammer.HammerMode mode)
    {
        return mode switch
        {
            MultiToolHammer.HammerMode.Clone    => new Color(0.3f, 1.0f, 0.4f),
            MultiToolHammer.HammerMode.Swap     => new Color(1.0f, 0.9f, 0.2f),
            MultiToolHammer.HammerMode.Lock     => new Color(0.2f, 0.8f, 1.0f),
            MultiToolHammer.HammerMode.Separate => new Color(0.9f, 0.4f, 1.0f),
            MultiToolHammer.HammerMode.Colour   => new Color(1.0f, 1.0f, 1.0f),
            MultiToolHammer.HammerMode.Delete   => new Color(1.0f, 0.3f, 0.3f),
            _                                  => Color.white
        };
    }
}
#endif
