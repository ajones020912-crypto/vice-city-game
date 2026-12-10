using System.Collections.Generic;
using UnityEngine;

// Pedestrians, ported from the browser game's Ped class and updatePopulation (index.html "PEDESTRIANS & COPS"):
// people appear on sidewalks 32-115 m from the player, wander along their heading, step out of the way of cars,
// get knocked down or killed by cars, flee from danger, drop cash when they die and despawn beyond 150 m.
// Game coordinates throughout (Unity x = -game x).
public class Peds : MonoBehaviour
{
    public static Peds Instance { get; private set; }
    public Transform player;

    public class Ped
    {
        public GameObject go; public HumanRig rig; public string design;
        public bool active, dead, cop, gang;
        public string state = "idle";
        public float x, y, z, vx, vz, dir, hp, t, tx, tz, speed = 1.4f, scale = 1, fx, fz, punchT;
        public HumanModels.Look look;
    }
    public readonly List<Ped> peds = new List<Ped>();
    float popT;
    const float SW = 1.4f;

    void Awake() { Instance = this; }

    public float PX => player ? -player.position.x : 0;
    public float PZ => player ? player.position.z : 0;

    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;

    void Update()
    {
        if (WorldLoader.Instance == null || !WorldLoader.Instance.Ready || !RoadNet.Ready) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        Population(dt);
        foreach (var p in peds) if (p.active) UpdatePed(p, dt);
    }

    // ---- population (updatePopulation, pickSidewalk)
    void Population(float dt)
    {
        popT -= dt; if (popT > 0) return; popT = .35f;
        int target = new[] { 16, 26, 36, 44 }[Mathf.Clamp(GameState.quality, 0, 3)], n = 0;
        foreach (var p in peds) if (p.active) n++;
        if (n < target && !Vehicles.InsideInterior) { var s = PickSidewalk(); if (s.HasValue) Activate(s.Value.x, s.Value.y); }
    }

    Vector2? PickSidewalk()
    {
        float range = 115f, px = PX, pz = PZ; var roads = RoadNet.roads; if (roads.Length == 0) return null;
        for (int tries = 0; tries < 8; tries++)
        {
            var r = roads[Random.Range(0, roads.Length)]; if (r.type == "hwy") continue;
            float p;
            if (r.h) { if (Mathf.Abs(r.c - pz) > range) continue; p = px + (Random.value * 2 - 1) * range; if (p < r.a || p > r.b) continue; }
            else { if (Mathf.Abs(r.c - px) > range) continue; p = pz + (Random.value * 2 - 1) * range; if (p < r.a || p > r.b) continue; }
            float side = Random.value < .5f ? -1 : 1, off = r.type == "dirt" ? r.hw + 1 : r.hw + SW;
            float x = r.h ? p : r.c + side * off, z = r.h ? r.c + side * off : p;
            if (Dist(x, z, px, pz) < 32) continue; if (H(x, z) < CarSim.WaterLevel + .2f) continue;
            bool bad = false; foreach (var c in WorldColliders.Query(x, z, .6f)) if (WorldColliders.CircleBox(x, z, .5f, c, out _, out _, out _)) bad = true;
            if (!bad) return new Vector2(x, z);
        }
        return null;
    }

    static float Dist(float ax, float az, float bx, float bz) => Mathf.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    public Ped Activate(float x, float z)
    {
        var look = HumanModels.RandomLook(x, z);
        Ped p = peds.Find(q => !q.active && q.design == look.design);
        if (p == null)
        {
            if (peds.Count >= 46)
            {
                var old = peds.Find(q => !q.active); if (old == null) return null;
                Destroy(old.go); peds.Remove(old);
            }
            p = new Ped { design = look.design, go = new GameObject("Ped " + look.design) };
            p.go.transform.SetParent(transform, false);
            var ped = p; Spawn(ped);
            peds.Add(p);
        }
        p.look = look;
        if (p.rig) HumanModels.Apply(p.rig, look);
        Init(p, x, z);
        return p;
    }

    async void Spawn(Ped p)
    {
        var rig = await HumanModels.Spawn(p.design, p.go.transform);
        if (rig == null) return;
        p.rig = rig; HumanModels.Apply(rig, p.look); rig.SetVisible(p.active);
    }

    void Init(Ped p, float x, float z)
    {
        p.active = true; p.dead = false; p.x = x; p.z = z; p.y = H(x, z); p.vx = p.vz = 0; p.hp = 70; p.state = "walk"; p.t = 0; p.punchT = 0;
        p.speed = 1.1f + Random.value * .7f; p.scale = .93f + Random.value * .12f;
        p.go.transform.localScale = Vector3.one * p.scale; p.go.SetActive(true);
        if (p.rig) p.rig.SetVisible(true);
        p.dir = Random.value * Mathf.PI * 2; Pick(p);
    }

    void Kill(Ped p) { p.active = false; p.go.SetActive(false); }

    void Pick(Ped p)
    {
        float a = p.dir + (Random.value < .3f ? (Random.value - .5f) * 2.4f : (Random.value - .5f) * .5f), d = 10 + Random.value * 24;
        p.tx = p.x + Mathf.Sin(a) * d; p.tz = p.z + Mathf.Cos(a) * d; p.t = d / p.speed + 2;
    }

    public void Flee(Ped p, float fx, float fz, float t = 8)
    {
        if (p.dead || p.cop || p.gang) return;
        p.state = "flee"; p.fx = fx; p.fz = fz; p.t = t; p.speed = 5.8f;
    }

    void UpdatePed(Ped p, float dt)
    {
        float px = PX, pz = PZ, d2 = (p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz);
        if (d2 > 150 * 150) { Kill(p); return; }
        bool visible = d2 < 125 * 125;
        if (p.punchT > 0) p.punchT -= dt;
        if (p.dead)
        {
            p.t -= dt; p.x += p.vx * dt; p.z += p.vz * dt; p.vx *= 1 - 4 * dt; p.vz *= 1 - 4 * dt;
            if (p.t < 0) { Kill(p); return; }
            if (p.t < 1.5f) p.go.transform.localScale = Vector3.one * (p.scale * Mathf.Max(.01f, p.t / 1.5f));
            p.y = H(p.x, p.z);
        }
        else if (p.state == "down")
        {
            p.t -= dt; p.vx *= 1 - 3 * dt; p.vz *= 1 - 3 * dt; p.x += p.vx * dt; p.z += p.vz * dt;
            if (p.t < 0) { p.state = "flee"; p.t = 8; p.speed = 5.8f; p.fx = p.x - p.vx; p.fz = p.z - p.vz; }
        }
        else if (p.state == "flee")
        {
            float dx = p.x - p.fx, dz = p.z - p.fz, l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) l = 1; dx /= l; dz /= l;
            p.dir = Mathf.Atan2(dx, dz); p.vx = dx * p.speed; p.vz = dz * p.speed; p.t -= dt;
            if (p.t < 0) { p.state = "walk"; p.speed = 1.2f + Random.value * .6f; Pick(p); }
        }
        else if (p.state == "walk")
        {
            float dx = p.tx - p.x, dz = p.tz - p.z, l = Mathf.Sqrt(dx * dx + dz * dz); p.t -= dt;
            if (l < 1.5f || p.t < 0) { Pick(p); dx = p.tx - p.x; dz = p.tz - p.z; }
            float L = Mathf.Sqrt(dx * dx + dz * dz); if (L < 1e-4f) L = 1;
            p.vx = dx / L * p.speed; p.vz = dz / L * p.speed; p.dir = Mathf.Atan2(dx, dz);
            // avoid cars about to hit us
            if (Vehicles.Instance)
                foreach (var cc in Vehicles.Instance.cars)
                {
                    var c = cc.sim; if (c.Speed < 2 || Mathf.Abs(c.y - p.y) > 4) continue;
                    float rx = p.x - c.x, rz = p.z - c.z;
                    if (rx * rx + rz * rz < 64) { float f = rx * c.vx + rz * c.vz; if (f > 0 && Mathf.Sqrt(rx * rx + rz * rz) < 7) { Flee(p, c.x, c.z, 3); break; } }
                }
        }
        if (!p.dead && p.state != "down")
        {
            p.x += p.vx * dt; p.z += p.vz * dt;
            float fx = p.x, fz = p.z;
            foreach (var col in WorldColliders.Query(p.x, p.z, .8f))
                if (WorldColliders.CircleBox(fx, fz, .35f, col, out float nx, out float nz, out float pen)) { fx += nx * pen; fz += nz * pen; if (p.state == "walk" && Random.value < .2f) Pick(p); }
            p.x = fx; p.z = fz; p.y = H(p.x, p.z);
            if (p.y < CarSim.WaterLevel - 1) { p.hp = 0; Die(p, 0, 0, "water"); }
        }
        // render
        var tr = p.go.transform;
        tr.position = new Vector3(-p.x, p.y, p.z);
        float want = (p.dead || p.state == "down") ? -tr.eulerAngles.y * Mathf.Deg2Rad : p.dir;
        float cur = -tr.eulerAngles.y * Mathf.Deg2Rad;
        cur += Mathf.DeltaAngle(cur * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad * Mathf.Min(1, dt * 10);
        tr.rotation = Quaternion.Euler(0, -cur * Mathf.Rad2Deg, 0);
        if (p.rig)
        {
            p.rig.SetVisible(visible);
            if (visible)
            {
                if (p.state == "down") p.rig.Animate(dt, 0, true, downTilt: -1.3f);
                else p.rig.Animate(dt, p.dead ? 0 : Mathf.Sqrt(p.vx * p.vx + p.vz * p.vz), p.dead, false, p.punchT > 0 ? 1 - p.punchT / .35f : 0, p.cop ? "pistol" : null);
            }
        }
    }

    public void Die(Ped p, float sx, float sz, string src)
    {
        if (p.dead) return;
        p.dead = true; p.state = "dead"; p.t = 12;
        float dx = p.x - sx, dz = p.z - sz, l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) l = 1;
        p.vx = dx / l * (src == "car" ? 5 : 2.5f); p.vz = dz / l * (src == "car" ? 5 : 2.5f);
        if (src == "water") p.t = 1;
        if (!p.cop && !p.gang && Random.value < .55f) Pickups.Drop("cash", p.x, p.z, 5 + Random.Range(0, 60));
    }

    // hurtPed (car, punch, gun)
    public void Hurt(Ped p, float d, float sx, float sz, string src, bool byPlayer)
    {
        if (p.dead) return;
        p.hp -= d;
        if (byPlayer) GameState.AddCrime(p.hp <= 0 ? 1.6f : .8f);
        if (p.hp <= 0) { Die(p, sx, sz, src); if (byPlayer) GameState.AddCrime(1.4f); }
        else if (src == "car")
        {
            p.state = "down"; p.t = 1.5f + Random.value * 2;
            float dx = p.x - sx, dz = p.z - sz, l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) l = 1;
            p.vx = dx / l * 4; p.vz = dz / l * 4; p.fx = sx; p.fz = sz;
        }
        else if (!p.cop) Flee(p, sx, sz, 10);
        if (src == "gun" || src == "punch")
            foreach (var o in peds) if (o.active && !o.dead && o != p && !o.cop && (o.x - p.x) * (o.x - p.x) + (o.z - p.z) * (o.z - p.z) < 400) Flee(o, p.x, p.z, 9);
    }

    // carHitPeds: anyone in the car's footprint at more than 2.2 m/s gets hit
    public void CarHitPeds(CarSim c, bool byPlayer)
    {
        float sp = c.Speed; if (sp < 1.5f) return;
        float sn = Mathf.Sin(c.h), cs = Mathf.Cos(c.h), hl = c.t.L / 2 + .2f, hw = c.t.W / 2 + .3f;
        foreach (var p in peds)
        {
            if (!p.active || p.dead || p.state == "down") continue;
            float dx = p.x - c.x, dz = p.z - c.z; if (dx * dx + dz * dz > 30) continue;
            if (c.y - p.y > 1.4f || p.y - c.y > 1.8f) continue;
            float lf = dx * sn + dz * cs, ll = dx * cs - dz * sn;
            if (Mathf.Abs(lf) < hl && Mathf.Abs(ll) < hw && sp > 2.2f) Hurt(p, sp * 7, c.x - c.vx * .1f, c.z - c.vz * .1f, "car", byPlayer);
        }
    }
}
