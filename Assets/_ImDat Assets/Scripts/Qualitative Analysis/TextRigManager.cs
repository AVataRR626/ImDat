using UnityEngine;
using System.Collections.Generic;
using UnityEditor.Animations;

public class TextRigManager : MonoBehaviour
{
    [Header("Text Settings")]
    public TMPro.TMP_InputField myInputField;
    public string selectedText;

    [Header("Clone Settings")]
    public TextRigManager cloneTemplate;
    public Transform clonePoint;


    [Header("Link Settings")]
    public LineRendererLink lineLinkerSource;
    public TransformFollow follower;
    public List<TextRigManager> children;
    public bool showingLinks = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        myInputField.onTextSelection.AddListener(GetSelectedText);
    }

    // Update is called once per frame
    void Update()
    {

    }

    public void GetSelectedText(string str, int start, int end)
    {
        selectedText = str.Substring(Mathf.Min(start, end), Mathf.Abs(end - start));
    }

    public void CloneSelf()
    {
        TextRigManager newClone = Instantiate(cloneTemplate, clonePoint.position,clonePoint.rotation);

        if(selectedText.Length > 0)
        {
            newClone.myInputField.text = selectedText;
        }

        newClone.lineLinkerSource.linkPoint = lineLinkerSource.transform;
        newClone.follower.subject = transform;
        newClone.follower.FollowOffset(true);
        newClone.children.Clear();

        children.Add(newClone);
        //newClone.transform.parent = transform;
    }

    public void HideLinks()
    {
        showingLinks = false;
        HideLinksCascade(true);
    }

    public void ShowLinks()
    {
        showingLinks = true;
        ShowLinksCascade(true);
    }

    public void HideLinksCascade(bool isRoot)
    {
        foreach(TextRigManager child in children)
        {
            child.HideLinksCascade(false);
        }

        gameObject.SetActive(isRoot);
    }

    public void ShowLinksCascade(bool isRoot)
    {
        if (showingLinks)
        {
            foreach (TextRigManager child in children)
            {
                child.ShowLinksCascade(true);
            }
        }

        gameObject.SetActive(isRoot);
    }

    public void DeleteSelf()
    {
        foreach(TextRigManager child in children)
            child.DeleteSelf();

        Destroy(gameObject);
    }
}
