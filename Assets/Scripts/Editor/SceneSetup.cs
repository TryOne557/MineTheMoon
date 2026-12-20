using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menü "Mine the Mars > Szene aufbauen": Mars, Raumstation und Spieler.
// Der Planet selbst wird erst beim Drücken von Play erzeugt.
public static class SceneSetup
{
    const int MoonRadius = 70;        // muss zu MoonVoxels.radius passen
    const float StationHeight = 75f;  // über der Planetenoberfläche, ca. 6–7 s Flug

    [MenuItem("Mine the Mars/Szene aufbauen")]
    static void Build()
    {
        PlayerSettings.productName = "Mine the Mars"; // Name des Spiels (Fenstertitel, Build)

        foreach (var name in new[] { "Moon", "Station", "Player", "Sun", "Atmosphere", "Stars" })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        // Mars (Mittelpunkt im Ursprung)
        var moonGo = new GameObject("Moon");
        var moon = moonGo.AddComponent<MoonVoxels>();
        Undo.RegisterCreatedObjectUndo(moonGo, "Szene");
        // Texturen aus Assets/Textures/Mars (Fels optional: fehlt er, nimmt der Planet überall Sand)
        Link(moon, "sandDetail", Tex("MarsSand_Detail.png", false));
        Link(moon, "sandNormal", Tex("MarsSand_Normal.png", true));
        Link(moon, "rockDetail", Tex("MarsRock_Detail.png", false));
        Link(moon, "rockNormal", Tex("MarsRock_Normal.png", true));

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
        var placer = player.AddComponent<Placer>();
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

        // Bohrmaschine: Motor, Gehäuse mit Warnstreifen, Griff und Spiral-Bohrkopf (erst nach dem Kauf sichtbar)
        var drill = new GameObject("Drill").transform;
        drill.SetParent(hand, false);
        drill.localPosition = new Vector3(0f, 0f, 0.1f);

        var dark = Mat("DrillDark", new Color(0.15f, 0.15f, 0.17f));
        DrillPart(PrimitiveType.Cylinder, drill, "Motor", new Vector3(0f, 0f, 0.02f), new Vector3(0.2f, 0.06f, 0.2f), dark);
        DrillPart(PrimitiveType.Cylinder, drill, "DrillBody", new Vector3(0f, 0f, 0.25f), new Vector3(0.2f, 0.2f, 0.2f),
            StripeMat("DrillHazard", new Color(1f, 0.75f, 0.1f), new Color(0.1f, 0.1f, 0.1f), 6));
        DrillPart(PrimitiveType.Cylinder, drill, "Chuck", new Vector3(0f, 0f, 0.48f), new Vector3(0.11f, 0.04f, 0.11f), dark);
        var grip = GameObject.CreatePrimitive(PrimitiveType.Cube);
        grip.name = "Grip";
        Object.DestroyImmediate(grip.GetComponent<Collider>());
        grip.transform.SetParent(drill, false);
        grip.transform.localPosition = new Vector3(0f, -0.14f, 0.18f);
        grip.transform.localScale = new Vector3(0.08f, 0.2f, 0.1f);
        grip.GetComponent<Renderer>().sharedMaterial = dark;

        // Bohrkopf mit Spiral-Streifen: dreht sich sichtbar und wird mit dem Bohrkopf-Upgrade grösser
        var bit = DrillPart(PrimitiveType.Cylinder, drill, "Bit", new Vector3(0f, 0f, 0.72f), Vector3.one,
            StripeMat("DrillSpiral", new Color(0.75f, 0.77f, 0.8f), new Color(0.3f, 0.31f, 0.34f), 8));
        bit.GetComponent<MeshFilter>().sharedMesh = ConeMesh(); // spitz zulaufend statt Zylinder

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

        // Platz für das Werkzeug in der Ich-Perspektive: rechts unten im Bild, wie in Minecraft
        var fpMount = new GameObject("FirstPersonMount").transform;
        fpMount.SetParent(cam.transform, false);
        fpMount.localPosition = new Vector3(0.42f, -0.38f, 0.6f);
        fpMount.localRotation = Quaternion.Euler(-10f, -20f, 0f);
        fpMount.localScale = Vector3.one * 0.8f;

        // Stirnlampe (L = an/aus)
        var lamp = new GameObject("Headlamp").AddComponent<Light>();
        lamp.transform.SetParent(cam.transform, false);
        lamp.type = LightType.Spot;
        lamp.range = 30f;
        lamp.spotAngle = 75f;
        lamp.innerSpotAngle = 40f;
        lamp.intensity = 6f;
        lamp.color = new Color(1f, 0.95f, 0.85f);
        lamp.shadows = LightShadows.None;

        // Sonne: starkes, warmes Licht mit Schatten + sichtbare Sonnenscheibe; kaum Umgebungslicht -> Höhlen sind dunkel
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            l.transform.rotation = Quaternion.Euler(25f, -40f, 0f);
            l.intensity = 1.6f;
            l.color = new Color(1f, 0.93f, 0.85f);
            l.shadows = LightShadows.Soft;

            var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sun.name = "Sun";
            Object.DestroyImmediate(sun.GetComponent<Collider>());
            sun.transform.position = -l.transform.forward * 800f;
            sun.transform.localScale = Vector3.one * 40f; // vom Mars aus wirkt die Sonne kleiner
            sun.GetComponent<Renderer>().sharedMaterial = UnlitMat("SunDisc", new Color(1f, 0.92f, 0.6f));
            Undo.RegisterCreatedObjectUndo(sun, "Szene");
            break;
        }
        // Atmosphäre: leuchtender Rand knapp über der Oberfläche
        var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        atmo.name = "Atmosphere";
        Object.DestroyImmediate(atmo.GetComponent<Collider>());
        atmo.transform.localScale = Vector3.one * (MoonRadius + 8f) * 2f;
        atmo.GetComponent<Renderer>().sharedMaterial = LoadOrCreate("Atmosphere", "MineTheMars/Atmosphere", new Color(1f, 0.5f, 0.3f));
        atmo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Undo.RegisterCreatedObjectUndo(atmo, "Szene");

        // Sternenhimmel (wird beim Start erzeugt)
        var stars = new GameObject("Stars", typeof(Starfield));
        Undo.RegisterCreatedObjectUndo(stars, "Szene");

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.08f, 0.05f, 0.04f); // leicht rötlich
        cam.farClipPlane = 1500f; // Sonne in 800 m muss sichtbar sein
        cam.clearFlags = CameraClearFlags.SolidColor; // schwarzer Weltraum
        cam.backgroundColor = Color.black; // Weltall, Sterne kommen vom Starfield
        cam.nearClipPlane = 0.05f;

        Link(walker, "camPivot", pivot);
        Link(walker, "model", model);
        Link(walker, "hand", hand);
        Link(walker, "shoulderMount", shoulder);
        Link(walker, "firstPersonMount", fpMount);
        Link(walker, "headlamp", lamp);
        Link(walker, "cam", cam.transform);
        Link(walker, "planet", moonGo.transform);
        Link(miner, "cam", cam.transform);
        Link(miner, "moon", moon);
        Link(miner, "pickaxe", pickaxe);
        Link(miner, "drill", drill);
        Link(miner, "drillBit", bit);
        Link(miner, "station", station);
        Link(placer, "cam", cam.transform);
        Link(placer, "moon", moon);
        Link(placer, "station", station);
        Link(station, "player", walker);
        Link(station, "miner", miner);
        Link(station, "placer", placer);

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        Debug.Log("Szene aufgebaut. Ctrl+S zum Speichern, dann Play – der Mars erscheint erst im Play-Modus.");
    }

    static void Link(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Kegel als Bohrspitze: zeigt entlang +Y (wie ein Zylinder-Primitiv), Länge 0.5, Basis-Radius 0.08.
    // UVs laufen einmal um den Kegel, so ergibt die Streifen-Textur eine Spirale. Als Asset gespeichert.
    static Mesh ConeMesh()
    {
        const string path = "Assets/Materials/DrillCone.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;

        const int seg = 16;
        const float radius = 0.08f, length = 0.5f;
        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, -length / 2f, Mathf.Sin(a) * radius)); // Rand unten
            verts.Add(new Vector3(0f, length / 2f, 0f));                                          // Spitze oben
            uvs.Add(new Vector2(i / (float)seg, 0f));
            uvs.Add(new Vector2(i / (float)seg, 1f));
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 2;
            tris.AddRange(new[] { b, b + 1, b + 2 }); // Mantel, nach aussen gerichtet
        }
        mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Texture2D Tex(string file, bool normalMap)
    {
        string path = $"Assets/Textures/Mars/{file}";
        if (normalMap && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap; // sonst wirkt die Normal-Map wie ein bläuliches Bild
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Transform DrillPart(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Zylinder liegt entlang der Bohrrichtung
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }

    // Material als Asset speichern, sonst geht es beim Neuladen der Szene verloren
    static Material Mat(string name, Color color) => LoadOrCreate(name, "Universal Render Pipeline/Lit", color);
    static Material UnlitMat(string name, Color color) => LoadOrCreate(name, "Universal Render Pipeline/Unlit", color);

    static Material LoadOrCreate(string name, string shader, Color color)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        m = new Material(Shader.Find(shader)) { color = color };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // Diagonale Streifen-Textur: auf einem Zylinder ergibt das eine Spirale. stripes muss gerade sein (nahtlos).
    static Material StripeMat(string name, Color a, Color b, int stripes)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        var tex = new Texture2D(64, 64) { wrapMode = TextureWrapMode.Repeat };
        for (int x = 0; x < 64; x++)
        for (int y = 0; y < 64; y++)
            tex.SetPixel(x, y, ((x + y) * stripes / 64) % 2 == 0 ? a : b);
        tex.Apply();
        AssetDatabase.CreateAsset(tex, $"Assets/Materials/{name}Tex.asset");

        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { mainTexture = tex };
        m.SetFloat("_Metallic", 0.5f);
        m.SetFloat("_Smoothness", 0.5f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
