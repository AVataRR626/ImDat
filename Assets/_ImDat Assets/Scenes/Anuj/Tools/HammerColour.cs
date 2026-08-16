using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class HammerColour : MonoBehaviour
{
    [Tooltip("Tags on colliders that should be ignored.")]
    public List<string> excludeTags = new();

    [Tooltip("Emission intensity multiplier.")]
    public float emissionIntensity = 1f;

    [Header("Events")]
    [Tooltip("Fired when a Vector3WorldBase is painted. Passes the painted Vector3WorldBase.")]
    public UnityEvent<Vector3WorldBase> onColourChanged;

    private float _cooldown = 0f;
    private const float CooldownDuration = 0.5f;

    // Colour cycle: red, green, blue, yellow, white, black, then restore original
    private static readonly Color[] _colours = {
        Color.red,
        Color.green,
        Color.blue,
        Color.yellow,
        Color.white,
        Color.black
    };

    // Track each vector's current colour index and its original colours
    private static Dictionary<Vector3WorldBase, int> _colourIndex = new();
    private static Dictionary<Vector3WorldBase, (Color baseCol, Color emissionCol)> _originalColours = new();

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

        Renderer rend = graphics.GetComponent<Renderer>();
        if (rend == null) return;

        Material mat = rend.material;

        // Save original colours on first hit
        if (!_originalColours.ContainsKey(wb))
        {
            Color origBase = Color.white;
            Color origEmission = Color.black;

            if (mat.HasProperty("_BaseColor"))
                origBase = mat.GetColor("_BaseColor");
            else if (mat.HasProperty("_Color"))
                origBase = mat.GetColor("_Color");

            if (mat.HasProperty("_EmissionColor"))
                origEmission = mat.GetColor("_EmissionColor");

            _originalColours[wb] = (origBase, origEmission);
        }

        // Advance to next colour in cycle
        int index = _colourIndex.ContainsKey(wb) ? _colourIndex[wb] : -1;
        index = (index + 1) % (_colours.Length + 1); // +1 for "no colour" (restore original)
        _colourIndex[wb] = index;

        Color paintColour;
        string colourName;

        if (index < _colours.Length)
        {
            // Apply a colour from the cycle
            paintColour = _colours[index];
            colourName = paintColour == Color.red    ? "Red"    :
                         paintColour == Color.green  ? "Green"  :
                         paintColour == Color.blue   ? "Blue"   :
                         paintColour == Color.yellow ? "Yellow" :
                         paintColour == Color.white  ? "White"  :
                         paintColour == Color.black  ? "Black"  : paintColour.ToString();

            ApplyColour(mat, paintColour);
        }
        else
        {
            // Restore original colour
            var orig = _originalColours[wb];
            paintColour = orig.baseCol;
            colourName = "Original";

            ApplyColour(mat, orig.baseCol);

            // Restore original emission specifically
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", orig.emissionCol);
        }

        _cooldown = CooldownDuration;
        onColourChanged?.Invoke(wb);

        Debug.Log($"[HammerColour] Painted '{wb.name}' → {colourName}");
    }

    void ApplyColour(Material mat, Color colour)
    {
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", colour);
        else if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", colour);

        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", colour * emissionIntensity);
        }
    }
}
