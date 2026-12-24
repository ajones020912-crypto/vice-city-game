using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

// Shops, restaurants, the gym, bars and safehouses you can walk into, ported from the browser game
// (index.html "INTERIORS", "ENTER / EXIT BUILDINGS", "store robberies"). Data and rooms come from the export
// (StreamingAssets/World/int: interiors.json + one model per room).
// - Every door has a glowing beam and a spinning marker in its colour; E within 3.6 m on foot goes in.
// - Rooms sit far out at sea (x = 6000 + i*80 in the game) at floor height 0, closed on all sides, lit by
//   two lamps like the game's interiorLight / interiorFill. Inside: E at the counter opens the shop, E at the door
//   leaves; R at the counter with a loaded gun robs the register (burger, clothes and gun shops; 3 s, 5 min restock).
// Game coordinates throughout (Unity x = -game x).
public class Interiors : MonoBehaviour
{
    [Serializable] public class Door { public float x, z, rx, rz; public string kind, name, col; }
    [Serializable] public class Room { public string kind, name; public float cx, cz, ex, ez, kx, kz; public float[] cols; }
    [Serializable] public class Step { public string text, type, need, tk; public float[] pos, near; public float r, h; public bool car, needCar, boat, weapon; public int color, n; public float time; public string lose; }
    [Serializable] public class Mission { public string id, title, done; public bool auto; public int req, reward, rep, rel; public float time; public float[] giver; public Step[] steps; }
    [Serializable] class File { public Door[] doors; public Room[] rooms; public Mission[] missions; }

    public static Interiors Instance { get; private set; }
    public Transform player;
    public FollowCamera follow;
    public Door[] doors = new Door[0];
    public Mission[] missions = new Mission[0];
    readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
    readonly Dictionary<string, Task<GltfImport>> models = new Dictionary<string, Task<GltfImport>>();
    readonly Dictionary<string, GameObject> built = new Dictionary<string, GameObject>();
    public bool Ready { get; private set; }

    public Door NearDoor { get; private set; }
    public Door InsideDoor { get; private set; }
    public Room InsideRoom { get; private set; }
    public CarController ServiceCar { get; private set; }   // the car parked outside Wrench Works / Pay 'n' Spray
    public bool Busy { get; private set; }
    float grace;        // WALKIN_V1: no re-trigger right after crossing a doorway
    float fadeSec = .45f;
    public static string Prompt;                               // shown by the HUD
    public float robT = -1;

    readonly List<Transform> icons = new List<Transform>();
    Light lamp, fill;
    string root;

    void Awake() { Instance = this; root = Application.streamingAssetsPath + "/World/int/"; }

    IEnumerator Start()
    {
        while (WorldLoader.Instance == null || !WorldLoader.Instance.Ready) yield return null;
        using (var r = UnityWebRequest.Get(root + "interiors.json"))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("interiors.json missing"); yield break; }
            var f = JsonUtility.FromJson<File>(r.downloadHandler.text);
            doors = f.doors ?? new Door[0]; missions = f.missions ?? new Mission[0];
            foreach (var room in f.rooms) rooms[room.kind] = room;
        }
        BuildMarkers();
        Ready = true;
    }

    static Color Col(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
    float PX => -player.position.x;
    float PZ => player.position.z;
    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;

    // ---- buildMarkers: open cylinder r 0.9, 7 m tall, additive 28%; octahedron 0.4 at 2.8 m
    void BuildMarkers()
    {
        var beam = Beam(.9f, 7, 12);
        var oct = Octahedron(.4f);
        var fxShader = Shader.Find("ViceCity/FX"); var lampShader = Shader.Find("ViceCity/Lamp");
        var mats = new Dictionary<string, (Material, Material)>();
        var holder = new GameObject("Doors").transform; holder.SetParent(transform, false);
        foreach (var d in doors)
        {
            if (!mats.TryGetValue(d.col, out var m))
            {
                var c = Col(d.col);
                var mb = new Material(fxShader) { color = new Color(c.r, c.g, c.b, .28f) };
                var mi = new Material(lampShader) { color = c };
                mats[d.col] = m = (mb, mi);
            }
            float gy = H(d.x, d.z);
            var b = new GameObject("Door " + d.kind); b.transform.SetParent(holder, false);
            b.transform.position = new Vector3(-d.x, gy, d.z);
            b.AddComponent<MeshFilter>().sharedMesh = beam; var br = b.AddComponent<MeshRenderer>(); br.sharedMaterial = m.Item1; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var ic = new GameObject("Icon"); ic.transform.SetParent(b.transform, false); ic.transform.localPosition = new Vector3(0, 2.8f, 0);
            ic.AddComponent<MeshFilter>().sharedMesh = oct; var ir = ic.AddComponent<MeshRenderer>(); ir.sharedMaterial = m.Item2; ir.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            icons.Add(ic.transform);
        }
    }

    public static Mesh Beam(float r, float h, int seg)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>(); var uv = new List<Vector2>();
        for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2 / seg; var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); v.Add(p); v.Add(p + Vector3.up * h); }
        for (int i = 0; i < seg; i++) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 }); }
        foreach (var _ in v) { col.Add(Color.white); uv.Add(new Vector2(-1, 0)); }
        var m = new Mesh(); m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    public static Mesh Octahedron(float r)
    {
        var m = new Mesh();
        m.vertices = new[] { new Vector3(r, 0, 0), new Vector3(-r, 0, 0), new Vector3(0, r, 0), new Vector3(0, -r, 0), new Vector3(0, 0, r), new Vector3(0, 0, -r) };
        m.triangles = new[] { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 4, 3, 0, 1, 3, 4, 5, 3, 1, 0, 3, 5 };
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    void Update()
    {
        if (!Ready || !player) return;
        float dt = Time.deltaTime;
        foreach (var t in icons) t.Rotate(0, dt * 90, 0, Space.Self);
        bool onFoot = Vehicles.Instance == null || Vehicles.Instance.PlayerCar == null;
        NearDoor = null; Prompt = null;
        float px = PX, pz = PZ;
        if (InsideRoom == null)
        {
            if (onFoot && GameState.alive && !Busy)
            {
                float bd = 3.6f;
                foreach (var d in doors) { float q = Dist(d.x, d.z, px, pz); if (q < bd) { bd = q; NearDoor = d; } }
                if (NearDoor != null) Prompt = "[E] Enter " + NearDoor.name;
                if (NearDoor != null && Time.time > grace && Dist(NearDoor.x, NearDoor.z, px, pz) < 1.3f) { fadeSec = .15f; StartCoroutine(Enter(NearDoor)); }
            }
            return;
        }
        // inside
        var o = InsideRoom; float kx = o.cx + o.kx, kz = o.cz + o.kz, ex = o.cx + o.ex, ez = o.cz + o.ez;
        bool atCounter = Dist(px, pz, kx, kz) < 3.2f, atExit = Dist(px, pz, ex, ez) < 3.4f;
        if (!Busy && Time.time > grace && pz > o.cz + 6.3f && Mathf.Abs(px - o.cx) < 1.3f) { fadeSec = .15f; StartCoroutine(Exit()); }
        if (!(Shops.Instance && Shops.Instance.Consumed))
        {
            if (atCounter) Prompt = "[E] " + CounterPrompt(o.kind);
            else if (atExit) Prompt = "[E] Leave";
            if (robT >= 0) Prompt = null;
        }
        if (Input.GetKeyDown(KeyCode.R) && GameState.alive && !(Shops.Instance && Shops.Instance.Consumed)) StartRobbery();
        UpdateRobbery(dt);
    }

    static string CounterPrompt(string k)
    {
        switch (k)
        {
            case "safe": return "Use bed / save";
            case "bank": return "Teller: accounts · [R] Rob the bank";
            case "hotel": return "Front desk";
            case "mansion": return Shops.MansionOwned ? "Your estate: save · sleep · armory" : "Talk to the butler";
            case "studio": return "Mixing desk";
            case "arcade": return "Prize counter";
            case "police": return "Talk to the desk officer";
            case "hospital": return "Reception";
            default: return Robbable.Contains(k) ? "Shop · [R] Rob register" : "Shop";
        }
    }

    static float Dist(float ax, float az, float bx, float bz) => Mathf.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    // E: inside, counter -> shop, door -> leave; outside, a door within reach -> enter. Returns true if used.
    public bool HandleE()
    {
        if (!Ready || Busy) return Busy;
        if (InsideRoom != null)
        {
            var o = InsideRoom; float px = PX, pz = PZ;
            if (Dist(px, pz, o.cx + o.kx, o.cz + o.kz) < 3.2f) { if (Shops.Instance) Shops.Instance.Show(InsideDoor.kind, InsideDoor.name); }
            else if (Dist(px, pz, o.cx + o.ex, o.cz + o.ez) < 3.4f) StartCoroutine(Exit());
            return true;
        }
        if (NearDoor != null) { StartCoroutine(Enter(NearDoor)); return true; }
        return false;
    }

    Task<GltfImport> Model(string kind)
    {
        if (!models.TryGetValue(kind, out var t)) models[kind] = t = LoadModel(kind);
        return t;
    }
    async Task<GltfImport> LoadModel(string kind)
    {
        var g = new GltfImport();
        if (await g.Load(root + kind + ".glb")) return g;
        Debug.LogError("Interior failed: " + kind); return null;
    }

    IEnumerator Fade(float to, float sec)
    {
        float from = GameState.fade;
        for (float t = 0; t < sec; t += Time.deltaTime) { GameState.fade = Mathf.Lerp(from, to, t / sec); yield return null; }
        GameState.fade = to;
    }

    void Teleport(float x, float y, float z, float yawDeg)
    {
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        player.position = new Vector3(-x, y + 1.05f, z);
        player.rotation = Quaternion.Euler(0, yawDeg, 0);
        if (cc) cc.enabled = true;
    }

    IEnumerator Enter(Door door)
    {
        if (!rooms.TryGetValue(door.kind, out var o)) { GameState.Toast("This store is closed right now"); yield break; }
        Busy = true;
        // repair / respray: the nearest drivable car within 18 m of the door
        ServiceCar = null;
        if ((door.kind == "repair" || door.kind == "spray") && Vehicles.Instance)
        {
            float bd = 18;
            foreach (var c in Vehicles.Instance.cars) { if (c.dead) continue; float d = Dist(c.sim.x, c.sim.z, door.x, door.z); if (d < bd) { bd = d; ServiceCar = c; } }
            if (ServiceCar) ServiceCar.keep = true;
        }
        var load = Model(door.kind);
        yield return Fade(1, fadeSec);
        while (!load.IsCompleted) yield return null;
        if (!built.TryGetValue(door.kind, out var go))
        {
            go = new GameObject("Interior " + door.kind);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(-o.cx, 0, o.cz);
            if (load.Result != null)
            {
                var inst = load.Result.InstantiateMainSceneAsync(go.transform);
                while (!inst.IsCompleted) yield return null;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            }
            // collision: floor, walls and counters (the room's boxes, floor at 0)
            var floor = go.AddComponent<BoxCollider>(); floor.center = new Vector3(0, -.25f, 0); floor.size = new Vector3(22, .5f, 16);
            var c = o.cols;
            for (int i = 0; i + 4 < c.Length; i += 5)
            {
                var bx = go.AddComponent<BoxCollider>();
                float x0 = c[i], z0 = c[i + 1], x1 = c[i + 2], z1 = c[i + 3], h = c[i + 4];
                bx.center = new Vector3(-(x0 + x1) / 2, h / 2, (z0 + z1) / 2); bx.size = new Vector3(x1 - x0, h, z1 - z0);
            }
            built[door.kind] = go;
        }
        foreach (var kv in built) kv.Value.SetActive(kv.Key == door.kind);
        InsideDoor = door; InsideRoom = o; Vehicles.InsideInterior = true;
        Lights(true, o);
        Teleport(o.cx, 0, o.cz + (fadeSec < .3f ? 6.1f : 4.6f), 180);
        grace = Time.time + 1.2f;
        if (follow) follow.Walk(180);
        GameState.Toast(door.name, 1800);
        yield return Fade(0, fadeSec * 1.5f);
        fadeSec = .45f;
        Busy = false;
    }

    public IEnumerator Exit()
    {
        if (InsideRoom == null) yield break;
        Busy = true; robT = -1;
        if (Shops.Instance) Shops.Instance.Close();
        yield return Fade(1, fadeSec);
        LeaveNow();
        grace = Time.time + 1.2f;
        yield return Fade(0, fadeSec * 1.5f);
        fadeSec = .45f;
        Busy = false;
    }

    // back out of the door at once (also used when you die or are arrested inside)
    public void LeaveNow()
    {
        if (InsideRoom == null) return;
        var d = InsideDoor;
        foreach (var kv in built) kv.Value.SetActive(false);
        InsideRoom = null; InsideDoor = null; Vehicles.InsideInterior = false; Lights(false, null);
        if (ServiceCar) { ServiceCar.keep = false; ServiceCar = null; }
        Teleport(d.rx, H(d.rx, d.rz), d.rz, 0);
        if (follow) follow.Walk(0);
    }

    // interiorLight (1.6, 36 m) and interiorFill (0.9, 28 m)
    void Lights(bool on, Room o)
    {
        if (!lamp)
        {
            lamp = new GameObject("InteriorLight").AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(1, .95f, .86f); lamp.shadows = LightShadows.None; lamp.transform.SetParent(transform, false);
            fill = new GameObject("InteriorFill").AddComponent<Light>(); fill.type = LightType.Point; fill.color = new Color(.95f, .97f, 1f); fill.shadows = LightShadows.None; fill.transform.SetParent(transform, false);
        }
        lamp.enabled = fill.enabled = on;
        if (!on) return;
        lamp.transform.position = new Vector3(-o.cx, 3.4f, o.cz - .5f); lamp.range = 36; lamp.intensity = 2.4f;
        fill.transform.position = new Vector3(-o.cx, 2.4f, o.cz + 3); fill.range = 28; fill.intensity = 1.4f;
    }

    // ---- store robberies
    static readonly HashSet<string> Robbable = new HashSet<string> { "burger", "clothes", "ammu" };
    string RobKey(Door d) => d.kind + ":" + Mathf.RoundToInt(d.x) + ":" + Mathf.RoundToInt(d.z);

    public string CanRob()
    {
        if (!GameState.alive || InsideRoom == null || Busy) return "Enter a store first.";
        var d = InsideDoor; var o = InsideRoom;
        if (!Robbable.Contains(d.kind) && d.kind != "bank") return "You cannot rob this location.";
        if (Dist(PX, PZ, o.cx + o.kx, o.cz + o.kz) > 3.6f) return "Move closer to the counter.";
        var w = GameState.weapon;
        if (w == "fists" || !GameState.owned.Contains(w) || GameState.ammo[w] <= 0) return "Equip a loaded firearm first (2–5).";
        if (GameState.robberyCooldowns.TryGetValue(RobKey(d), out var until) && until > GameState.time) return d.kind == "bank" ? "The tellers have nothing left. Try again in " + Mathf.CeilToInt((until - GameState.time) / 60) + " min." : "Register empty. Restocks in " + Mathf.CeilToInt(until - GameState.time) + " seconds.";
        return "";
    }

    public string CanHeist() => InsideDoor != null && InsideDoor.kind == "bank" ? CanRob() : "Go inside a bank first.";

    public void StartRobbery()
    {
        if (robT >= 0) return;
        var reason = CanRob(); if (reason != "") { GameState.Toast(reason, 2400); return; }
        if (Shops.Instance) Shops.Instance.Close();
        robT = 0;
        if (InsideDoor.kind == "bank") GameState.AddCrime(6);   // the alarm goes off at once
    }

    void UpdateRobbery(float dt)
    {
        if (robT < 0) return;
        var reason = CanRob(); if (reason != "") { robT = -1; if (lamp) lamp.color = new Color(1, .95f, .86f); GameState.Toast(reason); return; }
        robT += dt;
        bool bank = InsideDoor.kind == "bank"; float need = bank ? 8 : 3;
        Prompt = (bank ? "BAGGING THE CASH · the alarm is ringing " : "TAKING REGISTER CASH · stay by the counter ") + Mathf.Min(99, Mathf.FloorToInt(robT / need * 100)) + "%";
        if (lamp) lamp.color = bank && Mathf.FloorToInt(robT * 3) % 2 == 1 ? new Color(1, .19f, .19f) : new Color(1, .95f, .86f);
        if (robT < need) return;
        robT = -1;
        if (lamp) lamp.color = new Color(1, .95f, .86f);
        if (bank)
        {
            int take = Mathf.RoundToInt(2500 + UnityEngine.Random.value * 2500 + Mathf.Min(200, Mathf.Max(0, GameState.rep)) * 5);
            GameState.robberyCooldowns[RobKey(InsideDoor)] = GameState.time + 600;
            GameState.lastRobT = GameState.time; GameState.cash += take;
            GameState.AddCrime(Mathf.Max(16, 14 - GameState.crime)); GameState.AddRep(6);
            GameState.ShowBanner("BANK ROBBED", "+$" + take.ToString("N0") + " · get out and lose the police", new Color(1, .56f, .51f), 3800);
            return;
        }
        int amount = Mathf.RoundToInt(150 + UnityEngine.Random.value * 300 + Mathf.Min(150, Mathf.Max(0, GameState.rep)) * 1.5f);
        GameState.robberyCooldowns[RobKey(InsideDoor)] = GameState.time + 300;
        GameState.lastRobT = GameState.time;
        GameState.cash += amount;
        GameState.AddCrime(Mathf.Max(9, 8 - GameState.crime));
        GameState.AddRep(2);
        GameState.ShowBanner("REGISTER EMPTIED", "+$" + amount + " · escape and lose the police", new Color(1, .56f, .51f), 3500);
    }
}
