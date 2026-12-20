using UnityEngine;
using UnityEngine.InputSystem;

// Linke Maustaste halten = abbauen. Taste 1 = Spitzhacke (Schwung, Treffer beim Aufprall),
// Taste 2 = Bohrmaschine (dauerhaft, schneller; erst im Shop kaufen). Abgebautes landet im Rucksack.
[RequireComponent(typeof(PlanetPlayer))]
public class Miner : MonoBehaviour
{
    public enum Tool { Pickaxe, Drill }

    [SerializeField] Transform cam;
    [SerializeField] MoonVoxels moon;
    [SerializeField] Transform pickaxe;          // Drehpunkt an der Hand
    [SerializeField] Transform drill;
    [SerializeField] float reach = 5f;           // vom Spieler aus gemessen
    [SerializeField] float digSpeed = 0.8f;      // Abbau pro Sekunde in Stein mit der Start-Spitzhacke
    [SerializeField] float drillMultiplier = 2.5f;
    [SerializeField] float swingDuration = 0.45f;

    // Schwung-Ablauf (0..1): ausholen, zuschlagen (Treffer bei HitPhase), zurück in Ruhe
    const float WindupEnd = 0.6f, HitPhase = 0.8f;
    const float RestAngle = 30f, WindupAngle = -100f, StrikeAngle = 45f;
    const float DrillTick = 0.1f;

    public float Power { get; set; } = 1f;
    public float DigRadius { get; set; } = 1.2f;
    public int Capacity { get; set; } = 150;
    public int CargoCount { get; private set; }
    public int CargoValue { get; private set; }
    public bool HasDrill { get; set; }
    public Tool Current { get; private set; } = Tool.Pickaxe;

    PlanetPlayer player;
    ParticleSystem debris;
    Vector3 drillRestPos;
    float phase = -1f; // -1 = kein Schwung
    float drillTimer, drillSpin;
    string message;
    float messageUntil;

    void Awake()
    {
        player = GetComponent<PlanetPlayer>();
        debris = CreateDebris();
        drillRestPos = drill.localPosition;
        drill.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        phase = -1f;
        if (pickaxe != null) pickaxe.localRotation = Quaternion.Euler(RestAngle, 0f, 0f);
    }

    public void Select(Tool tool)
    {
        if (tool == Tool.Drill && !HasDrill) return;
        Current = tool;
        phase = -1f;
        pickaxe.gameObject.SetActive(tool == Tool.Pickaxe);
        drill.gameObject.SetActive(tool == Tool.Drill);
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb != null && kb.digit1Key.wasPressedThisFrame) Select(Tool.Pickaxe);
        if (kb != null && kb.digit2Key.wasPressedThisFrame) Select(Tool.Drill);
        bool holding = mouse != null && mouse.leftButton.isPressed;

        if (Current == Tool.Pickaxe) UpdatePickaxe(holding);
        else UpdateDrill(holding);
    }

    void UpdatePickaxe(bool holding)
    {
        // Ein angefangener Schwung wird immer zu Ende geführt
        if (phase < 0f && holding) phase = 0f;
        if (phase >= 0f)
        {
            float before = phase;
            phase += Time.deltaTime / swingDuration;
            if (before < HitPhase && phase >= HitPhase) Hit(swingDuration, 12, 0.08f);
            if (phase >= 1f) phase = holding ? phase - 1f : -1f;
        }
        pickaxe.localRotation = Quaternion.Euler(SwingAngle(phase), 0f, 0f);
    }

    void UpdateDrill(bool holding)
    {
        if (holding)
        {
            drillSpin += 1500f * Time.deltaTime;
            drill.localPosition = drillRestPos + Random.insideUnitSphere * 0.015f; // Vibration
            drillTimer -= Time.deltaTime;
            if (drillTimer <= 0f)
            {
                drillTimer = DrillTick;
                Hit(DrillTick * drillMultiplier, 3, 0.025f);
            }
        }
        else
        {
            drill.localPosition = drillRestPos;
        }
        drill.localRotation = Quaternion.Euler(10f, 0f, drillSpin);
    }

    static float SwingAngle(float p)
    {
        if (p < 0f) return RestAngle;
        if (p < WindupEnd) return Mathf.Lerp(RestAngle, WindupAngle, Mathf.SmoothStep(0f, 1f, p / WindupEnd));
        if (p < HitPhase) return Mathf.Lerp(WindupAngle, StrikeAngle, (p - WindupEnd) / (HitPhase - WindupEnd)); // schneller Schlag
        return Mathf.Lerp(StrikeAngle, RestAngle, (p - HitPhase) / (1f - HitPhase));
    }

    // seconds = wie viel Abbauzeit dieser Treffer zählt
    void Hit(float seconds, int debrisCount, float shake)
    {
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

        var mat = moon.MaterialAt(hit.point - hit.normal * 0.5f);
        float strength = digSpeed * seconds * Power / MoonVoxels.Hardness[(int)mat]; // härter = weniger pro Treffer

        var removed = moon.Dig(hit.point, DigRadius, strength, Capacity - CargoCount);
        for (int i = 0; i < removed.Length; i++)
        {
            CargoCount += removed[i];
            CargoValue += removed[i] * MoonVoxels.Values[i];
            if (i >= (int)MoonVoxels.Mat.Iron && removed[i] > 0)
                Say($"+{removed[i]} {MoonVoxels.Names[i]}!");
        }

        // Splitter in der Farbe des Gesteins + kurzer Ruck
        debris.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(hit.normal));
        debris.Emit(new ParticleSystem.EmitParams { startColor = MoonVoxels.ColorOf(mat), applyShapeToPosition = true }, debrisCount);
        player.Shake(shake);
    }

    static ParticleSystem CreateDebris()
    {
        var go = new GameObject("Debris");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;

        var emission = ps.emission;
        emission.enabled = false; // nur per Emit()

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 40f;
        shape.radius = 0.2f;

        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später ein Material-Asset verwenden
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        return ps;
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

        string tools = HasDrill ? "[1] Spitzhacke · [2] Bohrer" : "[1] Spitzhacke";
        GUI.Label(new Rect(20f, 110f, 700f, 30f), $"Werkzeug: {(Current == Tool.Drill ? "Bohrer" : "Spitzhacke")}   {tools}");

        GUI.Label(new Rect(20f, Screen.height - 40f, 900f, 30f),
            "WASD laufen · Leertaste springen · Shift fliegen · Linksklick abbauen · V Kamera · Tab Shop (Station)");

        if (Time.time < messageUntil)
            GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height / 2f + 60f, 600f, 30f), message, style);
    }
}
