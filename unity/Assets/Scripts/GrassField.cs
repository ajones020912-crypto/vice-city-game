using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// 3D grass around the camera, matching the browser game's js/grass.js (GRASS_V1).
// StreamingAssets/World/real/grass.bin says, for every 16 m cell of the map, what grows on each 4 m square
// (wild grass, swamp sawgrass or a mown lawn slab) and the ground's colour there; tools/unity-export/run-grass.js bakes
// it from the browser game, which keeps grass off roads, pavements, plazas, water, runways and buildings.
// Cells near the camera are filled with tufts of 7 curved blades, drawn with GPU instancing (ViceCity/Grass sways them in the
// wind and shrinks them into the ground towards the edge of the radius). Reach and thickness follow GameState.quality
// like the browser game: Low has no blades. Blades bend away from the player (or the car they drive).
public class GrassField : MonoBehaviour
{
    const float Cell = 16, Texel = 4;
    const float TuftsPerM2 = 20;                                     // built per cell; Ultra draws all of them
    static readonly float[] FarByQuality = { 0, 36, 58, 80 }, FracByQuality = { 0, .45f, .75f, 1 };

    class Info { public byte tint; public byte[] code; }             // code: 16 bytes (or 1 when uniform)
    class Chunk { public Matrix4x4[] m; public MaterialPropertyBlock mpb; public int n; }
    class Built { public List<Chunk> chunks = new List<Chunk>(); public int n; public Bounds bounds; public int lastUsed; }

    readonly Dictionary<long, Info> info = new Dictionary<long, Info>();
    readonly Dictionary<long, Built> built = new Dictionary<long, Built>();
    readonly List<Vector3> queue = new List<Vector3>();
    readonly List<long> drop = new List<long>();
    readonly Plane[] planes = new Plane[6];
    Color[] palette;
    Mesh tuft, tuftFar;
    Material mat;
    int frame;
    Transform player;
    public bool Ready { get; private set; }

    static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

    async void Start()
    {
        byte[] data;
        using (var r = UnityWebRequest.Get(Application.streamingAssetsPath + "/World/real/grass.bin"))
        {
            var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("GrassField: " + r.error); return; }
            data = r.downloadHandler.data;
        }
        if (data == null || data.Length < 784 || data[0] != 'V' || data[1] != 'C' || data[2] != 'G' || data[3] != '2') { Debug.LogError("GrassField: bad grass.bin"); return; }
        int count = System.BitConverter.ToInt32(data, 4), o = 16;
        palette = new Color[256];
        for (int i = 0; i < 256; i++, o += 3) palette[i] = new Color(data[o] / 255f, data[o + 1] / 255f, data[o + 2] / 255f, 1);
        for (int k = 0; k < count && o + 6 <= data.Length; k++)
        {
            int cx = System.BitConverter.ToInt16(data, o), cz = System.BitConverter.ToInt16(data, o + 2);
            byte tint = data[o + 4]; int n = data[o + 5]; o += 6;
            var code = new byte[n]; System.Array.Copy(data, o, code, 0, n); o += n;
            info[Key(cx, cz)] = new Info { tint = tint, code = code };
        }
        var sh = Shader.Find("ViceCity/Grass");
        if (sh == null) { Debug.LogError("GrassField: ViceCity/Grass shader missing"); return; }
        mat = new Material(sh) { enableInstancing = true, name = "Grass" };
        tuft = MakeTuft(false); tuftFar = MakeTuft(true);
        Ready = true;
    }

    // Seven blades of 9 vertices / 7 triangles each (4 segments), 1 m tall, fanned round the tuft's root.
    // uv.x: position across the blade (-.5...5), uv.y: height fraction 0..1, uv2: the blade's lean (x) and phase (y).
    // far = true: the far tuft used beyond 30% of the radius, 4 blades of 5 vertices (a quarter of the vertices).
    static Mesh MakeTuft(bool far)
    {
        float[] B = far ? new[] { -.5f, 0, .5f, 0, -.38f, .5f, .38f, .5f, 0, 1 }
                        : new[] { -.5f, 0, .5f, 0, -.48f, .25f, .48f, .25f, -.42f, .5f, .42f, .5f, -.3f, .75f, .3f, .75f, 0, 1 };
        int[] BI = far ? new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4 } : new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4, 4, 3, 5, 4, 5, 6, 6, 5, 7, 6, 7, 8 };
        int NV = far ? 5 : 9, blades = far ? 4 : 7;
        // offset (x, z, in metres), turn (radians), height scale
        float[,] T = { { 0, 0, 0, 1 }, { .27f, .1f, 1.9f, .82f }, { -.22f, .2f, 3.6f, .9f }, { .07f, -.27f, 4.9f, .7f }, { -.17f, -.15f, 1.1f, .62f }, { .2f, -.17f, 2.7f, .76f }, { -.05f, .3f, 5.6f, .86f } };
        const float width = .05f;
        var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var idx = new List<int>();
        for (int k = 0; k < blades; k++)
        {
            float ox = T[k, 0], oz = T[k, 1], a = T[k, 2], hs = T[k, 3];
            var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var fwd = new Vector3(-side.z, 0, side.x);
            float lean = .18f + .45f * Mathf.Repeat(k * .37f + .2f, 1f);
            for (int i = 0; i < NV; i++)
            {
                float x = B[i * 2], t = B[i * 2 + 1];
                // the blade curves forward with height (more bend is added by the wind in the shader)
                v.Add(new Vector3(ox, 0, oz) + side * (x * width) + Vector3.up * (t * hs) + fwd * (t * t * hs * lean));
                nrm.Add((Vector3.up + fwd * (.2f + t * .25f) + side * (x * 1.1f)).normalized);
                uv.Add(new Vector2(x, t)); uv2.Add(new Vector2(lean, k * 1.37f));
            }
            foreach (int i in BI) idx.Add(k * NV + i);
        }
        var m = new Mesh { name = far ? "GrassTuftFar" : "GrassTuft" };
        m.SetVertices(v); m.SetNormals(nrm); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(idx, 0);
        m.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2, 2, 2));
        return m;
    }

    static float Hash01(int x, int z, int s)
    {
        unchecked { uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(s * 83492791); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f; }
    }

    Built BuildCell(int cx, int cz, Info inf)
    {
        var b = new Built();
        var world = WorldLoader.Instance;
        var rnd = new System.Random(cx * 7919 + cz * 104729);
        var mats = new List<Matrix4x4>(); var cols = new List<Vector4>();
        Color baseCol = palette[inf.tint];
        int perTexel = Mathf.RoundToInt(Texel * Texel * TuftsPerM2);
        float ymin = 1e9f, ymax = -1e9f;
        for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++)
        {
            int code = inf.code.Length == 1 ? inf.code[0] : inf.code[j * 4 + i];
            if (code == 0) continue;
            bool lawn = code >= 3, swamp = code == 2; float lift0 = lawn ? (code - 3) / 100f : 0;
            for (int k = 0; k < perTexel; k++)
            {
                float gx = cx * Cell + (i + (float)rnd.NextDouble()) * Texel, gz = cz * Cell + (j + (float)rnd.NextDouble()) * Texel;
                float r2 = (float)rnd.NextDouble(), r3 = (float)rnd.NextDouble(), r4 = (float)rnd.NextDouble(), r5 = (float)rnd.NextDouble(), r1 = (float)rnd.NextDouble();
                float patch = Mathf.PerlinNoise(gx * .09f + 500, gz * .09f + 500), clump = Mathf.PerlinNoise(gx * .55f + 31, gz * .55f + 17);
                float keep = lawn ? .99f : Mathf.Clamp01(.96f + patch * .03f + clump * .02f);   // an unbroken carpet
                if (r1 > keep) continue;
                float h, w;
                if (lawn) { h = .12f + r2 * .12f; w = .6f + r3 * .3f; }
                else if (swamp) { h = .45f + r2 * .65f + patch * .3f; w = .6f + r3 * .5f; }
                else { h = (.2f + r2 * .3f) * (.75f + patch * .4f + clump * .15f); w = .9f + r3 * .7f; }
                // game -> Unity: x mirrored
                float ux = -gx, uz = gz;
                float y = world.GroundHeight(ux, uz) + lift0 - .02f;
                float lift = lawn ? .98f + r4 * .32f : .68f + r4 * .3f, dry = lawn ? r5 * .12f : Mathf.Max(0, r5 - .55f) * .9f * (1 - patch * .5f);
                float cr = baseCol.r * lift, cg = baseCol.g * lift, cb = baseCol.b * lift;
                var c = new Vector4(cr + (cr * 1.5f + .08f - cr) * dry, cg + (cg * 1.08f - cg) * dry, cb + (cb * .75f - cb) * dry, r4);
                mats.Add(Matrix4x4.TRS(new Vector3(ux, y, uz), Quaternion.Euler(0, r3 * 360f, 0), new Vector3(w, h, w)));
                cols.Add(c);
                ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y + h);
            }
        }
        // shuffle so drawing the first part of the list thins the whole cell evenly
        for (int k = mats.Count - 1; k > 0; k--)
        {
            int s = rnd.Next(k + 1);
            var tm = mats[k]; mats[k] = mats[s]; mats[s] = tm;
            var tc = cols[k]; cols[k] = cols[s]; cols[s] = tc;
        }
        b.n = mats.Count;
        for (int s = 0; s < mats.Count; s += 1023)
        {
            int n = Mathf.Min(1023, mats.Count - s);
            var ch = new Chunk { m = new Matrix4x4[n], mpb = new MaterialPropertyBlock(), n = n };
            var cv = new Vector4[n];
            for (int k = 0; k < n; k++) { ch.m[k] = mats[s + k]; cv[k] = cols[s + k]; }
            ch.mpb.SetVectorArray("_Tint", cv);
            b.chunks.Add(ch);
        }
        if (b.n > 0)
        {
            var center = new Vector3(-(cx * Cell + Cell / 2), (ymin + ymax) / 2, cz * Cell + Cell / 2);
            b.bounds = new Bounds(center, new Vector3(Cell + 2, ymax - ymin + 2, Cell + 2));
        }
        return b;
    }

    void LateUpdate()
    {
        if (!Ready || WorldLoader.Instance == null || !WorldLoader.Instance.Ready) return;
        var cam = Camera.main; if (!cam) return;
        frame++;
        int q = Mathf.Clamp(GameState.quality, 0, 3);
        float far = FarByQuality[q], frac = FracByQuality[q];
        if (q == 0) { if (built.Count > 0) built.Clear(); return; }
        if (Interiors.Instance != null && Interiors.Instance.InsideDoor != null) return;
        Vector3 c = cam.transform.position;
        if (c.y - WorldLoader.Instance.GroundHeight(c.x, c.z) > far * .9f) return;   // flying high: no grass
        Shader.SetGlobalFloat("_GrassFar", far);
        // the player (or the car they are in) pushes the blades aside
        if (!player) { var pc = FindFirstObjectByType<PlayerController>(); if (pc) player = pc.transform; }
        Vector4 push = Vector4.zero;
        var car = Vehicles.Instance != null ? Vehicles.Instance.PlayerCar : null;
        if (car != null) { var cp = car.transform.position; push = new Vector4(cp.x, cp.y, cp.z, 3f); }
        else if (player) { var p = player.position; push = new Vector4(p.x, p.y - 1f, p.z, 1.1f); }
        Shader.SetGlobalVector("_GrassPush", push);
        Shader.SetGlobalFloat("_GrassTime", GameState.time > 0 ? GameState.time : Time.time);
        GeometryUtility.CalculateFrustumPlanes(cam, planes);

        // game cell under the camera (game x = -Unity x)
        float gx = -c.x, gz = c.z;
        int ccx = Mathf.FloorToInt(gx / Cell), ccz = Mathf.FloorToInt(gz / Cell), rc = Mathf.CeilToInt(far / Cell);
        queue.Clear();
        for (int dz = -rc; dz <= rc; dz++) for (int dx = -rc; dx <= rc; dx++)
        {
            int cx = ccx + dx, cz = ccz + dz;
            float ex = Mathf.Max(0, Mathf.Abs(gx - (cx + .5f) * Cell) - Cell / 2), ez = Mathf.Max(0, Mathf.Abs(gz - (cz + .5f) * Cell) - Cell / 2), d = Mathf.Sqrt(ex * ex + ez * ez);
            if (d > far) continue;
            long key = Key(cx, cz);
            if (!info.TryGetValue(key, out var inf)) continue;
            if (!built.TryGetValue(key, out var b)) { queue.Add(new Vector3(d, cx, cz)); continue; }
            b.lastUsed = frame;
            if (b.n == 0 || !GeometryUtility.TestPlanesAABB(planes, b.bounds)) continue;
            // thinner further out, where the blades are shrinking into the ground anyway
            float lod = frac * (1 - .72f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(far * .2f, far, d)));
            var mesh = d < far * .3f ? tuft : tuftFar;
            int want = Mathf.Max(1, Mathf.RoundToInt(b.n * lod));
            foreach (var ch in b.chunks)
            {
                if (want <= 0) break;
                int n = Mathf.Min(want, ch.n); want -= n;
                Graphics.DrawMeshInstanced(mesh, 0, mat, ch.m, n, ch.mpb, ShadowCastingMode.Off, true);
            }
        }
        // build the nearest missing cells, a few milliseconds per frame
        queue.Sort((a, b) => a.x.CompareTo(b.x));
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < queue.Count && (i < 1 || Time.realtimeSinceStartup - t0 < .004f); i++)
        {
            int cx = (int)queue[i].y, cz = (int)queue[i].z; long key = Key(cx, cz);
            var b = BuildCell(cx, cz, info[key]); b.lastUsed = frame; built[key] = b;
        }
        // forget cells that have been out of range for a while
        if (frame % 60 == 0)
        {
            drop.Clear();
            foreach (var kv in built) if (frame - kv.Value.lastUsed > 240) drop.Add(kv.Key);
            foreach (var k in drop) built.Remove(k);
        }
    }
}
