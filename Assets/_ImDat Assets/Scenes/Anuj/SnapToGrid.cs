using UnityEngine;

public class SnapToGrid : MonoBehaviour
{
    public float gridSize = 1f;

    void OnValidate()
    {
        // Snap to grid when values change in the Inspector
        Snap();
    }

    void Snap()
    {
        if (gridSize == 0f) return;
        Vector3 pos = transform.position;
        pos.x = Mathf.Round(pos.x / gridSize) * gridSize;
        pos.y = Mathf.Round(pos.y / gridSize) * gridSize;
        pos.z = Mathf.Round(pos.z / gridSize) * gridSize;
        if (transform.position != pos)
        {
            transform.position = pos;
        }
    }
}
