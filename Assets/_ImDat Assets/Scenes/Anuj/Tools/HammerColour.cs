using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class HammerColour : MonoBehaviour
{
    public List<string> excludeTags = new();
    public float emissionIntensity = 1f;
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

    public static System.Action<Vector3WorldBase, string> OnAnyColourChanged;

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

        CycleColour(wb, emissionIntensity);
        _cooldown = CooldownDuration;
        onColourChanged?.Invoke(wb);
    }

    public static string CycleColour(Vector3WorldBase wb, float emissionIntensity = 1f)
    {
        if (wb == null) return "Original";

        Transform graphics = wb.transform.Find("Graphics");
        if (graphics == null)
        {
            Debug.Log($"[HammerColour] No 'Graphics' child found on '{wb.name}'");
            return "Original";
        }

        Renderer rend = graphics.GetComponent<Renderer>();
        if (rend == null) return "Original";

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
        index = (index + 1) % (_colours.Length + 1); 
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

            ApplyColourToMat(mat, paintColour, emissionIntensity);
        }
        else
        {
            // Restore original colour
            var orig = _originalColours[wb];
            paintColour = orig.baseCol;
            colourName = "Original";

            ApplyColourToMat(mat, orig.baseCol, emissionIntensity);

            // Restore original emission specifically
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", orig.emissionCol);
        }

        OnAnyColourChanged?.Invoke(wb, colourName);
        Debug.Log($"[HammerColour] Painted '{wb.name}' → {colourName}");
        return colourName;
    }

    public static string GetCurrentColourName(Vector3WorldBase wb)
    {
        if (wb == null || !_colourIndex.TryGetValue(wb, out int index) || index < 0 || index >= _colours.Length)
            return "Original";

        Color c = _colours[index];
        return c == Color.red    ? "Red"    :
               c == Color.green  ? "Green"  :
               c == Color.blue   ? "Blue"   :
               c == Color.yellow ? "Yellow" :
               c == Color.white  ? "White"  :
               c == Color.black  ? "Black"  : c.ToString();
    }

    public static Color GetCurrentColour(Vector3WorldBase wb)
    {
        if (wb == null || !_colourIndex.TryGetValue(wb, out int index) || index < 0 || index >= _colours.Length)
        {
            if (wb != null && _originalColours.TryGetValue(wb, out var orig))
                return orig.baseCol;
            return Color.white;
        }
        return _colours[index];
    }

    public static void ApplyColourToMat(Material mat, Color colour, float emissionIntensity = 1f)
    {
        if (mat == null) return;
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
