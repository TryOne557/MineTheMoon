using System.Collections.Generic;
using UnityEngine;

// Glatter Planet (Mars, Surface Nets): Ein Dichte-Gitter (>0 = fest) wird zu einer weichen Oberfläche vermascht.
// Abbauen = Dichte in einer Kugel verringern + betroffene Chunks neu bauen.
public class MoonVoxels : MonoBehaviour
{
    // Mars-Materialien, von aussen nach innen immer wertvoller
    public enum Mat : byte { Dust, Basalt, Hematite, Ice, Titanium, Gold, Crystal }

    public static readonly string[] Names = { "Marsstaub", "Basalt", "Hämatit", "Wassereis", "Titan", "Gold", "Marskristall" };
    public static readonly int[] Values = { 1, 3, 10, 15, 25, 40, 120 };
    public static readonly float[] Hardness = { 0.7f, 1f, 1.8f, 1.5f, 2.2f, 2.6f, 4f };

    static readonly Color[] Colors =
    {
        new(0.76f, 0.40f, 0.22f), // Marsstaub (rostrot)
        new(0.36f, 0.20f, 0.16f), // Basalt (dunkles Rotbraun)
        new(0.32f, 0.30f, 0.33f), // Hämatit (Eisenerz, metallisch grau)
        new(0.85f, 0.95f, 1.00f), // Wassereis
        new(0.62f, 0.72f, 0.85f), // Titan
        new(1.00f, 0.80f, 0.15f), // Gold
        new(1.00f, 0.25f, 0.35f), // Marskristall (leuchtet)
    };
    static readonly bool[] Glows = { false, false, false, false, false, false, true };
    static readonly float[] Metallic = { 0f, 0f, 0.5f, 0f, 0.6f, 0.7f, 0f };
    static readonly float[] Smoothness = { 0.05f, 0.1f, 0.35f, 0.65f, 0.45f, 0.5f, 0.6f };

    public static Color ColorOf(Mat m) => Colors[(int)m];

    [SerializeField] int radius = 70;
    [SerializeField] int seed = 7;
    [SerializeField] int boulderCount = 60;

    // Struktur-Texturen (Graustufen, werden mit der Materialfarbe eingefärbt). Fels fällt auf Sand zurück, falls leer.
    [SerializeField] Texture2D sandDetail, sandNormal, rockDetail, rockNormal;
    [SerializeField] float sandTiling = 0.5f; // Wiederholungen pro Meter
    [SerializeField] float rockTiling = 0.35f;

    const int ChunkSize = 16;
    const int Margin = 15; // Platz für Berge und Felsbrocken über dem Grundradius
    int n;          // Gitterpunkte pro Achse
    float half;     // Gitterpunkt i liegt bei lokaler Koordinate i - half
    float[] density;
    byte[] mats;
    MeshFilter[,,] chunks;
    int chunkCount;
    Vector3 oHills, oRidge, oDetail, oIron, oTitan, oGold, oHelium, oCrystal, oBoulder;

    public int Radius => radius;
    public int TotalSolid { get; private set; }
    public int RemovedSolid { get; private set; }

    int Idx(int x, int y, int z) => (x * n + y) * n + z;
    Vector3 Pos(int x, int y, int z) => new(x - half, y - half, z - half);

    void Awake()
    {
        Generate();
        var materials = CreateMaterials();

        chunkCount = Mathf.CeilToInt((n - 1) / (float)ChunkSize);
        chunks = new MeshFilter[chunkCount, chunkCount, chunkCount];
        for (int x = 0; x < chunkCount; x++)
        for (int y = 0; y < chunkCount; y++)
        for (int z = 0; z < chunkCount; z++)
        {
            var go = new GameObject($"Chunk {x}_{y}_{z}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterials = materials; // ein Submesh pro Material
            go.AddComponent<MeshCollider>();
            chunks[x, y, z] = go.AddComponent<MeshFilter>();
            Build(x, y, z);
        }
    }

    // Ungefähr "Meter unter der Oberfläche" (negativ = Luft)
    float BaseDensity(Vector3 p)
    {
        float r = p.magnitude;
        Vector3 s = (r > 0.001f ? p / r : Vector3.up) * radius; // Höhe hängt von der Richtung ab = echte Berge
        float hills = (Noise(s * 0.04f + oHills) - 0.5f) * 4f;
        float ridge = 1f - Mathf.Abs(Noise(s * 0.025f + oRidge) * 2f - 1f);
        float mountains = Mathf.Pow(ridge, 4f) * 7f; // Bergkämme, flach genug für eine runde Silhouette
        float detail = (Noise(p * 0.15f + oDetail) - 0.5f) * 1f;
        return radius - r + hills + mountains + detail;
    }

    void Generate()
    {
        n = 2 * (radius + Margin) + 1;
        half = (n - 1) / 2f;
        density = new float[n * n * n];
        mats = new byte[n * n * n];

        var rng = new System.Random(seed);
        Vector3 Offset() => new((float)rng.NextDouble() * 1000f, (float)rng.NextDouble() * 1000f, (float)rng.NextDouble() * 1000f);
        oHills = Offset(); oRidge = Offset(); oDetail = Offset();
        oIron = Offset(); oTitan = Offset(); oGold = Offset(); oHelium = Offset();
        oCrystal = Offset(); oBoulder = Offset();

        for (int x = 0; x < n; x++)
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        {
            int i = Idx(x, y, z);
            Vector3 p = Pos(x, y, z);
            float d = BaseDensity(p);

            bool border = x == 0 || y == 0 || z == 0 || x == n - 1 || y == n - 1 || z == n - 1;
            // Auf -1..1 begrenzt: sonst wäre tiefer Boden "dicker" und das Graben würde mit der Tiefe immer langsamer
            density[i] = border ? -1f : Mathf.Clamp(d, -1f, 1f); // Rand bleibt immer leer

            // d = Tiefe unter der Oberfläche: je tiefer, desto wertvoller
            Mat m = d < 2.5f ? Mat.Dust : Mat.Basalt;
            if (p.magnitude < 8f || (d > 35f && Noise(p * 0.2f + oCrystal) > 0.75f)) m = Mat.Crystal;
            else if (d > 25f && Noise(p * 0.15f + oGold) > 0.75f) m = Mat.Gold;
            else if (d > 15f && Noise(p * 0.13f + oTitan) > 0.73f) m = Mat.Titanium;
            else if (d > 8f && Noise(p * 0.1f + oHelium) > 0.72f) m = Mat.Ice; // grosse Eis-Linsen
            else if (d > 4f && Noise(p * 0.12f + oIron) > 0.70f) m = Mat.Hematite;
            mats[i] = (byte)m;
        }

        for (int b = 0; b < boulderCount; b++) StampBoulder(rng);

        TotalSolid = 0;
        foreach (float d in density) if (d > 0f) TotalSolid++;
    }

    // Halb eingegrabener Felsbrocken auf der Oberfläche – manche voller Hämatit oder Titan
    void StampBoulder(System.Random rng)
    {
        Vector3 dir;
        do dir = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
        while (dir.sqrMagnitude > 1f || dir.sqrMagnitude < 0.01f);
        dir.Normalize();

        // Oberfläche in dieser Richtung per Halbierungssuche finden
        float lo = radius - 20f, hi = radius + Margin - 2f;
        for (int k = 0; k < 20; k++)
        {
            float mid = (lo + hi) / 2f;
            if (BaseDensity(dir * mid) > 0f) lo = mid; else hi = mid;
        }

        float br = 1f + (float)rng.NextDouble() * 1.8f;
        Vector3 center = dir * (lo + br * 0.3f);
        double roll = rng.NextDouble();
        byte bm = (byte)(roll < 0.1 ? Mat.Titanium : roll < 0.35 ? Mat.Hematite : Mat.Basalt);

        Vector3 g = center + Vector3.one * half; // Gitterkoordinaten
        int r = Mathf.CeilToInt(br + 1f);
        for (int x = Mathf.Max(1, (int)g.x - r); x <= Mathf.Min(n - 2, (int)g.x + r); x++)
        for (int y = Mathf.Max(1, (int)g.y - r); y <= Mathf.Min(n - 2, (int)g.y + r); y++)
        for (int z = Mathf.Max(1, (int)g.z - r); z <= Mathf.Min(n - 2, (int)g.z + r); z++)
        {
            Vector3 p = Pos(x, y, z);
            float bd = br - Vector3.Distance(p, center) + (Noise(p * 0.6f + oBoulder) - 0.5f) * 0.8f; // unförmig statt Kugel
            int i = Idx(x, y, z);
            if (bd <= density[i]) continue;
            if (bd > 0f && density[i] <= 0f) mats[i] = bm;
            density[i] = Mathf.Clamp(bd, -1f, 1f);
        }
    }

    // Trägt den Boden in einer Kugel um "strength" ab (in der Mitte voll, am Rand weniger).
    // Gibt pro Material zurück, wie viele Gitterpunkte ganz entfernt wurden. maxUnits = Platz im Rucksack.
    public int[] Dig(Vector3 worldPoint, float digRadius, float strength, int maxUnits) =>
        Carve(worldPoint, digRadius, maxUnits, (p, dist, d) => d - strength * (1f - dist / digRadius));

    // Hobelt alles über "floorRadius" (Abstand zur Planetenmitte) ab, höchstens "strength" pro Aufruf.
    // Ergibt einen ebenen, sauberen Boden statt zackiger Löcher (für die Bohrroboter).
    public int[] Plane(Vector3 worldPoint, float digRadius, float floorRadius, float strength, int maxUnits) =>
        Carve(worldPoint, digRadius, maxUnits, (p, dist, d) => Mathf.Max(floorRadius - p.magnitude, d - strength));

    // newDensity(lokale Position, Abstand zur Mitte in Gitterpunkten, alte Dichte) -> neue Dichte; Boden wird nur entfernt, nie aufgefüllt
    int[] Carve(Vector3 worldPoint, float digRadius, int maxUnits, System.Func<Vector3, float, float, float> newDensity)
    {
        var removed = new int[Colors.Length];
        Vector3 c = transform.InverseTransformPoint(worldPoint) + Vector3.one * half;
        int r = Mathf.CeilToInt(digRadius) + 1;
        int x0 = Mathf.Max(1, (int)c.x - r), x1 = Mathf.Min(n - 2, (int)c.x + r + 1);
        int y0 = Mathf.Max(1, (int)c.y - r), y1 = Mathf.Min(n - 2, (int)c.y + r + 1);
        int z0 = Mathf.Max(1, (int)c.z - r), z1 = Mathf.Min(n - 2, (int)c.z + r + 1);

        int units = 0;
        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        {
            int i = Idx(x, y, z);
            float dist = Vector3.Distance(new Vector3(x, y, z), c);
            if (dist >= digRadius) continue;
            float carved = Mathf.Max(-1f, newDensity(Pos(x, y, z), dist, density[i]));
            if (carved >= density[i]) continue;

            bool wasSolid = density[i] > 0f;
            if (wasSolid && units >= maxUnits) continue;
            density[i] = carved;
            if (wasSolid && carved <= 0f)
            {
                removed[mats[i]]++;
                units++;
                RemovedSolid++;
            }
        }

        // Alle Chunks neu bauen, deren Kanten oder Zellen die geänderten Punkte berühren
        for (int cx = Mathf.Max(0, (x0 - 2) / ChunkSize); cx <= Mathf.Min(chunkCount - 1, (x1 + 1) / ChunkSize); cx++)
        for (int cy = Mathf.Max(0, (y0 - 2) / ChunkSize); cy <= Mathf.Min(chunkCount - 1, (y1 + 1) / ChunkSize); cy++)
        for (int cz = Mathf.Max(0, (z0 - 2) / ChunkSize); cz <= Mathf.Min(chunkCount - 1, (z1 + 1) / ChunkSize); cz++)
            Build(cx, cy, cz);

        return removed;
    }

    public Mat MaterialAt(Vector3 worldPoint)
    {
        Vector3 c = transform.InverseTransformPoint(worldPoint) + Vector3.one * half;
        int x = Mathf.Clamp(Mathf.RoundToInt(c.x), 0, n - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(c.y), 0, n - 1);
        int z = Mathf.Clamp(Mathf.RoundToInt(c.z), 0, n - 1);
        return (Mat)mats[Idx(x, y, z)];
    }

    void Build(int cx, int cy, int cz)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>[Colors.Length]; // pro Material eigene Dreiecke (Submesh)
        for (int m = 0; m < tris.Length; m++) tris[m] = new List<int>();
        var cellCache = new Dictionary<int, (Vector3 pos, Vector3 normal)>();

        int xs = cx * ChunkSize, ys = cy * ChunkSize, zs = cz * ChunkSize;
        for (int x = xs; x < Mathf.Min(xs + ChunkSize, n - 1); x++)
        for (int y = ys; y < Mathf.Min(ys + ChunkSize, n - 1); y++)
        for (int z = zs; z < Mathf.Min(zs + ChunkSize, n - 1); z++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                // Kante vom Punkt p zum Nachbarn p + Achse
                var p = new Vector3Int(x, y, z);
                var q = p; q[axis]++;
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                if (p[u] == 0 || p[v] == 0) continue;

                int ip = Idx(p.x, p.y, p.z), iq = Idx(q.x, q.y, q.z);
                bool inP = density[ip] > 0f, inQ = density[iq] > 0f;
                if (inP == inQ) continue;

                // Die 4 Zellen rund um diese Kante bilden ein Viereck
                var eu = Vector3Int.zero; eu[u] = 1;
                var ev = Vector3Int.zero; ev[v] = 1;
                var t = tris[mats[inP ? ip : iq]];

                int start = verts.Count;
                foreach (var cell in new[] { p, p - eu, p - eu - ev, p - ev })
                {
                    int key = Idx(cell.x, cell.y, cell.z);
                    if (!cellCache.TryGetValue(key, out var cv)) cellCache[key] = cv = CellVertex(cell);
                    verts.Add(cv.pos);
                    normals.Add(cv.normal);
                    uvs.Add(new Vector2(cv.pos[u], cv.pos[v])); // Projektion auf die Ebene quer zur Kante, in Metern
                }

                if (inP)
                {
                    t.Add(start); t.Add(start + 1); t.Add(start + 2);
                    t.Add(start); t.Add(start + 2); t.Add(start + 3);
                }
                else
                {
                    t.Add(start); t.Add(start + 2); t.Add(start + 1);
                    t.Add(start); t.Add(start + 3); t.Add(start + 2);
                }
            }
        }

        var mf = chunks[cx, cy, cz];
        var mesh = mf.sharedMesh;
        if (mesh == null) mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = tris.Length;
        for (int m = 0; m < tris.Length; m++) mesh.SetTriangles(tris[m], m);
        if (verts.Count > 0) mesh.RecalculateTangents(); // für die Normal-Maps
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;

        var mc = mf.GetComponent<MeshCollider>();
        mc.sharedMesh = null; // erzwingt neues Kollisions-Mesh
        if (verts.Count > 0) mc.sharedMesh = mesh;
    }

    // Punkt der Oberfläche in einer Zelle = Mittel aller Nulldurchgänge auf ihren 12 Kanten
    (Vector3 pos, Vector3 normal) CellVertex(Vector3Int c)
    {
        System.Span<float> d = stackalloc float[8];
        for (int k = 0; k < 8; k++)
            d[k] = density[Idx(c.x + (k >> 2 & 1), c.y + (k >> 1 & 1), c.z + (k & 1))];

        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int k = 0; k < 8; k++)
        {
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((k & bit) != 0) continue;
                int k2 = k | bit;
                if (d[k] > 0f == d[k2] > 0f) continue;

                float t = d[k] / (d[k] - d[k2]);
                var a = new Vector3(k >> 2 & 1, k >> 1 & 1, k & 1);
                var b = new Vector3(k2 >> 2 & 1, k2 >> 1 & 1, k2 & 1);
                sum += Vector3.Lerp(a, b, t);
                count++;
            }
        }

        Vector3 local = count > 0 ? sum / count : Vector3.one * 0.5f;
        // Dichte nimmt nach aussen ab, also zeigt die Normale gegen den Gradienten
        var grad = new Vector3(
            d[4] + d[5] + d[6] + d[7] - d[0] - d[1] - d[2] - d[3],
            d[2] + d[3] + d[6] + d[7] - d[0] - d[1] - d[4] - d[5],
            d[1] + d[3] + d[5] + d[7] - d[0] - d[2] - d[4] - d[6]);
        return (Pos(c.x, c.y, c.z) + local, -grad.normalized);
    }

    // Einfaches 3D-Value-Noise, Werte 0..1
    static float Noise(Vector3 p)
    {
        int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
        float fx = p.x - xi, fy = p.y - yi, fz = p.z - zi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        fz = fz * fz * (3f - 2f * fz);

        float Lerp3(int dx, int dy) =>
            Mathf.Lerp(Hash(xi + dx, yi + dy, zi), Hash(xi + dx, yi + dy, zi + 1), fz);
        return Mathf.Lerp(
            Mathf.Lerp(Lerp3(0, 0), Lerp3(0, 1), fy),
            Mathf.Lerp(Lerp3(1, 0), Lerp3(1, 1), fy), fx);
    }

    static float Hash(int x, int y, int z)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
        }
    }

    // Ungefähre Tiefe unter der ursprünglichen Oberfläche (negativ = darüber), für die HUD-Anzeige
    public float DepthAt(Vector3 worldPoint) => BaseDensity(transform.InverseTransformPoint(worldPoint));

    // Ist an dieser Stelle noch Boden? (nächster Gitterpunkt)
    public bool IsSolid(Vector3 worldPoint)
    {
        Vector3 c = transform.InverseTransformPoint(worldPoint) + Vector3.one * half;
        int x = Mathf.RoundToInt(c.x), y = Mathf.RoundToInt(c.y), z = Mathf.RoundToInt(c.z);
        if (x < 0 || y < 0 || z < 0 || x >= n || y >= n || z >= n) return false;
        return density[Idx(x, y, z)] > 0f;
    }

    // Ein URP-Lit-Material pro Mars-Material: Struktur-Textur + Normal-Map, eingefärbt mit der Materialfarbe
    Material[] CreateMaterials()
    {
        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später Material-Assets verwenden
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var result = new Material[Colors.Length];
        for (int i = 0; i < Colors.Length; i++)
        {
            bool sand = i == (int)Mat.Dust;
            var detail = sand || rockDetail == null ? sandDetail : rockDetail;
            var normal = sand || rockNormal == null ? sandNormal : rockNormal;
            float tiling = sand ? sandTiling : rockTiling;

            // Struktur-Textur ist im Mittel 75 % hell -> Farbe etwas anheben, damit sie nicht zu dunkel wirkt
            var c = Colors[i] * 1.33f;
            var m = new Material(shader) { color = new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f)) };
            if (detail != null) m.mainTexture = detail;
            m.mainTextureScale = Vector2.one * tiling;
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Metallic", Metallic[i]);
            m.SetFloat("_Smoothness", Smoothness[i]);
            if (Glows[i])
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Colors[i] * 1.5f);
            }
            result[i] = m;
        }
        return result;
    }
}
