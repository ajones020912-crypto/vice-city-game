using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

// Traffic for the roads the grid traffic AI can't follow: the two downtown diagonals, the roundabout where they
// meet and the bayfront drive (World/ai/avenues.json, written by tools/unity-export/run-ai.js). Cars enter from an
// avenue end, drive on the right, go anticlockwise round the roundabout and leave by another arm, keep a gap to
// whatever is ahead, and are recycled at the far end. Game coordinates throughout (Unity x = -game x).
public class AvenueTraffic : MonoBehaviour
{
    readonly List<Vector2[]> routes = new List<Vector2[]>();
    readonly List<float> routeSpeed = new List<float>();
    readonly Dictionary<CarController, (int route, int i)> mine = new Dictionary<CarController, (int, int)>();
    Vector2 ring; float ringR;
    bool ready;
    float spawnT;
    const int MaxCars = 9;

    void Start() { StartCoroutine(Load()); }

    System.Collections.IEnumerator Load()
    {
        using (var r = UnityWebRequest.Get(Application.streamingAssetsPath + "/World/ai/avenues.json"))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogWarning("avenues.json missing: no avenue traffic"); yield break; }
            try { Build(r.downloadHandler.text); ready = routes.Count > 0; }
            catch (System.Exception e) { Debug.LogError("avenues.json: " + e.Message); }
        }
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    static float Num(string json, string key)
    {
        var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*(-?[0-9.eE+-]+)");
        return m.Success ? F(m.Groups[1].Value) : 0;
    }
    static List<float[]> Arrays(string json, string key)
    {
        var res = new List<float[]>();
        var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\\[(.*?)\\]\\s*\\]");
        if (!m.Success) return res;
        foreach (Match a in Regex.Matches(m.Groups[1].Value + "]", "\\[([^\\[\\]]*)\\]"))
        {
            var parts = a.Groups[1].Value.Split(',');
            var v = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) v[i] = F(parts[i].Trim());
            res.Add(v);
        }
        return res;
    }

    static Vector2 Right(Vector2 f) => new Vector2(-f.y, f.x);   // right of travel, as RoadNet.LaneLat

    void Build(string json)
    {
        var rm = Regex.Match(json, "\"ring\"\\s*:\\s*\\{([^}]*)\\}");
        string rj = rm.Success ? "{" + rm.Groups[1].Value + "}" : "{}";
        ring = new Vector2(Num(rj, "x"), Num(rj, "z"));
        float rIn = Num(rj, "rIn"), rOut = Num(rj, "rOut"); ringR = (rIn + rOut) / 2f;
        float dhw = Num(json, "dhw"), bhw = Num(json, "bhw");
        var diags = Arrays(json, "diags");
        var blvd = Arrays(json, "blvd");

        // arms: outward direction from the ring and the far end
        var armDir = new List<Vector2>(); var armEnd = new List<Vector2>();
        foreach (var d in diags)
        {
            var a = new Vector2(d[0], d[1]); var b = new Vector2(d[2], d[3]); var u = (b - a).normalized;
            armDir.Add(-u); armEnd.Add(a); armDir.Add(u); armEnd.Add(b);
        }
        float lane = dhw / 2f;
        for (int i = 0; i < armDir.Count; i++)
            for (int j = 0; j < armDir.Count; j++)
            {
                if (i == j) continue;
                var pts = new List<Vector2>();
                // in along arm i
                Vector2 fIn = -armDir[i], inner = ring + armDir[i] * rOut * .92f;
                Line(pts, armEnd[i] + Right(fIn) * lane, inner + Right(fIn) * lane, 6);
                // round the ring, centre on the left (angle decreasing)
                Vector2 fOut = armDir[j], innerOut = ring + armDir[j] * rOut * .92f;
                Vector2 entry = pts[pts.Count - 1], exit = innerOut + Right(fOut) * lane;
                float a0 = Mathf.Atan2(entry.y - ring.y, entry.x - ring.x), a1 = Mathf.Atan2(exit.y - ring.y, exit.x - ring.x);
                float span = Mathf.Repeat(a0 - a1, Mathf.PI * 2); if (span < .3f) span += Mathf.PI * 2;
                int n = Mathf.Max(3, Mathf.CeilToInt(span * ringR / 4f));
                for (int k = 1; k < n; k++) { float a = a0 - span * k / n; pts.Add(ring + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringR); }
                Line(pts, exit, armEnd[j] + Right(fOut) * lane, 6);
                routes.Add(pts.ToArray()); routeSpeed.Add(13);
            }
        if (blvd.Count > 3)
            for (int dir = 0; dir < 2; dir++)
            {
                var src = new List<Vector2>(); foreach (var p in blvd) src.Add(new Vector2(p[0], p[1]));
                if (dir == 1) src.Reverse();
                var pts = new List<Vector2>();
                for (int k = 0; k < src.Count; k++)
                {
                    Vector2 f = (src[Mathf.Min(k + 1, src.Count - 1)] - src[Mathf.Max(k - 1, 0)]).normalized;
                    pts.Add(src[k] + Right(f) * bhw / 2f);
                }
                routes.Add(pts.ToArray()); routeSpeed.Add(15);
            }
    }

    static void Line(List<Vector2> pts, Vector2 a, Vector2 b, float step)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / step));
        for (int k = 0; k <= n; k++) { if (k == 0 && pts.Count > 0 && Vector2.Distance(pts[pts.Count - 1], a) < .5f) continue; pts.Add(Vector2.Lerp(a, b, k / (float)n)); }
    }

    Vector2 PlayerPos()
    {
        var v = Vehicles.Instance;
        if (v && v.PlayerCar != null) return new Vector2(v.PlayerCar.sim.x, v.PlayerCar.sim.z);
        var pc = FindObjectOfType<PlayerController>();
        return pc ? new Vector2(-pc.transform.position.x, pc.transform.position.z) : Vector2.zero;
    }

    void Update()
    {
        if (!ready || !Vehicles.Instance || WorldLoader.Instance == null || !WorldLoader.Instance.Ready) return;
        // forget cars that were removed, wrecked or taken by the player
        var drop = new List<CarController>();
        foreach (var kv in mine) if (kv.Key == null || kv.Key.dead || kv.Key.occ != "ai") drop.Add(kv.Key);
        foreach (var c in drop) { mine.Remove(c); if (c != null) c.driver = null; }

        spawnT -= Time.deltaTime;
        if (spawnT > 0) return;
        spawnT = .6f;
        var p = PlayerPos();
        if (Vector2.Distance(p, ring) > 650 || mine.Count >= MaxCars) return;
        TrySpawn(p);
    }

    void TrySpawn(Vector2 p)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            int ri = Random.Range(0, routes.Count); var r = routes[ri];
            int i = Random.Range(0, Mathf.Max(1, r.Length - 8));
            var pos = r[i];
            float d = Vector2.Distance(pos, p);
            if (d < 60 || d > 240) continue;
            bool busy = false;
            foreach (var c in Vehicles.Instance.cars) if (c != null && (new Vector2(c.sim.x, c.sim.z) - pos).sqrMagnitude < 144) { busy = true; break; }
            if (busy) continue;
            var f = (r[i + 1] - r[i]).normalized; float h = Mathf.Atan2(f.x, f.y);
            float w = Random.value;
            string tk = w < .32f ? "sedan" : w < .55f ? "suv" : w < .72f ? "sports" : w < .86f ? "taxi" : "van";
            int color = PASTEL[Random.Range(0, PASTEL.Length)];
            var car = Vehicles.Instance.Spawn(tk, color, pos.x, 0, pos.y, h, "traffic");
            if (car == null) continue;
            car.occ = "ai"; car.sim.hb = 0;
            float sp = routeSpeed[ri] * .7f; car.sim.vx = f.x * sp; car.sim.vz = f.y * sp;
            mine[car] = (ri, i);
            car.driver = Drive;
            return;
        }
    }

    static readonly int[] PASTEL = { 0xff8fc7, 0x5ce1e6, 0x9be7c4, 0xc5a3ff, 0xffc49b, 0xff6f61, 0xf7f7f2, 0x7fd1ff, 0xffe08a };

    void Drive(CarController c, float dt)
    {
        var s = c.sim;
        if (c.dead || !mine.TryGetValue(c, out var st)) { s.thr = 0; s.hb = 1; s.steerIn = 0; return; }
        var r = routes[st.route]; int i = st.i;
        var pos = new Vector2(s.x, s.z);
        // advance along the route
        while (i + 1 < r.Length && Vector2.Distance(pos, r[i + 1]) < Vector2.Distance(pos, r[i]) + .5f && Vector2.Distance(pos, r[i + 1]) < 9) i++;
        if (i >= r.Length - 2)
        {
            mine.Remove(c); c.driver = null;
            if (Vector2.Distance(pos, PlayerPos()) > 45) Vehicles.Instance.Remove(c);
            else { s.thr = 0; s.hb = 1; }
            return;
        }
        mine[c] = (st.route, i);
        // aim a few metres ahead on the path
        float look = Mathf.Clamp(s.Speed * .9f, 6, 14), acc = 0; int k = i; Vector2 tgt = r[Mathf.Min(i + 1, r.Length - 1)];
        while (k + 1 < r.Length && acc < look) { acc += Vector2.Distance(r[k], r[k + 1]); k++; tgt = r[k]; }
        float des = Mathf.Atan2(tgt.x - s.x, tgt.y - s.z), err = TrafficAI.Wrap(des - s.h);
        s.steerIn = Mathf.Clamp(err * 2.2f, -1, 1);
        float onRing = Vector2.Distance(pos, ring) < ringR + 14 ? 1 : 0;
        float vmax = routeSpeed[st.route] * (onRing > 0 ? .6f : 1) * (1 - Mathf.Clamp01(Mathf.Abs(err) - .25f) * .7f);
        // keep a gap: cars, the player and people ahead
        Vector2 fwd = new Vector2(Mathf.Sin(s.h), Mathf.Cos(s.h));
        float gap = 99;
        foreach (var o in Vehicles.Instance.cars)
        {
            if (o == null || o == c) continue;
            var dv = new Vector2(o.sim.x, o.sim.z) - pos; float ahead = Vector2.Dot(dv, fwd), lat = Mathf.Abs(dv.x * fwd.y - dv.y * fwd.x);
            if (ahead > 0 && ahead < 22 && lat < 3.2f) gap = Mathf.Min(gap, ahead);
        }
        var pp = PlayerPos(); { var dv = pp - pos; float ahead = Vector2.Dot(dv, fwd), lat = Mathf.Abs(dv.x * fwd.y - dv.y * fwd.x); if (ahead > 0 && ahead < 16 && lat < 2.5f) gap = Mathf.Min(gap, ahead); }
        if (gap < 22) vmax = Mathf.Min(vmax, Mathf.Max(0, (gap - 6) * .8f));
        if (vmax < .5f) { s.thr = s.vf > .3f ? -1 : 0; s.hb = s.Speed < .5f ? 1 : 0; return; }
        s.hb = 0; s.thr = s.vf < vmax ? 1 : (s.vf > vmax + 2 ? -.7f : 0);
    }
}
