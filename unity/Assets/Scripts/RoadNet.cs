using System;
using System.Collections.Generic;
using UnityEngine;

// The browser game's road network (roads, intersections, traffic lights, districts), exported to
// StreamingAssets/World/ai/roads.json, plus the helpers its traffic AI uses (laneOff, lanePt, nextCross, sigState,
// astar, nodeNear, zoneName). Everything is in the browser game's coordinates (Unity x = -game x).
public static class RoadNet
{
    [Serializable] public class Cross { public float p; public int n, o; [NonSerialized] public Node node; [NonSerialized] public Road other; }
    [Serializable] public class Road
    {
        public string o, type; public float c, a, b, w; public bool sig; public Cross[] cross;
        [NonSerialized] public float hw; [NonSerialized] public int id; [NonSerialized] public bool h;
        // HWY_LIFT_V1: set on a highway that rides an expressway between lo and hi (liftY in index.html)
        public float lo, hi, rise, approach;
        public bool Lifted => approach > 0;
        public float LiftY(float p)
        {
            if (!Lifted) return 0;
            float t = Mathf.Clamp01(Mathf.Min(p - lo, hi - p) / approach);
            return .066f + rise * t * t * (3 - 2 * t);
        }
    }
    [Serializable] public class Node
    {
        public float x, z, off; public bool sig; public int h, v; public float[] e;
        [NonSerialized] public int id; [NonSerialized] public Road hr, vr; [NonSerialized] public List<Edge> edges;
    }
    public class Edge { public Node to; public Road road; public int dir; public float len; }
    [Serializable] public class Head { public int n; public string axis; public float x, z, y, a; }
    [Serializable] class Region { public string n; public float x0, z0, x1, z1; }
    [Serializable] class Shore { public float x0, dx; public float[] z; }
    [Serializable] class Limits { public float city, hwy, dirt; }
    [Serializable] class NetFile { public Road[] roads; public Node[] nodes; public Head[] heads; public Region[] regions; public Shore shore; public Limits lim; public float cyc; }

    public static Road[] roads = new Road[0];
    public static Node[] nodes = new Node[0];
    public static Head[] heads = new Head[0];
    public static List<Node> sigNodes = new List<Node>();
    static Region[] regions = new Region[0];
    static Shore shore;
    static float limCity = 12, limHwy = 26, limDirt = 7, CYC = 28;
    public static bool Ready { get; private set; }

    public static void Load(string json)
    {
        var f = JsonUtility.FromJson<NetFile>(json);
        roads = f.roads; nodes = f.nodes; heads = f.heads ?? new Head[0]; regions = f.regions ?? new Region[0]; shore = f.shore;
        if (f.lim != null) { limCity = f.lim.city; limHwy = f.lim.hwy; limDirt = f.lim.dirt; }
        if (f.cyc > 0) CYC = f.cyc;
        for (int i = 0; i < roads.Length; i++) { var r = roads[i]; r.id = i; r.hw = r.w / 2f; r.h = r.o == "h"; }
        for (int i = 0; i < nodes.Length; i++)
        {
            var n = nodes[i]; n.id = i; n.edges = new List<Edge>();
            n.hr = n.h >= 0 ? roads[n.h] : null; n.vr = n.v >= 0 ? roads[n.v] : null;
            if (n.sig && n.hr != null && n.vr != null) sigNodes.Add(n);
        }
        foreach (var n in nodes)
            for (int k = 0; k + 3 < n.e.Length; k += 4)
                n.edges.Add(new Edge { to = nodes[(int)n.e[k]], road = roads[(int)n.e[k + 1]], dir = (int)n.e[k + 2], len = n.e[k + 3] });
        foreach (var r in roads) foreach (var c in r.cross) { c.node = nodes[c.n]; c.other = roads[c.o]; }
        Ready = true;
    }

    public static float Lim(Road r) => r.type == "hwy" ? limHwy : r.type == "dirt" ? limDirt : limCity;

    // ---- lanes
    public static float LaneOff(Road r, int lane) => r.type == "hwy" ? r.w * (lane != 0 ? .375f : .125f) : r.w * .25f;
    public static float LaneLat(Road r, int dir, int lane) => r.h ? r.c + LaneOff(r, lane) * dir : r.c - LaneOff(r, lane) * dir;
    public static Vector2 LanePt(Road r, int dir, int lane, float s) => r.h ? new Vector2(s, LaneLat(r, dir, lane)) : new Vector2(LaneLat(r, dir, lane), s);

    public static Cross NextCross(Road r, int dir, float s)
    {
        if (dir > 0) { foreach (var c in r.cross) if (c.p > s + 1) return c; }
        else for (int i = r.cross.Length - 1; i >= 0; i--) if (r.cross[i].p < s - 1) return r.cross[i];
        return null;
    }

    // ---- traffic lights: 0 red, 1 amber, 2 green
    public static int SigState(Node n, float t, string axis)
    {
        float ph = ((t + n.off) % CYC + CYC) % CYC;
        if (axis == "h") return ph < 10 ? 2 : ph < 12 ? 1 : 0;
        return ph >= 14 && ph < 24 ? 2 : ph >= 24 && ph < 26 ? 1 : 0;
    }
    public static bool SigRed(Node n, string axis) => SigState(n, GameState.time, axis) != 2;

    public static Node NodeNear(float x, float z)
    {
        Node b = null; float bd = 1e12f;
        foreach (var n in nodes) { float d = (n.x - x) * (n.x - x) + (n.z - z) * (n.z - z); if (d < bd) { bd = d; b = n; } }
        return b;
    }

    public static List<Node> AStar(Node a, Node b)
    {
        if (a == b) return new List<Node> { a };
        var open = new List<Node> { a }; var g = new Dictionary<Node, float> { [a] = 0 };
        var f = new Dictionary<Node, float> { [a] = Dist(a, b) }; var came = new Dictionary<Node, Node>(); var closed = new HashSet<Node>();
        int it = 0;
        while (open.Count > 0 && it++ < 900)
        {
            int bi = 0; for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[open[bi]]) bi = i;
            var n = open[bi]; open.RemoveAt(bi);
            if (n == b) { var p = new List<Node> { n }; var q = n; while (came.ContainsKey(q)) { q = came[q]; p.Insert(0, q); } return p; }
            closed.Add(n);
            foreach (var e in n.edges)
            {
                if (closed.Contains(e.to)) continue;
                float ng = g[n] + e.len;
                if (!g.ContainsKey(e.to) || ng < g[e.to]) { came[e.to] = n; g[e.to] = ng; f[e.to] = ng + Dist(e.to, b); if (!open.Contains(e.to)) open.Add(e.to); }
            }
        }
        return null;
    }
    static float Dist(Node a, Node b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

    // ---- districts
    public static float ShoreZ(float x)
    {
        if (shore == null || shore.z == null || shore.z.Length == 0) return -1e9f;
        float u = (x - shore.x0) / shore.dx; int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, shore.z.Length - 2);
        return Mathf.Lerp(shore.z[i], shore.z[i + 1], Mathf.Clamp01(u - i));
    }
    public static string ZoneName(float x, float z)
    {
        foreach (var r in regions) if (x > r.x0 && x < r.x1 && z > r.z0 && z < r.z1) return r.n;
        return z < ShoreZ(x) ? "PALMERA GULF" : "PALMERA COUNTRYSIDE";
    }
}
