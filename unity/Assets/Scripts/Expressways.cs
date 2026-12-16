using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// The elevated city expressways (port of js/city-expressways.js): decks, ramps, parapets and railings, piers and the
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
            // the ramp barriers follow the ground clearance, so wait (briefly) for the terrain
            for (int k = 0; CarSim.Surface == null && k < 600; k++) yield return null;
            Index();
            BuildBoxes(d.boxes);   // piers join the concrete mesh
            BuildMeshes();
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

    // where a deck side gets its barrier (and the rail collision): the main roads clear their 21 m end runs; the
    // ramps keep it right from the diverge until the deck is down near the ground, like the main overpass
    static bool Railed(R road, float s, float clear) =>
        road.ramp ? clear > 1.1f || (s > 21 && s < road.length - 21) : s > 21 && s < road.length - 21;

    // guard rails: push a car (or walker) back onto the deck it was on
    public static bool Edge(CarSim o, float oldX, float oldZ, float radius)
    {
        var e = Instance; if (e == null || !e.Ready) return false;
        if (!e.Find(oldX, oldZ, o.y + .7f, out var old) || Mathf.Abs(old.y - o.y) > 1.8f) return false;
        if (!e.Find(o.x, o.z, o.y + .85f, out var hit, radius + .7f) || Mathf.Abs(hit.y - old.y) > 1.8f) return false;
        var s = hit.seg;
        float over = Mathf.Abs(hit.side) - s.hw + radius + .25f; if (over <= 0) return false;
        float sAt = s.a.s + hit.t * s.span;
        if (!Railed(s.route, sAt, hit.y - (CarSim.Surface != null ? CarSim.Surface(o.x, o.z) : 0))) return false;
        if (e.Find(o.x, o.z, hit.y + .75f, out var other, 0, s.route) && other.y >= hit.y - .8f) return false;
        float sg = Mathf.Sign(hit.side), nx = -s.dz / s.span * sg, nz = s.dx / s.span * sg;
        o.x -= nx * over; o.z -= nz * over;
        float v = o.vx * nx + o.vz * nz;
        if (v > 0) { o.vx -= nx * v * 1.12f; o.vz -= nz * v * 1.12f; o.hit = Mathf.Max(o.hit, v); }
        return true;
    }

    // ---- meshes (OVERPASS_LOOK_V2, same pieces as the browser): asphalt deck and lane marks, a deep concrete deck
    // edge over longitudinal girders, a low concrete parapet with a two-rail metal railing, and T-shaped hammerhead
    // piers on chamfered columns. Every face is double-sided with its own vertices (flat shading, no culling holes).
    class Lists { public List<Vector3> v = new List<Vector3>(); public List<int> t = new List<int>(); }
    readonly Dictionary<string, Lists> lists = new Dictionary<string, Lists>();

    static Vector3 U(float x, float y, float z) => new Vector3(-x, y, z);
    static Vector3 Off(P p, float d, float raise = 0) => U(p.x + p.nx * d, p.y + raise, p.z + p.nz * d);

    void Tri(string style, Vector3 a, Vector3 b, Vector3 c)
    {
        if (!lists.TryGetValue(style, out var L)) lists[style] = L = new Lists();
        int i = L.v.Count;
        L.v.Add(a); L.v.Add(b); L.v.Add(c); L.v.Add(a); L.v.Add(c); L.v.Add(b);
        L.t.AddRange(new[] { i, i + 1, i + 2, i + 3, i + 4, i + 5 });
    }
    void Quad(string style, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(style, a, b, c); Tri(style, a, c, d); }
    void Wall(string style, P a, P b, float d0, float h0, float d1, float h1) =>
        Quad(style, Off(a, d0, h0), Off(b, d0, h0), Off(b, d1, h1), Off(a, d1, h1));
    void Strip(string style, P a, P b, float lo, float hi, float raise = 0) => Wall(style, a, b, lo, raise, hi, raise);
    // a cross-section polyline (d across, h up: pairs) swept from a to b
    void Sweep(string style, P a, P b, params float[] prof)
    {
        for (int i = 2; i + 1 < prof.Length; i += 2) Wall(style, a, b, prof[i - 2], prof[i - 1], prof[i], prof[i + 1]);
    }
    void Tube(string style, P a, P b, float d, float h, float r) =>
        Sweep(style, a, b, d - r, h - r, d + r, h - r, d + r, h + r, d - r, h + r, d - r, h - r);

    // a convex cross-section (u across, y: pairs, absolute heights) extruded half each way along the road at p
    void Prism(string style, P p, float[] poly, float half)
    {
        float tx = p.nz, tz = -p.nx; int n = poly.Length / 2;
        Vector3 Pt(int k, float w) => U(p.x + p.nx * poly[2 * k] + tx * w, poly[2 * k + 1], p.z + p.nz * poly[2 * k] + tz * w);
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; Quad(style, Pt(i, -half), Pt(j, -half), Pt(j, half), Pt(i, half)); }
        foreach (var w in new[] { -half, half }) for (int i = 1; i < n - 1; i++) Tri(style, Pt(0, w), Pt(i, w), Pt(i + 1, w));
    }
    // vertical prism through a ring of (across, along) offsets, oriented to the road at p
    void Ring(string style, float x, float z, float y0, float y1, P p, float[] ring)
    {
        int n = ring.Length / 2; float tx = p.nz, tz = -p.nx;
        Vector3 Pt(int k, float y) => U(x + p.nx * ring[2 * k] + tx * ring[2 * k + 1], y, z + p.nz * ring[2 * k] + tz * ring[2 * k + 1]);
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; Quad(style, Pt(i, y0), Pt(j, y0), Pt(j, y1), Pt(i, y1)); }
        for (int i = 1; i < n - 1; i++) Tri(style, Pt(0, y1), Pt(i, y1), Pt(i + 1, y1));
    }
    static float[] Octagon(float r) { float c = r * .72f; return new[] { r, -c, r, c, c, r, -c, r, -r, c, -r, -c, -c, -r, c, -r }; }
    static float GirderDepth(R road) => road.ramp ? 2.0f : 2.3f;

    void BuildDecks()
    {
        foreach (var road in routes)
        {
            float hw = road.width / 2, gd = GirderDepth(road); var ps = road.p;
            int gn = Mathf.Max(2, Mathf.RoundToInt((road.width - 4) / 5) + 1); float span = hw - 2.2f;
            for (int i = 1; i < ps.Length; i++)
            {
                P a = ps[i - 1], b = ps[i];
                Strip("asphalt", a, b, -hw, hw);
                Strip("concrete", a, b, -(hw - 1.6f), hw - 1.6f, -1.2f);
                for (int g = 0; g < gn; g++) { float c = -span + 2 * span * g / (gn - 1); Sweep("concrete", a, b, c - .55f, -1.2f, c - .55f, -gd, c + .55f, -gd, c + .55f, -1.2f); }
                for (int side = -1; side <= 1; side += 2)
                {
                    float S(float v) => side * v;
                    float s = (a.s + b.s) / 2, x = (a.x + b.x) / 2 + a.nx * side * hw, z = (a.z + b.z) / 2 + a.nz * side * hw, y = (a.y + b.y) / 2;
                    bool join = Find(x, z, y + .75f, out var j, .4f, road);
                    bool rail = Railed(road, s, y - (CarSim.Surface != null ? CarSim.Surface(x, z) : 0)) && (!join || j.y < y - .8f);
                    float top = rail ? .66f : 0;
                    // deck edge: overhang soffit, drip lip and the tall smooth fascia
                    Sweep("concrete", a, b, S(hw - 1.6f), -1.2f, S(hw - .05f), -.98f, S(hw + .08f), -.98f, S(hw + .08f), top);
                    Strip("white", a, b, Mathf.Min(S(hw - .62f), S(hw - .46f)), Mathf.Max(S(hw - .62f), S(hw - .46f)), .017f);
                    if (rail)
                    {
                        Sweep("parapet", a, b, S(hw + .08f), .66f, S(hw - .12f), .66f, S(hw - .17f), .34f, S(hw - .30f), .12f, S(hw - .36f), 0);
                        Tube("metal", a, b, S(hw - .03f), 1.06f, .045f); Tube("metal", a, b, S(hw - .03f), 1.40f, .055f);
                        if (Mathf.FloorToInt(a.s / 2.4f) != Mathf.FloorToInt(b.s / 2.4f))
                        {
                            float t = (Mathf.Ceil(a.s / 2.4f) * 2.4f - a.s) / Mathf.Max(b.s - a.s, 1e-3f), d = S(hw - .03f);
                            float px = Mathf.Lerp(a.x, b.x, t) + a.nx * d, pz = Mathf.Lerp(a.z, b.z, t) + a.nz * d, py = Mathf.Lerp(a.y, b.y, t);
                            Ring("metal", px, pz, py + .66f, py + 1.46f, a, new[] { .045f, -.065f, .045f, .065f, -.045f, .065f, -.045f, -.065f });
                        }
                    }
                }
                if (!road.ramp)
                {
                    Strip("median", a, b, -.38f, .38f, .022f);
                    float avail = hw - 1.05f; int lanes = Mathf.Max(1, Mathf.RoundToInt(avail / 3.6f));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float l = side * .73f; Strip("yellow", a, b, l - .075f, l + .075f, .025f);
                        if (Mathf.FloorToInt((a.s + b.s) * .5f / 4) % 3 == 0)
                            for (int k = 1; k < lanes; k++) { float dd = side * (1.05f + avail * k / lanes); Strip("white", a, b, dd - .08f, dd + .08f, .022f); }
                    }
                }
            }
        }
    }

    void BuildMeshes()
    {
        BuildDecks();
        var looks = new Dictionary<string, (int hex, float gloss, float metal)> { ["asphalt"] = (0x2f3438, .1f, 0), ["concrete"] = (0x8f9495, .08f, 0),
            ["parapet"] = (0x9ea2a1, .1f, 0), ["metal"] = (0x9aa2a6, .55f, .5f), ["white"] = (0xe9ece4, .3f, 0), ["yellow"] = (0xf0c864, .3f, 0), ["median"] = (0x6d7271, .1f, 0) };
        // faint procedural grain (texture, metres per tile) so the big flat faces don't read as plastic
        var maps = new Dictionary<string, (Texture2D tex, float k)> { ["asphalt"] = (Grain(7, 200, 46, 14), 1 / 5f),
            ["concrete"] = (Grain(11, 215, 24, 30), 1 / 9f), ["parapet"] = (Grain(13, 222, 22, 18), 1 / 6f) };
        foreach (var kv in lists)
        {
            var L = kv.Value;
            var mesh = new Mesh { name = "expressway-" + kv.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(L.v); mesh.SetTriangles(L.t, 0);
            if (maps.TryGetValue(kv.Key, out var map))
            {
                // box-projected UVs, picked per triangle from its normal
                var uv = new Vector2[L.v.Count];
                for (int i = 0; i + 2 < L.v.Count; i += 3)
                {
                    var n = Vector3.Cross(L.v[i + 1] - L.v[i], L.v[i + 2] - L.v[i]);
                    float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                    for (int j = 0; j < 3; j++)
                    {
                        var q = L.v[i + j] * map.k;
                        uv[i + j] = ay >= ax && ay >= az ? new Vector2(q.x, q.z) : ax >= az ? new Vector2(q.z, q.y) : new Vector2(q.x, q.y);
                    }
                }
                mesh.uv = uv;
            }
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(mesh.name); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (!looks.TryGetValue(kv.Key, out var look)) look = (0x8d9896, .1f, 0f);
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(look.hex, look.gloss, look.metal, map.tex);
            bool solid = kv.Key == "concrete" || kv.Key == "parapet" || kv.Key == "metal";
            mr.shadowCastingMode = solid ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (kv.Key == "asphalt" || kv.Key == "concrete" || kv.Key == "parapet") go.AddComponent<MeshCollider>().sharedMesh = mesh;   // walkable decks, walls, piers
        }
        lists.Clear();
    }

    static Texture2D Grain(int seed, float baseV, float spread, float blot)
    {
        const int N = 256; var px = new Color32[N * N];
        long r = seed; float Rnd() { r = r * 16807 % 2147483647; return r / 2147483647f; }
        var low = new float[64]; for (int i = 0; i < 64; i++) low[i] = Rnd();
        float Lw(int i, int j) => low[(i & 7) + (j & 7) * 8];
        float Sm(float t) => t * t * (3 - 2 * t);
        for (int i = 0; i < N * N; i++)
        {
            float x = (i & 255) / 32f, y = (i >> 8) / 32f; int X = Mathf.FloorToInt(x), Y = Mathf.FloorToInt(y); float fx = Sm(x - X), fy = Sm(y - Y);
            float l = Mathf.Lerp(Mathf.Lerp(Lw(X, Y), Lw(X + 1, Y), fx), Mathf.Lerp(Lw(X, Y + 1), Lw(X + 1, Y + 1), fx), fy);
            byte v = (byte)Mathf.Clamp(baseV + (Rnd() - .5f) * spread + (l - .5f) * blot, 0, 255);
            px[i] = new Color32(v, v, v, 255);
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        tex.SetPixels32(px); tex.Apply(true);
        return tex;
    }

    static Material Mat(int hex, float gloss, float metal = 0, Texture tex = null)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = GameState.Hex(hex); m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", metal);
        if (tex) m.mainTexture = tex;
        return m;
    }

    // The exported boxes (game position, scale, rotation.y) are the browser's piers, outrigger beams and sign gantries.
    // Square 1.9 m piers become hammerhead piers on the nearest deck; the old outrigger beams are dropped (the caps
    // reach out to off-centre columns); sign posts and beams stay boxes.
    void BuildBoxes(float[] b)
    {
        if (b == null) return;
        var mat = Mat(0x9aa2a6, .55f, .5f);
        var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cube = prim.GetComponent<MeshFilter>().sharedMesh; Destroy(prim);
        for (int i = 0; i + 6 < b.Length; i += 7)
        {
            bool pier = Mathf.Abs(b[i + 3] - 1.9f) < .01f && Mathf.Abs(b[i + 5] - 1.9f) < .01f;
            if (pier) { Pier(b[i], b[i + 1] - b[i + 4] / 2, b[i + 2], b[i + 1] + b[i + 4] / 2); continue; }
            if (Mathf.Abs(b[i + 5] - 3.4f) < .01f) continue;   // outrigger beam
            var go = new GameObject("gantry"); go.transform.SetParent(transform, false);
            go.transform.position = U(b[i], b[i + 1], b[i + 2]);
            go.transform.rotation = Quaternion.Euler(0, -b[i + 6] * Mathf.Rad2Deg, 0);   // mirrored X turns the game's rotation.y around
            go.transform.localScale = new Vector3(b[i + 3], b[i + 4], b[i + 5]);
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>();
        }
    }

    // a hammerhead pier under the deck point nearest (x, z) whose height fits the old pier's top
    void Pier(float x, float baseY, float z, float topY)
    {
        R road = null; P p = null; float best = float.MaxValue;
        foreach (var r in routes) foreach (var q in r.p)
        {
            if (Mathf.Abs(q.y - (topY + 1.06f)) > 1.5f) continue;
            float d2 = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z);
            if (d2 < best) { best = d2; road = r; p = q; }
        }
        if (p == null || best > 25 * 25) return;
        float hw = road.width / 2, gd = GirderDepth(road), half = road.ramp ? 1.1f : 1.35f;
        float d = (x - p.x) * p.nx + (z - p.z) * p.nz, capTop = p.y - gd, avail = capTop - baseY;
        if (avail < 2.6f) return;
        float x0 = Mathf.Min(-hw + .9f, d - 1.3f), x1 = Mathf.Max(hw - .9f, d + 1.3f), taper = Mathf.Clamp(avail - .9f - 1.7f, 0, 1.3f), colTop = capTop - .9f - taper;
        Prism("concrete", p, new[] { x0, capTop, x1, capTop, x1, capTop - .9f, d + 1.15f, colTop, d - 1.15f, colTop, x0, capTop - .9f }, half);
        float cx = p.x + p.nx * d, cz = p.z + p.nz * d;
        Ring("concrete", cx, cz, baseY - .5f, colTop + .02f, p, Octagon(1.0f));
        WorldColliders.Add(new WorldColliders.Box { x0 = cx - .95f, z0 = cz - .95f, x1 = cx + .95f, z1 = cz + .95f, h = colTop - baseY });
    }
}
