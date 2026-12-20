using UnityEngine;
using UnityEngine.InputSystem;

// Linke Maustaste halten = abbauen. Taste 1 = Spitzhacke (Schwung, Treffer beim Aufprall),
// Taste 2 = Bohrer (dauerhaft, schneller; drei Stufen im Shop), Taste 3 = Orbital-Laser (Strahl von der Station,
// verkauft direkt, überhitzt). Abgebautes von Hacke und Bohrer landet im Rucksack.
[RequireComponent(typeof(PlanetPlayer))]
public class Miner : MonoBehaviour
{
    public enum Tool { Pickaxe, Drill, Laser }

    [SerializeField] Transform cam;
    [SerializeField] MoonVoxels moon;
    [SerializeField] Station station;            // Laser startet hier und verkauft direkt
    [SerializeField] Transform pickaxe;          // Drehpunkt an der Hand
    [SerializeField] Transform drill;
    [SerializeField] Transform drillBit;         // wird mit dem Bohrkopf-Upgrade grösser
    [SerializeField] float reach = 5f;           // vom Spieler aus gemessen
    [SerializeField] float digSpeed = 0.8f;      // Abbau pro Sekunde in Stein mit der Start-Spitzhacke
    [SerializeField] float drillMultiplier = 2f; // Bohrer ab Werk etwa so stark wie eine gut ausgebaute Spitzhacke
    [SerializeField] float swingDuration = 0.45f;
    [SerializeField] float laserDigSpeed = 3f;   // stärker als jeder Bohrer
    [SerializeField] float laserHeatTime = 8f;   // so lange am Stück, dann überhitzt
    [SerializeField] float laserCoolTime = 5f;   // vom vollen Überhitzen bis wieder bereit

    // Schwung-Ablauf (0..1): ausholen, zuschlagen (Treffer bei HitPhase), zurück in Ruhe
    const float WindupEnd = 0.6f, HitPhase = 0.8f;
    const float DrillTick = 0.1f;
    const float BaseDigRadius = 1.2f;
    const float LaserTick = 0.1f;

    // Bohrer-Stufen: Handbohrer -> Schwerlastbohrer -> Plasmabohrer (Tempo-Faktor, extra Radius, Gehäusefarbe)
    public static readonly string[] DrillTierNames = { "Bohrer", "Schwerlastbohrer", "Plasmabohrer" };
    static readonly float[] DrillTierPower = { 1f, 1.3f, 1.7f }; // flach: mehr Tempo frisst sonst alles mit einem Klick
    static readonly float[] DrillTierRadius = { 0f, 0.3f, 0.6f };
    static readonly Color[] DrillTierTint = { Color.white, new(1f, 0.45f, 0.3f), new(0.4f, 0.9f, 1f) };

    // Winkel (Ruhe, Ausholen, Schlag): Third Person von der Schulter, Ich-Perspektive wie in Minecraft schräg nach oben
    static readonly Vector3 ThirdPersonSwing = new(30f, -100f, 45f);
    static readonly Vector3 FirstPersonSwing = new(-30f, -95f, 15f);

    // Spitzhacke und Bohrer werden getrennt verbessert: erst die Hacke ausbauen, dann auf den Bohrer umsteigen
    public float PickPower { get; set; } = 1f;
    public float DrillPower { get; set; } = 1f;
    public float DrillRadius { get; set; } = BaseDigRadius;
    public bool FirstPersonView { get; set; }
    public int Capacity { get; set; } = 150;
    public int CargoCount { get; private set; }
    public int CargoValue { get; private set; }
    public bool HasDrill { get; set; }
    public int DrillTier { get; private set; }
    public bool HasLaser { get; set; }
    public float LaserPower { get; set; } = 1f;
    public float LaserRadius { get; set; } = 2.5f;
    public float LaserCooling { get; set; } = 1f; // Kühlung-Upgrade: länger feuern, schneller abkühlen
    public Tool Current { get; private set; } = Tool.Pickaxe;

    PlanetPlayer player;
    ParticleSystem debris;
    Vector3 drillRestPos, bitBaseScale;
    float phase = -1f; // -1 = kein Schwung
    float drillTimer, drillSpin, laserTimer, heat;
    bool overheated;
    LineRenderer beam;
    Renderer drillBody;
    int laserEarned;
    float laserEarnedSince;
    string message;
    float messageUntil;

    void Awake()
    {
        player = GetComponent<PlanetPlayer>();
        debris = CreateDebris();
        drillRestPos = drill.localPosition;
        bitBaseScale = drillBit.localScale;
        drill.gameObject.SetActive(false);
        drillBody = drill.Find("DrillBody").GetComponent<Renderer>();
        beam = CreateBeam();
    }

    void OnDisable()
    {
        phase = -1f;
        if (pickaxe != null) pickaxe.localRotation = Quaternion.Euler(SwingAngle(-1f), 0f, 0f);
        if (beam != null) beam.enabled = false; // im Shop keinen eingefrorenen Strahl zeigen
    }

    public void Select(Tool tool)
    {
        if (tool == Tool.Drill && !HasDrill) return;
        if (tool == Tool.Laser && !HasLaser) return;
        Current = tool;
        phase = -1f;
        pickaxe.gameObject.SetActive(tool == Tool.Pickaxe);
        drill.gameObject.SetActive(tool == Tool.Drill);
        beam.enabled = false;
    }

    // Nächste Bohrer-Stufe: stärker, grösser, andere Gehäusefarbe
    public void SetDrillTier(int tier)
    {
        DrillTier = Mathf.Clamp(tier, 0, DrillTierNames.Length - 1);
        drillBody.material.color = DrillTierTint[DrillTier];
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb != null && kb.digit1Key.wasPressedThisFrame) Select(Tool.Pickaxe);
        if (kb != null && kb.digit2Key.wasPressedThisFrame) Select(Tool.Drill);
        if (kb != null && kb.digit3Key.wasPressedThisFrame) Select(Tool.Laser);
        bool holding = mouse != null && mouse.leftButton.isPressed;

        if (Current == Tool.Pickaxe) UpdatePickaxe(holding);
        else if (Current == Tool.Drill) UpdateDrill(holding);
        UpdateLaser(holding && Current == Tool.Laser);
    }

    void UpdateLaser(bool firing)
    {
        // Hitze: steigt beim Feuern, fällt sonst; voll = überhitzt, bis sie wieder unter 30 % ist
        if (firing && !overheated) heat += Time.deltaTime / (laserHeatTime * LaserCooling);
        else heat -= Time.deltaTime * LaserCooling / laserCoolTime;
        heat = Mathf.Clamp01(heat);
        if (heat >= 1f) overheated = true;
        if (overheated && heat <= 0.3f) overheated = false;

        beam.enabled = false;
        if (!firing || overheated) return;
        if (!Physics.Raycast(cam.position, cam.forward, out var hit, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.transform.parent != moon.transform)
            return;

        // Strahl von der Station zum Ziel, leicht flackernd
        beam.enabled = true;
        beam.SetPosition(0, station.transform.position);
        beam.SetPosition(1, hit.point);
        beam.widthMultiplier = LaserRadius * 0.25f * Random.Range(0.8f, 1.2f);

        laserTimer -= Time.deltaTime;
        if (laserTimer > 0f) return;
        laserTimer = LaserTick;

        var mat = moon.MaterialAt(hit.point - hit.normal * 0.5f);
        float strength = laserDigSpeed * LaserTick * LaserPower / MoonVoxels.Hardness[(int)mat];
        var removed = moon.Dig(hit.point, LaserRadius, strength, int.MaxValue);
        int value = 0;
        for (int i = 0; i < removed.Length; i++) value += removed[i] * MoonVoxels.Values[i];
        station.AddMoney(value); // wird direkt über die Station verkauft, kein Rucksack nötig

        // Einnahmen pro Sekunde anzeigen statt jede Zehntelsekunde
        laserEarned += value;
        if (Time.time - laserEarnedSince >= 1f)
        {
            if (laserEarned > 0) Say($"Laser: +{laserEarned} $");
            laserEarned = 0;
            laserEarnedSince = Time.time;
        }

        debris.transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(hit.normal));
        debris.Emit(new ParticleSystem.EmitParams { startColor = MoonVoxels.ColorOf(mat), applyShapeToPosition = true }, 6);
    }

    static LineRenderer CreateBeam()
    {
        var lr = new GameObject("LaserBeam").AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.numCapVertices = 4;
        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später ein Material-Asset verwenden
        lr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        lr.startColor = new Color(1f, 0.2f, 0.1f);
        lr.endColor = new Color(1f, 0.85f, 0.4f);
        lr.enabled = false;
        return lr;
    }

    void UpdatePickaxe(bool holding)
    {
        // Ein angefangener Schwung wird immer zu Ende geführt
        if (phase < 0f && holding) phase = 0f;
        if (phase >= 0f)
        {
            float before = phase;
            phase += Time.deltaTime / swingDuration;
            if (before < HitPhase && phase >= HitPhase) Hit(swingDuration * PickPower, BaseDigRadius, 12, 0.08f);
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
                Hit(DrillTick * drillMultiplier * DrillPower * DrillTierPower[DrillTier], DrillRadius + DrillTierRadius[DrillTier], 3, 0.025f);
            }
        }
        else
        {
            drill.localPosition = drillRestPos;
        }
        drill.localRotation = Quaternion.Euler(FirstPersonView ? 0f : 10f, 0f, 0f);
        drillBit.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, drillSpin, 0f); // nur der Kopf dreht
        // Grösserer Bohrkopf sichtbar, aber gedämpft, damit er nicht das halbe Bild verdeckt
        float ratio = (DrillRadius + DrillTierRadius[DrillTier]) / BaseDigRadius;
        drillBit.localScale = bitBaseScale * (1f + (ratio - 1f) * 0.35f);
    }

    float SwingAngle(float p)
    {
        Vector3 a = FirstPersonView ? FirstPersonSwing : ThirdPersonSwing; // x = Ruhe, y = Ausholen, z = Schlag
        if (p < 0f) return a.x;
        if (p < WindupEnd) return Mathf.Lerp(a.x, a.y, Mathf.SmoothStep(0f, 1f, p / WindupEnd));
        if (p < HitPhase) return Mathf.Lerp(a.y, a.z, (p - WindupEnd) / (HitPhase - WindupEnd)); // schneller Schlag
        return Mathf.Lerp(a.z, a.x, (p - HitPhase) / (1f - HitPhase));
    }

    // seconds = wie viel Abbauzeit dieser Treffer zählt (Werkzeugstärke schon eingerechnet)
    void Hit(float seconds, float radius, int debrisCount, float shake)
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
            Say("Rucksack voll! Zur Station oder zum Portal.");
            return;
        }

        var mat = moon.MaterialAt(hit.point - hit.normal * 0.5f);
        float strength = digSpeed * seconds / MoonVoxels.Hardness[(int)mat]; // härter = weniger pro Treffer

        var removed = moon.Dig(hit.point, radius, strength, Capacity - CargoCount);
        for (int i = 0; i < removed.Length; i++)
        {
            CargoCount += removed[i];
            CargoValue += removed[i] * MoonVoxels.Values[i];
            if (i >= (int)MoonVoxels.Mat.Hematite && removed[i] > 0)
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
            GUI.Label(new Rect(20f, 80f, 700f, 30f), $"Mars abgebaut: {100f * moon.RemovedSolid / moon.TotalSolid:0.000} %", style);

        // Orientierung unter Tage: wie tief bin ich?
        float depth = moon.DepthAt(transform.position);
        if (depth > 1.5f)
            GUI.Label(new Rect(Screen.width - 320f, 20f, 300f, 30f), $"Tiefe: {depth:0} m", style);

        string drillName = DrillTierNames[DrillTier];
        string tools = "[1] Spitzhacke" + (HasDrill ? $" · [2] {drillName}" : "") + (HasLaser ? " · [3] Orbital-Laser" : "");
        string current = Current == Tool.Pickaxe ? "Spitzhacke" : Current == Tool.Drill ? drillName : "Orbital-Laser";
        GUI.Label(new Rect(20f, 110f, 700f, 30f), $"Werkzeug: {current}   {tools}");

        if (HasLaser && (Current == Tool.Laser || heat > 0f))
        {
            var r = new Rect(Screen.width / 2f - 100f, Screen.height - 80f, 200f, 14f);
            GUI.Box(r, GUIContent.none);
            GUI.color = overheated ? Color.red : Color.Lerp(Color.yellow, new Color(1f, 0.4f, 0f), heat);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * heat, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (overheated) GUI.Label(new Rect(r.x, r.y - 22f, 300f, 20f), "LASER ÜBERHITZT");
        }

        GUI.Label(new Rect(20f, Screen.height - 40f, 900f, 30f),
            "WASD laufen · Leertaste springen · Shift fliegen · Linksklick abbauen · V Kamera · Tab Shop (Station)");

        if (Time.time < messageUntil)
            GUI.Label(new Rect(Screen.width / 2f - 200f, Screen.height / 2f + 60f, 600f, 30f), message, style);
    }
}
