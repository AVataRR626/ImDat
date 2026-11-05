using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Vector3WorldBase : MonoBehaviour
{
    public GameObject myHandle;
    public bool trackRotation = false;
    public Vector3Relay value;
    public Vector3Relay referenceValue;
    public Renderer myRenderer;

    [Header("Cloning Settings")]
    public Vector3WorldBase clonePrefab;
    public Transform clonePoint;
    public bool cloneAllow = false;
    public float spawnClock = 0;

    [Header("System Stuff (usually don't touch)")]
    public Vector3WorldOp myOperation;

    public void Start()
    {
        // OLD: myHandle.transform.parent = null;
        // NEW: Parent the handle to the same parent as this object (e.g. Table) so they move together
        if (myHandle != null)
            myHandle.transform.parent = transform.parent;

        if (value == null)
            value = GetComponent<Vector3Relay>();

        if (referenceValue != null && GetComponentInChildren<VectorContextDisplay>(true) == null)
        {
            VectorContextDisplay.EnsureContextDisplayFor(this);
        }
    }

    public void Update()
    {
        if (myHandle != null)
        {
            if (myHandle.activeSelf)
            {
                transform.position = myHandle.transform.position;

                if (trackRotation)
                    transform.rotation = myHandle.transform.rotation;
            }
        }

        if (referenceValue != null)
        {
            value.value = referenceValue.value;
        }


        if (spawnClock > 0)
        {
            spawnClock -= Time.deltaTime;
        }
        else
        {
            spawnClock = 0;
        }

    }


    public void DetachHandle()
    {
        myHandle.SetActive(false);
        if (myRenderer != null)
        {
            myRenderer.enabled = false;
        }
    }

    public void SpawnClone()
    {
        if (spawnClock <= 0)
        { 
            Transform spawnAt = clonePoint != null ? clonePoint : transform;
            Vector3WorldBase newClone = Instantiate(clonePrefab, spawnAt.position, Quaternion.identity);
            newClone.referenceValue = value;
            if (newClone.value != null && value != null)
            {
                newClone.value.value = value.value;
            }

            if (transform.parent != null)
            {
                newClone.transform.SetParent(transform.parent, true);
            }

            if (newClone.myHandle != null && myHandle != null && myHandle.transform.parent != null)
            {
                newClone.myHandle.transform.parent = myHandle.transform.parent;
            }

            string srcName = VectorContextDisplay.GetBaseVectorDisplayName(this);
            string tag = VectorContextDisplay.ExtractVectorTag(srcName);
            string mirrorName = $"Base Mirror {tag}";
            newClone.gameObject.name = mirrorName;
            VectorContextDisplay.SetMirrorVectorName(newClone, mirrorName);
            VectorContextDisplay.EnsureContextDisplayFor(newClone, this);

            spawnClock = 0.5f;
        }
    }

    public void DelHammer()
    {
        gameObject.SetActive(false);
    }

    public void OnDisable()
    {

        Debug.Log("Vector3WorldBase: OnDisable");

        if(myHandle != null)
            myHandle.gameObject.SetActive(false);

        if(myOperation != null)
            myOperation.gameObject.SetActive(false);

        //if(referenceValue != null)
            //referenceValue.gameObject.SetActive(false);
    }
}
