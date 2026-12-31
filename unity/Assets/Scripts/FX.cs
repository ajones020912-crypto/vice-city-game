using UnityEngine;

// The browser game's particle system (index.html "PARTICLES": emit / updateParticles / explosion) and gun tracers.
// particles that move, fall or rise, grow from s0 to s1 and fade from colour c0 to c1, drawn in one mesh. As in the
// browser (PARTICLES_V2) the colours and gravity pick one of five looks: 0 ragged smoke / dust puffs, 1 bouncing spark
// streaks, 2 glowing fire, 3 stretched water and glass drops, 4 solid chips. Tracers are thin solid quads that last 0.06 s. Game coordinates in, Unity x = -game x.
public class FX : MonoBehaviour
{
    const int PN = 1600, TN = 10;
    static FX inst;
    static readonly float[] px = new float[PN], py = new float[PN], pz = new float[PN], vx = new float[PN], vy = new float[PN], vz = new float[PN],
        life = new float[PN], max = new float[PN], s0 = new float[PN], s1 = new float[PN], g = new float[PN], a = new float[PN], seed = new float[PN], floor = new float[PN];
    static readonly int[] kind = new int[PN];
    static float floorX = 1e9f, floorZ = 1e9f, floorY = -1e9f;
    static readonly Color[] c0 = new Color[PN], c1 = new Color[PN];
    static int n;
    static readonly Vector3[] ta = new Vector3[TN], tb = new Vector3[TN]; static readonly float[] tt = new float[TN]; static int ti;

    public static readonly Color SMK = new Color(.35f, .35f, .37f), SMK2 = new Color(.12f, .12f, .13f), FIRE = new Color(1, .75f, .2f), FIRE2 = new Color(.9f, .15f, .05f),
        SPK = new Color(1, .9f, .5f), DUST = new Color(.75f, .7f, .6f), BLOOD = new Color(.9f, .3f, .3f), BLOOD2 = new Color(.5f, .1f, .1f);

    Mesh mesh; Material mat;
    Vector3[] verts; Color[] cols; Vector2[] uvs; Vector3[] looks; int[] tris;

    void Awake()
    {
        inst = this;
        int q = PN + TN;
        verts = new Vector3[q * 4]; cols = new Color[q * 4]; uvs = new Vector2[q * 4]; looks = new Vector3[q * 4]; tris = new int[q * 6];
        for (int i = 0; i < q; i++)
        {
            int v = i * 4; tris[i * 6] = v; tris[i * 6 + 1] = v + 1; tris[i * 6 + 2] = v + 2; tris[i * 6 + 3] = v; tris[i * 6 + 4] = v + 2; tris[i * 6 + 5] = v + 3;
            bool solid = i >= PN;
            uvs[v] = solid ? new Vector2(-1, 0) : new Vector2(0, 0); uvs[v + 1] = solid ? new Vector2(-1, 0) : new Vector2(1, 0);
            uvs[v + 2] = solid ? new Vector2(-1, 0) : new Vector2(1, 1); uvs[v + 3] = solid ? new Vector2(-1, 0) : new Vector2(0, 1);
        }
        mesh = new Mesh { name = "FX" }; mesh.MarkDynamic();
        mesh.vertices = verts; mesh.colors = cols; mesh.uv = uvs; mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        var sh = Shader.Find("ViceCity/FX");
        mat = new Material(sh != null ? sh : Shader.Find("Standard"));
    }

    public static void Emit(float x, float y, float z, float evx, float evy, float evz, float elife, float es0, float es1, Color ec0, Color ec1, float grav = 0, float alpha = 1)
    {
        int i = n; n = (n + 1) % PN;
        seed[i] = Random.value;
        bool white = ec0.r > .8f && ec0.g > .8f && ec0.b > .8f;
        kind[i] = ec0 == ec1 && grav >= 5 ? 4 : grav > 1.5f && white ? 3 : ec0.r > .95f && ec0.g > .8f && ec0.b < .65f ? 1 : ec0.r > .9f && ec0.g > .6f && ec0.b < .4f ? 2 : grav >= 5 ? 4 : 0;
        floor[i] = -1e9f;
        if (kind[i] == 1 || kind[i] == 4)   // sparks and chips bounce; one ground probe serves a whole burst
        {
            if (Mathf.Abs(x - floorX) + Mathf.Abs(z - floorZ) > 3 || y < floorY || y > floorY + 6)
            {
                floorX = x; floorZ = z;
                floorY = Physics.Raycast(new Vector3(-x, y + .3f, z), Vector3.down, out var hit, 6, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : -1e9f;
            }
            floor[i] = floorY + .03f;
        }
        px[i] = x; py[i] = y; pz[i] = z; vx[i] = evx; vy[i] = evy; vz[i] = evz; life[i] = max[i] = elife; s0[i] = es0; s1[i] = es1; g[i] = grav; a[i] = alpha; c0[i] = ec0; c1[i] = ec1;
    }

    public static void Tracer(Vector3 from, Vector3 to) { int i = ti++ % TN; ta[i] = from; tb[i] = to; tt[i] = .06f; }

    static float R => Random.value;
    public static void Explosion(float x, float y, float z, float power = 1)
    {
        for (int i = 0; i < 40 * power; i++)
        {
            float ang = R * Mathf.PI * 2, u = R * 2 - 1, s = Mathf.Sqrt(1 - u * u), sp = 4 + R * 8 * power;
            Emit(x, y + 1, z, Mathf.Cos(ang) * s * sp, u * sp * .8f + 3, Mathf.Sin(ang) * s * sp, .7f + R * .7f, 1.5f, 3.5f * power, FIRE, FIRE2, -2, .9f);
        }
        for (int i = 0; i < 30; i++) Emit(x + R * 2 - 1, y + 1, z + R * 2 - 1, R * 4 - 2, 3 + R * 5, R * 4 - 2, 2 + R * 2, 2, 6, SMK, SMK2, -1.5f, .7f);
        for (int i = 0; i < 16; i++) Emit(x, y + 1, z, R * 16 - 8, 6 + R * 8, R * 16 - 8, 1 + R, .25f, .1f, SPK, FIRE2, 12, 1);
        if (inst) inst.Flash(x, y + 1.5f, z);
    }

    // a short burst of orange light with each explosion
    Light boom; float boomT;
    void Flash(float x, float y, float z)
    {
        if (!boom) { boom = new GameObject("ExplosionLight").AddComponent<Light>(); boom.type = LightType.Point; boom.color = new Color(1, .6f, .25f); boom.range = 30; boom.shadows = LightShadows.None; boom.transform.SetParent(transform, false); }
        boom.transform.position = new Vector3(-x, y, z); boomT = .6f; boom.enabled = true;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (boom) { boomT -= dt; boom.enabled = boomT > 0; boom.intensity = Mathf.Max(0, boomT) * 14; }
        var cam = Camera.main; if (cam == null) return;
        Vector3 right = cam.transform.right, up = cam.transform.up, cp = cam.transform.position;
        for (int i = 0; i < PN; i++)
        {
            int v = i * 4;
            if (life[i] <= 0) { verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero; continue; }
            life[i] -= dt; float k = 1 - life[i] / max[i];
            px[i] += vx[i] * dt; py[i] += vy[i] * dt; pz[i] += vz[i] * dt; vy[i] -= g[i] * dt; vx[i] *= 1 - .8f * dt; vz[i] *= 1 - .8f * dt;
            if (py[i] < floor[i] && vy[i] < 0) { py[i] = floor[i]; vy[i] *= -.38f; vx[i] *= .65f; vz[i] *= .65f; }
            k = Mathf.Min(1, k); int kd = kind[i];
            float grow = kd == 0 ? 1 - (1 - k) * (1 - k) : k;
            float size = Mathf.Lerp(s0[i], s1[i], grow) * .5f * (kd == 0 ? 1.25f : kd == 2 ? 1.2f : 1);
            float al = a[i] * (kd == 1 || kd == 4 ? Mathf.Min(1, (1 - k) * 2.5f) : (1 - k) * Mathf.Min(1, k * 8 + .2f));
            if (life[i] <= 0) al = 0;
            var c = Color.Lerp(c0[i], c1[i], k); c.a = al;
            Vector3 p = new Vector3(-px[i], py[i], pz[i]), rr = right * size, uu = up * size;
            if (kd == 1 || kd == 3)   // stretched along the motion seen by the camera
            {
                var vel = new Vector3(-vx[i], vy[i], vz[i]) * (kd == 1 ? .045f : .025f);
                var view = (p - cp).normalized;
                var flat = vel - view * Vector3.Dot(vel, view);
                float len = Mathf.Min(flat.magnitude, 1.5f);
                if (len > .001f) { var dir = flat.normalized; rr = dir * (size + len * .5f); uu = Vector3.Cross(view, dir) * size; p -= dir * (len * .5f); }
            }
            else if (kd == 0 || kd == 2 || kd == 4)
            {
                float ang = seed[i] * 6.28f + k * (kd == 4 ? 14 : (seed[i] - .5f) * 3);
                if (kd != 2) { var r0 = rr; rr = r0 * Mathf.Cos(ang) + uu * Mathf.Sin(ang); uu = uu * Mathf.Cos(ang) - r0 * Mathf.Sin(ang); }
                if (kd == 4) uu *= .6f + seed[i] * .4f;
            }
            verts[v] = p - rr - uu; verts[v + 1] = p + rr - uu; verts[v + 2] = p + rr + uu; verts[v + 3] = p - rr + uu;
            cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = c;
            looks[v] = looks[v + 1] = looks[v + 2] = looks[v + 3] = new Vector3(kd, seed[i], k);
        }
        for (int j = 0; j < TN; j++)
        {
            int v = (PN + j) * 4;
            if (tt[j] <= 0) { verts[v] = verts[v + 1] = verts[v + 2] = verts[v + 3] = Vector3.zero; continue; }
            tt[j] -= dt;
            Vector3 A = new Vector3(-ta[j].x, ta[j].y, ta[j].z), B = new Vector3(-tb[j].x, tb[j].y, tb[j].z);
            Vector3 side = Vector3.Cross(B - A, (A + B) * .5f - cp).normalized * .025f;
            verts[v] = A - side; verts[v + 1] = A + side; verts[v + 2] = B + side; verts[v + 3] = B - side;
            var c = new Color(1, .914f, .627f, .9f); cols[v] = cols[v + 1] = cols[v + 2] = cols[v + 3] = c;
        }
        mesh.vertices = verts; mesh.colors = cols; mesh.SetUVs(1, looks);
        Graphics.DrawMesh(mesh, Matrix4x4.identity, mat, 0);
    }
}
