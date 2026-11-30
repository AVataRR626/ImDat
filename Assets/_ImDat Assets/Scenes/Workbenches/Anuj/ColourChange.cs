using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class ColourChange : MonoBehaviour
{
    public Color selectedColour = Color.red;

    private Color originalColour;
    private Renderer myRenderer;
    private SnapToGrid snapToGrid;

    void Start()
    {
        myRenderer = GetComponent<Renderer>();
        if (myRenderer != null)
            originalColour = myRenderer.material.color;

        snapToGrid = GetComponent<SnapToGrid>();
        Debug.Log("[ColourChange] Start() — snapToGrid found: " + (snapToGrid != null));

        XRGrabInteractable grab = GetComponent<XRGrabInteractable>();
        if (grab != null)
        {
            grab.selectEntered.AddListener(OnSelected);
            grab.selectExited.AddListener(OnDeselected);
            Debug.Log("[ColourChange] Subscribed to select events.");
        }
        else
        {
            Debug.LogWarning("[ColourChange] No XRGrabInteractable found on " + gameObject.name);
        }
    }

    void OnSelected(SelectEnterEventArgs args)
    {
        Debug.Log("[ColourChange] OnSelected fired.");
        if (myRenderer != null)
            myRenderer.material.color = selectedColour;
    }

    void OnDeselected(SelectExitEventArgs args)
    {
        Debug.Log("[ColourChange] OnDeselected fired — reverting colour.");
        if (myRenderer != null)
            myRenderer.material.color = originalColour;

        StartCoroutine(SnapNextFrame());
    }

    IEnumerator SnapNextFrame()
    {
        yield return null; // wait one frame
        Debug.Log("[ColourChange] SnapNextFrame — position before snap: " + transform.position);
        if (snapToGrid != null)
            snapToGrid.Snap();
        else
            Debug.LogWarning("[ColourChange] snapToGrid is null — SnapToGrid component missing?");
        Debug.Log("[ColourChange] SnapNextFrame — position after snap: " + transform.position);
    }
}
