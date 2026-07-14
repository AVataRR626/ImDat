using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Vector3Relay : MonoBehaviour
{
    public Vector3 value;
    public TextMeshProUGUI display;
    public float displayScale = 1;
    public bool showValue = true;

    [Header("System Stuff - Usually Don't Touch")]
    Vector3 displayValue;

    private void Update()
    {
        if(display != null)
        {
            if (showValue)
            {
                if (!display.gameObject.activeSelf) display.gameObject.SetActive(true);
                displayValue = value * displayScale;
                display.text = displayValue.ToString();
            }
            else
            {
                if (display.gameObject.activeSelf) display.gameObject.SetActive(false);
            }
        }
    }

}
