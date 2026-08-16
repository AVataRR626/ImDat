using UnityEngine;

public class SnapToGrid : MonoBehaviour
{
    public float gridSize = 1f;

    void Reset()
    {
        transform.rotation = Quaternion.identity;
        Snap();
    }

    void Start()
    {
        // Snap to grid when the script runs during actual gameplay
        Snap();
    }

    void OnValidate()
    {
        // Snap to grid when values change in the Inspector
        Snap();
    }

    public void Snap()
    {
        if (gridSize == 0f) return;
        Vector3 pos = transform.position;
        pos.x = Mathf.Round(pos.x / gridSize) * gridSize;
        pos.y = Mathf.Round(pos.y / gridSize) * gridSize;
        pos.z = Mathf.Round(pos.z / gridSize) * gridSize;

        Quaternion rot = Quaternion.identity;

        if (transform.position != pos)
        {
            transform.position = pos;
        }
        if (transform.rotation != rot)
        {
            transform.rotation = rot;
        }
    }
}
