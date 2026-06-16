using System.Collections.Generic;
using UnityEngine;

public class CodeThemeConnector : MonoBehaviour
{
    public CodeThemeRig myCode;

    public List<TextRigManager> connections;

    public Transform anchorPoint;

    public Rigidbody myRbody;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if(myRbody  == null)
            myRbody = GetComponent<Rigidbody>();
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void SnapToAnchor()
    {
        transform.position = anchorPoint.position;
        transform.rotation = anchorPoint.rotation;
        myRbody.linearVelocity = Vector3.zero;
        myRbody.angularVelocity = Vector3.zero;
    }

    public void OnCollisionEnter(Collision collision)
    {
        Debug.Log("---- CodeThemeConnector: " + collision.collider.gameObject.name);

        CodeThemeReceiver cr = collision.collider.gameObject.GetComponent<CodeThemeReceiver>();

        if(cr != null)
        {
            myCode.AddConnection(cr.myTextRigManager);
        }
    }
}
