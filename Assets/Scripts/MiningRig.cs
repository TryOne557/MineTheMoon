using UnityEngine;

// Bohrroboter: fährt in der Umgebung des Verkaufsportals herum und hobelt die Oberfläche eben ab,
// Schicht für Schicht. Die volle Ladung bringt er zum Portal, wo sie automatisch verkauft wird.
public class MiningRig : MonoBehaviour
{
    // Upgrades gelten für alle Roboter. Zurücksetzen beim Spielstart (statische Werte überleben sonst Play-Neustarts).
    public static float SpeedMultiplier = 1f, PowerMultiplier = 1f;
    public static int CapacityBonus;
    public static void ResetUpgrades()
    {
        SpeedMultiplier = 1f;
        PowerMultiplier = 1f;
        CapacityBonus = 0;
    }

    const float BaseSpeed = 3f;       // Meter pro Sekunde
    const float DigInterval = 0.25f;
    const float DigRadius = 2.5f;
    const float BaseStrength = 0.25f; // pro Bohrschritt, durch Materialhärte geteilt
    const float LayerStep = 1f;       // so viel tiefer, wenn in der aktuellen Schicht nichts mehr zu holen ist
    const float IdleBeforeLower = 4f; // Sekunden ohne Ausbeute, bevor er eine Schicht tiefer geht
    const int BaseCapacity = 60;
    const float WanderRange = 30f;    // so weit fährt er vom Portal weg

    MoonVoxels planet;
    Station station;
    Transform drillBit;
    Vector3 target, lastCheckPos;
    float digTimer, retargetTimer, stuckTimer, idleTimer;
    float floorRadius; // bis zu diesem Abstand zur Planetenmitte wird abgetragen
    int cargoCount, cargoValue;

    int Capacity => BaseCapacity + CapacityBonus;
    bool Full => cargoCount >= Capacity;

    void Start()
    {
        lastCheckPos = transform.position;
        PickTarget();
    }

    void Update()
    {
        drillBit.Rotate(0f, 900f * Time.deltaTime, 0f, Space.Self);

        if (Full)
        {
            var portal = NearestPortal();
            if (portal == null) return; // wartet, bis ein Portal steht
            target = portal.transform.position;
            if (Vector3.Distance(transform.position, target) < Portal.SellRadius)
            {
                station.AddMoney(cargoValue);
                cargoCount = cargoValue = 0;
                PickTarget();
                return;
            }
        }

        Drive();
        if (!Full) Mine();
    }

    void Drive()
    {
        Vector3 center = planet.transform.position;
        Vector3 up = (transform.position - center).normalized;
        Vector3 to = Vector3.ProjectOnPlane(target - transform.position, up);

        retargetTimer -= Time.deltaTime;
        if (!Full && (to.magnitude < 1.5f || retargetTimer <= 0f))
        {
            PickTarget();
            to = Vector3.ProjectOnPlane(target - transform.position, up);
        }
        if (to.sqrMagnitude < 0.01f) return;

        Vector3 dir = to.normalized;
        Vector3 pos = transform.position + dir * BaseSpeed * SpeedMultiplier * Time.deltaTime;

        // Auf den Boden setzen (auch in die eigene Spur hinein)
        Vector3 newUp = (pos - center).normalized;
        if (Physics.Raycast(pos + newUp * 4f, -newUp, out var hit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.parent == planet.transform)
            pos = hit.point;
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, newUp), newUp));

        // Steckt er fest? Dann neues Ziel
        stuckTimer += Time.deltaTime;
        if (stuckTimer > 3f)
        {
            if (Vector3.Distance(lastCheckPos, pos) < 1f && !Full) PickTarget();
            lastCheckPos = pos;
            stuckTimer = 0f;
        }
    }

    void Mine()
    {
        digTimer -= Time.deltaTime;
        if (digTimer > 0f) return;
        digTimer = DigInterval;

        // Hobel-Zentrum etwas über dem Boden, damit auch Buckel neben dem Roboter erfasst werden
        Vector3 center = transform.position + transform.up * 1f;
        var mat = planet.MaterialAt(transform.position - transform.up * 0.5f);
        float strength = BaseStrength * PowerMultiplier / MoonVoxels.Hardness[(int)mat];
        var removed = planet.Plane(center, DigRadius, floorRadius, strength, Capacity - cargoCount);
        int got = 0;
        for (int i = 0; i < removed.Length; i++)
        {
            got += removed[i];
            cargoCount += removed[i];
            cargoValue += removed[i] * MoonVoxels.Values[i];
        }

        // Schicht leer? Dann eine Schicht tiefer weitermachen
        idleTimer = got > 0 ? 0f : idleTimer + DigInterval;
        if (idleTimer >= IdleBeforeLower)
        {
            floorRadius = Mathf.Max(5f, floorRadius - LayerStep);
            idleTimer = 0f;
        }
    }

    void PickTarget()
    {
        retargetTimer = 15f;
        var portal = NearestPortal();
        Vector3 home = portal != null ? portal.transform.position : transform.position;
        Vector3 up = (home - planet.transform.position).normalized;
        Vector3 tangent = Vector3.ProjectOnPlane(Random.onUnitSphere, up).normalized;
        target = home + tangent * Random.Range(5f, WanderRange);
    }

    Portal NearestPortal()
    {
        Portal best = null;
        float bestDist = float.MaxValue;
        foreach (var p in Portal.All)
        {
            float d = Vector3.Distance(transform.position, p.transform.position);
            if (d < bestDist) { bestDist = d; best = p; }
        }
        return best;
    }

    void OnGUI()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + transform.up * 2f);
        if (sp.z <= 0f || sp.z > 25f) return; // nur in der Nähe anzeigen
        string text = Full && Portal.All.Count == 0 ? "Kein Portal!" : $"{cargoCount}/{Capacity}";
        GUI.Label(new Rect(sp.x - 30f, Screen.height - sp.y - 10f, 120f, 20f), text);
    }

    public static void Create(Vector3 pos, Vector3 up, MoonVoxels planet, Station station)
    {
        var go = new GameObject("MiningRover");
        go.transform.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, up));
        var rover = go.AddComponent<MiningRig>();
        rover.planet = planet;
        rover.station = station;
        rover.floorRadius = Vector3.Distance(pos, planet.transform.position) - 0.5f; // erste Schicht knapp unter dem Startpunkt

        var paint = Placer.Mat(new Color(1f, 0.55f, 0.1f));
        var dark = Placer.Mat(new Color(0.2f, 0.2f, 0.22f));
        var glass = Placer.Mat(new Color(0.2f, 0.5f, 0.9f));

        Placer.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 0.7f, 0f), new Vector3(1.6f, 0.6f, 2.2f), paint);
        Placer.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 1.15f, -0.4f), new Vector3(1.1f, 0.4f, 0.9f), glass);
        foreach (var w in new[] { new Vector3(-0.85f, 0.4f, 0.75f), new Vector3(0.85f, 0.4f, 0.75f), new Vector3(-0.85f, 0.4f, -0.75f), new Vector3(0.85f, 0.4f, -0.75f) })
            Placer.Part(PrimitiveType.Cylinder, go.transform, w, new Vector3(0.7f, 0.12f, 0.7f), dark).localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Bohrer vorne unten, zeigt in den Boden und dreht sich
        rover.drillBit = Placer.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.2f, 1.1f), new Vector3(0.35f, 0.4f, 0.35f), dark);
    }
}
