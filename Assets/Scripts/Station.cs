using UnityEngine;
using UnityEngine.InputSystem;

// Raumstation: Wer hier steht, verkauft automatisch den Rucksack.
// Tab = Shop (nur auf der Station).
public class Station : MonoBehaviour
{
    [SerializeField] PlanetPlayer player;
    [SerializeField] Miner miner;
    [SerializeField] float zoneRadius = 6f;

    class Upgrade
    {
        public string name, desc;
        public int cost, level;
        public int maxLevel; // 0 = unbegrenzt
        public float costGrowth;
        public System.Action apply;
    }

    static GUIStyle hudStyle;
    // shortcut: IMGUI nur für den Prototyp, später durch richtiges UI ersetzen
    public static GUIStyle HudStyle => hudStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };

    int money;
    bool open;
    Upgrade[] upgrades;
    int lastSale;
    float lastSaleTime = -99f;

    bool PlayerHere => Vector3.Distance(player.transform.position, transform.position) < zoneRadius;

    void Awake()
    {
        upgrades = new[]
        {
            new Upgrade { name = "Bohrmaschine", desc = "2.5x schneller abbauen (Taste 2)", cost = 150, maxLevel = 1,
                          apply = () => { miner.HasDrill = true; miner.Select(Miner.Tool.Drill); } },
            new Upgrade { name = "Spitzhacke", desc = "+50% Abbautempo", cost = 50, costGrowth = 1.7f,
                          apply = () => miner.Power *= 1.5f },
            new Upgrade { name = "Bohrkopf", desc = "+0.4 m Grabradius", cost = 80, costGrowth = 1.8f,
                          apply = () => miner.DigRadius += 0.4f },
            new Upgrade { name = "Rucksack", desc = "+100 Platz", cost = 60, costGrowth = 1.6f,
                          apply = () => miner.Capacity += 100 },
            new Upgrade { name = "Jetpack", desc = "+25% Fluggeschwindigkeit", cost = 70, costGrowth = 1.6f,
                          apply = () => player.JetSpeed *= 1.25f },
        };
    }

    void Update()
    {
        bool here = PlayerHere;
        if (here && miner.CargoCount > 0)
        {
            lastSale = miner.SellAll();
            money += lastSale;
            lastSaleTime = Time.time;
        }

        var kb = Keyboard.current;
        if (kb != null && kb.tabKey.wasPressedThisFrame && (here || open)) SetOpen(!open);
    }

    void SetOpen(bool value)
    {
        open = value;
        player.enabled = !open;
        miner.enabled = !open;
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
    }

    void OnGUI()
    {
        GUI.Label(new Rect(20f, 20f, 600f, 30f), $"Geld: {money} $", HudStyle);

        if (Time.time - lastSaleTime < 2f)
            GUI.Label(new Rect(Screen.width / 2f - 100f, Screen.height / 2f - 120f, 500f, 40f), $"Verkauft: +{lastSale} $", HudStyle);

        if (PlayerHere && !open)
            GUI.Label(new Rect(Screen.width / 2f - 60f, Screen.height - 100f, 300f, 30f), "[Tab] Shop", HudStyle);

        if (!open) return;

        GUILayout.BeginArea(new Rect(Screen.width / 2f - 220f, Screen.height / 2f - 175f, 440f, 350f), GUI.skin.box);
        GUILayout.Label("STATIONS-SHOP", HudStyle);
        foreach (var u in upgrades)
        {
            bool maxed = u.maxLevel > 0 && u.level >= u.maxLevel;
            string label = maxed ? $"{u.name} – GEKAUFT" : $"{u.name} (Stufe {u.level}) – {u.desc} – {u.cost} $";
            if (GUILayout.Button(label, GUILayout.Height(40f)) && !maxed && money >= u.cost)
            {
                money -= u.cost;
                u.level++;
                u.cost = Mathf.CeilToInt(u.cost * u.costGrowth);
                u.apply();
            }
        }
        GUILayout.EndArea();
    }
}
