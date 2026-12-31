using System;
using UnityEngine;

// Line-for-line port of the browser game's ground-vehicle model (stepCar in index.html), so cars handle the same.
// Everything here runs in the browser game's coordinates (x, z, heading h with forward = (sin h, cos h));
// CarController converts to Unity space (x flipped) for rendering.
[Serializable]
public class CarType
{
    public string key, name;
    public float L, W, wb, wr, mass, power, top, grip, steer, hp;
    public string[] colors;
    public bool boat, aircraft, bike;
    public bool heli, jetski;      // HELI_JETSKI_V1: the helicopter (an aircraft) and the jet ski (a boat)
    public int bikeStyle;          // motorbikes: 0 sport, 1 scooter, 2 dirt (rider pose)
    public float seatH, seatZ;     // motorbikes: seat height and its offset along the bike (Unity z, + forward)
    public FlyCfg fly;
}

// the browser game's flyCfg: acceleration, stall / rotation speeds, roll and pitch rates, bank limit, gear, size
[Serializable] public class FlyCfg { public float acc, vs, vr, roll, pitch, maxBank, half, len, flare; public bool retract; }

public class CarSim
{
    public CarType t;
    public float x, y, z, h, vx, vz, yr, steer, wheelRot, lastAcc, vf, vl;
    public float thr, steerIn, hb; // inputs
    public bool braking, playerDriven;
    public CarFlip flip;           // CAR_FLIP_V1: set while the car is rolling or lying on its side or roof
    public bool keepUpright;       // mission cars right themselves
    public float landed;           // how hard a rolling car hit the ground in the last Step
    public float hit;              // hardest wall impact (m/s) in the last Step, for crash damage
    public float hitX, hitZ, hitNx, hitNz;
    public float tyreMul = 1;      // spike strips pop the tyres (PoliceChase): less grip and pull until repaired   // where it hit (game space) and the surface normal, for dents
    public float Speed => Mathf.Sqrt(vx * vx + vz * vz);

    public static Func<float, float, float> Surface;   // game-space ground height (heightAt)
    public static float WaterLevel = -0.35f, WorldHalf = 8000f;
    public static float GripMul = 1f;   // wet roads (Weather.cs)

    readonly float[,] circles = new float[3, 2];

    // ground under (px, pz) for this car: the terrain, or an expressway deck within reach of its height
    float G(float px, float pz) => Expressways.Ground(px, pz, y);

    public float bobPitch, bobRoll;   // boats: wave motion, read by CarController.Place

    // boats: thrust and water drag, the hull grips sideways like a keel, it rides the waves at the water line, and
    // runs aground (heavy drag, no thrust) in shallows; the same building boxes stop it at the shore
    void BoatStep(float dt)
    {
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h);
        vf = vx * sn + vz * cs; vl = vx * cs - vz * sn;
        float depth = WaterLevel - Surface(x, z);
        bool afloat = depth > .45f;
        float a = afloat ? (thr > 0 ? t.power * thr * Mathf.Max(0, 1 - Mathf.Pow(Mathf.Max(vf, 0) / t.top, 2)) : thr < 0 ? t.power * .45f * thr : 0) : 0;
        a -= vf * Mathf.Abs(vf) * .006f + vf * (afloat ? .25f : 3.5f);
        vf += a * dt;
        vl *= Mathf.Exp(-(afloat ? 2.2f : 8f) * dt);
        float yrT = steerIn * t.steer * Mathf.Clamp(Mathf.Abs(vf) / 6f, 0, 1.4f) * Mathf.Sign(vf == 0 ? 1 : vf) * 1.6f;
        yr += (yrT - yr) * Mathf.Min(1f, dt * 3f);
        h += yr * dt;
        sn = Mathf.Sin(h); cs = Mathf.Cos(h);
        vx = vf * sn + vl * cs; vz = vf * cs - vl * sn;
        x += vx * dt; z += vz * dt;
        // ride on the water: bob with the waves, bow lifts as it planes, lean into turns
        float tm = Time.time, sea = .12f + .1f * Weather.Rain;
        float targetY = Mathf.Max(Surface(x, z) + .3f, WaterLevel + Mathf.Sin(tm * 1.3f + x * .05f) * sea);
        y = Mathf.Lerp(y, targetY, Mathf.Min(1, dt * 4));
        bobPitch = Mathf.Lerp(bobPitch, -Mathf.Clamp(vf / t.top, 0, 1) * .12f + Mathf.Sin(tm * 1.7f + z * .07f) * sea * .3f, dt * 3);
        bobRoll = Mathf.Lerp(bobRoll, -yr * .12f + Mathf.Sin(tm * 1.1f + x * .06f) * sea * .25f, dt * 3);
        if (t.jetski) { bobRoll = Mathf.Lerp(bobRoll, Mathf.Clamp(-yr * .55f * Mathf.Clamp01(Mathf.Abs(vf) / 10), -.6f, .6f), dt * 5); bobPitch -= .04f * Mathf.Clamp01(Mathf.Abs(vf) / 15) * dt * 3; }
        wheelRot = 0; braking = false;
        hit = 0; float r = t.W / 2f;
        Circles();
        for (int k = 0; k < 3; k++)
        {
            float px = circles[k, 0], pz = circles[k, 1];
            foreach (var col in WorldColliders.Query(px, pz, r + 1f))
            {
                if (!WorldColliders.CircleBox(px, pz, r, col, out float nx, out float nz, out float pen)) continue;
                x += nx * pen; z += nz * pen;
                float vn = vx * nx + vz * nz;
                if (vn < 0) { vx -= 1.4f * vn * nx; vz -= 1.4f * vn * nz; if (-vn > hit) { hit = -vn; hitX = px - nx * r; hitZ = pz - nz * r; hitNx = nx; hitNz = nz; } }
            }
        }
    }

    // ---- aircraft (port of the browser game's stepAircraft): throttle spools, the nose wheel steers on the ground and the
    // plane rotates past Vr; in the air it banks toward the stick (and levels itself), turns as g*tan(bank)/v, the flight
    // path follows the nose with authority growing with airspeed, it stalls below Vs, flares by itself close to the
    // ground, retracts its gear above 25 m, and a wingtip, nose or belly that meets the ground or a building crashes it.
    public float throttle, ap, bank, gam, gear = 1, airspeed, pitchIn, stallT; public bool airborne, flaps, crashed; public float crashImpact;
    public bool aiPilot, aiBrake; public float aiThrottle, aiPitch, aiSteer;   // AirTraffic's autopilot
    const float AirOff = .88f;   // the origin sits this far above the wheels
    void AirStep(float dt)
    {
        var F = t.fly; float g = 9.8f;
        float vs = F.vs * (flaps ? .82f : 1), vr = F.vr * (flaps ? .85f : 1);
        if (playerDriven) { if (thr > 0) throttle = Mathf.Min(1, throttle + .55f * dt); else if (thr < 0) throttle = Mathf.Max(0, throttle - .85f * dt); }
        else if (aiPilot) throttle = Mathf.Clamp01(aiThrottle);
        else throttle = Mathf.Max(0, throttle - dt);
        bool brake = playerDriven ? thr < 0 && throttle <= .01f : aiPilot && aiBrake;
        float ctlP = playerDriven ? pitchIn : aiPilot ? aiPitch : 0, ctlR = playerDriven ? steerIn : aiPilot ? aiSteer : 0;
        float k = F.acc / (t.top * t.top) * (flaps ? 1.35f : 1), v = airspeed;
        float auth = Mathf.Clamp01((v - vs * .4f) / (vs * .8f));
        if (!airborne)
        {
            v += (throttle * F.acc - k * v * Mathf.Abs(v) - (brake ? 8 : .45f) * Mathf.Sign(v)) * dt;
            if (Mathf.Abs(v) < .05f && throttle == 0) v = 0; if (v < 0) v = Mathf.Min(0, v + 2 * dt);
            h += ctlR * .6f * dt * Mathf.Clamp01(Mathf.Abs(v) / 3) * (Mathf.Abs(v) < vs ? 1 : .35f) * Mathf.Sign(v == 0 ? 1 : v);
            bank += (0 - bank) * Mathf.Min(1, dt * 6); gam = 0;
            ap += ((ctlP > 0 && v > vr * .8f ? .17f : 0) - ap) * Mathf.Min(1, dt * 2.2f);
            if (ap > .11f && v >= vr) { airborne = true; gam = .07f; }
        }
        else
        {
            float target = -ctlR * F.maxBank; bank += Mathf.Clamp(target - bank, -F.roll * dt, F.roll * dt) * (ctlR != 0 ? 1 : .85f);
            if (ctlP != 0) ap += ctlP * F.pitch * (.35f + .65f * auth) * dt; else ap += (0 - ap) * Mathf.Min(1, dt * .7f);
            ap = Mathf.Clamp(ap, -.75f, .7f);
            float turn = g * Mathf.Tan(Mathf.Clamp(-bank, -1.3f, 1.3f)) / Mathf.Max(v, 14); h += turn * dt * (.25f + .75f * auth);
            gam += (ap - gam) * Mathf.Min(1, dt * (.6f + 2.2f * auth)); gam -= (1 / Mathf.Max(.3f, Mathf.Cos(bank)) - 1) * .05f * dt;
            if (v < vs) { float s2 = 1 - v / vs; gam -= s2 * 1.4f * dt; ap -= s2 * 1f * dt; stallT = .4f; } else stallT = Mathf.Max(0, stallT - dt);
            gam = Mathf.Clamp(gam, -1.25f, .85f);
            v += (throttle * F.acc - k * v * v - g * Mathf.Sin(gam)) * dt; v = Mathf.Max(4, v);
            if (y > 700 && gam > 0) gam *= .9f;
            float altNow = y - (Surface(x, z) + AirOff); bool controlled = -vyAir < 9;
            if (aiPilot) ctlP = aiPitch;
            float flare = F.flare > 0 ? F.flare : 1;
            if (controlled && altNow < 12 && ctlP == 0 && throttle < .6f)
            { float maxSink = (1.5f + Mathf.Max(0, altNow) * .35f) * flare, g0 = -Mathf.Asin(Mathf.Clamp(maxSink / Mathf.Max(v, 1), 0, .5f)); gam += (g0 - gam) * Mathf.Min(1, dt * 3); ap += ((g0 + .06f) - ap) * Mathf.Min(1, dt * 3); }
            if (altNow < 15 && ctlR == 0) bank += (0 - bank) * Mathf.Min(1, dt * 2.5f);
            if (altNow < 10) { float lim = .3f + Mathf.Max(0, altNow) * .04f; bank = Mathf.Clamp(bank, -lim, lim); }
        }
        float hv = v * Mathf.Cos(gam); vyAir = airborne ? v * Mathf.Sin(gam) : 0;
        vx = Mathf.Sin(h) * hv; vz = Mathf.Cos(h) * hv; vf = hv; vl = 0; airspeed = v; braking = brake;
        x += vx * dt; z += vz * dt; y += vyAir * dt;
        float gnd = Surface(x, z) + AirOff;
        hit = 0;
        if (airborne || Mathf.Abs(v) > 1.5f) AirHitWorld(F);
        if (crashed) return;
        if (!airborne) y = gnd;
        else
        {
            float alt0 = y - gnd, wingY = t.key == "propPlane" ? 1.1f : .15f;
            float tipClear = alt0 + AirOff + wingY - Mathf.Abs(Mathf.Sin(bank)) * F.half, noseClear = alt0 + AirOff + .35f - Mathf.Max(0, Mathf.Sin(-ap)) * F.len;
            if (tipClear <= 0 || noseClear <= 0 || alt0 <= 0)
            {
                float sink = -vyAir; bool gearOK = !F.retract || gear > .9f, onLand = Surface(x, z) > WaterLevel - .1f;
                if (sink < 7 && Mathf.Abs(bank) < .5f && ap > -.3f && gearOK && onLand && tipClear > 0)
                {
                    if (sink > 4) { hit = (sink - 4) * 2.5f; hitX = x; hitZ = z; hitNx = 0; hitNz = 0; }
                    airborne = false; y = gnd; gam = 0; vyAir = 0; ap = Mathf.Max(0, ap * .5f); bank = 0;
                }
                else Crash(Mathf.Max(sink, 4) + hv * (gearOK ? .25f : .5f));
            }
        }
        float alt = y - gnd; gear += ((F.retract && airborne && alt > 25 ? 0 : 1) - gear) * Mathf.Min(1, dt * (alt < 40 ? 2.2f : .8f));
    }
    float vyAir;
    public float VerticalSpeed => vyAir;

    void AirHitWorld(FlyCfg F)
    {
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h), cb = Mathf.Cos(bank), sb = Mathf.Sin(bank);
        float[,] pts = { { 0, F.len, 0 }, { F.half * cb, 0, -F.half * sb }, { -F.half * cb, 0, F.half * sb } };
        for (int i = 0; i < 3; i++)
        {
            float lat = pts[i, 0], fw = pts[i, 1], dy = pts[i, 2];
            float px = x + sn * fw + cs * lat, pz = z + cs * fw - sn * lat, py = y + dy + Mathf.Sin(ap) * fw;
            foreach (var col in WorldColliders.Query(px, pz, .6f))
            {
                if (px < col.x0 - .3f || px > col.x1 + .3f || pz < col.z0 - .3f || pz > col.z1 + .3f) continue;
                if (py > Surface(px, pz) + col.h) continue;
                Crash(Mathf.Max(8, airspeed * .5f)); hitX = px; hitZ = pz; return;
            }
        }
    }

    void Crash(float impact)
    {
        hit = Mathf.Max(hit, impact); hitX = x; hitZ = z; hitNx = -Mathf.Sin(h); hitNz = -Mathf.Cos(h);
        crashImpact = impact;
        if (impact > 18) crashed = true;                   // a truly hard hit is not survivable
        airspeed *= .3f; if (!crashed) { airborne = false; y = Surface(x, z) + AirOff; gam = 0; bank = 0; ap = 0; }
    }

    // ---- helicopter (port of the browser game's stepHeli, HELI_JETSKI_V1): the rotor spools up while someone is at the
    // controls; pitchIn (Space / Shift) climbs and descends and letting go holds the height; thr (W/S) tilts the nose to
    // fly forward and back; steerIn (A/D) turns. It sets down gently on the ground, a helipad or a flat roof (slow,
    // level, sinking slowly, with a landing assist near the ground); a hard landing, a fast hit on a wall or the water
    // wrecks it.
    public float rpm; public bool onRoof;
    public static readonly System.Collections.Generic.List<Vector3> Pads = new System.Collections.Generic.List<Vector3>();   // game space (x, top y, z)
    const float RotorR = 5.3f;

    public float HeliGround(float px, float pz, float py, out bool roof)
    {
        float g = Mathf.Max(Surface(px, pz), Expressways.Ground(px, pz, py)); roof = false;
        foreach (var p in Pads) if ((px - p.x) * (px - p.x) + (pz - p.z) * (pz - p.z) < 7.6f * 7.6f && py >= p.y - .9f) g = Mathf.Max(g, p.y);
        foreach (var col in WorldColliders.Query(px, pz, .5f))
        {
            if (px < col.x0 || px > col.x1 || pz < col.z0 || pz > col.z1 || col.x1 - col.x0 < 2.5f || col.z1 - col.z0 < 2.5f) continue;
            float top = Surface(px, pz) + col.h;
            if (top > g && py >= top - .9f) { g = top; roof = true; }
        }
        return g;
    }

    void HeliStep(float dt)
    {
        float g = 9.8f;
        float up = playerDriven ? pitchIn : 0, fw = playerDriven ? thr : 0, turn = playerDriven ? steerIn : 0;
        rpm += Mathf.Clamp((playerDriven ? 1 : 0) - rpm, -.22f * dt, .32f * dt); throttle = rpm;
        float power = Mathf.Clamp01((rpm - .75f) / .25f);
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h);
        vf = vx * sn + vz * cs; vl = vx * cs - vz * sn;
        hit = 0;
        float g0 = HeliGround(x, z, y, out bool roof0);
        if (!airborne)
        {
            y = g0; onRoof = roof0; vf *= Mathf.Exp(-4 * dt); vl *= Mathf.Exp(-4 * dt); vyAir = 0; yr = 0;
            ap += (0 - ap) * Mathf.Min(1, dt * 4); bank += (0 - bank) * Mathf.Min(1, dt * 4);
            if (up > 0 && power >= 1) { airborne = true; vyAir = 1.5f; y += .05f; }
        }
        else
        {
            float spd = Mathf.Sqrt(vf * vf + vl * vl);
            ap += (-fw * .3f - ap) * Mathf.Min(1, dt * 2.2f);
            yr += (turn * 1.15f - yr) * Mathf.Min(1, dt * 3); h += yr * dt * power;
            bank += (-turn * .12f - yr * Mathf.Clamp01(spd / 30) * .28f - bank) * Mathf.Min(1, dt * 3);
            vf += (Mathf.Sin(-ap) * g * 4.4f * power - vf * .32f) * dt; vl *= Mathf.Exp(-1.8f * dt);
            float tvy = up > 0 ? 9 : up < 0 ? -7 : 0;
            vyAir += (power * tvy - (1 - power) * g * 2 - vyAir) * Mathf.Min(1, dt * (power > .5f ? 2.2f : .8f));
            float agl = y - HeliGround(x, z, y, out _);
            if (power > .5f && agl < 10 && vyAir < 0) vyAir = Mathf.Max(vyAir, -(1.4f + Mathf.Max(0, agl) * .55f));
            if (y > 650 && vyAir > 0) vyAir *= .8f;
        }
        sn = Mathf.Sin(h); cs = Mathf.Cos(h);
        vx = vf * sn + vl * cs; vz = vf * cs - vl * sn; airspeed = Mathf.Sqrt(vx * vx + vz * vz);
        x += vx * dt; z += vz * dt; if (airborne) y += vyAir * dt;
        x = Mathf.Clamp(x, -WorldHalf + 150, WorldHalf - 150); z = Mathf.Clamp(z, -WorldHalf + 150, WorldHalf - 150);
        if (!airborne) return;
        HeliHitWorld(); if (crashed) return;
        float g1 = HeliGround(x, z, y, out bool roof1);
        bool wet = Surface(x, z) < WaterLevel - .2f && !roof1;
        float floor = wet ? WaterLevel : g1;
        if (y > floor) return;
        float sink = -vyAir, hs = airspeed;
        if (!wet && sink < 5 && hs < 13 && Mathf.Abs(bank) < .4f && Mathf.Abs(ap) < .38f)
        {
            if (sink > 3) { hit = (sink - 3) * 2.5f; hitX = x; hitZ = z; hitNx = 0; hitNz = 0; }
            airborne = false; y = g1; vyAir = 0; onRoof = roof1;
        }
        else
        {
            float impact = Mathf.Max(sink * 2.2f, 10) + hs * .9f;
            y = floor; hit = Mathf.Max(hit, impact * .4f); hitX = x; hitZ = z; hitNx = -sn; hitNz = -cs; crashImpact = impact;
            if (wet || impact > 25) crashed = true;
            else { airborne = false; vyAir = 0; vx *= .3f; vz *= .3f; }
        }
    }

    // the rotor tips, nose and tail against buildings: a slow bump pushes it off, a fast one wrecks it
    void HeliHitWorld()
    {
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h), R = RotorR * .92f;
        float[,] pts = { { 0, 2.8f, 1.3f }, { 0, -7, 2.3f }, { R, 0, 3.2f }, { -R, 0, 3.2f }, { 0, R, 3.2f }, { 0, -R, 3.2f } };
        for (int i = 0; i < 6; i++)
        {
            float lat = pts[i, 0], fw = pts[i, 1], dy = pts[i, 2];
            float px = x + sn * fw + cs * lat, pz = z + cs * fw - sn * lat, py = y + dy;
            foreach (var col in WorldColliders.Query(px, pz, .6f))
            {
                if (px < col.x0 - .2f || px > col.x1 + .2f || pz < col.z0 - .2f || pz > col.z1 + .2f) continue;
                float top = Surface(px, pz) + col.h;
                if (py > top || y >= top - .9f) continue;
                float nx = -sn, nz = -cs, pen = 0;
                if (WorldColliders.CircleBox(px, pz, .3f, col, out float cnx, out float cnz, out float cpen)) { nx = cnx; nz = cnz; pen = cpen; }
                float into = Mathf.Max(0, -(vx * nx + vz * nz));
                x += nx * (pen + .15f); z += nz * (pen + .15f);
                if (into > 7) { hit = into * 1.4f * .4f; hitX = px; hitZ = pz; hitNx = nx; hitNz = nz; crashImpact = into * 1.4f; if (into * 1.4f > 25) crashed = true; vyAir = Mathf.Min(vyAir, -2); }
                float vn = vx * nx + vz * nz; if (vn < 0) { vx -= 1.5f * vn * nx; vz -= 1.5f * vn * nz; }
                return;
            }
        }
    }

    public void Step(float dt)
    {
        if (Surface == null) return;
        if (t.boat) { BoatStep(dt); return; }
        if (t.aircraft && t.heli && !crashed) { HeliStep(dt); return; }
        if (t.aircraft) { if (!crashed) AirStep(dt); else { airspeed = Mathf.Max(0, airspeed - 12 * dt); vx *= .95f; vz *= .95f; y = Mathf.Max(Surface(x, z) + .3f, y - 9 * dt); x += vx * dt; z += vz * dt; } return; }
        landed = 0;
        if (flip != null) { flip.Step(this, dt); return; }
        float oldX = x, oldZ = z;
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h);
        vf = vx * sn + vz * cs; vl = vx * cs - vz * sn;
        float a = 0f;
        float water = WaterLevel - G(x, z);
        float wetDrag = water > .15f ? 1f + Mathf.Min(water, 1.5f) * 1.6f : 1f;

        if (thr > 0)
        {
            if (vf < -.4f) a = 24f;
            else a = (t.power * tyreMul * thr * Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Max(vf, 0f) / t.top, 2.3f)) + (vf < 6f ? 2.2f * thr : 0f)) / wetDrag;
        }
        else if (thr < 0)
        {
            if (vf > .4f) a = -27f * -thr;
            else a = -(7f * -thr) * Mathf.Max(0f, 1f - (-vf) / 11f);
        }
        else if (Mathf.Abs(vf) > .01f) a = -Mathf.Sign(vf) * Mathf.Min(Mathf.Abs(vf) / dt, 1.4f);

        braking = (thr < 0 && vf > .4f) || (thr > 0 && vf < -.4f) || hb > 0;
        if (hb > 0 && Mathf.Abs(vf) > .01f) a -= Mathf.Sign(vf) * Mathf.Min(Mathf.Abs(vf) / dt, 11f);
        a -= vf * Mathf.Abs(vf) * .0012f; a -= vf * (wetDrag - 1f) * .9f;
        float gF = (G(x + sn * t.wb / 2f, z + cs * t.wb / 2f) - G(x - sn * t.wb / 2f, z - cs * t.wb / 2f)) / t.wb;
        a -= 9.8f * gF * .8f;
        vf += a * dt; lastAcc = a;

        float slip = Mathf.Abs(vl) / (Mathf.Abs(vf) + 3f);
        float gr = t.grip * GripMul * (.4f + .6f * tyreMul) * (hb > 0 && Mathf.Abs(vf) > 3f ? .13f : 1f) / (1f + slip * 1.1f) / (wetDrag > 1f ? 1.3f : 1f);
        vl *= Mathf.Exp(-gr * dt);
        float maxS = t.steer / (1f + Mathf.Abs(vf) * .08f);
        steer += (steerIn * maxS - steer) * Mathf.Min(1f, dt * 7f);
        float yrT = vf * Mathf.Tan(steer) / t.wb;
        if (hb > 0 && Mathf.Abs(vf) > 3f) yrT *= 1.7f;
        yrT = Mathf.Clamp(yrT, -2.6f, 2.6f);
        yr += (yrT - yr) * Mathf.Min(1f, dt * (hb > 0 ? 5f : 11f));
        vx = vf * sn + vl * cs; vz = vf * cs - vl * sn;
        x += vx * dt; z += vz * dt; h += yr * dt;

        // ride height: highest support under the four wheels and centre
        sn = Mathf.Sin(h); cs = Mathf.Cos(h);
        float wbh = t.wb / 2f, hw = t.W / 2f;
        Expressways.Edge(this, oldX, oldZ, hw);
        float hC = G(x, z);
        float hFL = G(x + sn * wbh + cs * hw, z + cs * wbh - sn * hw), hFR = G(x + sn * wbh - cs * hw, z + cs * wbh + sn * hw);
        float hBL = G(x - sn * wbh + cs * hw, z - cs * wbh - sn * hw), hBR = G(x - sn * wbh - cs * hw, z - cs * wbh + sn * hw);
        float hF = (hFL + hFR) * .5f, hB = (hBL + hBR) * .5f, hL = (hFL + hBL) * .5f, hR = (hFR + hBR) * .5f;
        float targetY = Mathf.Max(Mathf.Max(hC, hF), Mathf.Max(Mathf.Max(hB, hL), Mathf.Max(hR, (hFL + hFR + hBL + hBR) * .25f)));
        if (y < targetY - .02f) y = targetY; else y = Mathf.Lerp(y, targetY, Mathf.Min(1f, dt * 22f));
        wheelRot += vf / t.wr * dt;

        // static collisions against the game's building boxes
        Circles();
        float r = hw + .08f; hit = 0;
        float above = y - Surface(x, z);    // up on a deck: the boxes underneath (piers, low roofs) don't reach
        for (int k = 0; k < 3; k++)
        {
            float px = circles[k, 0], pz = circles[k, 1];
            foreach (var col in WorldColliders.Query(px, pz, r + 1f))
            {
                if (above > col.h - .2f) continue;
                if (!WorldColliders.CircleBox(px, pz, r, col, out float nx, out float nz, out float pen)) continue;
                x += nx * pen; z += nz * pen; px += nx * pen; pz += nz * pen;
                float vn = vx * nx + vz * nz;
                if (vn < 0)
                {
                    vx -= 1.3f * vn * nx; vz -= 1.3f * vn * nz; vx *= .985f; vz *= .985f;
                    float imp = -vn; if (imp > hit) { hitX = px - nx * r; hitZ = pz - nz * r; hitNx = nx; hitNz = nz; }
                    hit = Mathf.Max(hit, imp); float nl = nx * cs - nz * sn, off = (k - 1) * -(t.L / 2f - .95f);
                    yr += off * nl * imp * .035f;
                }
            }
        }
        x = Mathf.Clamp(x, -WorldHalf + 150f, WorldHalf - 150f);
        z = Mathf.Clamp(z, -WorldHalf + 150f, WorldHalf - 150f);
    }

    // CAR_FLIP_V1: movement while rolling: slide, stay on the ground and bounce off walls, no tyres
    public void SlideStep(float dt)
    {
        float oldX = x, oldZ = z, hw = t.W / 2f, r = hw + .08f;
        x += vx * dt; z += vz * dt; h += yr * dt; vf = vx * Mathf.Sin(h) + vz * Mathf.Cos(h); vl = 0; braking = false; hit = 0;
        Expressways.Edge(this, oldX, oldZ, hw);
        float g = G(x, z); y = y < g ? g : Mathf.Lerp(y, g, Mathf.Min(1, dt * 10));
        float above = y - Surface(x, z);
        Circles();
        for (int k = 0; k < 3; k++)
        {
            float px = circles[k, 0], pz = circles[k, 1];
            foreach (var col in WorldColliders.Query(px, pz, r + 1f))
            {
                if (above > col.h - .2f) continue;
                if (!WorldColliders.CircleBox(px, pz, r, col, out float nx, out float nz, out float pen)) continue;
                x += nx * pen; z += nz * pen; px += nx * pen; pz += nz * pen;
                float vn = vx * nx + vz * nz;
                if (vn < 0) { vx -= 1.3f * vn * nx; vz -= 1.3f * vn * nz; if (-vn > hit) { hit = -vn; hitX = px - nx * r; hitZ = pz - nz * r; hitNx = nx; hitNz = nz; } }
            }
        }
        x = Mathf.Clamp(x, -WorldHalf + 150f, WorldHalf - 150f);
        z = Mathf.Clamp(z, -WorldHalf + 150f, WorldHalf - 150f);
    }

    public float[,] Circles()
    {
        float sn = Mathf.Sin(h), cs = Mathf.Cos(h), o = t.L / 2f - .95f;
        circles[0, 0] = x + sn * o; circles[0, 1] = z + cs * o;
        circles[1, 0] = x; circles[1, 1] = z;
        circles[2, 0] = x - sn * o; circles[2, 1] = z - cs * o;
        return circles;
    }

    // Port of carCarCollide: three circles per car, mass-weighted push apart and impulse.
    // last car-to-car contact (game space): the point and the normal pointing from b to a
    public static float CX, CZ, CNx, CNz;
    public static float Collide(CarSim a, CarSim b)
    {
        float imp = 0, dx = b.x - a.x, dz = b.z - a.z;
        if (dx * dx + dz * dz > 36f || Mathf.Abs(a.y - b.y) > 1.8f) return 0;
        var ca = (float[,])a.Circles().Clone(); var cb = b.Circles();
        float r = a.t.W / 2f + b.t.W / 2f + .16f;
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                float nx = ca[i, 0] - cb[j, 0], nz = ca[i, 1] - cb[j, 1], d = Mathf.Sqrt(nx * nx + nz * nz);
                if (d >= r || d < 1e-4f) continue;
                nx /= d; nz /= d;
                float pen = (r - d) * .5f, ma = a.t.mass, mb = b.t.mass, ta = mb / (ma + mb), tb = ma / (ma + mb);
                a.x += nx * pen * ta; a.z += nz * pen * ta; b.x -= nx * pen * tb; b.z -= nz * pen * tb;
                float vrel = (a.vx - b.vx) * nx + (a.vz - b.vz) * nz;
                if (vrel < 0)
                {
                    if (-vrel > imp) { CX = (ca[i, 0] + cb[j, 0]) * .5f; CZ = (ca[i, 1] + cb[j, 1]) * .5f; CNx = nx; CNz = nz; }
                    imp = Mathf.Max(imp, -vrel);
                    float j2 = -1.25f * vrel / (1f / ma + 1f / mb);
                    a.vx += j2 / ma * nx; a.vz += j2 / ma * nz; b.vx -= j2 / mb * nx; b.vz -= j2 / mb * nz;
                }
            }
        return imp;
    }
}
