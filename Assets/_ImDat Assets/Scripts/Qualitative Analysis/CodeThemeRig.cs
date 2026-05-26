using UnityEngine;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using TMPro;

public class CodeThemeRig : MonoBehaviour
{
    [Header("Text Settings")]
    public TMPro.TMP_InputField myInputField;
    public TextMeshPro textDisplay;
    public TextMeshProUGUI textDisplayUGui;
    public string codeThemeText;

    [Header("Link Settings")]
    public List<TextRigManager> connections;
    public Transform connectionLinkRoot;
    public List<XRLineLinker> xrLineLinkers;
    public XRLineLinker lineLinkerPrefab;
    public Transform xrLinkerSpawnPoint;
    public bool showingLinks = true;

    [Header("User Feedback Settings")]
    public GameObject focusIndicator;
    public XRKeyboard myKeyboard;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if(codeThemeText.Length == 0)
        {
            codeThemeText = myInputField.text;
        }

        myKeyboard.UpdateText(codeThemeText);
    }

    // Update is called once per frame
    void Update()
    {
        if(focusIndicator != null)
        {
            focusIndicator.SetActive(CodeThemeRigManager.Instance.currentFocus == this);
        }

        if(myKeyboard != null)
        {
            codeThemeText = myKeyboard.text;

            myKeyboard.gameObject.SetActive(CodeThemeRigManager.Instance.currentFocus == this);
        }

        myInputField.text = codeThemeText;
    }

    public void SetSelf2Focus()
    {
        Debug.Log("SetSelf2Focus: " + name);
        CodeThemeRigManager.Instance.ChangeFocus(this);
    }

    public void AddConnection(TextRigManager newConnection)
    {
        if (!connections.Contains(newConnection))
        {
            //connections.Add(newConnection);

            //LineRendererLink newLink = Instantiate(connectionPrefab, connectionLinkRoot);
            //newLink.linkPoint = newConnection.lineLinkerSource.transform;

            //lineConnectors.Add(newLink);

            XRLineLinker newXRLink = Instantiate(lineLinkerPrefab, xrLinkerSpawnPoint);

            newXRLink.source = connectionLinkRoot;
            newXRLink.destination = newConnection.lineLinkerSource.transform;
            newXRLink.state = XRLineLinker.State.TwoLinks;

            xrLineLinkers.Add(newXRLink);
        }
    }
}
