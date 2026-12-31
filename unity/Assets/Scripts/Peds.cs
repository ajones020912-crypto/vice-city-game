using System.Collections.Generic;
using UnityEngine;

// People, ported from the browser game's Ped class, hurtPed, updatePopulation and the gang code (index.html
// "PEDESTRIANS & COPS", "gangs"):
// - pedestrians appear on sidewalks 32-115 m from the player, wander along their heading, step out of the way of cars,
//   get knocked down or killed by cars, flee from danger (gunfire, punches), drop cash when they die, despawn past 150 m;
// - police officers (out of police cars) chase you: at one star they run up and arrest you (stand still within 1.9 m for
//   1.1 s = BUSTED), at two or more they shoot from up to 28 m;
// - Harbor Kings gang members roam Port Calusa and open fire when you come within 16 m or hurt one of them.
// Game coordinates throughout (Unity x = -game x).
public partial class Peds : MonoBehaviour
{
    public static Peds Instance { get; private set; }
    public Transform player;

    public class Ped
    {
        public GameObject go; public HumanRig rig; public string design;
        public bool active, dead, cop, gang, hostile, aimNow, mission;
        public string state = "idle", gun;
        public float x, y, z, vx, vz, dir, hp, t, tx, tz, speed = 1.4f, scale = 1, fx, fz, punchT, fireT, bust;
        public HumanModels.Look look; public object ride;   // TAXI_FARES_V1
        public Walk walk = new Walk();   // CROWD_V1 (PedCrowd.cs)
    }
    public readonly List<Ped> peds = new List<Ped>();
    float popT, gangWarn, arrestWarn, idleTalkT = 8f;
    const float SW = 1.4f;

    void Awake() { Instance = this; }

    public float PX => player ? -player.position.x : 0;
    public float PZ => player ? player.position.z : 0;
    float PY => player ? player.position.y - 1f : 0;
    static bool PlayerInCar => Vehicles.Instance && Vehicles.Instance.PlayerCar;

    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;

    void Update()
    {
        if (WorldLoader.Instance == null || !WorldLoader.Instance.Ready || !RoadNet.Ready) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        Population(dt);
        idleTalkT -= dt;
        if (idleTalkT <= 0)
        {
            idleTalkT = 14f + Random.value * 16f;
            if (!PlayerInCar && GameState.wanted == 0)
            {
                Ped best = null; float bd = 30f;
                foreach (var q in peds) if (q.active && !q.dead && !q.cop && !q.gang && !q.mission) { float d = Dist(q.x, q.z, PX, PZ); if (d < bd) { bd = d; best = q; } }
                if (best != null) Talk.Bark("idle", "ped" + best.GetHashCode(), "Pedestrian");
            }
        }
        for (int i = 0; i < peds.Count; i++) if (peds[i].active) UpdatePed(peds[i], dt);
    }

    // ---- population (updatePopulation, pickSidewalk, gangPopulation)
    void Population(float dt)
    {
        popT -= dt; if (popT > 0) return; popT = .35f;
        int target = new[] { 16, 26, 36, 44 }[Mathf.Clamp(GameState.quality, 0, 3)], n = 0, g = 0;
        foreach (var p in peds) { if (!p.active) continue; if (p.gang) { if (!p.dead) g++; } else if (!p.cop) n++; }
        if (Vehicles.InsideInterior) return;
        target = Mathf.RoundToInt(target * Density());
        if (n < target) { var s = PickSidewalk(); if (s.HasValue) { var p = Activate(s.Value.x, s.Value.y); if (p != null) Group(p, target - n - 1); } }
        if (RoadNet.ZoneName(PX, PZ) == "PORT CALUSA" && g < 6)
        {
            var q = PickSidewalk();
            if (q.HasValue && RoadNet.ZoneName(q.Value.x, q.Value.y) == "PORT CALUSA") ActivateGang(q.Value.x, q.Value.y);
        }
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

    // activatePed / activateGang: reuse an inactive person of the same model, else make one (pool limits as in the game)
    Ped Get(HumanModels.Look look, bool cop, bool gang)
    {
        int limit = cop ? 14 : gang ? 12 : 46, count = 0;
        foreach (var q in peds) if (q.cop == cop && q.gang == gang) count++;
        Ped p = peds.Find(q => !q.active && q.design == look.design && q.cop == cop && q.gang == gang);
        if (p == null)
        {
            if (count >= limit)
            {
                var old = peds.Find(q => !q.active && q.cop == cop && q.gang == gang); if (old == null) return null;
                Destroy(old.go); peds.Remove(old);
            }
            p = new Ped { design = look.design, cop = cop, gang = gang, go = new GameObject((cop ? "Cop " : gang ? "Gang " : "Ped ") + look.design) };
            p.go.transform.SetParent(transform, false);
            Spawn(p);
            peds.Add(p);
        }
        p.look = look;
        if (p.rig) HumanModels.Apply(p.rig, look);
        return p;
    }

    public Ped Activate(float x, float z)
    {
        var p = Get(HumanModels.RandomLook(x, z), false, false); if (p == null) return null;
        Init(p, x, z); return p;
    }

    // a ped with a fixed look (story characters in cutscenes)
    public Ped ActivateLook(float x, float z, HumanModels.Look look)
    {
        var p = Get(look, false, false); if (p == null) return null;
        Init(p, x, z); return p;
    }

    public Ped ActivateCop(float x, float z)
    {
        var p = Get(HumanModels.CopLook(), true, false); if (p == null) return null;
        Init(p, x, z); p.state = "chase"; p.speed = 6; return p;
    }

    public Ped ActivateGang(float x, float z)
    {
        var p = Get(HumanModels.GangLook(), false, true); if (p == null) return null;
        Init(p, x, z); p.state = "gang"; return p;
    }

    async void Spawn(Ped p)
    {
        var rig = await HumanModels.Spawn(p.design, p.go.transform);
        if (rig == null) return;
        p.rig = rig; HumanModels.Apply(rig, p.look); rig.SetVisible(p.active);
    }

    void Init(Ped p, float x, float z)
    {
        p.active = true; p.dead = false; p.x = x; p.z = z; p.y = H(x, z); p.vx = p.vz = 0; p.hp = p.cop ? 110 : 70; p.state = "walk"; p.t = 0; p.punchT = 0;
        p.fireT = Random.value; p.bust = 0; p.hostile = false; p.aimNow = false;
        if (p.gang) { p.scale = 1; p.hp = 90; p.speed = 1.2f + Random.value * .4f; p.gun = Random.value < .35f ? "smg" : "pistol"; }
        else if (p.cop) { p.scale = 1; p.gun = "pistol"; }
        else { p.speed = 1.1f + Random.value * .7f; p.scale = .93f + Random.value * .12f; p.gun = null; }
        p.go.transform.localScale = Vector3.one * p.scale; p.go.SetActive(true);
        if (p.rig) p.rig.SetVisible(true);
        p.dir = Random.value * Mathf.PI * 2; ResetWalk(p); Pick(p);
    }

    public void Kill(Ped p) { p.active = false; p.mission = false; p.go.SetActive(false); }
    public static System.Action GangDied;   // Turf War counts Harbor Kings kills

    void Pick(Ped p)
    {
        if (CrowdPick(p)) return;
        float a = p.dir + (Random.value < .3f ? (Random.value - .5f) * 2.4f : (Random.value - .5f) * .5f), d = 10 + Random.value * 24;
        p.tx = p.x + Mathf.Sin(a) * d; p.tz = p.z + Mathf.Cos(a) * d; p.t = d / p.speed + 2;
    }

    public void Flee(Ped p, float fx, float fz, float t = 8)
    {
        if (p.dead || p.cop || p.gang) return;
        p.state = "flee"; p.fx = fx; p.fz = fz; p.t = t; p.speed = 5.8f;
    }

    // after a respawn the police stop chasing (respawn in index.html)
    public void StandDown() { foreach (var p in peds) if (p.active && p.cop && !p.dead) { p.state = "walk"; p.speed = 1.3f; Pick(p); } }

    void UpdatePed(Ped p, float dt)
    {
        float px = PX, pz = PZ, d2 = (p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz);
        if (d2 > 150 * 150 && !p.mission) { Kill(p); return; }
        bool visible = d2 < 125 * 125, aim = false;
        CrowdThink(p, dt);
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
            if (p.t < 0)
            {
                if (p.gang) { p.state = "gang"; p.hostile = true; }
                else { p.state = "flee"; p.t = 8; p.speed = 5.8f; p.fx = p.x - p.vx; p.fz = p.z - p.vz; }
            }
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
                    if (rx * rx + rz * rz < 64) { float f = rx * c.vx + rz * c.vz; if (f > 0 && Mathf.Sqrt(rx * rx + rz * rz) < 7 && Mathf.Abs(rx * c.vz - rz * c.vx) < 2.4f * c.Speed) { Flee(p, c.x, c.z, 3); break; } }
                }
        }
        else if (p.state == "hail")
        {   // TAXI_FARES_V1: walk to the kerb, wait, then step to the taxi door
            float dx = p.tx - p.x, dz = p.tz - p.z, l = Mathf.Sqrt(dx * dx + dz * dz); p.t -= dt;
            if (l > .4f) { float v = Mathf.Max(1.6f, p.speed); p.vx = dx / l * v; p.vz = dz / l * v; p.dir = Mathf.Atan2(dx, dz); }
            else { p.vx = p.vz = 0; p.dir = Mathf.Atan2(p.fx - p.x, p.fz - p.z); }
            if (p.t < 0) { p.state = "walk"; Pick(p); }
        }
        else if (p.state == "chase") { CopUpdate(p, dt); aim = p.aimNow; }
        else if (p.state == "gang") { GangUpdate(p, dt); aim = p.aimNow; }
        if (!p.dead && p.state != "down")
        {
            p.x += p.vx * dt; p.z += p.vz * dt;
            float fx = p.x, fz = p.z;
            foreach (var col in WorldColliders.Query(p.x, p.z, .8f))
                if (WorldColliders.CircleBox(fx, fz, .35f, col, out float nx, out float nz, out float pen)) { fx += nx * pen; fz += nz * pen; if (p.state == "walk" && Random.value < .2f) Pick(p); }
            p.x = fx; p.z = fz; p.y = H(p.x, p.z);
            if (p.y < CarSim.WaterLevel - 1) { p.hp = 0; Die(p, 0, 0, "water"); }
        }
        CrowdAfter(p, dt);
        // render
        var tr = p.go.transform;
        tr.position = new Vector3(-p.x, p.y, p.z);
        float cur = -tr.eulerAngles.y * Mathf.Deg2Rad;
        float want = (p.dead || p.state == "down") ? cur : p.dir;
        cur += Mathf.DeltaAngle(cur * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad * Mathf.Min(1, dt * 10);
        tr.rotation = Quaternion.Euler(0, -cur * Mathf.Rad2Deg, 0);
        if (p.rig)
        {
            p.rig.SetVisible(visible);
            if (visible)
            {
                if (p.state == "down") p.rig.Animate(dt, 0, true, downTilt: -1.3f);
                else p.rig.Animate(dt, p.dead ? 0 : Mathf.Sqrt(p.vx * p.vx + p.vz * p.vz), p.dead, aim, p.punchT > 0 ? 1 - p.punchT / .35f : 0, p.gun);
            }
        }
    }

    // ---- Ped.gangUpdate
    void GangUpdate(Ped p, float dt)
    {
        float dx = PX - p.x, dz = PZ - p.z, d = Mathf.Sqrt(dx * dx + dz * dz); p.aimNow = false;
        bool alive = GameState.alive && !Vehicles.InsideInterior;
        if (!alive) p.hostile = false;
        if (!p.hostile && d < 16 && alive)
        {
            p.hostile = true;
            if (!(gangWarn > GameState.time)) { GameState.Toast("⚠ Harbor Kings turf — they're armed!", 2400); gangWarn = GameState.time + 25; }
        }
        if (p.hostile && d < 70)
        {
            p.dir = Mathf.Atan2(dx, dz);
            if (d > 11) { p.vx = dx / d * 4.2f; p.vz = dz / d * 4.2f; }
            else { float k = Mathf.Sin(GameState.time * .8f + p.x) * 1.6f; p.vx = Mathf.Cos(p.dir) * k; p.vz = -Mathf.Sin(p.dir) * k; }
            if (d < 40)
            {
                p.aimNow = true; p.fireT -= dt;
                if (p.fireT <= 0)
                {
                    p.fireT = (p.gun == "smg" ? .35f : .9f) + Random.value * .7f;
                    var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
                    float acc = Mathf.Clamp(1 - d / 45, .05f, .4f) * (car != null && car.sim.Speed > 10 ? .5f : 1);
                    MuzzleFlash(p);
                    if (Random.value < acc) { if (car != null) { Vehicles.Instance.DamageCar(car, 3, "shot"); GameState.HurtPlayer(1.5f); } else GameState.HurtPlayer(4 + Random.value * 3); if (car == null) PlayerBleeds(p); }
                }
            }
            return;
        }
        float ex = p.tx - p.x, ez = p.tz - p.z, l = Mathf.Sqrt(ex * ex + ez * ez); p.t -= dt;
        if (l < 1.5f || p.t < 0) { Pick(p); ex = p.tx - p.x; ez = p.tz - p.z; }
        float L = Mathf.Sqrt(ex * ex + ez * ez); if (L < 1e-4f) L = 1;
        p.vx = ex / L * p.speed; p.vz = ez / L * p.speed; p.dir = Mathf.Atan2(ex, ez);
    }

    // ---- Ped.copUpdate
    void CopUpdate(Ped p, float dt)
    {
        float dx = PX - p.x, dz = PZ - p.z, d = Mathf.Sqrt(dx * dx + dz * dz); p.aimNow = false; p.dir = Mathf.Atan2(dx, dz);
        bool inCar = PlayerInCar, alive = GameState.alive, inside = Vehicles.InsideInterior;
        if (GameState.wanted <= 0) { p.state = "walk"; p.speed = 1.3f; Pick(p); return; }
        if (GameState.wanted == 1)
        {
            float reach = 1.9f;
            if (inCar || inside || !alive || d > 60) { p.vx = p.vz = 0; p.bust = Mathf.Max(0, p.bust - dt); return; }
            if (d > reach - .5f) { p.vx = dx / d * 5.4f; p.vz = dz / d * 5.4f; } else p.vx = p.vz = 0;
            if (d < 4 && !(arrestWarn > GameState.time)) { GameState.Toast("👮 \"Police! Stay where you are!\"", 1800); arrestWarn = GameState.time + 6; }
            if (d < reach) { p.bust += dt; if (p.bust > 1.1f && !GameState.busted && Combat.Instance) Combat.Instance.Bust(); } else p.bust = Mathf.Max(0, p.bust - dt);
            return;
        }
        float stopD = inCar ? 6 : 11;
        if (d > stopD) { p.vx = dx / d * 6.2f; p.vz = dz / d * 6.2f; } else p.vx = p.vz = 0;
        if (d < 28 && alive && !inside)
        {
            p.aimNow = true; p.fireT -= dt;
            if (p.fireT <= 0)
            {
                p.fireT = (GameState.wanted >= 3 ? .7f : 1.2f) + Random.value * .6f;
                var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
                float acc = Mathf.Clamp(1 - d / 32, .05f, .5f) * (car != null && car.sim.Speed > 10 ? .5f : 1);
                MuzzleFlash(p);
                if (Random.value < acc) { if (car != null) { Vehicles.Instance.DamageCar(car, 3, "shot"); GameState.HurtPlayer(2); } else GameState.HurtPlayer(5 + Random.value * 3); if (car == null) PlayerBleeds(p); }
            }
        }
        if (d < 1.9f && !inCar && alive) { p.bust += dt; if (p.bust > 1.1f && !GameState.busted && Combat.Instance) Combat.Instance.Bust(); }
        else p.bust = Mathf.Max(0, p.bust - dt);
    }

    static void MuzzleFlash(Ped p)
    {
        FX.Emit(p.x + Mathf.Sin(p.dir) * .6f, p.y + 1.4f, p.z + Mathf.Cos(p.dir) * .6f, 0, 0, 0, .08f, .4f, .2f, FX.SPK, FX.SPK, 0, 1);
        Combat.GunSound(p.x, p.y, p.z);
    }

    // the player is hit on foot: a small spray away from the shooter
    void PlayerBleeds(Ped p)
    {
        if (!player) return;
        var at = new Vector3(-player.position.x, player.position.y + .35f, player.position.z);
        Gore.Shot(at, new Vector3(at.x - p.x, 0, at.z - p.z), false, .45f);
    }

    public void Die(Ped p, float sx, float sz, string src)
    {
        if (p.dead) return;
        p.dead = true; p.state = "dead"; p.t = 12; p.aimNow = false;
        if (p.gang) GangDied?.Invoke();
        float dx = p.x - sx, dz = p.z - sz, l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) l = 1;
        p.vx = dx / l * (src == "car" ? 5 : 2.5f); p.vz = dz / l * (src == "car" ? 5 : 2.5f);
        if (src == "water") p.t = 1;
        else { var pd = p; Gore.Pool(() => new Vector3(pd.x, pd.y, pd.z), pd.scale); }
        if (p.gang) { if (Random.value < .6f) Pickups.Drop("ammo", p.x, p.z, 15); Pickups.Drop("cash", p.x + .5f, p.z, 40 + Random.Range(0, 100)); }
        else if (p.cop) { if (Random.value < .7f) Pickups.Drop("ammo", p.x, p.z, 12); Pickups.Drop("cash", p.x + .5f, p.z, 30 + Random.Range(0, 80)); }
        else if (Random.value < .55f) Pickups.Drop("cash", p.x, p.z, 5 + Random.Range(0, 60));
    }

    void AlertGang(Ped p) { foreach (var g in peds) if (g.active && g.gang && !g.dead && Dist(g.x, g.z, p.x, p.z) < 45) { if (!g.hostile) Talk.Bark("gang", "ped" + g.GetHashCode(), "Gang member"); g.hostile = true; } }

    bool CopsNear(float r) { foreach (var c in peds) if (c.active && c.cop && !c.dead && Dist(c.x, c.z, PX, PZ) < r) return true; return false; }

    // hurtPed (car, punch, gun, blast)
    public void Hurt(Ped p, float d, float sx, float sz, string src, bool byPlayer)
    {
        if (p.dead) return;
        p.hp -= d;
        {
            float gx = p.x - sx, gz = p.z - sz, gl = Mathf.Max(.01f, Mathf.Sqrt(gx * gx + gz * gz)); var gd = new Vector3(gx / gl, 0, gz / gl);
            if (src == "punch") Gore.Punch(new Vector3(p.x, p.y + 1.55f, p.z), gd);
            else if (src == "car") Gore.RunOver(new Vector3(p.x, p.y, p.z), gd * (d / 7f));
            else if (src == "blast") Gore.Shot(new Vector3(p.x, p.y + 1.1f, p.z), gd + Vector3.up * .4f, true, 1.6f);
        }
        if (src != "water") { Talk.Grunt(p.hp <= 0 ? "die" : (d >= 25 || src == "car") ? "hurt" : "hit", "ped" + p.GetHashCode()); if (byPlayer && src == "punch") Talk.Grunt("effort", "player", .8f); }
        if (!p.cop && !p.mission) Talk.Bark(p.hp <= 0 ? "witness" : src == "car" ? "carhit" : p.gang ? "gang" : (byPlayer || src == "gun" || src == "punch") ? "hit" : "scared", "ped" + p.GetHashCode(), p.gang ? "Gang member" : "Pedestrian");
        if (byPlayer) { if (p.cop) GameState.AddCrime(src == "gun" || src == "punch" ? 3 : 2); else if (p.gang) AlertGang(p); else GameState.AddCrime(p.hp <= 0 ? 1.6f : .8f); }
        if (p.hp <= 0)
        {
            Die(p, sx, sz, src);
            if (byPlayer)
            {
                if (p.cop) GameState.AddCrime(6);
                else if (p.gang) { AlertGang(p); if (CopsNear(60)) GameState.AddCrime(.6f); }
                else GameState.AddCrime(1.4f);
            }
        }
        else if (src == "car")
        {
            p.state = "down"; p.t = 1.5f + Random.value * 2;
            float dx = p.x - sx, dz = p.z - sz, l = Mathf.Sqrt(dx * dx + dz * dz); if (l < 1e-4f) l = 1;
            p.vx = dx / l * 4; p.vz = dz / l * 4; p.fx = sx; p.fz = sz;
        }
        else if (!p.cop) Flee(p, sx, sz, 10);
        if (src == "gun" || src == "punch")
            foreach (var o in peds) if (o.active && !o.dead && o != p && !o.cop && !o.gang && (o.x - p.x) * (o.x - p.x) + (o.z - p.z) * (o.z - p.z) < 400) Flee(o, p.x, p.z, 9);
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
