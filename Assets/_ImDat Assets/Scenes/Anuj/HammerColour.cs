using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class HammerColour : MonoBehaviour
{
    [Tooltip("Tags on colliders that should be ignored.")]
    public List<string> excludeTags = new();

    [Tooltip("The colour to apply to Base Map and Emission.")]
    public Color paintColour = Color.red;

    [Tooltip("Emission intensity multiplier.")]
    public float emissionIntensity = 1f;

    [Header("Events")]
    [Tooltip("Fired when a Vector3WorldBase is painted. Passes the painted Vector3WorldBase.")]
    public UnityEvent<Vector3WorldBase> onColourChanged;

    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

    void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
    }

    void OnCollisionEnter(Collision collision)
    {
        HandleHit(collision.gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        HandleHit(other.gameObject);
    }

    void HandleHit(GameObject hitObject)
    {
        if (_cooldown > 0f) return;
        if (excludeTags.Contains(hitObject.tag)) return;

        // Find a Vector3WorldBase on the hit object
        Vector3WorldBase wb = hitObject.GetComponent<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInChildren<Vector3WorldBase>();
        if (wb == null)
            wb = hitObject.GetComponentInParent<Vector3WorldBase>();

        if (wb == null) return;

        // Find the Graphics child
        Transform graphics = wb.transform.Find("Graphics");
        if (graphics == null)
        {
            Debug.Log($"[HammerColour] No 'Graphics' child found on '{wb.name}'");
            return;
        }

        // Get the renderer on Graphics and change material properties
        Renderer rend = graphics.GetComponent<Renderer>();
        if (rend != null)
        {
            // Use material instance so only this vector is affected
            Material mat = rend.material;

            // Set Base Map colour (_BaseColor for URP, _Color for Standard)
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", paintColour);
            else if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", paintColour);

            // Set Emission colour
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", paintColour * emissionIntensity);
            }
        }

        _cooldown = CooldownDuration;

        // Fire the event
        onColourChanged?.Invoke(wb);

        Debug.Log($"[HammerColour] Painted '{wb.name}' Graphics to {paintColour}");
    }
}
