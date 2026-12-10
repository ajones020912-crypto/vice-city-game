using System.Collections.Generic;
using UnityEngine;

// Renders one CarSim: places the exported car model (game coords -> Unity: x flipped, heading negated),
// spins the wheels and steers the front wheel pivots, and gives the car a collider so the player can't walk through it.
// Also carries the game's per-car state used by traffic (mode, AI route, occupant) and recolours the body paint.
public class CarController : MonoBehaviour
{
    public CarSim sim;
    public string tk, mode = "parked", occ;   // mode: parked | traffic | player | cop | wreck
    public int color;
    public bool keep;
    public TrafficAI.AI ai;
    // damage (damageCar / explodeCar): hp from the car type, burning for 22 s after it explodes, wreck removed after 30 s
    public float hp = 100, fire, wreckT, smokeT;
    public bool dead, parkedCop;
    public int cops;                  // officers inside a police car, unloaded when it stops near you
    Light siren;

    struct Wheel { public Transform t; public Quaternion rest; }
    readonly List<Wheel> spin = new List<Wheel>(), steerPivots = new List<Wheel>();
    BoxCollider box;

    public void BindModel(Transform model)
    {
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("wheel_")) spin.Add(new Wheel { t = t, rest = t.localRotation });
            else if (t.name.StartsWith("wheelpiv_") && t.name.EndsWith("_F")) steerPivots.Add(new Wheel { t = t, rest = t.localRotation });
        }
        var paint = GameState.Hex(color);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            bool has = false;
            foreach (var m in r.sharedMaterials) if (m && m.name.StartsWith("paint")) has = true;
            if (!has) continue;
            foreach (var m in r.materials)
                if (m.name.StartsWith("paint"))
                {
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", paint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", paint);
                }
        }
    }

    // Pay 'n' Spray: new body colour
    public void Paint(int c)
    {
        color = c; var paint = GameState.Hex(c);
        foreach (var r in GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
                if (m.name.StartsWith("paint"))
                {
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", paint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", paint);
                }
    }

    // explodeCar: the body turns charred black
    public void Wreck()
    {
        var black = GameState.Hex(0x1a1a1a);
        foreach (var r in GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
            {
                if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", black);
                if (m.HasProperty("_Color")) m.SetColor("_Color", black);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black);
            }
        if (siren) siren.enabled = false;
    }

    // police light bar: alternating red / blue while the car is on a call
    public void Siren(bool on)
    {
        if (on && !siren)
        {
            siren = new GameObject("Siren").AddComponent<Light>();
            siren.type = LightType.Point; siren.range = 14; siren.intensity = 3.5f; siren.shadows = LightShadows.None;
            siren.transform.SetParent(transform, false); siren.transform.localPosition = new Vector3(0, 2f, 0);
        }
        if (!siren) return;
        siren.enabled = on;
        if (on) siren.color = Mathf.FloorToInt(GameState.time * 6) % 2 == 0 ? new Color(1, .1f, .15f) : new Color(.15f, .35f, 1);
    }

    void Awake()
    {
        box = gameObject.AddComponent<BoxCollider>();
    }

    public void Place()
    {
        if (sim == null) return;
        transform.position = new Vector3(-sim.x, sim.y, sim.z);
        transform.rotation = Quaternion.Euler(0, -sim.h * Mathf.Rad2Deg, 0);
        if (box) { box.size = new Vector3(sim.t.W, 1.4f, sim.t.L); box.center = new Vector3(0, .75f, 0); }
        float spinDeg = sim.wheelRot * Mathf.Rad2Deg, steerDeg = -sim.steer * Mathf.Rad2Deg;
        foreach (var w in spin) w.t.localRotation = w.rest * Quaternion.Euler(spinDeg, 0, 0);
        foreach (var p in steerPivots) p.t.localRotation = p.rest * Quaternion.Euler(0, steerDeg, 0);
    }
}
