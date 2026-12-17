using System.Collections.Generic;
using UnityEngine;

// Police escalation on top of the chase cars (TrafficAI's cop branch, which now flanks and boxes you in):
//  3+ stars - roadblocks: two cruisers parked across a junction ahead of you, officers out behind them
//  4+ stars - a spike strip in front of each roadblock (TyreMul: popped tyres grip and pull far less), and a police
//             helicopter that circles overhead with a searchlight after dark
// Game coordinates (Unity x = -game x).
public class PoliceChase : MonoBehaviour
{
    public static PoliceChase Instance;
    class Block { public List<CarController> cars = new List<CarController>(); public Vector3 strip; public Vector3 stripDir; public float stripLen; public GameObject spikes; public float life; }
    readonly List<Block> blocks = new List<Block>();
    float blockT = 12;
    GameObject heli; Transform rotor, tailRotor; Light searchlight; AudioSource heliAudio;
    Vector3 heliPos; float heliAng;

    void Awake() { Instance = this; }

    void Update()
    {
        var V = Vehicles.Instance; if (V == null) return;
        int wanted = GameState.wanted; float dt = Time.deltaTime;
        var pt = PlayerPos(out var pv, out var pcar);

        // ---- roadblocks
        blockT -= dt;
        if (wanted >= 3 && blockT <= 0 && blocks.Count < (wanted >= 5 ? 2 : 1) && pcar != null && pv.magnitude > 6)
        {
            blockT = wanted >= 5 ? 22 : 35;
            TryRoadblock(pt, pv, wanted >= 4);
        }
        for (int i = blocks.Count - 1; i >= 0; i--)
        {
            var b = blocks[i]; b.life -= dt;
            float d = Vector2.Distance(new Vector2(b.strip.x, b.strip.z), new Vector2(pt.x, pt.z));
            if (wanted == 0 || b.life < 0 && d > 160 || d > 380) { Clear(b); blocks.RemoveAt(i); continue; }
            // spikes: the player's car rolling over the strip pops its tyres
            if (b.spikes && pcar != null && pcar.sim.tyreMul > .5f)
            {
                var rel = new Vector3(pt.x - b.strip.x, 0, pt.z - b.strip.z);
                float along = Vector3.Dot(rel, b.stripDir), across = Vector3.Dot(rel, new Vector3(-b.stripDir.z, 0, b.stripDir.x));
                if (Mathf.Abs(along) < b.stripLen / 2 && Mathf.Abs(across) < 1.2f)
                {
                    pcar.sim.tyreMul = .45f; GameState.Toast("Spike strip! Your tyres are shredded — get to a Pay 'n' Spray");
                    GameState.shake = Mathf.Max(GameState.shake, .35f);
                    for (int k = 0; k < 14; k++) FX.Emit(pt.x, pt.y + .3f, pt.z, Random.Range(-3f, 3f), Random.Range(1f, 3f), Random.Range(-3f, 3f), .5f, .12f, .05f, FX.SPK, FX.FIRE2, 9, 1);
                }
            }
        }

        // ---- helicopter
        bool wantHeli = wanted >= 4 && !Vehicles.InsideInterior;
        if (wantHeli && heli == null) SpawnHeli(pt);
        if (heli != null)
        {
            if (!wantHeli) { heliPos += new Vector3(0, 12, 0) * dt; heliPos.x += 25 * dt; if (heliPos.y > 160) { Destroy(heli); heli = null; } }
            else
            {
                heliAng += dt * .22f;
                var want = new Vector3(pt.x + Mathf.Cos(heliAng) * 38, pt.y + 48, pt.z + Mathf.Sin(heliAng) * 38);
                heliPos = Vector3.Lerp(heliPos, want, 1 - Mathf.Exp(-dt * .7f));
            }
            if (heli != null)
            {
                var u = new Vector3(-heliPos.x, heliPos.y, heliPos.z);
                var toP = new Vector3(-pt.x, pt.y, pt.z) - u;
                heli.transform.position = u;
                var flat = new Vector3(toP.x, 0, toP.z);
                if (flat.sqrMagnitude > 1) heli.transform.rotation = Quaternion.Slerp(heli.transform.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(8, 0, 0), dt * 1.5f);
                rotor.localRotation *= Quaternion.Euler(0, 1500 * dt, 0);
                tailRotor.localRotation *= Quaternion.Euler(2200 * dt, 0, 0);
                searchlight.transform.rotation = Quaternion.LookRotation(toP + new Vector3(Mathf.Sin(Time.time * .7f) * 3, 0, Mathf.Cos(Time.time * .5f) * 3));
                searchlight.enabled = Shader.GetGlobalFloat("_VCNight") > .3f;
                heliAudio.volume = Mathf.Clamp01(1 - toP.magnitude / 220) * .55f;
            }
        }
    }

    Vector3 PlayerPos(out Vector3 vel, out CarController pcar)
    {
        pcar = Vehicles.Instance.PlayerCar; vel = Vector3.zero;
        if (pcar != null) { vel = new Vector3(pcar.sim.vx, 0, pcar.sim.vz); return new Vector3(pcar.sim.x, pcar.sim.y, pcar.sim.z); }
        var pc = FindObjectOfType<PlayerController>();
        return pc ? new Vector3(-pc.transform.position.x, pc.transform.position.y - 1, pc.transform.position.z) : Vector3.zero;
    }

    void TryRoadblock(Vector3 p, Vector3 v, bool spikes)
    {
        var dir = v.normalized;
        var ahead = p + dir * 170;
        var n = RoadNet.NodeNear(ahead.x, ahead.z);
        if (n == null) return;
        var np = new Vector3(n.x, 0, n.z);
        var toN = np - new Vector3(p.x, 0, p.z);
        if (toN.magnitude < 90 || Vector3.Dot(toN.normalized, dir) < .6f) return;     // must be well ahead of you
        var back = -toN.normalized;                                                  // block just before the junction
        var c0 = np + back * 12;
        var across = new Vector3(-back.z, 0, back.x);
        var b = new Block { life = 45 };
        var V = Vehicles.Instance;
        for (int s = -1; s <= 1; s += 2)
        {
            var cp = c0 + across * (2.7f * s);
            float h = Mathf.Atan2(across.x, across.z) + (s > 0 ? 0 : Mathf.PI) + Random.Range(-.25f, .25f);
            var car = V.SpawnRoadblockCar(cp.x, cp.z, h);
            if (car != null) b.cars.Add(car);
            if (Peds.Instance) Peds.Instance.ActivateCop(cp.x - back.x * 3.2f, cp.z - back.z * 3.2f);    // behind the cars
        }
        if (b.cars.Count == 0) return;
        b.strip = c0 + back * 16; b.stripDir = across; b.stripLen = 9;
        if (spikes) b.spikes = BuildSpikes(b.strip, across, b.stripLen);
        blocks.Add(b);
        GameState.Toast(spikes ? "Roadblock and spike strip ahead!" : "Police roadblock ahead!");
    }

    void Clear(Block b)
    {
        foreach (var c in b.cars) if (c != null && !c.dead) Vehicles.Instance.Remove(c);
        if (b.spikes) Destroy(b.spikes);
    }

    GameObject BuildSpikes(Vector3 at, Vector3 across, float len)
    {
        float gy = CarSim.Surface != null ? CarSim.Surface(at.x, at.z) : at.y;
        var root = new GameObject("SpikeStrip");
        root.transform.position = new Vector3(-at.x, gy + .03f, at.z);
        root.transform.rotation = Quaternion.LookRotation(new Vector3(-across.x, 0, across.z));
        var dark = new Material(Shader.Find("Standard")) { color = new Color(.08f, .08f, .09f) };
        var metal = new Material(Shader.Find("Standard")) { color = new Color(.7f, .7f, .72f) }; metal.SetFloat("_Metallic", .9f);
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bar.GetComponent<Collider>());
        bar.transform.SetParent(root.transform, false); bar.transform.localScale = new Vector3(.32f, .05f, len); bar.GetComponent<Renderer>().sharedMaterial = dark;
        for (int i = 0; i < 28; i++)
        {
            var sp = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(sp.GetComponent<Collider>());
            sp.transform.SetParent(root.transform, false);
            sp.transform.localPosition = new Vector3((i % 2 == 0 ? -.08f : .08f), .07f, -len / 2 + len * (i + .5f) / 28);
            sp.transform.localScale = new Vector3(.03f, .12f, .03f); sp.transform.localRotation = Quaternion.Euler(0, 45, 0);
            sp.GetComponent<Renderer>().sharedMaterial = metal;
        }
        return root;
    }

    void SpawnHeli(Vector3 pt)
    {
        heliPos = pt + new Vector3(160, 80, 160);
        heli = new GameObject("PoliceHelicopter");
        Material M(Color c, float met = 0, float gl = .5f) { var m = new Material(Shader.Find("Standard")) { color = c }; m.SetFloat("_Metallic", met); m.SetFloat("_Glossiness", gl); return m; }
        var body = M(new Color(.1f, .12f, .18f), .3f, .7f); var white = M(new Color(.85f, .87f, .9f), .2f, .6f); var glass = M(new Color(.05f, .07f, .09f), .5f, .95f); var black = M(new Color(.03f, .03f, .03f));
        GameObject P(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3 rot = default)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(heli.transform, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = Quaternion.Euler(rot);
            g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }
        P(PrimitiveType.Sphere, new Vector3(0, 0, .3f), new Vector3(2.2f, 2f, 4.2f), body);
        P(PrimitiveType.Sphere, new Vector3(0, .15f, 1.5f), new Vector3(1.8f, 1.4f, 2f), glass);
        P(PrimitiveType.Cube, new Vector3(0, -.2f, .2f), new Vector3(2.24f, .35f, 3.4f), white);                 // police stripe
        P(PrimitiveType.Cylinder, new Vector3(0, .25f, -3.6f), new Vector3(.38f, 2.6f, .38f), body, new Vector3(90, 0, 0));
        P(PrimitiveType.Cube, new Vector3(0, .9f, -5.9f), new Vector3(.1f, 1.2f, .8f), body);
        for (int s = -1; s <= 1; s += 2) P(PrimitiveType.Cube, new Vector3(s * .9f, -1.3f, .3f), new Vector3(.1f, .1f, 3.6f), black);
        rotor = new GameObject("Rotor").transform; rotor.SetParent(heli.transform, false); rotor.localPosition = new Vector3(0, 1.25f, .2f);
        for (int i = 0; i < 4; i++)
        {
            var bl = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bl.GetComponent<Collider>());
            bl.transform.SetParent(rotor, false); bl.transform.localRotation = Quaternion.Euler(0, i * 90, 0); bl.transform.localPosition = bl.transform.localRotation * new Vector3(0, 0, 2.9f);
            bl.transform.localScale = new Vector3(.28f, .04f, 5.8f); bl.GetComponent<Renderer>().sharedMaterial = black;
        }
        tailRotor = new GameObject("TailRotor").transform; tailRotor.SetParent(heli.transform, false); tailRotor.localPosition = new Vector3(.25f, .9f, -6f);
        var tb = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(tb.GetComponent<Collider>()); tb.transform.SetParent(tailRotor, false); tb.transform.localScale = new Vector3(.04f, 1.6f, .14f); tb.GetComponent<Renderer>().sharedMaterial = black;
        searchlight = new GameObject("Searchlight").AddComponent<Light>(); searchlight.transform.SetParent(heli.transform, false);
        searchlight.transform.localPosition = new Vector3(0, -1.1f, 1.8f);
        searchlight.type = LightType.Spot; searchlight.spotAngle = 16; searchlight.range = 160; searchlight.intensity = 9; searchlight.color = new Color(1, .97f, .9f); searchlight.shadows = LightShadows.None;
        // rotor thump: synthesized
        heliAudio = heli.AddComponent<AudioSource>(); heliAudio.loop = true; heliAudio.spatialBlend = 0; heliAudio.volume = 0;
        int rate = 22050, n = rate; var d = new float[n]; var rnd = new System.Random(5); float lp = 0;
        for (int i = 0; i < n; i++) { float t = i / (float)rate; lp += ((float)rnd.NextDouble() * 2 - 1 - lp) * .08f; float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 11)), 18); d[i] = Mathf.Clamp(lp * 2.5f * (.25f + beat) + Mathf.Sin(t * 2 * Mathf.PI * 55) * .15f * beat, -1, 1); }
        var clip = AudioClip.Create("rotor", n, 1, rate, false); clip.SetData(d, 0); heliAudio.clip = clip; heliAudio.Play();
        GameState.Toast("Police helicopter overhead!");
    }
}
