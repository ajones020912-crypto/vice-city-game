using UnityEngine;

// CROWD_V1, the Unity half of js/crowd.js: pedestrians keep to the sidewalks, wait for the light at crosswalks, walk in
// small groups, stop to chat, keep a little space between each other and thin out late at night and in the rain.
// Gang members, police and mission characters keep their own behaviour.
public partial class Peds
{
    public class Walk
    {
        public RoadNet.Road road; public int side = 1, dir = 1;          // the sidewalk being followed
        public RoadNet.Node node; public string axis; public float cx, cz, waited, hangT, stuckT, lx, lz, lane, pace = 1.4f, offSide, back;
        public bool crossing, go; public Ped lead, friend; public int gen, leadGen;
    }

    static bool Civ(Ped p) => !p.cop && !p.gang && !p.mission;
    static float Along(RoadNet.Road r, Ped p) => r.h ? p.x : p.z;
    static float Lat(RoadNet.Road r, Ped p) => r.h ? p.z : p.x;
    static Vector2 At(RoadNet.Road r, float s, float lat) => r.h ? new Vector2(s, lat) : new Vector2(lat, s);
    static float Line(RoadNet.Road r, int side, float lane) => r.c + side * (r.hw + SW + lane);

    static float Density()
    {
        float h = GameState.clock, t = h >= 23 || h < 5 ? .45f : h < 7 || h >= 22 ? .7f : 1f;
        return t * (1 - .4f * Mathf.Clamp01(Weather.Rain));
    }

    void ResetWalk(Ped p)
    {
        var w = p.walk; w.road = null; w.crossing = w.go = false; w.lead = w.friend = null; w.hangT = w.stuckT = 0; w.lx = p.x; w.lz = p.z;
        w.lane = (Random.value - .5f) * 1.1f; w.pace = p.speed; w.gen++;
    }

    // sometimes a new walker brings one or two friends; room = how many more people the street may hold
    void Group(Ped leader, int room)
    {
        if (room < 1 || Random.value > .25f) return;
        int n = Mathf.Min(room, Random.value < .25f ? 2 : 1), made = 0;
        for (int i = 0; i < n; i++)
        {
            float side = (i > 0 ? -1 : 1) * .85f, back = .15f + i * .35f, cs = Mathf.Cos(leader.dir), sn = Mathf.Sin(leader.dir);
            var q = Activate(leader.x + cs * side - sn * back, leader.z - sn * side - cs * back); if (q == null) break;
            q.state = "follow"; q.walk.lead = leader; q.walk.leadGen = leader.walk.gen; q.walk.offSide = side; q.walk.back = back;
            q.walk.pace = q.speed = leader.walk.pace; q.dir = leader.dir; leader.walk.friend = q; made++;
        }
        if (made > 0 && leader.state == "walk" && Random.value < .2f) Hang(leader, 8 + Random.value * 14);
    }

    static void Hang(Ped p, float t) { p.state = "hang"; p.walk.hangT = t; p.vx = p.vz = 0; }

    static void WalkTo(Ped p, Vector2 to) { p.tx = to.x; p.tz = to.y; p.t = Dist(p.x, p.z, to.x, to.y) / p.speed + 4; }

    static void WaitAt(Ped p, Vector2 to, RoadNet.Node node, string axis)
    {
        var w = p.walk; w.cx = to.x; w.cz = to.y; w.node = node; w.axis = axis; w.waited = 0; w.crossing = true; w.go = false;
        p.state = "wait"; p.vx = p.vz = 0; p.dir = Mathf.Atan2(to.x - p.x, to.y - p.z);
    }

    // true = the crowd code chose the target (otherwise the old wander picks one)
    bool CrowdPick(Ped p)
    {
        if (!Civ(p) || p.state != "walk") return false;
        var w = p.walk;
        if (w.crossing && w.go)
        {
            if (Dist(w.cx, w.cz, p.x, p.z) > 1.6f && w.waited < 80) { p.tx = w.cx; p.tz = w.cz; p.t = 3; w.waited += 3; return true; }   // finish the crossing
            w.crossing = false; p.speed = w.pace;
        }
        if (w.road != null && Random.value < .05f) { Hang(p, 4 + Random.value * 9); return true; }
        return Route(p);
    }

    static bool Attach(Ped p, float maxD)
    {
        var w = p.walk; float bd = maxD; RoadNet.Road best = null; int bs = 1;
        foreach (var r in RoadNet.roads)
        {
            if (r.type != "city") continue; float s = Along(r, p); if (s < r.a || s > r.b) continue;
            int side = Lat(r, p) >= r.c ? 1 : -1; float d = Mathf.Abs(Lat(r, p) - Line(r, side, w.lane));
            if (d < bd) { bd = d; best = r; bs = side; }
        }
        w.road = best; if (best == null) return false;
        w.side = bs; w.dir = (best.h ? Mathf.Sin(p.dir) : Mathf.Cos(p.dir)) >= 0 ? 1 : -1;
        return true;
    }

    // next leg along the sidewalk
    bool Route(Ped p)
    {
        var w = p.walk;
        if (w.road != null && Mathf.Abs(Lat(w.road, p) - Line(w.road, w.side, w.lane)) > 3) w.road = null;   // scared off the sidewalk
        if (w.road == null)
        {
            if (!Attach(p, 20)) return false;
            float line = Line(w.road, w.side, w.lane);
            if (Mathf.Abs(Lat(w.road, p) - line) > 1.5f) { WalkTo(p, At(w.road, Along(w.road, p), line)); return true; }
        }
        var r = w.road; float s = Along(r, p), lat = Line(r, w.side, w.lane);
        RoadNet.Cross c = null; float best = 1e9f;   // the next side street whose far kerb is still ahead
        foreach (var q in r.cross) { float d = (q.p - s) * w.dir; if (d > -(q.other.hw + .3f) && d < best) { best = d; c = q; } }
        if (c == null)
        {
            float end = w.dir > 0 ? r.b : r.a;
            if ((end - s) * w.dir < 3) { w.dir = -w.dir; WalkTo(p, At(r, s + w.dir * 8, lat)); }
            else WalkTo(p, At(r, s + w.dir * Mathf.Min((end - s) * w.dir, 12 + Random.value * 20), lat));
            return true;
        }
        var o = c.other; float corner = c.p - w.dir * (o.hw + SW + w.lane), toCorner = (corner - s) * w.dir;
        if (toCorner > 1.8f) { WalkTo(p, At(r, s + w.dir * Mathf.Min(toCorner, 12 + Random.value * 20), lat)); return true; }
        // at the corner: carry on across the side street, turn the corner, or cross over
        float far = c.p + w.dir * (o.hw + SW + w.lane), ahead = r.c + w.side * (r.hw + 12);
        float wOn = o.type != "hwy" && far >= r.a && far <= r.b ? 5 : 0;
        float wTurn = o.type == "city" && ahead >= o.a && ahead <= o.b ? 3 : 0;
        float wOver = wOn + wTurn > 0 ? 1.4f : 1, k = Random.value * (wOn + wTurn + wOver);
        if (k < wOn) WaitAt(p, At(r, far, lat), c.node, o.o);
        else if (k < wOn + wTurn)
        {
            int side = -w.dir, dir = w.side; w.road = o; w.side = side; w.dir = dir;
            WalkTo(p, At(o, Lat(r, p) + dir * (8 + Random.value * 14), Line(o, side, w.lane)));
        }
        else { w.side = -w.side; WaitAt(p, At(r, s, Line(r, w.side, w.lane)), c.node, r.o); }
        return true;
    }

    bool ClearToCross(Ped p)
    {
        var w = p.walk;
        if (w.node.sig && w.waited < 45)
        {
            float need = Mathf.Min(13, Dist(w.cx, w.cz, p.x, p.z) / (w.pace * 1.3f));
            return RoadNet.SigState(w.node, GameState.time, w.axis) == 0 && RoadNet.SigState(w.node, GameState.time + need, w.axis) == 0;
        }
        if (Vehicles.Instance)
            foreach (var cc in Vehicles.Instance.cars)
            { var k = cc.sim; if (k.Speed >= 2 && Dist(k.x, k.z, w.node.x, w.node.z) < 22) return false; }
        return true;
    }

    // before the movement step
    void CrowdThink(Ped p, float dt)
    {
        if (!Civ(p) || p.dead) return;
        var w = p.walk; var L = w.lead;
        if (L != null && (!L.active || L.dead || L.walk.gen != w.leadGen))
        { L = w.lead = null; if (p.state == "follow") { p.state = "walk"; p.speed = w.pace; Pick(p); } }
        if (L != null)
        {
            if (L.state == "flee" && (p.state == "follow" || p.state == "walk")) Flee(p, L.fx, L.fz, L.t);
            else if (p.state == "walk" && Dist(L.x, L.z, p.x, p.z) < 12) p.state = "follow";
            else if (p.state == "follow" && L.state == "down") { p.state = "walk"; Pick(p); }
        }
        if (p.state == "flee" || p.state == "down") { w.crossing = w.go = false; w.road = null; }
        else if (p.state == "follow" && w.lead != null)
        {
            L = w.lead;
            float cs = Mathf.Cos(L.dir), sn = Mathf.Sin(L.dir), sx = L.x + cs * w.offSide - sn * w.back, sz = L.z - sn * w.offSide - cs * w.back;
            float dx = sx - p.x, dz = sz - p.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > 14) { w.lead = null; p.state = "walk"; Pick(p); }
            else if (d < .3f) { p.vx = p.vz = 0; p.dir = L.vx * L.vx + L.vz * L.vz > .04f ? L.dir : Mathf.Atan2(L.x - p.x, L.z - p.z); }
            else { float sp = Mathf.Min(w.pace * 1.7f, d * 2 + .2f); p.vx = dx / d * sp; p.vz = dz / d * sp; p.dir = Mathf.Atan2(p.vx, p.vz); }
        }
        else if (p.state == "wait")
        {
            w.waited += dt; p.vx = p.vz = 0;
            if (ClearToCross(p)) { p.state = "walk"; w.go = true; w.waited = 0; p.speed = w.pace * 1.3f; WalkTo(p, new Vector2(w.cx, w.cz)); }
        }
        else if (p.state == "hang")
        {
            w.hangT -= dt; p.vx = p.vz = 0;
            var f = w.friend;
            if (f != null && f.active && !f.dead && f.walk.lead == p) p.dir = Mathf.Atan2(f.x - p.x, f.z - p.z);
            else if (Random.value < dt * .35f) p.dir += (Random.value - .5f) * 2;
            if (w.hangT < 0) { p.state = "walk"; Pick(p); }
        }
    }

    // after the movement step: turn back when wedged, keep a little room, step around the player
    void CrowdAfter(Ped p, float dt)
    {
        if (!Civ(p) || p.dead || !p.active) return;
        var w = p.walk;
        if (p.state == "walk")
        {
            w.stuckT += dt;
            if (w.stuckT > 2.5f)
            {
                if (Dist(p.x, p.z, w.lx, w.lz) < .6f)
                {
                    w.crossing = w.go = false; p.speed = w.pace;
                    if (w.road != null) w.dir = -w.dir; else p.dir += Mathf.PI;
                    Pick(p);
                }
                w.stuckT = 0; w.lx = p.x; w.lz = p.z;
            }
        }
        else { w.stuckT = 0; w.lx = p.x; w.lz = p.z; }
        if (p.state != "walk" && p.state != "follow" && p.state != "wait" && p.state != "hang") return;
        float px = 0, pz = 0;
        foreach (var o in peds)
        {
            if (o == p || !o.active || o.dead) continue;
            float dx = p.x - o.x, dz = p.z - o.z, d2 = dx * dx + dz * dz;
            if (d2 < .49f && d2 > 1e-4f) { float d = Mathf.Sqrt(d2), k = (.7f - d) * .5f / d; px += dx * k; pz += dz * k; }
        }
        if (!PlayerInCar && !Vehicles.InsideInterior)
        {
            float dx = p.x - PX, dz = p.z - PZ, d2 = dx * dx + dz * dz;
            if (d2 < .64f && d2 > 1e-4f) { float d = Mathf.Sqrt(d2), k = (.8f - d) / d; px += dx * k; pz += dz * k; }
        }
        p.x += px; p.z += pz;
    }
}
