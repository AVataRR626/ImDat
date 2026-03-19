using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class ColourChange : MonoBehaviour
{
    public Color grabbedColour = Color.red;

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
            grab.selectEntered.AddListener(OnGrab);
            grab.selectExited.AddListener(OnRelease);
            Debug.Log("[ColourChange] Subscribed to XRGrabInteractable events.");
        }
        else
        {
            Debug.LogWarning("[ColourChange] No XRGrabInteractable found on " + gameObject.name);
        }
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        Debug.Log("[ColourChange] OnGrab fired.");
        if (myRenderer != null)
            myRenderer.material.color = grabbedColour;
    }

    void OnRelease(SelectExitEventArgs args)
    {
        Debug.Log("[ColourChange] OnRelease fired — starting snap coroutine.");
        // // Revert colour on release
        // if (myRenderer != null)
        //     myRenderer.material.color = originalColour;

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
