using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using TMPro;

public class CodeThemeRigManager : MonoBehaviour
{
    public static CodeThemeRigManager Instance;

    public CodeThemeRig currentFocus;
    public XRKeyboard myKeyboard;
    public TMP_InputField keyboardInputField;

    public CodeThemeRig prevFocus;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (Instance == null)
            Instance = this;
        else
            Debug.Log("Duplicate Instance Detected: " + name);
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void ChangeFocus(CodeThemeRig newFocus)
    {
        prevFocus = currentFocus;
        //keyboardInputField.text = newFocus.codeThemeText;
        currentFocus = newFocus;
    }
}
