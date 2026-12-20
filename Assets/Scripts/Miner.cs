using UnityEngine;
using UnityEngine.InputSystem;

// Linke Maustaste halten = Mond abgraben (Kugel ausschneiden). Abgebautes landet im Rucksack.
public class Miner : MonoBehaviour
{
    [SerializeField] Transform cam;
    [SerializeField] MoonVoxels moon;
    [SerializeField] float reach = 5f;      // vom Spieler aus gemessen
    [SerializeField] float digSpeed = 0.6f; // Meter pro Sekunde in Stein mit der Start-Spitzhacke

    public float Power { get; set; } = 1f;
    public float DigRadius { get; set; } = 1.2f;
    public int Capacity { get; set; } = 150;
    public int CargoCount { get; private set; }
    public int CargoValue { get; private set; }

    float cooldown;
    string message;
    float messageUntil;

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        cooldown -= Time.deltaTime;
        if (!mouse.leftButton.isPressed || cooldown > 0f) return;

        // Der Spieler liegt auf "Ignore Raycast", darum trifft der Strahl nicht die eigene Figur
        if (!Physics.Raycast(cam.position, cam.forward, out var hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.transform.parent != moon.transform)
            return;

        if (Vector3.Distance(hit.point, transform.position + transform.up) > reach)
        {
            Say("Zu weit weg – geh näher ran.");
            return;
        }
        if (CargoCount >= Capacity)
        {
            Say("Rucksack voll! Flieg zur Station.");
            return;
        }

        // 10 Schläge pro Sekunde, jeder trägt etwas ab – härteres Material = weniger pro Schlag
        cooldown = 0.1f;
        var mat = moon.MaterialAt(hit.point - hit.normal * 0.5f);
        float strength = digSpeed * 0.1f * Power / MoonVoxels.Hardness[(int)mat];

        var removed = moon.Dig(hit.point, DigRadius, strength, Capacity - CargoCount);
        for (int i = 0; i < removed.Length; i++)
        {
            CargoCount += removed[i];
            CargoValue += removed[i] * MoonVoxels.Values[i];
            if (i >= (int)MoonVoxels.Mat.Iron && removed[i] > 0)
                Say($"+{removed[i]} {MoonVoxels.Names[i]}!");
        }
    }

    public int SellAll()
    {
        int value = CargoValue;
        CargoValue = 0;
        CargoCount = 0;
        return value;
    }

    void Say(string text)
    {
        message = text;
        messageUntil = Time.time + 2f;
    }

    void OnGUI()
    {
        var style = Station.HudStyle;
        GUI.Label(new Rect(Screen.width / 2f - 7f, Screen.height / 2f - 15f, 30f, 30f), "+", style);
        GUI.Label(new Rect(20f, 50f, 700f, 30f), $"Rucksack: {CargoCount}/{Capacity}  (Wert {CargoValue} $)", style);

        if (moon.TotalSolid > 0)
            GUI.Label(new Rect(20f, 80f, 700f, 30f), $"Mond abgebaut: {100f * moon.RemovedSolid / moon.TotalSolid:0.000} %", style);

        GUI.Label(new Rect(20f, Screen.height - 40f, 900f, 30f),
            "WASD laufen · Leertaste springen · Shift fliegen · Linksklick graben · V Kamera · Tab Shop (Station)");

        if (Time.time < messageUntil)
            GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height / 2f + 60f, 600f, 30f), message, style);
    }
}
