using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

// Cars: loads the car models (StreamingAssets/World/ai/cars/<type>.glb, body paint recoloured per car) and handling
// values (World/cars/cars.json), spawns the cars the game parks at the start, keeps the streets filled with moving
// traffic and parked cars like updatePopulation does, steps every car with CarSim, and handles getting in and out
// like the game: E near a car (within 4.6 m) to get in (pulling the driver out of a stopped car is a crime),
// E again to get out (below 12 m/s). Driving: W/S throttle and brake/reverse, A/D steer, Space handbrake.
// Cars take damage from crashes, gunfire and blasts (damageCar), smoke below 40 HP and explode at 0 (explodeCar),
// burn for 22 s and are cleared 30 s later. Police patrol cars roam near the player; from two stars more police cars
// join the chase (spawnCopCar, the cop branch in TrafficAI).
public class Vehicles : MonoBehaviour
{
    [Serializable] class Parked { public string tk, color; public float x, y, z, h; }
    [Serializable] class CarsFile { public CarType[] types; public Parked[] parked; }
    [Serializable] class Pad { public string name; public float x, y, z; }
    [Serializable] class PlanesFile { public CarType[] types; public Parked[] parked; public Pad[] pads; }
    readonly Dictionary<string, string> planeModel = new Dictionary<string, string>();   // aircraft type -> ai/planes/<file>

    public static Vehicles Instance { get; private set; }
    public static bool InsideInterior;
    public CarController OwnedCar;        // G.ownedCar: the last car you drove stays parked where you left it
    public Transform player;
    public FollowCamera follow;

    public readonly List<CarController> cars = new List<CarController>();
    float stallToast = -9;
    public CarController PlayerCar { get; private set; }
    public CarController NearCar { get; private set; }

    readonly Dictionary<string, CarType> types = new Dictionary<string, CarType>();
    readonly Dictionary<string, Task<GltfImport>> models = new Dictionary<string, Task<GltfImport>>();
    CarsFile file;
    string root;
    float popT, carHitT;
    bool ready;
    public bool Ready => ready;

    static readonly int[] PASTEL = { 0xff8fc7, 0x5ce1e6, 0x9be7c4, 0xc5a3ff, 0xffc49b, 0xff6f61, 0xf7f7f2, 0x7fd1ff, 0xffe08a };

    void Awake()
    {
        Instance = this;
        root = Application.streamingAssetsPath + "/World/";
    }

    async Task<string> GetText(string url)
    {
        using (var r = UnityWebRequest.Get(url))
        {
            var op = r.SendWebRequest();
            while (!op.isDone) await Task.Yield();
            return r.result == UnityWebRequest.Result.Success ? r.downloadHandler.text : null;
        }
    }

    public async void SpawnParked()
    {
        var text = await GetText(root + "cars/cars.json");
        if (text == null) { Debug.LogError("cars.json missing"); return; }
        file = JsonUtility.FromJson<CarsFile>(text);
        foreach (var t in file.types) types[t.key] = t;
        var roads = await GetText(root + "ai/roads.json");
        if (roads != null) RoadNet.Load(roads); else Debug.LogError("roads.json missing");
        foreach (var p in file.parked) Spawn(p.tk, Convert.ToInt32(p.color, 16), p.x, p.y, p.z, p.h, "parked");
        // speedboats (an original model): moored where deep water meets the shore near the city
        types["speedboat"] = new CarType { key = "speedboat", name = "Speedboat", L = 6.2f, W = 2.3f, wb = 3f, wr = .3f, mass = 1300, power = 10, top = 27, grip = 1, steer = .7f, hp = 140,
            colors = new[] { "1f5fbf", "d93a3a", "f2f2f2", "1a8f7a", "f0b429" }, boat = true };
        // motorbikes (original models, tools/unity-export/car/bike.py): parked around town, ridden with a visible rider
        types["sportbike"] = new CarType { key = "sportbike", name = "Sport Bike", L = 2.1f, W = .8f, wb = 1.42f, wr = .31f, mass = 220, power = 14, top = 62, grip = 10.5f, steer = .72f, hp = 70,
            colors = new[] { "c8102e", "1f5fbf", "f2f2f2", "111111", "f0b429", "19a974" }, bike = true, bikeStyle = 0, seatH = .87f, seatZ = -.27f };
        types["scooter"] = new CarType { key = "scooter", name = "Scooter", L = 1.8f, W = .7f, wb = 1.3f, wr = .22f, mass = 120, power = 7, top = 27, grip = 9, steer = .8f, hp = 50,
            colors = new[] { "ff8fc7", "5ce1e6", "9be7c4", "f7f7f2", "ffe08a", "c8102e" }, bike = true, bikeStyle = 1, seatH = .85f, seatZ = -.24f };
        types["dirtbike"] = new CarType { key = "dirtbike", name = "Dirt Bike", L = 2.15f, W = .8f, wb = 1.48f, wr = .37f, mass = 110, power = 11.5f, top = 44, grip = 9.5f, steer = .78f, hp = 55,
            colors = new[] { "f26b1d", "1f5fbf", "19a974", "f0b429", "c8102e" }, bike = true, bikeStyle = 2, seatH = 1f, seatZ = -.22f };
        // jet ski (HELI_JETSKI_V1, the browser game's model, ai/cars/jetski.glb): a small, fast boat ridden with a visible rider
        types["jetski"] = new CarType { key = "jetski", name = "Jet ski", L = 3.3f, W = 1.25f, wb = 1.8f, wr = .25f, mass = 380, power = 15, top = 31, grip = 1, steer = .95f, hp = 70,
            colors = new[] { "ff4f9a", "2ec4e8", "f0c44d", "7dd35a", "8a5cf6" }, boat = true, jetski = true, bikeStyle = 3, seatH = .75f, seatZ = -.22f };
        SpawnBoats();
        // aircraft (the browser game's own models and handling; ai/planes, exported by tools/unity-export/run-aircraft.js)
        var pj = await GetText(root + "ai/planes/planes.json");
        if (pj != null)
        {
            var pf = JsonUtility.FromJson<PlanesFile>(pj);
            if (pf.pads != null) foreach (var pad in pf.pads) { CarSim.Pads.Add(new Vector3(pad.x, pad.y, pad.z)); BuildPad(pad.x, pad.y, pad.z); }
            foreach (var t in pf.types) { t.aircraft = true; types[t.key] = t; planeModel[t.key] = t.key + "_" + t.colors[0]; }
            foreach (var p in pf.parked)
            {
                if (!types.ContainsKey(p.tk)) continue;
                planeModel[p.tk + "_" + p.color] = p.tk + "_" + p.color;
                var pl = Spawn(p.tk, Convert.ToInt32(p.color, 16), p.x, p.y, p.z, p.h, "parked");
                if (pl != null) { pl.keep = true; pl.planeLivery = p.tk + "_" + p.color; }
            }
        }
        ready = true;
    }

    void SpawnBoats()
    {
        if (CarSim.Surface == null) return;
        var spots = new List<Vector2>();
        float cx = player ? -player.position.x : 0, cz = player ? player.position.z : 0;
        for (float r = 120; r < 2400 && spots.Count < 8; r += 40)
            for (int k = 0; k < 48 && spots.Count < 8; k++)
            {
                float a = k * Mathf.PI * 2 / 48 + r * .01f, x = cx + Mathf.Cos(a) * r, z = cz + Mathf.Sin(a) * r;
                if (CarSim.WaterLevel - CarSim.Surface(x, z) < 1.6f) continue;
                // a mooring: deep water here with dry land within 12 m
                Vector2 land = Vector2.zero; bool found = false;
                for (int j = 0; j < 12 && !found; j++) { float b = j * Mathf.PI / 6; float lx = x + Mathf.Cos(b) * 12, lz = z + Mathf.Sin(b) * 12; if (CarSim.Surface(lx, lz) > CarSim.WaterLevel + .3f) { land = new Vector2(lx, lz); found = true; } }
                if (!found) continue;
                bool close = false; foreach (var q in spots) if ((q - new Vector2(x, z)).sqrMagnitude < 220 * 220) close = true;
                if (close) continue;
                spots.Add(new Vector2(x, z));
                float h = Mathf.Atan2(x - land.x, z - land.y);   // bow away from the shore
                var t = types["speedboat"];
                var b2 = Spawn("speedboat", Convert.ToInt32(t.colors[spots.Count % t.colors.Length], 16), x, CarSim.WaterLevel, z, h, "parked");
                if (b2 != null) b2.keep = true;
                // a jet ski moored beside every other speedboat
                if (spots.Count % 2 == 1)
                {
                    float jx = x + Mathf.Cos(h) * 9, jz = z - Mathf.Sin(h) * 9;
                    if (CarSim.WaterLevel - CarSim.Surface(jx, jz) > 1f)
                    {
                        var jt = types["jetski"];
                        var js = Spawn("jetski", Convert.ToInt32(jt.colors[spots.Count / 2 % jt.colors.Length], 16), jx, CarSim.WaterLevel, jz, h, "parked");
                        if (js != null) js.keep = true;
                    }
                }
            }
    }

    // nearest dry ground to (x, z) within ~20 m, for stepping off a boat
    public static bool Shore(float x, float z, out Vector2 land)
    {
        for (float r = 2; r <= 20; r += 2)
            for (int j = 0; j < 16; j++)
            {
                float b = j * Mathf.PI / 8, lx = x + Mathf.Cos(b) * r, lz = z + Mathf.Sin(b) * r;
                if (CarSim.Surface(lx, lz) > CarSim.WaterLevel + .25f)
                {
                    bool bad = false; foreach (var col in WorldColliders.Query(lx, lz, 1f)) if (WorldColliders.CircleBox(lx, lz, .45f, col, out _, out _, out _)) bad = true;
                    if (!bad) { land = new Vector2(lx, lz); return true; }
                }
            }
        land = Vector2.zero; return false;
    }

    // realistic models (Realism on): car type -> StreamingAssets/World/real/cars/<file>.glb (see its CREDITS.txt)
    static readonly Dictionary<string, string> RealCars = new Dictionary<string, string> { ["sports"] = "supercar_gen", ["rareCoupe"] = "supercar_gen",
        ["sedan"] = "sedan_gen", ["taxi"] = "taxi_gen", ["suv"] = "suv_gen", ["speedboat"] = "speedboat_gen",
        ["sportbike"] = "sportbike_gen", ["scooter"] = "scooterbike_gen", ["dirtbike"] = "dirtbike_gen" };

    Task<GltfImport> Model(string tk)
    {
        string file = planeModel.TryGetValue(tk, out var pm) ? "ai/planes/" + pm
            : (Realism.On || tk == "speedboat" || tk == "sportbike" || tk == "scooter" || tk == "dirtbike") && RealCars.TryGetValue(tk, out var rf) ? "real/cars/" + rf : "ai/cars/" + tk;
        if (!models.TryGetValue(file, out var task)) models[file] = task = LoadModel(file, tk);
        return task;
    }

    async Task<GltfImport> LoadModel(string file, string tk)
    {
        var g = new GltfImport();
        if (await g.Load(root + file + ".glb")) return g;
        Debug.LogError("Car model failed: " + file);
        if (file.StartsWith("real/")) { g = new GltfImport(); if (await g.Load(root + "ai/cars/" + tk + ".glb")) return g; }
        return null;
    }

    public CarController Spawn(string tk, int color, float x, float y, float z, float h, string mode)
    {
        if (!types.TryGetValue(tk, out var t)) return null;
        var go = new GameObject("Car " + tk);
        go.transform.SetParent(transform, false);
        var cc = go.AddComponent<CarController>();
        cc.tk = tk; cc.color = color; cc.mode = mode;
        cc.sim = new CarSim { t = t, x = x, y = Mathf.Max(y, CarSim.Surface != null ? CarSim.Surface(x, z) : y), z = z, h = h, hb = 1 };
        cc.hp = t.hp > 0 ? t.hp : 100;
        cc.Place();
        cars.Add(cc);
        AttachModel(cc);
        return cc;
    }

    async void AttachModel(CarController cc)
    {
        var model = await Model(cc.planeLivery ?? cc.tk);
        if (model == null || cc == null) return;
        var holder = new GameObject("Model").transform;
        holder.SetParent(cc.transform, false);
        if (await model.InstantiateMainSceneAsync(holder) && cc != null)
        {
            cc.BindModel(holder);
            if (Realism.On && !cc.sim.t.bike) cc.FitWheels(await WheelTemplate());
        }
    }

    // a car model with no physics, for other online players (Multiplayer.cs); null when the type has no model here
    public async System.Threading.Tasks.Task<GameObject> Ghost(string tk, int color, Transform parent)
    {
        if (!types.ContainsKey(tk)) return null;
        var model = await Model(tk);
        if (model == null || parent == null) return null;
        var holder = new GameObject("Ghost " + tk).transform; holder.SetParent(parent, false);
        if (!await model.InstantiateMainSceneAsync(holder) || parent == null) { if (holder) Destroy(holder.gameObject); return null; }
        var paint = GameState.Hex(color);
        foreach (var r in holder.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
                if (m.name.StartsWith("paint")) { if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", paint); if (m.HasProperty("_Color")) m.SetColor("_Color", paint); CarController.Clearcoat(m); }
        return holder.gameObject;
    }

    // one hidden copy of real/cars/wheel.glb, cloned onto every car (CarController.FitWheels)
    Task<GameObject> wheelTask;
    Task<GameObject> WheelTemplate() => wheelTask ?? (wheelTask = LoadWheel());
    async Task<GameObject> LoadWheel()
    {
        var g = new GltfImport();
        if (!await g.Load(root + "real/cars/wheel.glb")) { Debug.LogError("wheel.glb failed"); return null; }
        var go = new GameObject("WheelTemplate"); go.transform.SetParent(transform, false);
        if (!await g.InstantiateMainSceneAsync(go.transform)) return null;
        go.SetActive(false);
        return go;
    }

    // a helipad (HELI_JETSKI_V1): a raised concrete disc with a yellow ring, a white H and green edge lights, at the same
    // place as the browser game's; its top is the helicopter's landing surface (CarSim.Pads)
    void BuildPad(float x, float top, float z)
    {
        var root = new GameObject("Helipad").transform; root.SetParent(transform, false);
        root.position = new Vector3(-x, top, z);
        Material M(Color c, float gl = .2f, Color? em = null) { var m = new Material(Shader.Find("Standard")) { color = c }; m.SetFloat("_Glossiness", gl); if (em.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", em.Value); } return m; }
        GameObject Prim(PrimitiveType pt, Material m, Vector3 pos, Vector3 scale, float yaw = 0)
        {
            var go = GameObject.CreatePrimitive(pt); Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false); go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<Renderer>().sharedMaterial = m; return go;
        }
        var concrete = M(new Color(.55f, .57f, .59f)); var yellow = M(new Color(.95f, .76f, .19f)); var white = M(new Color(.95f, .95f, .93f));
        var slab = Prim(PrimitiveType.Cylinder, concrete, new Vector3(0, -.25f, 0), new Vector3(15.6f, .25f, 15.6f));
        slab.AddComponent<MeshCollider>().sharedMesh = slab.GetComponent<MeshFilter>().sharedMesh;   // you can walk on it
        Prim(PrimitiveType.Cylinder, yellow, new Vector3(0, .005f, 0), new Vector3(13.4f, .005f, 13.4f));
        Prim(PrimitiveType.Cylinder, concrete, new Vector3(0, .01f, 0), new Vector3(12.2f, .005f, 12.2f));
        Prim(PrimitiveType.Cube, white, new Vector3(-1.6f, .02f, 0), new Vector3(.8f, .01f, 5f));
        Prim(PrimitiveType.Cube, white, new Vector3(1.6f, .02f, 0), new Vector3(.8f, .01f, 5f));
        Prim(PrimitiveType.Cube, white, new Vector3(0, .02f, 0), new Vector3(2.4f, .01f, .8f));
        var lamp = M(new Color(.55f, 1f, .6f), .6f, new Color(.25f, 1f, .4f) * 1.5f);
        for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.PI * 2; Prim(PrimitiveType.Sphere, lamp, new Vector3(Mathf.Cos(a) * 7.55f, .05f, Mathf.Sin(a) * 7.55f), Vector3.one * .24f); }
    }

    public void Remove(CarController c)
    {
        cars.Remove(c);
        if (PlayerCar == c) PlayerCar = null;
        Destroy(c.gameObject);
    }

    float PX => player ? -player.position.x : 0;
    float PZ => player ? player.position.z : 0;

    void Update()
    {
        if (WorldLoader.Instance != null && !WorldLoader.Instance.Ready) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        GameState.Tick(dt);
        float px = PX, pz = PZ;

        // nearest enterable car
        NearCar = null;
        if (PlayerCar == null && player)
        {
            float best = 4.6f;
            foreach (var c in cars)
            {
                if (c.dead) continue;
                float d = Mathf.Sqrt((c.sim.x - px) * (c.sim.x - px) + (c.sim.z - pz) * (c.sim.z - pz));
                if (c.sim.t.aircraft) d -= c.sim.t.L * .3f;
                if (d < best) { best = d; NearCar = c; }
            }
        }

        if ((Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown) && GameState.alive && !(Shops.Instance && Shops.Instance.Consumed) && !(Interiors.Instance && Interiors.Instance.HandleE()))
        {
            if (PlayerCar != null)
            {
                var ps = PlayerCar.sim;
                if (ps.t.heli && ps.airborne) GameState.Toast("Land the helicopter before getting out", 1600);
                else if (ps.t.heli && ps.onRoof) GameState.Toast("Fly back down to the ground to get out", 1800);
                else if (ps.Speed < 12f) Exit();
            }
            else if (NearCar != null) Enter(NearCar);
        }

        if (ready && RoadNet.Ready) Population(px, pz);

        bool onFoot = PlayerCar == null;
        foreach (var c in cars)
        {
            var s = c.sim;
            if (c == PlayerCar && GameState.alive)
            {
                s.thr = Mathf.Clamp((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0) + TouchControls.Move.y * 1.3f, -1, 1);
                s.steerIn = Mathf.Clamp((Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0) - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - TouchControls.Move.x * 1.2f, -1, 1);
                s.hb = Input.GetKey(KeyCode.Space) || TouchControls.Brake ? 1 : 0;
                if (s.t.bike) BikeInput(c, s, Time.deltaTime);
                if (s.t.aircraft)
                {
                    s.hb = 0;
                    s.pitchIn = (Input.GetKey(KeyCode.Space) ? 1 : 0) - (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 1 : 0);
                    if (!s.t.heli && Input.GetKeyDown(KeyCode.F)) { s.flaps = !s.flaps; GameState.Toast(s.flaps ? "Flaps down — slower take-off and landing" : "Flaps up", 1800); }
                    if (s.stallT > 0 && Time.time - stallToast > 4) { stallToast = Time.time; GameState.Toast("STALL — push the nose down (Shift) and add power", 2200); }
                }
            }
            else if (c.driver != null) c.driver(c, dt);
            else if (c.ai != null && !c.dead) TrafficAI.Control(c, dt, px, pz, onFoot);
            else { s.thr = 0; s.steerIn = 0; if (c.occ == null) s.hb = s.Speed < 8f ? 1 : 0; }
            s.keepUpright = c.keep && c != PlayerCar && !c.dead;
            if (c == PlayerCar || c.ai != null || c.driver != null || s.Speed > .05f || s.thr != 0 || s.flip != null)
            {
                s.Step(dt);
                if (s.hit > 1f) c.Crumple(s.hit, s.hitX, s.hitZ, s.hitNx, s.hitNz, true);
                if (s.t.aircraft && s.crashed && !c.dead) ExplodeCar(c, "crash");
                if (s.hit > 2.5f) CarImpact(c, s.hit);
                if (s.hit > 1f) Flip(c, s.hit, s.hitNx, s.hitNz, 0);
                if (s.landed > 0) DamageCar(c, s.landed * 4, "crash");
                // the driver gives up on a car that ends up on its side or roof
                if (s.flip != null && s.flip.rest && c != PlayerCar && !c.keep && !c.dead && c.ai != null) { c.ai = null; c.occ = null; c.mode = "parked"; }
            }
            CarEffects(c, dt);
            if (s.Speed > 1.5f)
            {
                if (Peds.Instance && !c.dead) Peds.Instance.CarHitPeds(s, c == PlayerCar);
                if (onFoot && c != PlayerCar) CarHitsPlayer(s, px, pz);
            }
        }
        for (int i = 0; i < cars.Count; i++)
            for (int j = i + 1; j < cars.Count; j++)
            {
                var a = cars[i]; var b = cars[j];
                float imp = CarSim.Collide(a.sim, b.sim);
                if (imp > 1) { a.Crumple(imp, CarSim.CX, CarSim.CZ, CarSim.CNx, CarSim.CNz, true); b.Crumple(imp, CarSim.CX, CarSim.CZ, -CarSim.CNx, -CarSim.CNz, true); Flip(a, imp, CarSim.CNx, CarSim.CNz, b.sim.t.mass); Flip(b, imp, -CarSim.CNx, -CarSim.CNz, a.sim.t.mass); }
                if (imp > 3)
                {
                    float ma = a.sim.t.mass, mb = b.sim.t.mass;
                    DamageCar(a, (imp - 3) * 2.2f * mb / ma, "crash"); DamageCar(b, (imp - 3) * 2.2f * ma / mb, "crash");
                    if (a == PlayerCar || b == PlayerCar) GameState.shake = Mathf.Max(GameState.shake, Mathf.Min(1, imp / 12));
                }
            }
        foreach (var c in cars) c.Place();

        if (PlayerCar != null && player) player.position = PlayerCar.transform.position + Vector3.up * 1f;
    }

    // CAR_HITS_PLAYER_V2: only a car driving into you hurts, once per contact, scaled by closing speed
    void CarHitsPlayer(CarSim c, float px, float pz)
    {
        if (carHitT > GameState.time || !GameState.alive || c.Speed < 2.5f) return;
        float py = player.position.y - 1f;
        if (c.y - py > 1.4f || py - c.y > 1.8f) return;
        float dx = px - c.x, dz = pz - c.z; if (dx * dx + dz * dz > 30) return;
        float sn = Mathf.Sin(c.h), cs = Mathf.Cos(c.h), hl = c.t.L / 2 + .2f, hw = c.t.W / 2 + .3f;
        float lf = dx * sn + dz * cs, ll = dx * cs - dz * sn;
        if (Mathf.Abs(lf) >= hl || Mathf.Abs(ll) >= hw) return;
        float d = Mathf.Sqrt(dx * dx + dz * dz); if (d < 1e-4f) d = 1;
        float toward = (c.vx * dx + c.vz * dz) / d;
        if (toward <= 2.5f) return;
        carHitT = GameState.time + .8f;
        GameState.HurtPlayer(Mathf.Min(95, 4 + toward * toward * .22f + toward * 1.2f));
        var pc = player.GetComponent<PlayerController>();
        if (pc) pc.Knock(new Vector3(-(c.vx * .9f + dx / d * toward * .4f), 2 + Mathf.Min(5, toward * .25f), c.vz * .9f + dz / d * toward * .4f));
    }

    // ---- updatePopulation: traffic & parked cars around the player
    void Population(float px, float pz)
    {
        popT -= Time.deltaTime; if (popT > 0) return; popT = .35f;
        int tc = 0, pc = 0;
        foreach (var c in cars) { if (c.mode == "traffic") tc++; else if (c.mode == "parked" && !c.keep) pc++; }
        int q = Mathf.Clamp(GameState.quality, 0, 3);
        int tt = Mathf.RoundToInt(new[] { 20, 36, 52, 66 }[q] * TrafficAI.TrafficMul(GameState.clock)), pt = new[] { 12, 22, 30, 36 }[q];
        for (int k = 0; k < 3 && tc < tt; k++) if (SpawnTraffic(false, px, pz) != null) tc++;
        for (int k = 0; k < 2 && pc < pt; k++) if (SpawnTraffic(true, px, pz) != null) pc++;
        // RUSH_HOUR_V1: thin the extra cars out of sight once rush hour ends
        if (tc > tt)
            foreach (var c in cars)
                if (c.mode == "traffic" && !c.keep && c.ai != null && TrafficAI.OutOfView(c.sim.x, c.sim.z, px, pz, 60, 120)) { c.ai.remove = true; break; }
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i]; if (c == PlayerCar) continue;
            float d = Mathf.Sqrt((c.sim.x - px) * (c.sim.x - px) + (c.sim.z - pz) * (c.sim.z - pz));
            if (c.mode == "wreck") { c.wreckT -= .35f; if (c.wreckT < 0 || d > 330) Remove(c); continue; }
            if (c.keep) continue;
            if ((c.ai != null && c.ai.remove) || d > (c.mode == "cop" ? 420 : c.mode == "traffic" ? 270 : 310)) Remove(c);
        }
        // POLICE_PATROLS_V1: a few patrol cars always roam near the player; from two stars more cars join the chase
        int wanted = GameState.wanted, cc = 0, patrols = 0;
        foreach (var c in cars) if (c.mode == "cop" && !c.dead) { cc++; if (c.ai != null && c.ai.patrol) patrols++; }
        int wantCars = new[] { 0, 0, 2, 3, 4, 5, 7 }[Mathf.Min(6, wanted)];
        if (cc < wantCars && wanted > 1) SpawnCopCar(px, pz);
        int wantPatrol = new[] { 2, 2, 3, 3 }[q];
        if (patrols < wantPatrol && !InsideInterior)
        {
            var pcar = SpawnCopCar(px, pz);
            if (pcar != null) { pcar.ai.patrol = true; pcar.ai.offduty = wanted < 2; pcar.sim.vx *= .6f; pcar.sim.vz *= .6f; }
        }
        if (wanted == 0)
            foreach (var c in cars)
                if (c.mode == "cop" && !c.dead)
                {
                    if (c.ai != null) c.ai.offduty = true;
                    if (c.parkedCop) { c.mode = "parked"; c.parkedCop = false; c.ai = null; }
                }
    }

    // a police car parked across the road for a roadblock (PoliceChase), lights on, nobody inside
    public CarController SpawnRoadblockCar(float x, float z, float h)
    {
        if (!types.ContainsKey("police")) return null;
        float y = CarSim.Surface != null ? CarSim.Surface(x, z) : 0;
        var car = Spawn("police", Convert.ToInt32(types["police"].colors[0], 16), x, y, z, h, "cop");
        if (car == null) return null;
        car.parkedCop = true; car.keep = true; car.occ = null; car.cops = 0;
        car.ai = new TrafficAI.AI { cop = true };
        return car;
    }

    // ---- POLICE_CHASE_V2: a fleeing suspect car on a road minD-maxD from the player (PoliceChase.Chase)
    public CarController SpawnFlee(float minD, float maxD)
    {
        var roads = RoadNet.roads; float px = PX, pz = PZ; if (PlayerCar != null) { px = PlayerCar.sim.x; pz = PlayerCar.sim.z; }
        string[] kinds = { "sports", "sedan", "suv", "rareCoupe" }; int[] cols = { 0x1c1c22, 0xe03030, 0xf2f2f2, 0x2b4bd8 };
        for (int tries = 0; tries < 40; tries++)
        {
            var r = roads[UnityEngine.Random.Range(0, roads.Length)]; if (r.type == "dirt") continue;
            float cc = r.h ? pz : px, pp = r.h ? px : pz; if (Mathf.Abs(r.c - cc) > maxD) continue;
            float p = pp + (UnityEngine.Random.value * 2 - 1) * maxD; if (p < r.a + 15 || p > r.b - 15) continue;
            int dir = UnityEngine.Random.value < .5f ? 1 : -1, lane = r.type == "hwy" ? 1 : 0;
            var pos = RoadNet.LanePt(r, dir, lane, p); float d = Vector2.Distance(pos, new Vector2(px, pz));
            if (d < minD || d > maxD || CarSim.Surface(pos.x, pos.y) < CarSim.WaterLevel + .3f) continue;
            bool busy = false;
            foreach (var c in cars) if ((c.sim.x - pos.x) * (c.sim.x - pos.x) + (c.sim.z - pos.y) * (c.sim.z - pos.y) < 64) { busy = true; break; }
            if (busy) continue;
            string tk = kinds[UnityEngine.Random.Range(0, kinds.Length)]; if (!types.ContainsKey(tk)) continue;
            float h = r.h ? (dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2) : (dir > 0 ? 0 : Mathf.PI);
            var car = Spawn(tk, cols[UnityEngine.Random.Range(0, cols.Length)], pos.x, 0, pos.y, h, "traffic");
            if (car == null) return null;
            car.occ = "ai"; car.keep = true; car.suspect = true; car.hp = Mathf.Max(car.hp, 180);
            car.ai = new TrafficAI.AI { rs = new TrafficAI.RS { road = r, dir = dir, lane = lane, s = p }, vmax = 26, flee = true };
            car.sim.vx = Mathf.Sin(h) * 10; car.sim.vz = Mathf.Cos(h) * 10; car.sim.hb = 0;
            TrafficAI.ExtendRoute(car.ai);
            return car;
        }
        return null;
    }

    // ---- spawnCopCar: a police car on a road 110-260 m from the player, two officers inside
    CarController SpawnCopCar(float px, float pz)
    {
        var roads = RoadNet.roads; if (roads.Length == 0 || !types.ContainsKey("police")) return null;
        for (int tries = 0; tries < 12; tries++)
        {
            var r = roads[UnityEngine.Random.Range(0, roads.Length)]; if (r.type == "dirt") continue;
            float p;
            if (r.h) { if (Mathf.Abs(r.c - pz) > 230) continue; p = px + (UnityEngine.Random.value * 2 - 1) * 230; if (p < r.a + 15 || p > r.b - 15) continue; }
            else { if (Mathf.Abs(r.c - px) > 230) continue; p = pz + (UnityEngine.Random.value * 2 - 1) * 230; if (p < r.a + 15 || p > r.b - 15) continue; }
            int dir = UnityEngine.Random.value < .5f ? 1 : -1, lane = r.type == "hwy" ? (UnityEngine.Random.value < .5f ? 0 : 1) : 0;
            var pos = RoadNet.LanePt(r, dir, lane, p); float d = Vector2.Distance(pos, new Vector2(px, pz));
            if (d < 110 || d > 260) continue;
            if (CarSim.Surface(pos.x, pos.y) < CarSim.WaterLevel + .3f) continue;
            bool busy = false;
            foreach (var c in cars) if ((c.sim.x - pos.x) * (c.sim.x - pos.x) + (c.sim.z - pos.y) * (c.sim.z - pos.y) < 64) { busy = true; break; }
            if (busy) continue;
            float h = r.h ? (dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2) : (dir > 0 ? 0 : Mathf.PI);
            var car = Spawn("police", Convert.ToInt32(types["police"].colors[0], 16), pos.x, 0, pos.y, h, "cop");
            if (car == null) return null;
            car.occ = "cop"; car.cops = 2; car.keep = false;
            car.ai = new TrafficAI.AI { rs = new TrafficAI.RS { road = r, dir = dir, lane = lane, s = p }, vmax = 30, cop = true };
            car.sim.vx = Mathf.Sin(h) * 15; car.sim.vz = Mathf.Cos(h) * 15; car.sim.hb = 0;
            TrafficAI.ExtendRoute(car.ai);
            return car;
        }
        return null;
    }

    // ---- carImpact / damageCar / explodeCar
    // CAR_FLIP_V1: hard hits roll road cars
    void Flip(CarController c, float imp, float nx, float nz, float mass)
    {
        bool was = c.sim.flip != null;
        if (!CarFlip.Hit(c.sim, imp, nx, nz, mass) || c != PlayerCar) return;
        if (!was) GameState.Toast("Flipped! Once it stops, hold a direction to flip it back", 2500);
        GameState.shake = Mathf.Max(GameState.shake, .8f);
    }

    void CarImpact(CarController c, float imp)
    {
        DamageCar(c, (imp - 2.5f) * (c == PlayerCar ? 3 : 2.6f), "crash");
        var s = c.sim;
        if (imp > 4) for (int i = 0; i < 6; i++) FX.Emit(s.x + Mathf.Sin(s.h) * 2, s.y + .6f, s.z + Mathf.Cos(s.h) * 2, (UnityEngine.Random.value - .5f) * 6, UnityEngine.Random.value * 3, (UnityEngine.Random.value - .5f) * 6, .4f, .2f, .05f, FX.SPK, FX.FIRE2, 9, 1);
        if (c == PlayerCar) GameState.shake = Mathf.Max(GameState.shake, Mathf.Min(1, imp / 14));
    }

    public void Repair(CarController c)
    {
        c.hp = types.TryGetValue(c.tk, out var t) && t.hp > 0 ? t.hp : 100; c.fire = 0; c.smokeT = 0; c.Unbend(); c.sim.tyreMul = 1;
    }
    public void Respray(CarController c)
    {
        Repair(c);
        int col; do col = PASTEL[UnityEngine.Random.Range(0, PASTEL.Length)]; while (col == c.color);
        c.Paint(col);
    }

    public void DamageCar(CarController c, float d, string src)
    {
        if (c == null || c.dead || d <= 0) return;
        c.hp -= d;
        if (c.hp <= 0) ExplodeCar(c, src);
    }

    public void ExplodeCar(CarController c, string src)
    {
        if (c.dead) return;
        var s = c.sim;
        c.dead = true; c.hp = 0; c.fire = 22; c.mode = c == PlayerCar ? "player" : "wreck";
        FX.Explosion(s.x, s.y, s.z, 1); GameState.shake = 1;
        c.Wreck();
        s.vx *= .3f; s.vz *= .3f;
        if (c == PlayerCar) { Exit(true); GameState.HurtPlayer(src == "crash" ? 35 : src == "water" ? 100 : 50); }
        else if (c.occ != null && c.occ != "player" && src != "water") { if (c.cops > 0) GameState.AddCrime(6); GameState.AddCrime(2); }
        c.mode = "wreck"; c.occ = null; c.ai = null; c.wreckT = 30; c.parkedCop = false;
        if (Peds.Instance)
            foreach (var p in Peds.Instance.peds)
                if (p.active && !p.dead && Mathf.Sqrt((p.x - s.x) * (p.x - s.x) + (p.z - s.z) * (p.z - s.z)) < 7) Peds.Instance.Hurt(p, 80, s.x, s.z, "blast", false);
        foreach (var o in cars.ToArray())
        {
            if (o == c || o.dead) continue;
            float d = Mathf.Sqrt((o.sim.x - s.x) * (o.sim.x - s.x) + (o.sim.z - s.z) * (o.sim.z - s.z));
            if (d < 8 && d > .01f) { float k = 1 - d / 8; o.sim.vx += (o.sim.x - s.x) / d * k * 10; o.sim.vz += (o.sim.z - s.z) / d * k * 10; DamageCar(o, 90 * k, "blast"); }
        }
        if (PlayerCar == null && Mathf.Sqrt((PX - s.x) * (PX - s.x) + (PZ - s.z) * (PZ - s.z)) < 7) GameState.HurtPlayer(40);
    }

    // tyre smoke from both rear wheels when sliding, road spray behind fast cars in the wet
    static readonly Color TYRE = new Color(.8f, .8f, .82f), TYRE2 = new Color(.55f, .55f, .58f), MIST = new Color(.78f, .82f, .88f),
        DROP = new Color(.85f, .9f, .95f), DROP2 = new Color(.81f, .84f, .9f);
    void TyreEffects(CarController c, float dt, float sn, float cs)
    {
        var s = c.sim;
        if (!types.TryGetValue(c.tk, out var t) || t.boat || t.aircraft) return;
        if (t.wb <= 0) return;
        float speed = Mathf.Abs(s.vf), wet = Weather.Wet > .25f && speed > 9 ? Weather.Wet : 0;
        bool drift = Mathf.Abs(s.vl) > 3.2f && speed > 4;
        if (!drift && wet <= 0) return;
        var cam = Camera.main;
        if (!cam || Mathf.Abs(-s.x - cam.transform.position.x) > 80 || Mathf.Abs(s.z - cam.transform.position.z) > 80) return;
        float back = t.wb * .5f + .15f, half = t.W * .42f;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = s.x - sn * back + cs * half * side, z = s.z - cs * back - sn * half * side;
            if (drift && wet <= 0 && UnityEngine.Random.value < dt * 22)
                FX.Emit(x, s.y + .2f, z, s.vx * .12f + UnityEngine.Random.value - .5f, .5f + UnityEngine.Random.value * .7f, s.vz * .12f + UnityEngine.Random.value - .5f, 1 + UnityEngine.Random.value * .7f, .4f, 2.6f, TYRE, TYRE2, -.2f, .42f);
            if (wet <= 0) continue;
            float k = Mathf.Min(1, speed / 28) * wet;
            if (UnityEngine.Random.value < dt * 20 * k)
                FX.Emit(x, s.y + .25f, z, s.vx * .35f + UnityEngine.Random.value - .5f, .6f + UnityEngine.Random.value, s.vz * .35f + UnityEngine.Random.value - .5f, .6f, .35f, 1.9f, MIST, MIST, .6f, .3f * k);
            if (UnityEngine.Random.value < dt * 24 * k)
                FX.Emit(x, s.y + .15f, z, s.vx * .4f + (UnityEngine.Random.value - .5f) * 2.5f, 1.5f + UnityEngine.Random.value * 2, s.vz * .4f + (UnityEngine.Random.value - .5f) * 2.5f, .45f, .06f, .04f, DROP, DROP2, 9, .7f);
        }
    }

    // engine smoke below 40 HP, flames while a wreck burns, flashing lights on police cars that are on a call
    void CarEffects(CarController c, float dt)
    {
        var s = c.sim; float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        if (c.hp < 40 && !c.dead && UnityEngine.Random.value < dt * 10 * (1 - c.hp / 40))
            FX.Emit(s.x + sn * 1.8f, s.y + 1, s.z + cs * 1.8f, 0, 1.5f, 0, 1.6f, .4f, 1.8f, FX.SMK, FX.SMK2, -.6f, .6f);
        if (!c.dead) TyreEffects(c, dt, sn, cs);
        if (c.fire > 0)
        {
            c.fire -= dt;
            FX.Emit(s.x + (UnityEngine.Random.value - .5f) * 1.5f, s.y + .8f, s.z + (UnityEngine.Random.value - .5f) * 1.5f, 0, 2 + UnityEngine.Random.value * 2, 0, .6f, .7f, .2f, FX.FIRE, FX.FIRE2, -1, .8f);
            if (UnityEngine.Random.value < dt * 8) FX.Emit(s.x, s.y + 1.4f, s.z, 0, 2, 0, 2, .8f, 2.5f, FX.SMK, FX.SMK2, -.6f, .5f);
        }
        if (c.tk == "police") c.Siren(!c.dead && (c.mode == "cop" || c.parkedCop) && c.ai != null && !c.ai.offduty && GameState.wanted > 0);
    }

    readonly List<(RoadNet.Road r, float len)> near = new List<(RoadNet.Road, float)>();

    CarController SpawnTraffic(bool parked, float px, float pz)
    {
        float range = parked ? 160 : 200;
        near.Clear(); float tot = 0;
        foreach (var r in RoadNet.roads)
        {
            float lo = Mathf.Min(r.a, r.b), hi = Mathf.Max(r.a, r.b), cc = r.h ? pz : px, pp = r.h ? px : pz;
            if (Mathf.Abs(r.c - cc) > range) continue;
            float len = Mathf.Min(hi, pp + range) - Mathf.Max(lo, pp - range);
            if (len > 30) { near.Add((r, len)); tot += len; }
        }
        if (near.Count == 0) return null;
        for (int tries = 0; tries < 14; tries++)
        {
            float k = UnityEngine.Random.value * tot; var r = near[0].r;
            foreach (var (q, len) in near) { k -= len; if (k <= 0) { r = q; break; } }
            if (r.type == "dirt" && UnityEngine.Random.value < .7f) continue;
            if (!parked && r.type == "city" && r.w <= 12 && UnityEngine.Random.value < .55f) continue;
            float p;
            if (r.h) { if (Mathf.Abs(r.c - pz) > range) continue; p = px + (UnityEngine.Random.value * 2 - 1) * range; if (p < r.a + 15 || p > r.b - 15) continue; }
            else { if (Mathf.Abs(r.c - px) > range) continue; p = pz + (UnityEngine.Random.value * 2 - 1) * range; if (p < r.a + 15 || p > r.b - 15) continue; }
            int dir = UnityEngine.Random.value < .5f ? 1 : -1, lane = r.type == "hwy" ? (UnityEngine.Random.value < .5f ? 0 : 1) : 0;
            Vector2 pos; float h = r.h ? (dir > 0 ? Mathf.PI / 2 : -Mathf.PI / 2) : (dir > 0 ? 0 : Mathf.PI);
            if (parked) { if (r.type == "hwy") continue; float side = UnityEngine.Random.value < .5f ? -1 : 1, lat = r.c + side * (r.hw - 1.05f); pos = r.h ? new Vector2(p, lat) : new Vector2(lat, p); }
            else pos = RoadNet.LanePt(r, dir, lane, p);
            if (Vector2.Distance(pos, new Vector2(px, pz)) < (parked ? 35 : 75)) continue;
            if (CarSim.Surface(pos.x, pos.y) < CarSim.WaterLevel + .3f) continue;
            bool busy = false;
            foreach (var c in cars) if ((c.sim.x - pos.x) * (c.sim.x - pos.x) + (c.sim.z - pos.y) * (c.sim.z - pos.y) < 64) { busy = true; break; }
            if (busy) continue;
            foreach (var c in r.cross) { Vector2 q = r.h ? new Vector2(c.p, r.c) : new Vector2(r.c, c.p); if ((q - pos).sqrMagnitude < (c.other.hw + 8) * (c.other.hw + 8)) busy = true; }
            if (busy) continue;
            float w = UnityEngine.Random.value;
            string tk = w < .30f ? "sedan" : w < .52f ? "suv" : w < .68f ? "sports" : w < .72f ? "rareCoupe" : w < .84f ? "taxi" : w < .92f ? "van" : "sedan";
            if (parked && UnityEngine.Random.value < .16f) { float b = UnityEngine.Random.value; tk = b < .4f ? "scooter" : b < .75f ? "sportbike" : "dirtbike"; }
            if (!types.TryGetValue(tk, out var t)) continue;
            int color = tk != "taxi" && tk != "rareCoupe" && UnityEngine.Random.value < .33f ? PASTEL[UnityEngine.Random.Range(0, PASTEL.Length)]
                : Convert.ToInt32(t.colors[UnityEngine.Random.Range(0, t.colors.Length)], 16);
            var car = Spawn(tk, color, pos.x, 0, pos.y, h, parked ? "parked" : "traffic");
            if (parked) car.hp *= .8f + UnityEngine.Random.value * .2f;
            if (!parked)
            {
                car.occ = "ai";
                float sp = RoadNet.Lim(r) * (.8f + UnityEngine.Random.value * .4f);
                car.ai = new TrafficAI.AI { rs = new TrafficAI.RS { road = r, dir = dir, lane = lane, s = p }, vmax = sp };
                car.sim.vx = Mathf.Sin(h) * sp * .7f; car.sim.vz = Mathf.Cos(h) * sp * .7f; car.sim.hb = 0;
                TrafficAI.ExtendRoute(car.ai);
            }
            return car;
        }
        return null;
    }

    // motorbikes: hold Shift while accelerating to pull a wheelie (steering goes light); long wheelies pay a little
    float wheelieT;
    void BikeInput(CarController c, CarSim s, float dt)
    {
        bool want = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TouchControls.Sprint) && s.thr > 0 && s.vf > 2 && s.vf < 34 && s.hb == 0;
        c.wheelie = Mathf.MoveTowards(c.wheelie, want ? 1 : 0, dt * (want ? 1.5f : 2.6f));
        s.steerIn *= 1 - .65f * c.wheelie;
        if (c.wheelie > .6f) wheelieT += dt;
        else if (wheelieT > 0)
        {
            if (wheelieT > 2f) { int pay = Mathf.RoundToInt(wheelieT * 12); GameState.cash += pay; GameState.Toast($"Wheelie! {wheelieT:0.0} s  +${pay}", 2200); }
            wheelieT = 0;
        }
    }

    public void Enter(CarController c)
    {
        if (c.dead) return;
        if (c.occ != null && c.occ != "player")
        {   // carjack (a stopped car only)
            if (c.sim.Speed > 4) { GameState.Toast("Too fast: you can only carjack a stopped car", 1600); return; }
            GameState.AddCrime(c.cops > 0 ? 4 : c.mode == "parked" ? .6f : 2);
            var s = c.sim;
            if (Peds.Instance) { var p = Peds.Instance.Activate(s.x + Mathf.Cos(s.h) * 2.4f, s.z - Mathf.Sin(s.h) * 2.4f); if (p != null) Peds.Instance.Flee(p, s.x, s.z, 10); }
            GameState.Toast("Carjacked!");
            c.cops = 0;
        }
        PlayerCar = c;
        c.sim.playerDriven = true;
        c.mode = "player"; c.occ = "player"; c.ai = null; c.keep = true;
        if (OwnedCar && OwnedCar != c && !OwnedCar.dead) OwnedCar.keep = false;
        OwnedCar = c;
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        player.GetComponent<PlayerController>().enabled = false;
        if (!c.sim.t.bike && !c.sim.t.jetski) foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;   // a rider stays visible on a bike or jet ski
        if (c.sim.t.heli) GameState.Toast("🚁 Space climb · Shift descend · W/S fly forward/back · A/D turn · E get out after landing", 6000);
        if (follow) follow.Drive(c);
    }

    public void Exit(bool force = false)
    {
        var c = PlayerCar; if (c == null) return; var s = c.sim;
        PlayerCar = null; s.playerDriven = false; s.thr = 0; s.steerIn = 0; s.hb = 1;
        c.mode = c.dead ? "wreck" : "parked"; c.occ = null; c.keep = !c.dead;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        float gx = s.x, gz = s.z;
        foreach (var side in new[] { 1f, -1f, 2.6f, -2.6f })
        {
            float x = s.x + cs * side * (s.t.W / 2f + .9f), z = s.z - sn * side * (s.t.W / 2f + .9f);
            bool bad = false;
            foreach (var col in WorldColliders.Query(x, z, 1f)) if (WorldColliders.CircleBox(x, z, .45f, col, out _, out _, out _)) bad = true;
            if (!bad) { gx = x; gz = z; break; }
        }
        if (s.t.boat && Shore(s.x, s.z, out var land)) { gx = land.x; gz = land.y; }
        float gy = CarSim.Surface(gx, gz);
        player.position = new Vector3(-gx, gy + 1.05f, gz);
        player.rotation = Quaternion.Euler(0, -s.h * Mathf.Rad2Deg, 0);
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = true;
        player.GetComponent<PlayerController>().enabled = true;
        if (force) player.GetComponent<PlayerController>().Knock(new Vector3(-s.vx, 4, s.vz));
        var model = player.GetComponent<PlayerModel>();
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = !(model && model.placeholder == r && model.Loaded);
        if (follow) follow.Walk(-s.h * Mathf.Rad2Deg);
    }
}
