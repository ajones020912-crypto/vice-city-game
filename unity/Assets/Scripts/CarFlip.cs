using UnityEngine;

// CAR_FLIP_V1 (port of js/car-flip.js): a hard enough hit throws a road car into the air and rolls it. It lands on its
// wheels, side or roof. CarSim.flip holds the state; CarSim.Step hands the car over to it while it is set.
public class CarFlip
{
    const float Need = 19, G = 12.7f, Quarter = Mathf.PI / 2;
    public float q, y;          // roll angle (the browser's chassis rotation.z) and height of the body's middle
    public bool rest;           // stopped on its side or roof
    float w, vy, t, cool, push; bool righting;

    public static float HalfHeight(CarType c)
    {
        switch (c.key) { case "van": case "swat": return 1.075f; case "suv": return .875f; case "sports": case "rareCoupe": return .6f; }
        return .725f;
    }
    static float Tippy(CarType c)
    {
        switch (c.key) { case "suv": return 1.15f; case "van": return 1.05f; case "swat": return .75f; case "sports": case "rareCoupe": return .85f; }
        return 1;
    }
    static float Support(float a, float b, float q) => Mathf.Abs(Mathf.Sin(q)) * a + Mathf.Abs(Mathf.Cos(q)) * b;
    static float Wrap(float q) => Mathf.Atan2(Mathf.Sin(q), Mathf.Cos(q));

    // imp: closing speed (m/s); (nx, nz): where the hit pushes this car; other: mass of what hit it (0 = a wall)
    public static bool Hit(CarSim s, float imp, float nx, float nz, float other)
    {
        if (s.t.boat || s.t.aircraft || s.t.bike || imp <= 0 || (s.flip != null && s.flip.cool > 0)) return false;
        float lat = nx * Mathf.Cos(s.h) - nz * Mathf.Sin(s.h);
        float mass = other > 0 ? Mathf.Clamp(other / s.t.mass, .5f, 1.8f) : 1;
        float score = imp * (.7f + .5f * Mathf.Min(1, Mathf.Abs(lat))) * Mathf.Sqrt(mass) * Tippy(s.t);
        if (score < Need) return false;
        float k = Mathf.Clamp01((score - Need) / 18), side = Mathf.Abs(lat) > .25f ? Mathf.Sign(lat) : Random.value < .5f ? 1 : -1;
        var f = s.flip ?? (s.flip = new CarFlip { y = HalfHeight(s.t) });
        f.w = -side * (4.6f + 6 * k); f.vy = 3.2f + 3 * k; f.t = 0; f.cool = .35f; f.rest = false; f.righting = false; f.push = 0;
        s.steer = 0;
        return true;
    }

    public void Step(CarSim s, float dt)
    {
        float a = s.t.W / 2, b = HalfHeight(s.t);
        cool -= dt;
        // the driver can only rock it back onto its wheels once it has stopped (an idle kept car rights itself)
        if (rest)
        {
            bool shove = s.playerDriven ? s.thr != 0 || s.steerIn != 0 : s.keepUpright;
            push = shove ? push + dt : 0;
            if (push > (s.playerDriven ? .8f : 3)) { righting = true; rest = false; }
        }
        float landed = 0; bool scrape = false;
        if (righting)
        {
            float a0 = Wrap(q), turn = 2.6f * dt;
            q = Mathf.Abs(a0) <= turn ? 0 : a0 - Mathf.Sign(a0) * turn; y = Support(a, b, q);
            if (q == 0) s.flip = null;
        }
        else if (!rest)
        {
            t += dt; vy -= G * dt; y += vy * dt; q += w * dt;
            float need = Support(a, b, q);
            if (y <= need)
            {
                if (vy < -3) { landed = -vy - 3; w *= .72f; }
                vy = vy < -2.5f ? -vy * .28f : 0; y = need;
            }
            if (y <= need + .03f)
            {
                float sn = Mathf.Sin(q), cs = Mathf.Cos(q), slope = System.Math.Sign(sn) * cs * a - System.Math.Sign(cs) * sn * b;
                w += -9.8f * slope / (.6f * (a * a + b * b)) * dt; w *= Mathf.Exp(-1.6f * dt);
                scrape = Mathf.Abs(Wrap(q)) > .9f;
                float flat = Mathf.Round(q / Quarter) * Quarter;
                if (t > 5 || (Mathf.Abs(w) < 1.2f && Mathf.Abs(q - flat) < .12f && vy == 0))
                {
                    q = Wrap(flat); w = 0; vy = 0; y = Support(a, b, q);
                    if (Mathf.Abs(q) < .1f) s.flip = null; else rest = true;
                }
            }
        }
        // slide to a stop: fast while the body is on the ground, barely slowed in the air
        float sp = s.Speed; bool air = !rest && !scrape && vy != 0;
        float keep = sp > 0 ? Mathf.Max(0, sp - (air ? 1 : 9) * dt) / sp : 0;
        s.vx *= keep; s.vz *= keep; s.yr *= Mathf.Exp(-(air ? .5f : 4) * dt);
        s.SlideStep(dt);
        s.landed = landed;
    }
}
