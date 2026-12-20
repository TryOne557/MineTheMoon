using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü "Mine the Moon > Szene aufbauen": Mond, Raumstation und Spieler.
// Der Mond selbst wird erst beim Drücken von Play erzeugt.
public static class SceneSetup
{
    const int MoonRadius = 50;        // muss zu MoonVoxels.radius passen
    const float StationHeight = 75f;  // über der Mondoberfläche, ca. 6–7 s Flug

    [MenuItem("Mine the Moon/Szene aufbauen")]
    static void Build()
    {
        foreach (var name in new[] { "Moon", "Station", "Player" })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        // Mond (Mittelpunkt im Ursprung)
        var moonGo = new GameObject("Moon");
        var moon = moonGo.AddComponent<MoonVoxels>();
        Undo.RegisterCreatedObjectUndo(moonGo, "Szene");

        // Raumstation über dem Nordpol
        float stationY = MoonRadius + StationHeight;
        var stationGo = new GameObject("Station");
        stationGo.transform.position = new Vector3(0f, stationY, 0f);
        var station = stationGo.AddComponent<Station>();
        Undo.RegisterCreatedObjectUndo(stationGo, "Szene");

        var platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        platform.name = "Platform";
        platform.transform.SetParent(stationGo.transform, false);
        platform.transform.localScale = new Vector3(8f, 0.3f, 8f);
        platform.GetComponent<Renderer>().sharedMaterial = Mat("StationFloor", new Color(0.55f, 0.58f, 0.62f));

        var hut = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hut.name = "Hut";
        hut.transform.SetParent(stationGo.transform, false);
        hut.transform.localPosition = new Vector3(0f, 1.3f, 3f);
        hut.transform.localScale = new Vector3(3f, 2f, 1.5f);
        hut.GetComponent<Renderer>().sharedMaterial = Mat("StationHut", new Color(0.9f, 0.45f, 0.15f));

        // Spieler auf der Station
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0f, stationY + 0.4f, -1f);
        var rb = player.AddComponent<Rigidbody>();
        rb.mass = 1f;
        var capsule = player.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.9f, 0f);
        capsule.height = 1.8f;
        capsule.radius = 0.4f;
        var walker = player.AddComponent<PlanetPlayer>();
        var miner = player.AddComponent<Miner>();
        player.layer = 2; // "Ignore Raycast": Graben und Kamera treffen nicht die eigene Figur
        Undo.RegisterCreatedObjectUndo(player, "Szene");

        // Sichtbare Figur (ohne Collider) mit Visier. "Model" sitzt in der Körpermitte, damit die Neigung natürlich aussieht.
        var model = new GameObject("Model").transform;
        model.SetParent(player.transform, false);
        model.localPosition = new Vector3(0f, 0.9f, 0f);

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(model, false);
        body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
        body.GetComponent<Renderer>().sharedMaterial = Mat("Suit", new Color(0.95f, 0.95f, 0.95f));

        var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visor.name = "Visor";
        Object.DestroyImmediate(visor.GetComponent<Collider>());
        visor.transform.SetParent(model, false);
        visor.transform.localPosition = new Vector3(0f, 0.55f, 0.35f);
        visor.transform.localScale = new Vector3(0.5f, 0.22f, 0.1f);
        visor.GetComponent<Renderer>().sharedMaterial = Mat("Visor", new Color(0.1f, 0.3f, 0.8f));

        // Rechte Hand: sitzt an der Schulter (Third Person) und wandert in der Ich-Perspektive an die Kamera
        var shoulder = new GameObject("ShoulderMount").transform;
        shoulder.SetParent(model, false);
        shoulder.localPosition = new Vector3(0.45f, 0.35f, 0f);

        var hand = new GameObject("Hand").transform;
        hand.SetParent(shoulder, false);

        // Spitzhacke: Drehpunkt in der Hand, Stiel zeigt nach vorne
        var pickaxe = new GameObject("Pickaxe").transform;
        pickaxe.SetParent(hand, false);
        pickaxe.localRotation = Quaternion.Euler(30f, 0f, 0f);

        var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        handle.name = "Handle";
        Object.DestroyImmediate(handle.GetComponent<Collider>());
        handle.transform.SetParent(pickaxe, false);
        handle.transform.localPosition = new Vector3(0f, 0f, 0.4f);
        handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        handle.transform.localScale = new Vector3(0.06f, 0.4f, 0.06f);
        handle.GetComponent<Renderer>().sharedMaterial = Mat("PickHandle", new Color(0.45f, 0.28f, 0.15f));

        var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        head.name = "Head";
        Object.DestroyImmediate(head.GetComponent<Collider>());
        head.transform.SetParent(pickaxe, false);
        head.transform.localPosition = new Vector3(0f, 0f, 0.8f);
        head.transform.localScale = new Vector3(0.08f, 0.5f, 0.1f);
        head.GetComponent<Renderer>().sharedMaterial = Mat("PickHead", new Color(0.6f, 0.62f, 0.66f));

        // Bohrmaschine: Gehäuse + Bohrspitze, zeigt nach vorne (erst nach dem Kauf sichtbar)
        var drill = new GameObject("Drill").transform;
        drill.SetParent(hand, false);
        drill.localPosition = new Vector3(0f, 0f, 0.1f);

        var drillBody = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        drillBody.name = "DrillBody";
        Object.DestroyImmediate(drillBody.GetComponent<Collider>());
        drillBody.transform.SetParent(drill, false);
        drillBody.transform.localPosition = new Vector3(0f, 0f, 0.25f);
        drillBody.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        drillBody.transform.localScale = new Vector3(0.18f, 0.25f, 0.18f);
        drillBody.GetComponent<Renderer>().sharedMaterial = Mat("DrillBody", new Color(1f, 0.75f, 0.1f));

        var bit = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bit.name = "Bit";
        Object.DestroyImmediate(bit.GetComponent<Collider>());
        bit.transform.SetParent(drill, false);
        bit.transform.localPosition = new Vector3(0f, 0f, 0.65f);
        bit.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        bit.transform.localScale = new Vector3(0.05f, 0.2f, 0.05f);
        bit.GetComponent<Renderer>().sharedMaterial = Mat("PickHead", new Color(0.6f, 0.62f, 0.66f));

        var pivot = new GameObject("CamPivot").transform;
        pivot.SetParent(player.transform, false);
        pivot.localPosition = new Vector3(0f, 1.6f, 0f);

        var cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            Undo.RegisterCreatedObjectUndo(cam.gameObject, "Szene");
        }
        Undo.SetTransformParent(cam.transform, pivot, "Szene");
        cam.transform.localPosition = new Vector3(0f, 0f, -5f);
        cam.transform.localRotation = Quaternion.identity;

        // Platz für das Werkzeug in der Ich-Perspektive: rechts unten im Bild
        var fpMount = new GameObject("FirstPersonMount").transform;
        fpMount.SetParent(cam.transform, false);
        fpMount.localPosition = new Vector3(0.3f, -0.22f, 0.45f);
        fpMount.localRotation = Quaternion.Euler(-15f, -8f, 0f); // Hacke zeigt etwas nach oben und zur Bildmitte
        cam.clearFlags = CameraClearFlags.SolidColor; // schwarzer Weltraum
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f;

        Link(walker, "camPivot", pivot);
        Link(walker, "model", model);
        Link(walker, "hand", hand);
        Link(walker, "shoulderMount", shoulder);
        Link(walker, "firstPersonMount", fpMount);
        Link(walker, "cam", cam.transform);
        Link(walker, "planet", moonGo.transform);
        Link(miner, "cam", cam.transform);
        Link(miner, "moon", moon);
        Link(miner, "pickaxe", pickaxe);
        Link(miner, "drill", drill);
        Link(station, "player", walker);
        Link(station, "miner", miner);

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        Debug.Log("Szene aufgebaut. Ctrl+S zum Speichern, dann Play – der Mond erscheint erst im Play-Modus.");
    }

    static void Link(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Material als Asset speichern, sonst geht es beim Neuladen der Szene verloren
    static Material Mat(string name, Color color)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
