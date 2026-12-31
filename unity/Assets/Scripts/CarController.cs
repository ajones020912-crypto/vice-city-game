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
    public string planeLivery;   // aircraft: which exported livery model to load
    public System.Action<CarController, float> driver;   // a custom AI (SideJobs' street racers)
    public TrafficAI.AI ai;
    // damage (damageCar / explodeCar): hp from the car type, burning for 22 s after it explodes, wreck removed after 30 s
    public float hp = 100, fire, wreckT, smokeT;
    public bool dead, parkedCop;
    public bool suspect;              // a fleeing suspect (PoliceChase.Chase): shooting or ramming it isn't a crime
    public int cops;                  // officers inside a police car, unloaded when it stops near you
    Light siren;

    struct Wheel { public Transform t; public Quaternion rest; }
    readonly List<Wheel> spin = new List<Wheel>(), steerPivots = new List<Wheel>();
    BoxCollider box;
    Suspension susp;                  // SUSPENSION_V1: road cars only
    // motorbikes: lean into turns, and the front wheel lifts in a wheelie (0-1, set by Vehicles from Shift)
    public float wheelie; public float Lean { get; private set; } float prevH = 999;

    // Realism: the models' own wheels are swapped for one detailed wheel (real/cars/wheel.glb: axle along X, outer
    // face -X after glTFast's mirror, tyre 0.69 m across, 0.25 m wide), fitted to each wheel's size and side.
    public void FitWheels(GameObject tpl)
    {
        if (tpl == null) return;
        foreach (var w in spin)
        {
            var rs = w.t.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length == 0) continue;
            Vector3 lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(c));
                    lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                }
            }
            if (lo.x > hi.x) continue;
            Vector3 size = hi - lo, ctr = (hi + lo) / 2;
            bool axX = size.x <= size.z;
            float width = axX ? size.x : size.z, dia = Mathf.Max(size.y, axX ? size.z : size.x);
            if (dia < .2f) continue;
            Vector3 axis = axX ? Vector3.right : Vector3.forward;
            float side = Mathf.Sign(axX ? ctr.x : ctr.z); if (side == 0) side = 1;
            foreach (var r in rs) r.enabled = false;
            var g = Instantiate(tpl, w.t, false); g.name = "wheelFit"; g.SetActive(true);
            g.transform.position = transform.TransformPoint(ctr);
            g.transform.rotation = Quaternion.FromToRotation(Vector3.left, transform.TransformDirection(axis * side));
            float ps = Mathf.Max(1e-4f, w.t.lossyScale.y), radial = dia / .69f;
            g.transform.localScale = new Vector3(Mathf.Clamp(width / .25f, radial * .6f, radial * 1.5f), radial, radial) / ps;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.enabled = true; }
        }
    }

    public void BindModel(Transform model)
    {
        modelRoot = model; parts = null;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("wheel_")) spin.Add(new Wheel { t = t, rest = t.localRotation });
            else if (t.name.StartsWith("wheelpiv_") && t.name.EndsWith("_F")) steerPivots.Add(new Wheel { t = t, rest = t.localRotation });
            else if (t.name == "heli-rotor") rotorT = t; else if (t.name == "heli-trot") tailRotorT = t;   // HELI_JETSKI_V1
        }
        if (sim != null && !sim.t.boat && !sim.t.aircraft && !sim.t.bike) susp = Suspension.Bind(transform, model);
        var paint = GameState.Hex(color);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            // the concept car's glass is nearly clear without the browser's reflections, and its white seats glare
            foreach (var m in r.sharedMaterials)
            {
                if (!m || !m.HasProperty("baseColorFactor")) continue;
                if (m.name.StartsWith("Glass")) m.SetColor("baseColorFactor", new Color(.025f, .032f, .04f, .8f));
                else if (m.name.StartsWith("Interior 3 Pearl")) m.SetColor("baseColorFactor", new Color(.06f, .06f, .065f, 1));
            }
            bool has = false;
            foreach (var m in r.sharedMaterials) if (m && m.name.StartsWith("paint")) has = true;
            if (!has) continue;
            foreach (var m in r.materials)
                if (m.name.StartsWith("paint"))
                {
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", paint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", paint);
                    Clearcoat(m);
                }
        }
    }

    // CAR_CLEARCOAT_V1: a high-gloss lacquer finish. glTFast's built-in shader has no second coat layer, so the paint
    // itself is made smooth enough to mirror the sky.
    public static void Clearcoat(Material m)
    {
        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", .08f);
        if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", .35f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .92f);
    }

    // ---- dents (port of the browser's crumpleParts / crumpleCrash): the body panels bend in at the contact point,
    // the hood or trunk buckles up, and the shape morphs in over 0.16 s. Wheels are left alone. Repair restores it.
    class Part { public Mesh mesh; public Vector3[] baseV, from, to, cur; public Matrix4x4 toCar, fromCar; }
    List<Part> parts; Transform modelRoot; float lastDent = -99, morphStart = -1; bool dented;

    List<Part> Parts()
    {
        if (parts != null) return parts;
        parts = new List<Part>();
        if (!modelRoot) return parts;
        foreach (var mf in modelRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            bool wheel = false;
            for (var t = mf.transform; t && t != modelRoot; t = t.parent) if (t.name.StartsWith("wheel")) { wheel = true; break; }
            if (wheel || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
            var mesh = mf.mesh;                        // this car's own copy
            mesh.MarkDynamic();
            var v = mesh.vertices;
            var toCar = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            parts.Add(new Part { mesh = mesh, baseV = v, cur = (Vector3[])v.Clone(), toCar = toCar, fromCar = toCar.inverse });
        }
        return parts;
    }

    // imp: impact speed (m/s); (px, pz) contact point and (nx, nz) the normal pushing this car away, game space
    public void Crumple(float imp, float px, float pz, float nx, float nz, bool hasContact)
    {
        if (dead || imp <= 1 || sim == null) return;
        var cam = Camera.main; if (cam && (cam.transform.position - transform.position).sqrMagnitude > 90 * 90) return;
        if (Time.time - lastDent < .18f) return;
        lastDent = Time.time;
        var ps = Parts(); if (ps.Count == 0) return;
        float h = sim.h, sn = Mathf.Sin(h), cs = Mathf.Cos(h), L = sim.t.L, W = sim.t.W;
        float n = Mathf.Sqrt(nx * nx + nz * nz); if (n < .001f) { float fw = sim.vf < 0 ? -1 : 1; nx = -sn * fw; nz = -cs * fw; n = 1; }
        nx /= n; nz /= n;
        // into the car's frame (game space: x right, z forward along the heading)
        float dx = px - sim.x, dz = pz - sim.z, lx = dx * cs - dz * sn, lz = dx * sn + dz * cs, ix = nx * cs - nz * sn, iz = nx * sn + nz * cs;
        bool along = Mathf.Abs(iz) >= Mathf.Abs(ix); float side = (along ? lz : lx) >= 0 ? 1 : -1;
        float strength = Mathf.Clamp01((imp - 3.2f) / 22f);
        float amount = imp < 3.2f ? .035f + .065f * Mathf.Clamp01((imp - 1) / 2.2f) : .1f + .395f * strength;
        float Sm(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        foreach (var p in ps)
        {
            p.from = (Vector3[])p.cur.Clone(); p.to = new Vector3[p.cur.Length];
            for (int i = 0; i < p.cur.Length; i++)
            {
                // car-local Unity space -> game-style car space (x mirrored)
                Vector3 b = p.toCar.MultiplyPoint3x4(p.baseV[i]), q = p.toCar.MultiplyPoint3x4(p.cur[i]);
                float bx = -b.x, by = b.y, bz = b.z, qx = -q.x, qy = q.y, qz = q.z;
                float zone = along ? Sm((side * bz - L * .12f) / (L * .36f)) : Sm((side * bx - W * .08f) / (W * .42f));
                float spread = along ? Mathf.Exp(-Mathf.Pow((bx - lx) / (W * .72f), 2) * .7f) : Mathf.Exp(-Mathf.Pow((bz - lz) / (L * .28f), 2));
                float weight = zone * spread * Mathf.Clamp((1.9f - by) / 1.1f, .08f, 1);
                float lift = along ? Mathf.Sin(Mathf.PI * zone) * amount * .5f * spread * Mathf.Clamp(1.5f - by, 0, 1) : amount * .09f * weight;
                qx = Mathf.Clamp(qx + ix * amount * weight, bx - Mathf.Min(.45f, W * .22f), bx + Mathf.Min(.45f, W * .22f));
                qz = Mathf.Clamp(qz + iz * amount * weight, bz - Mathf.Min(.95f, L * .22f), bz + Mathf.Min(.95f, L * .22f));
                qy = Mathf.Clamp(qy + lift, by - .06f, by + .38f);
                p.to[i] = p.fromCar.MultiplyPoint3x4(new Vector3(-qx, qy, qz));
            }
        }
        dented = true; morphStart = Time.time;
    }

    public void Unbend()
    {
        if (parts == null || !dented) return;
        foreach (var p in parts) { p.cur = (Vector3[])p.baseV.Clone(); p.mesh.vertices = p.cur; p.mesh.RecalculateNormals(); p.mesh.RecalculateBounds(); }
        dented = false; morphStart = -1;
    }

    void LateUpdate()
    {
        if (morphStart < 0 || parts == null) return;
        float k = Mathf.Clamp01((Time.time - morphStart) / .16f), e = k * k * (3 - 2 * k);
        foreach (var p in parts)
        {
            if (p.from == null) continue;
            for (int i = 0; i < p.cur.Length; i++) p.cur[i] = Vector3.LerpUnclamped(p.from[i], p.to[i], e);
            p.mesh.vertices = p.cur; p.mesh.RecalculateNormals();
            if (k >= 1) { p.mesh.RecalculateBounds(); p.from = p.to = null; }
        }
        if (k >= 1) morphStart = -1;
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

    Transform rotorT, tailRotorT; float rotorA, tailA;

    public void Place()
    {
        if (sim == null) return;
        transform.position = new Vector3(-sim.x, sim.y, sim.z);
        transform.rotation = Quaternion.Euler(0, -sim.h * Mathf.Rad2Deg, 0);
        if (sim.t.boat) transform.rotation *= Quaternion.Euler(sim.bobPitch * Mathf.Rad2Deg, 0, sim.bobRoll * Mathf.Rad2Deg);
        if (sim.t.aircraft) transform.rotation *= Quaternion.Euler(-sim.ap * Mathf.Rad2Deg, 0, -sim.bank * Mathf.Rad2Deg);
        if (sim.t.heli)
        {   // main and tail rotors spin with the rotor speed
            rotorA = (rotorA + sim.rpm * Time.deltaTime * 42 * Mathf.Rad2Deg) % 360; tailA = (tailA + sim.rpm * Time.deltaTime * 70 * Mathf.Rad2Deg) % 360;
            if (rotorT) rotorT.localRotation = Quaternion.Euler(0, rotorA, 0);
            if (tailRotorT) tailRotorT.localRotation = Quaternion.Euler(tailA, 0, 0);
        }
        if (sim.t.jetski) Lean = sim.bobRoll;
        if (sim.t.bike)
        {
            float dtp = Mathf.Max(Time.deltaTime, 1e-4f);
            float yawRate = prevH > 900 ? 0 : TrafficAI.Wrap(sim.h - prevH) / dtp; prevH = sim.h;
            float target = Mathf.Clamp(yawRate * sim.Speed * .085f, -.7f, .7f);
            Lean = Mathf.Lerp(Lean, target, 1 - Mathf.Exp(-7 * dtp));
            // a wheelie pivots about the rear tyre's contact patch
            float pitch = -wheelie * 38f;
            var pivot = new Vector3(0, 0, -sim.t.wb / 2f);
            var tilt = Quaternion.Euler(pitch, 0, 0);
            transform.position += transform.rotation * (pivot - tilt * pivot);
            transform.rotation *= Quaternion.Euler(0, 0, Lean * Mathf.Rad2Deg) * tilt;
        }
        if (box) { box.size = new Vector3(sim.t.W, sim.t.bike ? 1.1f : 1.4f, sim.t.L); box.center = new Vector3(0, sim.t.bike ? .55f : .75f, 0); }
        if (sim.flip != null)
        {   // CAR_FLIP_V1: roll about the middle of the body
            float mid = CarFlip.HalfHeight(sim.t);
            var roll = Quaternion.Euler(0, 0, -sim.flip.q * Mathf.Rad2Deg);
            var pivot = new Vector3(0, mid, 0);
            transform.position += Vector3.up * (sim.flip.y - mid) + transform.rotation * (pivot - roll * pivot);
            transform.rotation *= roll;
        }
        float spinDeg = sim.wheelRot * Mathf.Rad2Deg, steerDeg = -sim.steer * Mathf.Rad2Deg;
        foreach (var w in spin) w.t.localRotation = w.rest * Quaternion.Euler(spinDeg, 0, 0);
        foreach (var p in steerPivots) p.t.localRotation = p.rest * Quaternion.Euler(0, steerDeg, 0);
        susp?.Update(transform, sim, dead || sim.flip != null);
    }
}
