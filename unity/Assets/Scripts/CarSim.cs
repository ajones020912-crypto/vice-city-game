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
    public bool boat;
}

public class CarSim
{
    public CarType t;
    public float x, y, z, h, vx, vz, yr, steer, wheelRot, lastAcc, vf, vl;
    public float thr, steerIn, hb; // inputs
    public bool braking, playerDriven;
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

    public void Step(float dt)
    {
        if (Surface == null) return;
        if (t.boat) { BoatStep(dt); return; }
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
