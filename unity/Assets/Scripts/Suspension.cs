using System.Collections.Generic;
using UnityEngine;

// SUSPENSION_V1 (port of js/suspension.js): a road car's body rides on springs above its wheels. It squats when you
// accelerate, dives under braking, leans out of corners and bobs after kerbs and crashes, while each wheel stays on the
// ground under it. Looks only: the driving physics is untouched. Only cars near the camera are simulated.
public class Suspension
{
    const float Range = 90, Travel = .11f;
    struct Wheel { public Transform t; public Vector3 rest; }   // rest: position in the car's own space
    readonly List<Wheel> wheels = new List<Wheel>();
    readonly Transform body;
    float h, vh, p, vp, r, vr, lastY, lastVy, lastVf, acc; bool live;

    // model: the holder of the car model, sitting unrotated at the car's origin
    public static Suspension Bind(Transform car, Transform model)
    {
        var s = new Suspension(model);
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("wheelpiv_")) s.wheels.Add(new Wheel { t = t, rest = car.InverseTransformPoint(t.position) });
        return s.wheels.Count == 4 ? s : null;
    }

    Suspension(Transform model) { body = model; }

    public void Update(Transform car, CarSim sim, bool dead)
    {
        var cam = Camera.main;
        if (dead || CarSim.Surface == null || (cam && (cam.transform.position - car.position).sqrMagnitude > Range * Range)) { Rest(car); return; }
        float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0) return;
        // w: spring speed (higher is firmer), z: damping (lower bounces more), roll / pitch: how far the body tips
        float w = 10, z = .36f, rollK = 1, pitchK = 1;
        switch (sim.t.key)
        {
            case "sports": case "rareCoupe": w = 14; z = .55f; rollK = .55f; pitchK = .6f; break;
            case "police": case "airportPolice": w = 11.5f; z = .45f; rollK = .8f; pitchK = .85f; break;
            case "suv": w = 8.5f; z = .32f; rollK = 1.3f; pitchK = 1.2f; break;
            case "van": w = 8; z = .34f; rollK = 1.4f; pitchK = 1.25f; break;
            case "swat": w = 9; z = .45f; rollK = 1.1f; break;
        }
        if (!live) { live = true; h = vh = p = vp = r = vr = acc = lastVy = 0; lastY = sim.y; lastVf = sim.vf; }

        float sn = Mathf.Sin(sim.h), cs = Mathf.Cos(sim.h), f = 0, b = 0, left = 0, right = 0;
        var ground = new float[4];
        for (int i = 0; i < 4; i++)
        {
            var q = wheels[i].rest; float gx = -q.x;   // game space has x the other way round
            ground[i] = Expressways.Ground(sim.x + sn * q.z + cs * gx, sim.z + cs * q.z - sn * gx, sim.y);
            if (q.z > 0) f += ground[i] / 2; else b += ground[i] / 2;
            if (gx > 0) left += ground[i] / 2; else right += ground[i] / 2;
        }
        acc += (Mathf.Clamp((sim.vf - lastVf) / dt, -28, 28) - acc) * Mathf.Min(1, dt * 12); lastVf = sim.vf;
        float tp = Mathf.Clamp(-Mathf.Atan2(f - b, sim.t.wb), -.3f, .3f) - Mathf.Clamp(acc * .0028f * pitchK, -.055f, .065f);
        float tr = Mathf.Clamp(Mathf.Atan2(left - right, sim.t.W - .4f), -.25f, .25f) + Mathf.Clamp(sim.vf * sim.yr * .0042f * rollK, -.085f, .085f);
        // the body lags behind sudden vertical changes of the car (kerbs, ramps, landings)
        float vy = Mathf.Clamp((sim.y - lastY) / dt, -5, 5);
        vh -= Mathf.Clamp(vy - lastVy, -2.5f, 2.5f) * .8f; lastY = sim.y; lastVy = vy;
        float k = w * w, d = 2 * z * w;
        vh += (-k * h - d * vh) * dt; h += vh * dt;
        if (h < -.08f || h > .1f) { h = Mathf.Clamp(h, -.08f, .1f); vh = 0; }
        vp += ((tp - p) * k - d * vp) * dt; p = Mathf.Clamp(p + vp * dt, -.34f, .34f);
        vr += ((tr - r) * k - d * vr) * dt; r = Mathf.Clamp(r + vr * dt, -.3f, .3f);

        var tilt = Quaternion.Euler(p * Mathf.Rad2Deg, 0, -r * Mathf.Rad2Deg);
        body.localRotation = tilt; body.localPosition = new Vector3(0, h, 0);
        for (int i = 0; i < 4; i++)
        {   // wheels ignore the body: each sits on its own patch of ground, within the spring travel
            var q = wheels[i].rest;
            float bodyOff = (tilt * q).y + h - q.y;
            float off = Mathf.Clamp(ground[i] - sim.y, bodyOff - Travel, bodyOff + Travel);
            wheels[i].t.position = car.TransformPoint(new Vector3(q.x, q.y + off, q.z));
        }
    }

    void Rest(Transform car)
    {
        if (!live) return;
        live = false;
        body.localRotation = Quaternion.identity; body.localPosition = Vector3.zero;
        foreach (var w in wheels) w.t.position = car.TransformPoint(w.rest);
    }
}
