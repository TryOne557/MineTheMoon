using System.Collections.Generic;
using UnityEngine;

// Glatter Mond (Surface Nets): Ein Dichte-Gitter (>0 = fest) wird zu einer weichen Oberfläche vermascht.
// Abbauen = Kugel aus dem Gitter herausschneiden + betroffene Chunks neu bauen.
public class MoonVoxels : MonoBehaviour
{
    public enum Mat : byte { Dust, Stone, Iron, Gold, Crystal }

    public static readonly string[] Names = { "Staub", "Stein", "Eisen", "Gold", "Kristall" };
    public static readonly int[] Values = { 1, 2, 8, 25, 80 };
    public static readonly float[] Hardness = { 0.7f, 1f, 1.8f, 2.6f, 4f };

    static readonly Color[] Colors =
    {
        new(0.80f, 0.80f, 0.77f), // Staub
        new(0.45f, 0.45f, 0.48f), // Stein
        new(0.72f, 0.42f, 0.30f), // Eisen
        new(1.00f, 0.80f, 0.15f), // Gold
        new(0.35f, 0.95f, 1.00f), // Kristall
    };

    [SerializeField] int radius = 50;
    [SerializeField] int seed = 7;

    const int ChunkSize = 16;
    int n;          // Gitterpunkte pro Achse
    float half;     // Gitterpunkt i liegt bei lokaler Koordinate i - half
    float[] density;
    byte[] mats;
    MeshFilter[,,] chunks;
    int chunkCount;

    public int Radius => radius;
    public int TotalSolid { get; private set; }
    public int RemovedSolid { get; private set; }

    int Idx(int x, int y, int z) => (x * n + y) * n + z;
    Vector3 Pos(int x, int y, int z) => new(x - half, y - half, z - half);

    void Awake()
    {
        Generate();
        var material = CreateMaterial();

        chunkCount = Mathf.CeilToInt((n - 1) / (float)ChunkSize);
        chunks = new MeshFilter[chunkCount, chunkCount, chunkCount];
        for (int x = 0; x < chunkCount; x++)
        for (int y = 0; y < chunkCount; y++)
        for (int z = 0; z < chunkCount; z++)
        {
            var go = new GameObject($"Chunk {x}_{y}_{z}");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<MeshCollider>();
            chunks[x, y, z] = go.AddComponent<MeshFilter>();
            Build(x, y, z);
        }
    }

    void Generate()
    {
        n = 2 * (radius + 12) + 1;
        half = (n - 1) / 2f;
        density = new float[n * n * n];
        mats = new byte[n * n * n];

        var rng = new System.Random(seed);
        Vector3 Offset() => new((float)rng.NextDouble() * 1000f, (float)rng.NextDouble() * 1000f, (float)rng.NextDouble() * 1000f);
        Vector3 oShape = Offset(), oDetail = Offset(), oIron = Offset(), oGold = Offset(), oCrystal = Offset();

        for (int x = 0; x < n; x++)
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        {
            int i = Idx(x, y, z);
            Vector3 p = Pos(x, y, z);
            float r = p.magnitude;

            bool border = x == 0 || y == 0 || z == 0 || x == n - 1 || y == n - 1 || z == n - 1;
            float d = radius - r
                      + (Noise(p * 0.04f + oShape) - 0.5f) * 8f    // grosse Hügel
                      + (Noise(p * 0.15f + oDetail) - 0.5f) * 2f;  // kleine Unebenheiten
            density[i] = border ? -1f : d; // Rand bleibt immer leer

            float depth = radius - r;
            Mat m = depth < 3f ? Mat.Dust : Mat.Stone;
            if (r < 8f || (depth > 35f && Noise(p * 0.2f + oCrystal) > 0.75f)) m = Mat.Crystal;
            else if (depth > 18f && Noise(p * 0.15f + oGold) > 0.74f) m = Mat.Gold;
            else if (depth > 5f && Noise(p * 0.12f + oIron) > 0.70f) m = Mat.Iron;
            mats[i] = (byte)m;

            if (density[i] > 0f) TotalSolid++;
        }
    }

    // Trägt den Boden in einer Kugel um "strength" ab (in der Mitte voll, am Rand weniger).
    // Gibt pro Material zurück, wie viele Gitterpunkte ganz entfernt wurden. maxUnits = Platz im Rucksack.
    public int[] Dig(Vector3 worldPoint, float digRadius, float strength, int maxUnits)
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
            float carved = density[i] - strength * (1f - dist / digRadius);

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
        var tris = new List<int>();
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
                var mat = mats[inP ? ip : iq];
                var uv = new Vector2((mat + 0.5f) / Colors.Length, 0.5f);

                int start = verts.Count;
                foreach (var cell in new[] { p, p - eu, p - eu - ev, p - ev })
                {
                    int key = Idx(cell.x, cell.y, cell.z);
                    if (!cellCache.TryGetValue(key, out var cv)) cellCache[key] = cv = CellVertex(cell);
                    verts.Add(cv.pos);
                    normals.Add(cv.normal);
                    uvs.Add(uv);
                }

                if (inP)
                {
                    tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                }
                else
                {
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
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
        mesh.SetTriangles(tris, 0);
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

    static Material CreateMaterial()
    {
        // Farbpalette: 1 Pixel pro Material, UVs zeigen auf das passende Pixel
        var tex = new Texture2D(Colors.Length, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        tex.SetPixels(Colors);
        tex.Apply();

        // shortcut: Shader.Find zur Laufzeit, für den Steam-Build später ein Material-Asset verwenden
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { mainTexture = tex };
        m.SetFloat("_Smoothness", 0f);
        return m;
    }
}
