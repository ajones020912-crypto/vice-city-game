using System.Collections.Generic;
using UnityEngine;

// The browser game's traffic driver (index.html "ROAD NETWORK AI"): cars follow lane waypoints along the road network,
// pick a turn at each junction (straight more likely, highways rarely exit), take curved paths through the turn,
// stop for red lights, keep a gap to whatever is ahead (cars, people, the player), slow before water, back up when
// stuck and U-turn at dead ends. Inputs go to the same CarSim the player drives. Game coordinates throughout.
public static class TrafficAI
{
    public class RS { public RoadNet.Road road; public int dir, lane; public float s; public RS Copy() => (RS)MemberwiseClone(); }
    public class Pt { public float x, z; public RoadNet.Node node; public string axis; public bool slow; public RS rs; public RoadNet.Road rd; public int dir, lane; }
    public class AI
    {
        public RS rs; public readonly List<Pt> route = new List<Pt>();
        public float vmax, rev, stuck, tPlan, jam;
        public List<RoadNet.Node> path;
        // police (spawnCopCar / the cop branch of controlAI)
        public bool cop, offduty, patrol, direct, unloaded, remove;
        // POLICE_CHASE_V2: search-zone sweep point; fleeing suspects run red lights and push through gaps
        public Vector2? sweep; public float sweepT; public bool flee;
        // LANE_CHANGE_V1 / TAXI_FARES_V1 timers
        public float lcT = 1, fareT = -999; public Fare fare;
    }

    // RUSH_HOUR_V1: heavier, slower traffic 06:30-09:30 and 16:00-19:00, quiet roads late at night
    public static float RushK(float h) => Mathf.Max(0, Mathf.Min(1, (h - 6.5f) * 2, (9.5f - h) * 2), Mathf.Min(1, (h - 16) * 2, (19 - h) * 2));
    public static float TrafficMul(float h) => h >= 23 || h < 5 ? .5f : 1 + .35f * RushK(h);

    public static bool OutOfView(float x, float z, float px, float pz, float near, float far)
    {
        float d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)); if (d > far) return true;
        var cam = Camera.main; if (d <= near || !cam) return false;
        var f = cam.transform.forward; var p = cam.transform.position;
        return (x + p.x) * -f.x + (z - p.z) * f.z < 0;   // game x is mirrored in the Unity world
    }

    // ---- pickTurn
    struct Choice { public RoadNet.Road road; public int dir; public float w; }
    static readonly List<Choice> opts = new List<Choice>();

    static Choice? PickTurn(RoadNet.Road r, int dir, RoadNet.Cross cr, AI ai)
    {
        var node = cr.node; var o = cr.other; opts.Clear();
        bool cont = dir > 0 ? cr.p < r.b - 1 : cr.p > r.a + 1;
        if (cont) opts.Add(new Choice { road = r, dir = dir, w = r.type == "hwy" ? 9 : 5 });
        foreach (int e in new[] { 1, -1 })
        {
            bool ok = e > 0 ? (o.h ? node.x < o.b - 1 : node.z < o.b - 1) : (o.h ? node.x > o.a + 1 : node.z > o.a + 1);
            if (!ok) continue;
            if (r.type == "hwy" && o.type != "hwy" && Random.value < .7f) continue;
            opts.Add(new Choice { road = o, dir = e, w = 2.2f });
        }
        if (ai != null && ai.path != null && ai.path.Count > 1 && ai.path[0] == node)
            foreach (var e in node.edges)
                if (e.to == ai.path[1] && !(e.road == r && e.dir != dir)) { ai.path.RemoveAt(0); return new Choice { road = e.road, dir = e.dir }; }
        if (opts.Count == 0) return null;
        float tot = 0; foreach (var q in opts) tot += q.w;
        float k = Random.value * tot;
        foreach (var q in opts) { k -= q.w; if (k <= 0) return q; }
        return opts[0];
    }

    // ---- extendRoute
    public static void ExtendRoute(AI ai)
    {
        int guard = 0;
        while (ai.route.Count < 5 && guard++ < 8)
        {
            var rs = ai.rs; var r = rs.road; int dir = rs.dir; var cr = RoadNet.NextCross(r, dir, rs.s);
            float endS = cr != null ? cr.p - dir * (cr.other.hw + 3) : (dir > 0 ? r.b : r.a) - dir * 10;
            float s = rs.s;
            while ((endS - s) * dir > 13.5f) { s += dir * 13; var p = RoadNet.LanePt(r, dir, rs.lane, s); ai.route.Add(new Pt { x = p.x, z = p.y, rd = r, dir = dir, lane = rs.lane }); }
            var pe = RoadNet.LanePt(r, dir, rs.lane, endS);
            if (cr == null)
            {   // dead end: hairpin back onto the opposite lane
                float end = dir > 0 ? r.b : r.a;
                ai.route.Add(new Pt { x = pe.x, z = pe.y, slow = true });
                Vector2 pm = r.h ? new Vector2(end - dir * 3, r.c) : new Vector2(r.c, end - dir * 3), p3 = RoadNet.LanePt(r, -dir, rs.lane, end - dir * 10);
                ai.route.Add(new Pt { x = pm.x, z = pm.y, slow = true }); ai.route.Add(new Pt { x = p3.x, z = p3.y, slow = true });
                ai.rs = new RS { road = r, dir = -dir, lane = rs.lane, s = end - dir * 10 };
            }
            else
            {
                ai.route.Add(new Pt { x = pe.x, z = pe.y, node = cr.node, axis = r.o });
                var ch = PickTurn(r, dir, cr, ai);
                if (ch == null)
                {
                    float end = cr.p; Vector2 pm = r.h ? new Vector2(end - dir * 2, r.c) : new Vector2(r.c, end - dir * 2), p3 = RoadNet.LanePt(r, -dir, rs.lane, end - dir * (cr.other.hw + 3));
                    ai.route.Add(new Pt { x = pm.x, z = pm.y, slow = true }); ai.route.Add(new Pt { x = p3.x, z = p3.y, slow = true });
                    ai.rs = new RS { road = r, dir = -dir, lane = rs.lane, s = end - dir * (cr.other.hw + 3) };
                }
                else if (ch.Value.road == r)
                {
                    rs.s = cr.p + dir * (cr.other.hw + 3); var p2 = RoadNet.LanePt(r, dir, rs.lane, rs.s); ai.route.Add(new Pt { x = p2.x, z = p2.y });
                }
                else
                {
                    var o = ch.Value.road; int cdir = ch.Value.dir; int lane = o.type == "hwy" ? (Random.value < .5f ? 0 : 1) : 0;
                    var E = RoadNet.LanePt(r, dir, rs.lane, cr.p - dir * (cr.other.hw + .5f));
                    float Xs = (o.h ? cr.node.x : cr.node.z) + cdir * (r.hw + 3);
                    var X = RoadNet.LanePt(o, cdir, lane, Xs);
                    Vector2 C = r.h ? new Vector2(RoadNet.LaneLat(o, cdir, lane), RoadNet.LaneLat(r, dir, rs.lane)) : new Vector2(RoadNet.LaneLat(r, dir, rs.lane), RoadNet.LaneLat(o, cdir, lane));
                    foreach (float t in new[] { .2f, .5f, .8f, 1f })
                    {
                        float u = 1 - t;
                        ai.route.Add(new Pt { x = u * u * E.x + 2 * u * t * C.x + t * t * X.x, z = u * u * E.y + 2 * u * t * C.y + t * t * X.y, slow = true });
                    }
                    ai.rs = new RS { road = o, dir = cdir, lane = lane, s = Xs };
                }
            }
            ai.route[ai.route.Count - 1].rs = ai.rs.Copy();
        }
    }

    // LANE_CHANGE_V1: on the two-lane highways traffic overtakes slower cars (and now and then just swaps lanes) when
    // the other lane is clear, well before any junction. Pt.rd/dir/lane say which lane the car is on now.
    static float AlongOf(RoadNet.Road r, float x, float z) => r.h ? x : z;
    static float LatOf(RoadNet.Road r, float x, float z) => r.h ? z : x;
    static float RoomAhead(RoadNet.Road r, int dir, float s) { var cr = RoadNet.NextCross(r, dir, s); return ((cr != null ? cr.p : (dir > 0 ? r.b : r.a)) - s) * dir; }

    static void LaneThink(CarController cc, float dt)
    {
        var ai = cc.ai; var c = cc.sim; ai.lcT -= dt; if (ai.lcT > 0) return; ai.lcT = .5f;
        var rt = ai.route.Count > 0 ? ai.route[0] : null;
        if (rt == null || rt.rd == null || rt.rd.type != "hwy" || (ai.fare != null && ai.fare.phase != "ride") || c.Speed < 5) return;
        var r = rt.rd; int dir = rt.dir; float s = AlongOf(r, c.x, c.z), lead = 14 + c.Speed * .5f;
        if (RoomAhead(r, dir, s) < lead + 55) return;
        if (Mathf.Abs(Wrap(c.h - (r.h ? dir * Mathf.PI / 2 : dir > 0 ? 0 : Mathf.PI))) > .2f) return;
        int lane = rt.lane != 0 ? 0 : 1; float mine = RoadNet.LaneLat(r, dir, rt.lane), other = RoadNet.LaneLat(r, dir, lane), v = (r.h ? c.vx : c.vz) * dir;
        bool want = Random.value < .04f;
        foreach (var o in Vehicles.Instance.cars)
        {
            if (o == cc) continue;
            float al = (AlongOf(r, o.sim.x, o.sim.z) - s) * dir; if (al < -60 || al > 60) continue;
            float lat = LatOf(r, o.sim.x, o.sim.z), ov = (r.h ? o.sim.vx : o.sim.vz) * dir;
            if (Mathf.Abs(lat - other) < 2.2f && al > -(12 + Mathf.Max(0, ov - v) * 2) && al < 14 + Mathf.Max(0, v - ov) * 2) return;   // other lane taken
            if (Mathf.Abs(lat - mine) < 2.2f && al > 0 && al < 12 + v * 1.4f && ov < ai.vmax - 3) want = true;
        }
        if (!want) return;
        ai.route.Clear(); ai.rs = new RS { road = r, dir = dir, lane = lane, s = s + dir * lead }; ExtendRoute(ai); ai.lcT = 6 + Random.value * 4;
    }

    // TAXI_FARES_V1: AI taxis pull over for people who hail them, carry them a while and let them out further on
    public class Spot { public Vector2 stop, curb; public RoadNet.Road road; public int dir; }
    public class Fare { public string phase; public Spot spot; public Peds.Ped ped; public float t; }
    struct Pull { public bool wait, aim; public float x, z, vmax; }

    static Spot CurbStop(CarController cc)
    {
        var rt = cc.ai.route.Count > 0 ? cc.ai.route[0] : null; var c = cc.sim;
        if (rt == null || rt.rd == null || rt.rd.type != "city" || rt.rd.w < 12) return null;
        var r = rt.rd; int dir = rt.dir; float s = AlongOf(r, c.x, c.z), p = s + dir * 34;
        if (RoomAhead(r, dir, s) < 52 || p < r.a + 6 || p > r.b - 6) return null;
        int side = r.h ? dir : -dir;
        Vector2 At(float off) => r.h ? new Vector2(p, r.c + side * off) : new Vector2(r.c + side * off, p);
        var stop = At(r.hw - 1.9f); var curb = At(r.hw + .5f);
        if (CarSim.Surface(curb.x, curb.y) < CarSim.WaterLevel + .2f) return null;
        foreach (var col in WorldColliders.Query(curb.x, curb.y, .6f)) if (WorldColliders.CircleBox(curb.x, curb.y, .4f, col, out _, out _, out _)) return null;
        foreach (var o in Vehicles.Instance.cars) if (o != cc && (o.sim.x - stop.x) * (o.sim.x - stop.x) + (o.sim.z - stop.y) * (o.sim.z - stop.y) < 30) return null;
        return new Spot { stop = stop, curb = curb, road = r, dir = dir };
    }

    static Peds.Ped HailPed(CarController cc, Spot spot)
    {
        if (!Peds.Instance) return null;
        float x = spot.curb.x, z = spot.curb.y, bd = 200; Peds.Ped p = null;
        foreach (var q in Peds.Instance.peds)
        {
            if (!q.active || q.dead || q.cop || q.gang || q.mission || q.state != "walk") continue;
            float d = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z);
            if (d < bd && Mathf.Abs(LatOf(spot.road, q.x, q.z) - LatOf(spot.road, x, z)) < 3) { bd = d; p = q; }
        }
        if (p == null)
        {
            if (!OutOfView(x, z, Peds.Instance.PX, Peds.Instance.PZ, 0, 45)) return null;
            p = Peds.Instance.Activate(x, z); if (p == null) return null;
        }
        p.state = "hail"; p.ride = cc; p.t = 30; p.tx = x; p.tz = z; p.fx = spot.stop.x; p.fz = spot.stop.y;
        return p;
    }

    static Pull? TaxiFare(CarController cc, float dt)
    {
        var ai = cc.ai; var c = cc.sim; var f = ai.fare; var wait = new Pull { wait = true };
        if (f == null)
        {
            if (ai.fareT < -900) ai.fareT = 2 + Random.value * 12;
            ai.fareT -= dt; if (ai.fareT > 0) return null; ai.fareT = 1.5f;
            var spot = CurbStop(cc); var ped = spot != null ? HailPed(cc, spot) : null;
            if (ped != null) ai.fare = new Fare { phase = "pickup", spot = spot, ped = ped, t = 22 };
            return null;
        }
        var p = f.ped; bool gone = p != null && (!p.active || p.dead || p.state != "hail" || p.ride != cc);
        void Drop() { if (p != null && !gone) p.state = "walk"; ai.fare = null; ai.fareT = 12 + Random.value * 25; }
        f.t -= dt;
        if (f.phase == "ride")
        {
            if (f.t > 0) return null;
            var spot = CurbStop(cc); if (spot != null) { f.phase = "dropoff"; f.spot = spot; f.t = 20; } else f.t = 1;
            return null;
        }
        if (f.phase == "board")
        {
            if (gone || f.t <= 0) { Drop(); return null; }
            float dx = p.x - c.x, dz = p.z - c.z, d = Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dz * dz)), k = (c.t.W / 2 + .35f) / d;
            p.tx = c.x + dx * k; p.tz = c.z + dz * k; p.t = 8;
            if (d < c.t.W / 2 + 1) { Peds.Instance.Kill(p); p.ride = null; ai.fare = new Fare { phase = "ride", t = 30 + Random.value * 40 }; }
            return wait;
        }
        if (f.phase == "pause") { if (f.t <= 0) Drop(); return wait; }
        // pickup / dropoff: brake into the kerb
        var sp = f.spot; float al = (AlongOf(sp.road, sp.stop.x, sp.stop.y) - AlongOf(sp.road, c.x, c.z)) * sp.dir;
        if (f.phase == "pickup" && gone) { Drop(); return null; }
        if (al < -4 || f.t <= 0) { if (f.phase == "dropoff") { f.phase = "ride"; f.t = 8; } else Drop(); return null; }
        if (al < 2.5f && c.Speed < .8f)
        {
            if (f.phase == "pickup") { f.phase = "board"; f.t = 12; return wait; }
            var q = Peds.Instance ? Peds.Instance.Activate(sp.curb.x + (c.x - sp.stop.x), sp.curb.y + (c.z - sp.stop.y)) : null;
            if (q != null) q.dir = Mathf.Atan2(sp.curb.x - sp.stop.x, sp.curb.y - sp.stop.y);
            f.phase = "pause"; f.t = 1.5f; return wait;
        }
        return al < 20 ? new Pull { aim = true, x = sp.stop.x, z = sp.stop.y, vmax = Mathf.Sqrt(Mathf.Max(0, 5 * (al - 1))) } : new Pull { vmax = 9 };
    }

    // ---- controlAI (traffic and police)
    public static void Control(CarController cc, float dt, float px, float pz, bool playerOnFoot)
    {
        var ai = cc.ai; var c = cc.sim; if (ai == null) return;
        var t = c.t; float sn = Mathf.Sin(c.h), cs = Mathf.Cos(c.h);
        float vmax = ai.cop || ai.flee ? ai.vmax : ai.vmax * (1 - .15f * RushK(GameState.clock)), tx = 0, tz = 0; bool direct = false;
        // police behaviour: patrol until you are wanted, then route to you with A* and drive straight at you when close;
        // on foot within 16 m the car stops and the officers get out
        if (ai.cop)
        {
            var pcar = Vehicles.Instance.PlayerCar; bool inCar = pcar != null; int wanted = GameState.wanted;
            float dp = Mathf.Sqrt((px - c.x) * (px - c.x) + (pz - c.z) * (pz - c.z));
            if (wanted >= 2) ai.offduty = false;
            else if (wanted == 1 && !cc.parkedCop) { bool sees = !inCar && GameState.alive && !Vehicles.InsideInterior && dp < 70; ai.offduty = !sees; if (!sees) ai.direct = false; }
            if (ai.offduty) { vmax = 14; if (dp > (ai.patrol ? 320 : 150) && wanted == 0) { ai.remove = true; c.thr = 0; c.hb = 1; return; } }
            else
            {
                vmax = Mathf.Clamp((inCar ? pcar.sim.Speed + 6 : 20) + 8, 16, 36);
                // POLICE_CHASE_V2: they only home in on you while someone can see you; otherwise they sweep the search zone
                bool seenP = GameState.sightT < 2.5f || !GameState.lastSeen.HasValue;
                Vector2 goal; if (seenP) { ai.sweep = null; goal = new Vector2(px, pz); } else { goal = PoliceChase.Sweep(ai, c.x, c.z); vmax = Mathf.Min(vmax, 24); }
                ai.tPlan -= dt;
                if (ai.tPlan <= 0 && Vector2.Distance(goal, new Vector2(c.x, c.z)) > 38)
                {
                    ai.tPlan = 2.2f;
                    int k = ai.route.FindIndex(q => q.rs != null);
                    if (k >= 0) { ai.route.RemoveRange(k + 1, ai.route.Count - k - 1); ai.rs = ai.route[k].rs.Copy(); }
                    var nx = RoadNet.NextCross(ai.rs.road, ai.rs.dir, ai.rs.s); var b = RoadNet.NodeNear(goal.x, goal.y);
                    var path = nx != null && b != null ? RoadNet.AStar(nx.node, b) : null; if (path != null) ai.path = path;
                }
                bool plWet = CarSim.Surface(px, pz) < CarSim.WaterLevel + .15f;
                if (dp < 45 && !ai.direct && !plWet && seenP) ai.direct = true;
                if (dp > 70 || plWet || !seenP) ai.direct = false;
                if (ai.direct)
                {
                    direct = true; tx = px; tz = pz;
                    // box you in: aim where your car will be, some cruisers flanking left and right
                    if (inCar)
                    {
                        var ps = pcar.sim; float lead = Mathf.Clamp(dp / 28f, .2f, 1.3f), pspd = ps.Speed;
                        float fx = pspd > 1 ? ps.vx / pspd : Mathf.Sin(ps.h), fz = pspd > 1 ? ps.vz / pspd : Mathf.Cos(ps.h);
                        int flank = (cc.GetInstanceID() & 3) - 1;   // -1 left, 0 behind, 1 right, 2 ahead
                        float side = flank == 2 ? 0 : flank * 2.6f, fwd = flank == 2 ? 6f : flank == 0 ? -1.5f : 1.2f;
                        tx = px + ps.vx * lead + fz * side + fx * fwd; tz = pz + ps.vz * lead - fx * side + fz * fwd;
                    }
                    if (!inCar && dp < 16)
                    {
                        vmax = 0;
                        if (c.Speed < 2 && !ai.unloaded)
                        {
                            ai.unloaded = true;
                            if (Peds.Instance) for (int i = 0; i < cc.cops; i++) Peds.Instance.ActivateCop(c.x + Mathf.Cos(c.h) * (2.5f + i), c.z - Mathf.Sin(c.h) * (2.5f + i));
                            cc.cops = 0; cc.occ = null; ai.offduty = false; cc.mode = "cop"; cc.parkedCop = true;
                        }
                    }
                }
            }
        }
        if (cc.parkedCop) { c.thr = 0; c.hb = 1; c.steerIn = 0; return; }
        if (!direct) {
        if (ai.route.Count < 5) ExtendRoute(ai);
        bool civ = !ai.cop && !ai.flee; if (civ) LaneThink(cc, dt);
        Pull? fare = civ && cc.tk == "taxi" ? TaxiFare(cc, dt) : null;
        if (fare != null && fare.Value.wait) { c.thr = 0; c.hb = 1; c.steerIn = 0; ai.stuck = 0; ai.jam = 0; return; }
        var rt = ai.route.Count > 0 ? ai.route[0] : null;
        while (rt != null && rt.node == null && Mathf.Sqrt((rt.x - c.x) * (rt.x - c.x) + (rt.z - c.z) * (rt.z - c.z)) < 5 + c.Speed * .18f) { ai.route.RemoveAt(0); rt = ai.route.Count > 0 ? ai.route[0] : null; }
        if (rt != null && rt.node != null)
        {
            float d = Mathf.Sqrt((rt.x - c.x) * (rt.x - c.x) + (rt.z - c.z) * (rt.z - c.z));
            bool mustStop = rt.node.sig && (!ai.cop && !ai.flee || ai.offduty) && RoadNet.SigRed(rt.node, rt.axis), passedStop = ((rt.x - c.x) * sn + (rt.z - c.z) * cs) < -.5f;
            if (passedStop || (d < 2.2f && !mustStop)) { ai.route.RemoveAt(0); rt = ai.route.Count > 0 ? ai.route[0] : null; }
            else if (mustStop) vmax = Mathf.Min(vmax, Mathf.Sqrt(Mathf.Max(0, 2 * 4.5f * (d - 1.5f))));
        }
        if (rt == null) { c.thr = 0; c.hb = 1; return; }
        if (rt.slow) vmax = Mathf.Min(vmax, ai.cop ? 14 : 7.5f);
        tx = rt.x; tz = rt.z;
        if (ai.route.Count > 1 && Mathf.Sqrt((rt.x - c.x) * (rt.x - c.x) + (rt.z - c.z) * (rt.z - c.z)) < 8) { var r2 = ai.route[1]; tx = Mathf.Lerp(rt.x, r2.x, .45f); tz = Mathf.Lerp(rt.z, r2.z, .45f); }
        if (fare != null) { vmax = Mathf.Min(vmax, fare.Value.vmax); if (fare.Value.aim) { tx = fare.Value.x; tz = fare.Value.z; } }
        }

        // obstacle avoidance
        float gap = 99, rng = 8 + c.vf * 1.3f;
        CarController blocker = null; float blockGap = 99;
        bool Chk(float ox, float oz, float hl, float hw, float m = .5f)
        {
            float dx = ox - c.x, dz = oz - c.z; if (dx * dx + dz * dz > (rng + 8) * (rng + 8)) return false;
            float lf = dx * sn + dz * cs, ll = dx * cs - dz * sn;
            if (lf > 0 && lf < rng + hl + t.L / 2 && Mathf.Abs(ll) < t.W / 2 + hw + m) { float g = lf - hl - t.L / 2; if (g < gap) gap = g; return true; }
            return false;
        }
        // parked cars and wrecks don't move: drive round them instead of queueing behind them for ever
        static bool Static(CarController o) => o.dead || o.mode == "wreck" || (o.mode == "parked" && o.occ == null && o.sim.Speed < .5f);
        foreach (var o in Vehicles.Instance.cars)
        {
            if (o == cc || o.dead) continue;
            float before = gap;
            bool s = Static(o);
            if (Chk(o.sim.x, o.sim.z, o.sim.t.L / 2, o.sim.t.W / 2, s ? .2f : .5f) && s && gap < before && gap < blockGap) { blocker = o; blockGap = gap; }
        }
        if (blocker != null && Mathf.Abs(blockGap - gap) < .01f && !direct)
        {
            // pass on the side away from it, then rejoin the lane at the next waypoint
            var o = blocker; float dx = o.sim.x - c.x, dz = o.sim.z - c.z, ll = dx * cs - dz * sn;
            float side = ll > 0 ? -1 : 1, off = o.sim.t.W / 2 + t.W / 2 + .9f;
            float px2 = o.sim.x + cs * side * off, pz2 = o.sim.z - sn * side * off;
            tx = px2 + sn * (o.sim.t.L / 2 + 3); tz = pz2 + cs * (o.sim.t.L / 2 + 3);
            gap = 99; vmax = Mathf.Min(vmax, 6.5f);
            // anything else (moving cars, people) in the passing line still stops us
            float sx = tx - c.x, sz = tz - c.z, sl = Mathf.Max(1, Mathf.Sqrt(sx * sx + sz * sz));
            foreach (var q in Vehicles.Instance.cars)
            {
                if (q == cc || q == o || q.dead) continue;
                float qx = q.sim.x - c.x, qz = q.sim.z - c.z, along = (qx * sx + qz * sz) / sl, across = Mathf.Abs(qx * sz - qz * sx) / sl;
                if (along > 0 && along < sl + 4 && across < t.W / 2 + q.sim.t.W / 2 + (Static(q) ? .1f : .6f)) gap = Mathf.Min(gap, along - q.sim.t.L / 2 - t.L / 2);
            }
        }
        if (Peds.Instance) foreach (var p in Peds.Instance.peds) if (p.active && !p.dead) Chk(p.x, p.z, .3f, .35f);
        if (playerOnFoot) Chk(px, pz, .3f, .35f);
        if (gap < 99 && !((ai.cop || ai.flee) && gap > 6)) vmax = Mathf.Min(vmax, Mathf.Max(0, gap - 3.2f) * 1.5f);
        // steering (pure pursuit)
        float des = Mathf.Atan2(tx - c.x, tz - c.z), err = Wrap(des - c.h);
        if (ai.rev > 0) { ai.rev -= dt; c.steerIn = -Mathf.Sign(err); if (c.steerIn == 0) c.steerIn = 1; c.thr = -.8f; c.hb = 0; return; }
        c.steerIn = Mathf.Clamp(err * 1.9f, -1, 1); vmax *= 1 - Mathf.Clamp(Mathf.Abs(err) / 1.3f, 0, .8f);

        { float la = 6 + Mathf.Max(0, c.vf) * .6f; if (CarSim.Surface(c.x + sn * la, c.z + cs * la) < CarSim.WaterLevel - .8f) vmax = Mathf.Min(vmax, 1.5f); }
        if (ai.cop && ai.direct)
            foreach (var col in WorldColliders.Query(c.x + sn * 6, c.z + cs * 6, 3))
                if (WorldColliders.CircleBox(c.x + sn * 6, c.z + cs * 6, 2.2f, col, out _, out _, out _)) { vmax = Mathf.Min(vmax, 6); break; }

        // longitudinal control
        float vf = c.vf;
        if (vf < vmax - .6f) { c.thr = Mathf.Clamp((vmax - vf) * .5f, .15f, 1); c.hb = 0; }
        else if (vf > vmax + 1) { c.thr = -Mathf.Clamp((vf - vmax) * .3f, .2f, 1); c.hb = 0; }
        else { c.thr = 0; c.hb = 0; }
        if (vmax < .3f && Mathf.Abs(vf) < 1.2f) { c.thr = 0; c.hb = 1; }
        // stuck recovery
        if (vmax > 3 && c.Speed < .6f && gap > 5) { ai.stuck += dt; if (ai.stuck > 2.2f) { ai.rev = 1.1f; ai.stuck = -1; } }
        else if (c.Speed > 1.5f) ai.stuck = 0;
        // JAM_FIX_V1: clear a traffic car that has been wedged for ages, but only out of sight
        ai.jam = c.Speed < .6f ? ai.jam + dt : 0;
        if (cc.mode == "traffic" && ai.jam > 35 && OutOfView(c.x, c.z, px, pz, 30, 80)) ai.remove = true;
    }

    public static float Wrap(float a) { while (a > Mathf.PI) a -= Mathf.PI * 2; while (a < -Mathf.PI) a += Mathf.PI * 2; return a; }
}
