using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// The elevated city expressways (port of js/city-expressways.js): decks, ramps, guard rails, piers and the
// driving surface. The baked world tiles carry the browser's expressway meshes as plain scenery (no surface to
// drive on, and the older ramp layout), so WorldLoader hides them and this builds the current layout from
// StreamingAssets/World/ai/expressways.json (exported from the browser game: route points, pier / post boxes).
// Cars ride the decks through Ground(x, z, y) and are kept on them by the rails (Edge); the player walks on them
// through mesh colliders. Game coordinates in the API (Unity x = -game x).
public class Expressways : MonoBehaviour
{
    [Serializable] class Route { public string id, name, exit; public float width, length; public bool ramp; public float[] pts; }
    [Serializable] class Data { public Route[] routes; public float[] boxes; }

    class P { public float x, y, z, nx, nz, s; }
    class R { public string id; public float width, length; public bool ramp; public P[] p; }
    class Seg { public P a, b; public float dx, dz, span, hw; public R route; public bool first, last; }

    public static Expressways Instance;
    const float CELL = 36;
    readonly List<R> routes = new List<R>();
    readonly Dictionary<long, List<Seg>> hash = new Dictionary<long, List<Seg>>();
    public bool Ready { get; private set; }

    // the browser's expressway materials (sRGB), used to hide the baked copies
    public static readonly int[] BakedColors = { 0x353d42, 0x8d9896, 0xe9ece4, 0x535c5b, 0xf0c864, 0xa9b3ab, 0x85918f };
    public static bool IsBakedExpressway(Material m)
    {
        if (!m || !m.HasProperty("baseColorFactor")) return false;
        if (m.HasProperty("_CullMode") && m.GetFloat("_CullMode") != 0) return false;   // they were double-sided
        if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null) return false;
        var c = m.GetColor("baseColorFactor");
        foreach (var h in BakedColors)
        {
            var e = new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
            // glTFast may hand the factor back in linear space; accept either
            if (Close(c, e) || Close(c, e.linear)) return true;
        }
        return false;
    }
    static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) < .004f && Mathf.Abs(a.g - b.g) < .004f && Mathf.Abs(a.b - b.b) < .004f;

    void Awake() { Instance = this; StartCoroutine(Load()); }

    System.Collections.IEnumerator Load()
    {
        using (var r = UnityWebRequest.Get(Application.streamingAssetsPath + "/World/ai/expressways.json"))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("expressways.json missing"); yield break; }
            var d = JsonUtility.FromJson<Data>(r.downloadHandler.text);
            foreach (var src in d.routes)
            {
                int n = src.pts.Length / 6; var ps = new P[n];
                for (int i = 0; i < n; i++) { int k = i * 6; ps[i] = new P { x = src.pts[k], y = src.pts[k + 1], z = src.pts[k + 2], nx = src.pts[k + 3], nz = src.pts[k + 4], s = src.pts[k + 5] }; }
                routes.Add(new R { id = src.id, width = src.width, length = src.length, ramp = src.ramp, p = ps });
            }
            Index();
            BuildMeshes();
            BuildBoxes(d.boxes);
            Ready = true;
        }
    }

    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    void Index()
    {
        foreach (var route in routes)
            for (int i = 1; i < route.p.Length; i++)
            {
                P a = route.p[i - 1], b = route.p[i];
                var seg = new Seg { a = a, b = b, dx = b.x - a.x, dz = b.z - a.z, hw = route.width / 2, route = route, first = i == 1, last = i == route.p.Length - 1 };
                seg.span = Mathf.Sqrt(seg.dx * seg.dx + seg.dz * seg.dz);
                if (seg.span < 1e-4f) continue;
                for (int x = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - seg.hw - 2) / CELL); x <= Mathf.FloorToInt((Mathf.Max(a.x, b.x) + seg.hw + 2) / CELL); x++)
                    for (int z = Mathf.FloorToInt((Mathf.Min(a.z, b.z) - seg.hw - 2) / CELL); z <= Mathf.FloorToInt((Mathf.Max(a.z, b.z) + seg.hw + 2) / CELL); z++)
                    {
                        long k = Key(x, z);
                        if (!hash.TryGetValue(k, out var l)) hash[k] = l = new List<Seg>();
                        l.Add(seg);
                    }
            }
    }

    struct Hit { public float y, side, t; public Seg seg; }

    // highest deck point under (x, z) no higher than ceiling
    bool Find(float x, float z, float ceiling, out Hit best, float margin = 0, R exclude = null)
    {
        best = default; bool found = false;
        if (!hash.TryGetValue(Key(Mathf.FloorToInt(x / CELL), Mathf.FloorToInt(z / CELL)), out var l)) return false;
        foreach (var s in l)
        {
            if (s.route == exclude) continue;
            float t = ((x - s.a.x) * s.dx + (z - s.a.z) * s.dz) / (s.span * s.span);
            if (t < -.18f || t > 1.18f || (s.first && t < 0) || (s.last && t > 1)) continue;
            float side = ((z - s.a.z) * s.dx - (x - s.a.x) * s.dz) / s.span, y = Mathf.Lerp(s.a.y, s.b.y, Mathf.Clamp01(t));
            if (Mathf.Abs(side) > s.hw + margin || y > ceiling + .0001f) continue;
            if (!found || y > best.y + .012f || (Mathf.Abs(y - best.y) < .012f && Mathf.Abs(side) < Mathf.Abs(best.side)))
            { best = new Hit { y = y, side = side, seg = s, t = t }; found = true; }
        }
        return found;
    }

    // travelGround: the terrain, or a deck within reach of someone at height y
    public static float Ground(float x, float z, float y, float tolerance = .65f)
    {
        float baseH = CarSim.Surface != null ? CarSim.Surface(x, z) : 0;
        var e = Instance;
        if (e == null || !e.Ready || float.IsNaN(y)) return baseH;
        return e.Find(x, z, y + tolerance, out var h) ? Mathf.Max(baseH, h.y) : baseH;
    }

    // guard rails: push a car (or walker) back onto the deck it was on
    public static bool Edge(CarSim o, float oldX, float oldZ, float radius)
    {
        var e = Instance; if (e == null || !e.Ready) return false;
        if (!e.Find(oldX, oldZ, o.y + .7f, out var old) || Mathf.Abs(old.y - o.y) > 1.8f) return false;
        if (!e.Find(o.x, o.z, o.y + .85f, out var hit, radius + .7f) || Mathf.Abs(hit.y - old.y) > 1.8f) return false;
        var s = hit.seg;
        float over = Mathf.Abs(hit.side) - s.hw + radius + .25f; if (over <= 0) return false;
        float sAt = s.a.s + hit.t * s.span;
        if (sAt < 21 || sAt > s.route.length - 21) return false;
        if (e.Find(o.x, o.z, hit.y + .75f, out var other, 0, s.route) && other.y >= hit.y - .8f) return false;
        float sg = Mathf.Sign(hit.side), nx = -s.dz / s.span * sg, nz = s.dx / s.span * sg;
        o.x -= nx * over; o.z -= nz * over;
        float v = o.vx * nx + o.vz * nz;
        if (v > 0) { o.vx -= nx * v * 1.12f; o.vz -= nz * v * 1.12f; o.hit = Mathf.Max(o.hit, v); }
        return true;
    }

    // ---- meshes (same pieces as the browser: deck, underside, edge lines, side walls, rails, median, lane marks)
    class Lists { public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>(); }
    readonly Dictionary<string, Lists> lists = new Dictionary<string, Lists>();

    static Vector3 U(float x, float y, float z) => new Vector3(-x, y, z);
    static Vector3 Off(P p, float d, float raise = 0) => U(p.x + p.nx * d, p.y + raise, p.z + p.nz * d);

    // quad a b c d; faceUp: winding so the face looks up (or down when false); null = both sides
    void Quad(string style, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool? faceUp)
    {
        if (!lists.TryGetValue(style, out var L)) lists[style] = L = new Lists();
        int i = L.v.Count; L.v.Add(a); L.v.Add(b); L.v.Add(c); L.v.Add(d);
        // Unity: triangle (a, b, c) faces along Cross(b - a, c - a)
        var n = Vector3.Cross(b - a, c - a);
        bool natural = !faceUp.HasValue || ((n.y > 0) == faceUp.Value);
        if (natural) L.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else L.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        if (!faceUp.HasValue) L.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }
    void Strip(string style, P a, P b, float lo, float hi, float raise = 0, bool up = true) =>
        Quad(style, Off(a, lo, raise), Off(b, lo, raise), Off(b, hi, raise), Off(a, hi, raise), up);

    void BuildMeshes()
    {
        foreach (var road in routes)
        {
            float hw = road.width / 2; var ps = road.p;
            for (int i = 1; i < ps.Length; i++)
            {
                P a = ps[i - 1], b = ps[i];
                Strip("asphalt", a, b, -hw, hw);
                Strip("concrete", a, b, -hw, hw, -1.05f, false);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lo = side * (hw - .32f), hi = side * hw;
                    Strip("white", a, b, Mathf.Min(lo, hi) - .10f, Mathf.Min(lo, hi) + .08f, .017f);
                    float s = (a.s + b.s) / 2, x = (a.x + b.x) / 2 + a.nx * side * hw, z = (a.z + b.z) / 2 + a.nz * side * hw, y = (a.y + b.y) / 2;
                    bool join = Find(x, z, y + .75f, out var j, .4f, road);
                    bool rail = s > 21 && s < road.length - 21 && (!join || j.y < y - .8f);
                    Quad("concrete", Off(a, hi, -1.05f), Off(b, hi, -1.05f), Off(b, hi, rail ? .83f : 0), Off(a, hi, rail ? .83f : 0), null);
                    if (rail)
                    {
                        Strip("rail", a, b, Mathf.Min(lo, hi), Mathf.Max(lo, hi), .83f);
                        Quad("concrete", Off(a, lo, 0), Off(b, lo, 0), Off(b, lo, .83f), Off(a, lo, .83f), null);
                    }
                }
                if (!road.ramp)
                {
                    Strip("median", a, b, -.38f, .38f, .022f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float l = side * .73f; Strip("yellow", a, b, l - .075f, l + .075f, .025f);
                        if (Mathf.FloorToInt((a.s + b.s) * .5f / 5) % 3 == 0) { float dd = side * (hw * .5f + .15f); Strip("white", a, b, dd - .09f, dd + .09f, .022f); }
                    }
                }
            }
        }
        var colors = new Dictionary<string, (int hex, float gloss)> { ["asphalt"] = (0x353d42, .18f), ["concrete"] = (0x8d9896, .1f), ["rail"] = (0xa9b3ab, .35f),
            ["white"] = (0xe9ece4, .2f), ["yellow"] = (0xf0c864, .2f), ["median"] = (0x535c5b, .15f) };
        foreach (var kv in lists)
        {
            var mesh = new Mesh { name = "expressway-" + kv.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(kv.Value.v); mesh.SetTriangles(kv.Value.t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(mesh.name); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(colors[kv.Key].hex, colors[kv.Key].gloss);
            mr.shadowCastingMode = kv.Key == "concrete" ? UnityEngine.Rendering.ShadowCastingMode.TwoSided : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (kv.Key == "asphalt" || kv.Key == "concrete") go.AddComponent<MeshCollider>().sharedMesh = mesh;   // walkable decks and walls
        }
        lists.Clear();
    }

    static Material Mat(int hex, float gloss)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = GameState.Hex(hex); m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0);
        return m;
    }

    // piers, cross beams, sign posts: unit boxes (game position, scale, rotation.y)
    void BuildBoxes(float[] b)
    {
        if (b == null) return;
        var mat = Mat(0x85918f, .08f);
        var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cube = prim.GetComponent<MeshFilter>().sharedMesh; Destroy(prim);
        for (int i = 0; i + 6 < b.Length; i += 7)
        {
            var go = new GameObject("pier"); go.transform.SetParent(transform, false);
            go.transform.position = U(b[i], b[i + 1], b[i + 2]);
            go.transform.rotation = Quaternion.Euler(0, -b[i + 6] * Mathf.Rad2Deg, 0);   // mirrored X turns the game's rotation.y around
            go.transform.localScale = new Vector3(b[i + 3], b[i + 4], b[i + 5]);
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            go.AddComponent<BoxCollider>();
            // tall square piers block cars like the browser's addCol boxes
            if (Mathf.Abs(b[i + 3] - 1.9f) < .01f && Mathf.Abs(b[i + 5] - 1.9f) < .01f)
                WorldColliders.Add(new WorldColliders.Box { x0 = b[i] - .95f, z0 = b[i + 2] - .95f, x1 = b[i] + .95f, z1 = b[i + 2] + .95f, h = b[i + 4] });
        }
    }
}
