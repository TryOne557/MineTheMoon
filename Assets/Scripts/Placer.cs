using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Gekaufte Maschinen aufstellen, dort wo man hinschaut:
// P = Verkaufsportal aufstellen (oder aufheben, wenn man daneben steht), R = Bohrroboter aussetzen.
public class Placer : MonoBehaviour
{
    [SerializeField] Transform cam;
    [SerializeField] MoonVoxels moon;
    [SerializeField] Station station;
    [SerializeField] float placeRange = 12f;

    public int Portals { get; set; }
    public int Rigs { get; set; }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.pKey.wasPressedThisFrame)
        {
            var near = NearbyPortal();
            if (near != null)
            {
                Destroy(near.gameObject); // aufheben, um es woanders hinzustellen
                Portals++;
            }
            else if (Portals > 0 && TryGround(out var pos, out var up))
            {
                Portal.Create(pos, up);
                Portals--;
            }
        }
        if (kb.rKey.wasPressedThisFrame && Rigs > 0 && TryGround(out var rpos, out var rup))
        {
            MiningRig.Create(rpos, rup, moon, station);
            Rigs--;
        }
    }

    Portal NearbyPortal()
    {
        foreach (var p in Portal.All)
            if (Vector3.Distance(transform.position, p.transform.position) < 4f) return p;
        return null;
    }

    bool TryGround(out Vector3 pos, out Vector3 up)
    {
        pos = up = Vector3.zero;
        if (!Physics.Raycast(cam.position, cam.forward, out var hit, placeRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.transform.parent != moon.transform)
            return false;
        pos = hit.point;
        up = (hit.point - moon.transform.position).normalized; // Maschinen stehen senkrecht zur Planetenmitte
        return true;
    }

    void OnGUI()
    {
        string text = NearbyPortal() != null ? "[P] Portal aufheben"
                    : Portals > 0 ? "[P] Portal aufstellen"
                    : "";
        if (Rigs > 0) text += $"   [R] Bohrroboter aussetzen ({Rigs})";
        if (text.Length > 0) GUI.Label(new Rect(20f, 135f, 700f, 30f), text.Trim(), Station.HudStyle);
    }

    // Einfache Laufzeit-Materialien für die Maschinen (pro Farbe nur einmal erzeugt)
    static readonly Dictionary<Color, Material> cache = new();

    public static Material Mat(Color color, bool glow = false)
    {
        if (cache.TryGetValue(color, out var m) && m != null) return m;
        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später Material-Assets verwenden
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        if (glow)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 2f);
        }
        cache[color] = m;
        return m;
    }

    // Würfel/Zylinder ohne Collider als Bauteil einer Maschine
    public static Transform Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }
}
