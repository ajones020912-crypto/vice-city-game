using System;
using UnityEngine;

// Blood: sprays of droplets on hits (along the bullet, bigger for headshots), splatter decals on the ground and on
// walls behind the victim, smears on the road after a car hit and a wet pool that spreads under every body.
// Decals are lit quads (ViceCity/Decal) drawn from a fixed pool, oldest recycled first, fading out after a while.
// Game coordinates in (like FX): Unity x = -game x.
public class Gore : MonoBehaviour
{
    const int N = 260;
    const float LIFE = 120f, FADE = 6f;
    static Gore inst;

    struct Decal { public Vector3 pos, normal; public float size, stretch, spin, age, grow, delay, alpha; public int variant; public bool live; public Func<Vector3> follow; }
    readonly Decal[] decals = new Decal[N];
    int next;
    Mesh quad; Material mat; MaterialPropertyBlock mpb;
    static readonly Color DROP = new Color(.42f, .02f, .02f), DROP2 = new Color(.22f, .0f, .0f), MIST = new Color(.55f, .06f, .05f);

    static Gore I
    {
        get
        {
            if (inst == null) inst = new GameObject("Gore").AddComponent<Gore>();
            return inst;
        }
    }

    void Awake()
    {
        inst = this;
        quad = new Mesh { name = "GoreQuad" };
        quad.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        quad.tangents = new[] { new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1) };
        quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        quad.bounds = new Bounds(Vector3.zero, Vector3.one);
        var sh = Shader.Find("ViceCity/Decal");
        mat = new Material(sh != null ? sh : Shader.Find("Standard")) { mainTexture = MakeAtlas(), name = "Blood" };
        mat.SetColor("_Color", Color.white);
        mpb = new MaterialPropertyBlock();
    }

    // ---- blood texture atlas: 0 splat, 1 spray streaks, 2 pool, 3 droplets (2x2, 256 px each)
    static float Hash(float x, float y) { float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return h - Mathf.Floor(h); }
    static float Noise(float x, float y)
    {
        float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    static float Fbm(float x, float y) => Noise(x, y) * .55f + Noise(x * 2.1f, y * 2.1f) * .3f + Noise(x * 4.3f, y * 4.3f) * .15f;

    static Texture2D MakeAtlas()
    {
        const int S = 256, A = 512;
        var px = new Color32[A * A];
        var rnd = new System.Random(7);
        for (int v = 0; v < 4; v++)
        {
            int ox = (v % 2) * S, oy = (v / 2) * S;
            // droplets: (x, y, r) in 0..1 tile space
            var drops = new System.Collections.Generic.List<Vector3>();
            int nd = v == 2 ? 6 : v == 3 ? 40 : 26;
            for (int i = 0; i < nd; i++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2, dist = v == 1 ? .1f + (float)rnd.NextDouble() * .38f : v == 3 ? (float)rnd.NextDouble() * .4f : .28f + (float)rnd.NextDouble() * .18f;
                if (v == 1) ang = Mathf.PI / 2 + ((float)rnd.NextDouble() - .5f) * .5f;          // streaks fan out along +y
                float r = (v == 3 ? .008f : .006f) + (float)rnd.NextDouble() * (v == 2 ? .03f : .022f);
                drops.Add(new Vector3(.5f + Mathf.Cos(ang) * dist, (v == 1 ? .25f : .5f) + Mathf.Sin(ang) * dist, r));
            }
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + .5f) / S, w = (y + .5f) / S, du = u - .5f, dw = w - .5f;
                    float a = 0;
                    if (v == 0 || v == 2)
                    {
                        float ang = Mathf.Atan2(dw, du), rad = Mathf.Sqrt(du * du + dw * dw);
                        float edge = (v == 2 ? .36f : .27f) * (.72f + .5f * Fbm(Mathf.Cos(ang) * 2.2f + v * 9, Mathf.Sin(ang) * 2.2f + v * 5));
                        a = Mathf.Clamp01((edge - rad) * 70f);
                    }
                    else if (v == 1)
                    {
                        float dx = u - .5f, dy = w - .25f;                                       // a teardrop spray: wide near the source
                        float half = .05f + .16f * Mathf.Clamp01(dy * 1.6f) * (.6f + .6f * Fbm(u * 9, w * 3));
                        a = dy > -.05f && dy < .62f ? Mathf.Clamp01((half - Mathf.Abs(dx)) * 60f) * Mathf.Clamp01((.62f - dy) * 6f) : 0;
                        a *= Mathf.Clamp01(Fbm(u * 14, w * 5) * 2.2f - .35f);
                    }
                    foreach (var d in drops)
                    {
                        float dd = Mathf.Sqrt((u - d.x) * (u - d.x) + (w - d.y) * (w - d.y));
                        a = Mathf.Max(a, Mathf.Clamp01((d.z - dd) * 600f));
                    }
                    if (v == 3 && a == 0) a = 0;
                    // darker, thicker in the middle; a little texture
                    float n = Fbm(u * 18 + v, w * 18);
                    float depth = Mathf.Clamp01(a * (.65f + .35f * n));
                    var c = Color.Lerp(new Color(.36f, .015f, .015f), new Color(.16f, .0f, .005f), depth * (v == 2 ? .9f : .6f));
                    px[(oy + y) * A + ox + x] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(a * (.82f + .18f * n)) * 255));
                }
        }
        var t = new Texture2D(A, A, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "BloodAtlas" };
        t.SetPixels32(px); t.Apply(true, true);
        return t;
    }

    static float R => UnityEngine.Random.value;
    static Vector3 U(Vector3 g) => new Vector3(-g.x, g.y, g.z);
    static float Ground(float x, float z, float fallback) => CarSim.Surface != null ? CarSim.Surface(x, z) : fallback;

    void Add(Vector3 gamePos, Vector3 gameNormal, float size, int variant, float stretch = 1, float spin = -1, float grow = 0, float delay = 0, Func<Vector3> follow = null)
    {
        int i = next; next = (next + 1) % N;
        decals[i] = new Decal { pos = U(gamePos), normal = U(gameNormal).normalized, size = size, variant = variant, stretch = stretch, spin = spin < 0 ? R * 360 : spin,
            age = 0, grow = grow, delay = delay, alpha = .9f + R * .1f, live = true, follow = follow };
    }

    // ---- public effects
    // a bullet hit at hp (game space) travelling along dir
    public static void Shot(Vector3 hp, Vector3 dir, bool head, float amount = 1)
    {
        var g = I; dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        int drops = Mathf.RoundToInt((head ? 60 : 34) * amount);
        for (int i = 0; i < drops; i++)
        {
            float sp = 2 + R * 5;
            var v = dir * sp + new Vector3(R - .5f, R * .9f, R - .5f) * 2.6f;
            FX.Emit(hp.x, hp.y, hp.z, v.x, v.y, v.z, .45f + R * .5f, .05f + R * .06f, .03f, DROP, DROP2, 9.8f, 1);
        }
        for (int i = 0; i < (head ? 9 : 6); i++)
            FX.Emit(hp.x, hp.y, hp.z, dir.x * 1.5f + (R - .5f), .4f + R * .6f, dir.z * 1.5f + (R - .5f), .35f + R * .25f, .18f, head ? .7f : .45f, MIST, DROP2, 0, .55f);
        // exit spatter: on a wall right behind, otherwise on the ground a little further along
        var flat = new Vector3(dir.x, 0, dir.z); if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward; flat.Normalize();
        var hit = Combat.CastRay(hp + dir * .35f, dir, 3.2f, true);
        if (hit.kind == "world")
        {
            var wp = hp + dir * (.35f + hit.t);
            var n = Mathf.Abs(flat.x) > Mathf.Abs(flat.z) ? new Vector3(-Mathf.Sign(flat.x), 0, 0) : new Vector3(0, 0, -Mathf.Sign(flat.z));
            g.Add(wp + n * .02f, n, (head ? 1.1f : .75f) + R * .35f, R < .5f ? 1 : 0, 1, 180 + (R - .5f) * 50);
        }
        if (head || R < .35f) Chunks(hp, dir, head ? 5 : 3, 4.5f);
        float far = .6f + R * 1.6f, gx = hp.x + flat.x * far, gz = hp.z + flat.z * far;
        g.Add(new Vector3(gx, Ground(gx, gz, hp.y - 1.3f) + .02f, gz), Vector3.up, (head ? .9f : .6f) + R * .4f, R < .6f ? 1 : 3, 1, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg * -1);
        if (R < .6f) { float dx = hp.x + (R - .5f) * .6f, dz = hp.z + (R - .5f) * .6f; g.Add(new Vector3(dx, Ground(dx, dz, hp.y - 1.3f) + .021f, dz), Vector3.up, .35f + R * .3f, 3); }
    }

    // heavy pieces: bigger, slower bits that arc out and drop
    public static void Chunks(Vector3 at, Vector3 dir, int n, float force)
    {
        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        for (int i = 0; i < n; i++)
        {
            var v = dir * (force * (.3f + R)) + new Vector3((R - .5f) * 3, 2.5f + R * 4, (R - .5f) * 3);
            FX.Emit(at.x, at.y, at.z, v.x, v.y, v.z, 1.1f + R * .8f, .22f + R * .16f, .18f, DROP2, DROP, 9.8f, 1);
        }
    }

    // a punch: a few drops
    public static void Punch(Vector3 at, Vector3 dir)
    {
        for (int i = 0; i < 16; i++) { var v = dir.normalized * (1 + R * 3) + new Vector3(R - .5f, R, R - .5f); FX.Emit(at.x, at.y, at.z, v.x, v.y, v.z, .4f, .05f, .03f, DROP, DROP2, 9.8f, 1); }
        if (R < .8f) { float x = at.x + dir.x * .7f, z = at.z + dir.z * .7f; I.Add(new Vector3(x, Ground(x, z, at.y - 1.5f) + .02f, z), Vector3.up, .3f + R * .2f, 3); }
    }

    // a person hit by a car moving along vel: a burst and a smear on the road in the direction of travel
    public static void RunOver(Vector3 at, Vector3 vel)
    {
        var g = I; float sp = vel.magnitude; var d = sp > .1f ? vel / sp : Vector3.forward;
        Chunks(at + Vector3.up, d, 6, 6f);
        for (int i = 0; i < 80; i++) { var v = d * (sp * (.3f + R * .5f)) + new Vector3(R - .5f, R * 1.4f, R - .5f) * 4; FX.Emit(at.x, at.y + 1, at.z, v.x, v.y, v.z, .6f + R * .5f, .06f + R * .07f, .03f, DROP, DROP2, 9.8f, 1); }
        for (int i = 0; i < 4; i++) FX.Emit(at.x, at.y + 1, at.z, d.x * 2 + R - .5f, 1 + R, d.z * 2 + R - .5f, .4f, .25f, .9f, MIST, DROP2, 0, .5f);
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        for (int k = 0; k < 4; k++)
        {
            float o = 1.2f + k * 2.2f + R, x = at.x + d.x * o, z = at.z + d.z * o;
            g.Add(new Vector3(x, Ground(x, z, at.y) + .02f, z), Vector3.up, 1.1f + R * .5f, k == 0 ? 0 : 1, 1.9f, -yaw + (R - .5f) * 20);
        }
    }

    // a slowly spreading pool under a body (follow: the body's game-space feet position, read when it starts)
    public static void Pool(Func<Vector3> where, float size = 1)
    {
        I.Add(where(), Vector3.up, (2.3f + R * .9f) * size, 2, 1, -1, 9f, 1.1f, where);
    }

    // ---- drawing
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        var tiles = new[] { new Vector4(.5f, .5f, 0, 0), new Vector4(.5f, .5f, .5f, 0), new Vector4(.5f, .5f, 0, .5f), new Vector4(.5f, .5f, .5f, .5f) };
        for (int i = 0; i < N; i++)
        {
            ref var d = ref decals[i];
            if (!d.live) continue;
            if (d.delay > 0)
            {
                d.delay -= dt;
                if (d.delay <= 0 && d.follow != null)
                {
                    try { var p = d.follow(); float gy = Ground(p.x, p.z, p.y); d.pos = U(new Vector3(p.x, Mathf.Max(gy, p.y - .3f) + .025f, p.z)); } catch { }
                    d.follow = null;
                }
                continue;
            }
            d.age += dt;
            if (d.age > LIFE + FADE) { d.live = false; continue; }
            float k = d.grow > 0 ? 1 - Mathf.Pow(1 - Mathf.Clamp01(d.age / d.grow), 2.2f) : 1;
            float s = d.size * Mathf.Max(.04f, k);
            float a = d.alpha * Mathf.Clamp01((LIFE + FADE - d.age) / FADE) * (d.grow > 0 ? Mathf.Clamp01(d.age * 3) : 1);
            var rot = Quaternion.FromToRotation(Vector3.up, d.normal) * Quaternion.Euler(0, d.spin, 0);
            var m = Matrix4x4.TRS(d.pos, rot, new Vector3(s, 1, s * d.stretch));
            mpb.SetVector("_MainTex_ST", tiles[d.variant]);
            mpb.SetColor("_Color", new Color(1, 1, 1, a));
            mpb.SetFloat("_Gloss", d.variant == 2 ? .9f : .7f);
            Graphics.DrawMesh(quad, m, mat, 0, null, 0, mpb, false, true);
        }
    }
}
