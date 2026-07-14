using UnityEngine;
using UnityEngine.UIElements;

public class AutoReplicator : MonoBehaviour
{
    [Header("Object Settings")]
    public GameObject currentObject;
    public GameObject templateObject;
    
    [Header("Spawn Parameters")]
    public float respawnTime = 3;
    public Transform spawnPoint;   
    public Transform spawnParent;

    [Header("System Stuff - Usually Don't Touch")]
    public float clock = 0;
    public bool spawnFlag = true;
    public Collider myCollider;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        spawnFlag = true;

        if (myCollider == null)
        {
            myCollider = GetComponent<Collider>();
        }

        if (myCollider != null)
        { 
            myCollider.isTrigger = true;
        }
    }

    // Update is called once per frame
    void Update()
    {
        if(clock > 0)
        {
            clock -= Time.deltaTime;
        }
        else
        {
            if(!spawnFlag)
            {
                ForceSpawn();
            }
        }
    }

    public void ForceSpawn()
    {

        Debug.Log("ForceSpawn()");

        spawnFlag = true;
        currentObject = Instantiate(templateObject, spawnPoint.position, spawnPoint.rotation);

        if(spawnParent != null)
        {
            currentObject.transform.parent = spawnParent;
        }
    }

    public void Spawn()
    {
        Debug.Log("Spawn()");

        clock = respawnTime;
        spawnFlag = false;
    }

    public void OnTriggerExit(Collider other)
    {
        Debug.Log("---Autospawn Exit: " + other.name);

        AutoReplicatorObjectRootPointer root = other.gameObject.GetComponent<AutoReplicatorObjectRootPointer>();

        if (root != null)
        {
            Debug.Log("---Has AutoReplicatorObjectRootPointer");

            if (root.objectRoot == currentObject)
            {
                Debug.Log("---Comparison Succeeded...");
                Spawn();
            }
        }
    }

}
