using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Raumstation: Wer hier (oder an einem Verkaufsportal) steht, verkauft automatisch den Rucksack.
// Tab = Shop (nur auf der Station).
public class Station : MonoBehaviour
{
    [SerializeField] PlanetPlayer player;
    [SerializeField] Miner miner;
    [SerializeField] Placer placer;
    [SerializeField] float zoneRadius = 6f;

    enum Kind { Upgrade, Unlock, Machine } // Stufen / einmal kaufen / beliebig oft kaufen

    class Item
    {
        public Kind kind;
        public string name, desc, requirement;
        public int cost, level, maxLevel;
        public float costGrowth = 1f;
        public Func<bool> available = () => true; // Voraussetzung erfüllt?
        public Func<bool> visible = () => true;
        public Action apply;
    }

    static GUIStyle hudStyle;
    // shortcut: IMGUI nur für den Prototyp, später durch richtiges UI ersetzen
    public static GUIStyle HudStyle => hudStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };

    int money;
    bool open;
    Item[] items;
    int lastSale;
    float lastSaleTime = -99f;
    Vector2 scroll;
    int pickaxeLevel, roversBought;
    bool portalBought;

    int MotorLevel() => System.Array.Find(items, i => i.name == "Bohrmotor").level;

    bool PlayerHere => Vector3.Distance(player.transform.position, transform.position) < zoneRadius;

    bool NearPortal
    {
        get
        {
            foreach (var p in Portal.All)
                if (Vector3.Distance(player.transform.position, p.transform.position) < Portal.SellRadius) return true;
            return false;
        }
    }

    public void AddMoney(int amount) => money += amount; // z. B. von Bohrrobotern

    void Awake()
    {
        MiningRig.ResetUpgrades();
        // Kosten wachsen pro Stufe mit costGrowth. Ziel: grob 2–3 Stunden bis zum vollen Ausbau.
        items = new[]
        {
            // 1. Spitzhacke: viele kleine Stufen
            new Item { kind = Kind.Upgrade, name = "Spitzhacke", desc = "+15% Abbautempo", cost = 30, costGrowth = 1.45f, maxLevel = 10,
                       visible = () => !miner.HasDrill,
                       apply = () => { miner.PickPower *= 1.15f; pickaxeLevel++; } },

            // 2. Bohrer in drei Stufen, jede mit eigenen Upgrades
            new Item { kind = Kind.Unlock, name = "Bohrmaschine", desc = "dauerhaft bohren statt schlagen (Taste 2)", cost = 1500,
                       available = () => pickaxeLevel >= 8, requirement = "benötigt Spitzhacke Stufe 8",
                       apply = () => { miner.HasDrill = true; miner.Select(Miner.Tool.Drill); } },
            new Item { kind = Kind.Upgrade, name = "Bohrmotor", desc = "+10% Bohrtempo", cost = 600, costGrowth = 1.45f, maxLevel = 10,
                       visible = () => miner.HasDrill,
                       apply = () => miner.DrillPower *= 1.1f },
            new Item { kind = Kind.Upgrade, name = "Bohrkopf", desc = "grösserer Bohrkopf, +0.2 m Radius", cost = 800, costGrowth = 1.5f, maxLevel = 8,
                       visible = () => miner.HasDrill,
                       apply = () => miner.DrillRadius += 0.2f },
            new Item { kind = Kind.Unlock, name = "Schwerlastbohrer", desc = "+30% Tempo, grösserer Kopf", cost = 25000,
                       visible = () => miner.HasDrill,
                       available = () => MotorLevel() >= 5, requirement = "benötigt Bohrmotor Stufe 5",
                       apply = () => miner.SetDrillTier(1) },
            new Item { kind = Kind.Unlock, name = "Plasmabohrer", desc = "+70% Tempo, noch grösserer Kopf", cost = 150000,
                       visible = () => miner.DrillTier >= 1,
                       available = () => MotorLevel() >= 8, requirement = "benötigt Bohrmotor Stufe 8",
                       apply = () => miner.SetDrillTier(2) },

            // 3. Orbital-Laser von der Station
            new Item { kind = Kind.Unlock, name = "Orbital-Laser", desc = "Strahl von der Station, verkauft direkt (Taste 3)", cost = 600000,
                       visible = () => miner.DrillTier >= 2,
                       available = () => MotorLevel() >= 10, requirement = "benötigt Bohrmotor Stufe 10",
                       apply = () => { miner.HasLaser = true; miner.Select(Miner.Tool.Laser); } },
            new Item { kind = Kind.Upgrade, name = "Laser-Leistung", desc = "+20% Abbau", cost = 200000, costGrowth = 1.6f, maxLevel = 8,
                       visible = () => miner.HasLaser,
                       apply = () => miner.LaserPower *= 1.2f },
            new Item { kind = Kind.Upgrade, name = "Laser-Fokus", desc = "+0.5 m Strahlbreite", cost = 250000, costGrowth = 1.7f, maxLevel = 6,
                       visible = () => miner.HasLaser,
                       apply = () => miner.LaserRadius += 0.5f },
            new Item { kind = Kind.Upgrade, name = "Laser-Kühlung", desc = "länger feuern, schneller abkühlen", cost = 150000, costGrowth = 1.6f, maxLevel = 6,
                       visible = () => miner.HasLaser,
                       apply = () => miner.LaserCooling *= 1.25f },

            // Ausrüstung
            new Item { kind = Kind.Upgrade, name = "Rucksack", desc = "+150 Platz", cost = 60, costGrowth = 1.5f, maxLevel = 15,
                       apply = () => miner.Capacity += 150 },
            new Item { kind = Kind.Upgrade, name = "Jetpack", desc = "+20% Fluggeschwindigkeit", cost = 80, costGrowth = 1.6f, maxLevel = 8,
                       apply = () => player.JetSpeed *= 1.2f },

            // Maschinen
            new Item { kind = Kind.Unlock, name = "Verkaufsportal", desc = "verkauft vor Ort, mit P aufstellen/aufheben", cost = 2000,
                       apply = () => { placer.Portals++; portalBought = true; } },
            new Item { kind = Kind.Machine, name = "Bohrroboter", desc = "planiert die Oberfläche, liefert ans Portal (Taste R)", cost = 3000, costGrowth = 1.5f,
                       available = () => portalBought, requirement = "benötigt Verkaufsportal",
                       apply = () => { placer.Rigs++; roversBought++; } },
            new Item { kind = Kind.Upgrade, name = "Roboter-Motor", desc = "alle Roboter +20% Tempo", cost = 2000, costGrowth = 1.55f, maxLevel = 10,
                       visible = () => roversBought > 0,
                       apply = () => MiningRig.SpeedMultiplier *= 1.2f },
            new Item { kind = Kind.Upgrade, name = "Roboter-Bohrer", desc = "alle Roboter +25% Abbau", cost = 2500, costGrowth = 1.55f, maxLevel = 10,
                       visible = () => roversBought > 0,
                       apply = () => MiningRig.PowerMultiplier *= 1.25f },
            new Item { kind = Kind.Upgrade, name = "Roboter-Ladung", desc = "alle Roboter +40 Platz", cost = 2000, costGrowth = 1.5f, maxLevel = 10,
                       visible = () => roversBought > 0,
                       apply = () => MiningRig.CapacityBonus += 40 },
        };
    }

    void Update()
    {
        bool here = PlayerHere;
        if ((here || NearPortal) && miner.CargoCount > 0)
        {
            lastSale = miner.SellAll();
            money += lastSale;
            lastSaleTime = Time.time;
        }

        var kb = Keyboard.current;
        if (kb != null && kb.tabKey.wasPressedThisFrame && (here || open)) SetOpen(!open);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // DEV-CHEAT zum Testen: F9 = +50 Mio. $. Steht nur im Editor und in Test-Builds zur Verfügung,
        // im fertigen Steam-Build wird dieser Block automatisch weggelassen. Vor dem Release komplett löschen.
        if (kb != null && kb.f9Key.wasPressedThisFrame)
        {
            money += 50_000_000;
            lastSale = 50_000_000;
            lastSaleTime = Time.time;
        }
#endif
    }

    void SetOpen(bool value)
    {
        open = value;
        player.SetFrozen(open); // im Shop nicht weiterfliegen
        miner.enabled = !open;
        placer.enabled = !open;
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
    }

    string Label(Item it)
    {
        if (!it.available()) return $"{it.name} – {it.requirement}";
        return it.kind switch
        {
            Kind.Upgrade when it.level >= it.maxLevel => $"{it.name} – MAXIMAL",
            Kind.Upgrade => $"{it.name}  Stufe {it.level}/{it.maxLevel} – {it.desc} – {it.cost} $",
            Kind.Unlock when it.level > 0 => $"{it.name} – GEKAUFT",
            Kind.Machine => $"{it.name} – {it.desc} – Kaufen {it.cost} $  (gekauft: {it.level})",
            _ => $"{it.name} – {it.desc} – Kaufen {it.cost} $",
        };
    }

    bool CanBuy(Item it) =>
        it.available() && money >= it.cost &&
        !(it.kind == Kind.Upgrade && it.level >= it.maxLevel) &&
        !(it.kind == Kind.Unlock && it.level > 0);

    void OnGUI()
    {
        GUI.Label(new Rect(20f, 20f, 600f, 30f), $"Geld: {money} $", HudStyle);

        if (Time.time - lastSaleTime < 2f)
            GUI.Label(new Rect(Screen.width / 2f - 100f, Screen.height / 2f - 120f, 500f, 40f), $"Verkauft: +{lastSale} $", HudStyle);

        if (PlayerHere && !open)
            GUI.Label(new Rect(Screen.width / 2f - 60f, Screen.height - 100f, 300f, 30f), "[Tab] Shop", HudStyle);

        // Markierung der Station im Bild, damit man unter Tage weiss, wo "oben" ist
        var cam = Camera.main;
        if (cam != null && !PlayerHere)
        {
            Vector3 sp = cam.WorldToScreenPoint(transform.position);
            if (sp.z > 0f)
            {
                float dist = Vector3.Distance(player.transform.position, transform.position);
                GUI.Label(new Rect(sp.x - 60f, Screen.height - sp.y - 15f, 300f, 30f), $"◆ STATION {dist:0} m", HudStyle);
            }
        }

        if (!open) return;

        GUILayout.BeginArea(new Rect(Screen.width / 2f - 320f, Screen.height / 2f - 260f, 640f, 520f), GUI.skin.box);
        GUILayout.Label("STATIONS-SHOP", HudStyle);
        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var it in items)
        {
            if (!it.visible()) continue;
            GUI.enabled = CanBuy(it);
            if (GUILayout.Button(Label(it), GUILayout.Height(40f)))
            {
                money -= it.cost;
                it.level++;
                it.cost = Mathf.CeilToInt(it.cost * it.costGrowth);
                it.apply();
            }
        }
        GUI.enabled = true;
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
