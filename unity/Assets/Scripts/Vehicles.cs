using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

// Cars: loads the car models and handling values exported from the browser game (StreamingAssets/World/cars),
// spawns the cars the game parks at the start, steps every car with CarSim, and handles getting in and out
// like the game does: E near a car (within 4.6 m) to get in, E again to get out (below 12 m/s).
// Driving: W/S throttle and brake/reverse, A/D steer, Space handbrake.
public class Vehicles : MonoBehaviour
{
    [Serializable] class Parked { public string tk, color; public float x, y, z, h; }
    [Serializable] class CarsFile { public CarType[] types; public Parked[] parked; }

    public static Vehicles Instance { get; private set; }
    public Transform player;
    public FollowCamera follow;

    public readonly List<CarController> cars = new List<CarController>();
    public CarController PlayerCar { get; private set; }
    public CarController NearCar { get; private set; }

    readonly Dictionary<string, CarType> types = new Dictionary<string, CarType>();
    readonly Dictionary<string, Task<GltfImport>> models = new Dictionary<string, Task<GltfImport>>();
    CarsFile file;
    string root;

    void Awake()
    {
        Instance = this;
        root = Application.streamingAssetsPath + "/World/cars/";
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
        var text = await GetText(root + "cars.json");
        if (text == null) { Debug.LogError("cars.json missing"); return; }
        file = JsonUtility.FromJson<CarsFile>(text);
        foreach (var t in file.types) types[t.key] = t;
        foreach (var p in file.parked) await Spawn(p.tk, p.color, p.x, p.y, p.z, p.h);
    }

    Task<GltfImport> Model(string tk, string color)
    {
        string key = tk + "_" + color;
        if (!models.TryGetValue(key, out var task))
            models[key] = task = LoadModel(key);
        return task;
    }

    async Task<GltfImport> LoadModel(string key)
    {
        var g = new GltfImport();
        if (await g.Load(root + key + ".glb")) return g;
        Debug.LogError("Car model failed: " + key);
        return null;
    }

    public async Task<CarController> Spawn(string tk, string color, float x, float y, float z, float h)
    {
        if (!types.TryGetValue(tk, out var t)) return null;
        var go = new GameObject("Car " + tk);
        var cc = go.AddComponent<CarController>();
        cc.sim = new CarSim { t = t, x = x, y = Mathf.Max(y, CarSim.Surface != null ? CarSim.Surface(x, z) : y), z = z, h = h, hb = 1 };
        cc.Place();
        cars.Add(cc);
        var model = await Model(tk, color);
        if (model == null || go == null) return cc;
        var holder = new GameObject("Model").transform;
        holder.SetParent(go.transform, false);
        if (await model.InstantiateMainSceneAsync(holder)) cc.BindModel(holder);
        return cc;
    }

    void Update()
    {
        if (WorldLoader.Instance != null && !WorldLoader.Instance.Ready) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        // nearest enterable car
        NearCar = null;
        if (PlayerCar == null && player)
        {
            float best = 4.6f, px = -player.position.x, pz = player.position.z;
            foreach (var c in cars)
            {
                float d = Mathf.Sqrt((c.sim.x - px) * (c.sim.x - px) + (c.sim.z - pz) * (c.sim.z - pz));
                if (d < best) { best = d; NearCar = c; }
            }
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (PlayerCar != null) { if (PlayerCar.sim.Speed < 12f) Exit(); }
            else if (NearCar != null) Enter(NearCar);
        }

        // inputs (same keys as the browser game)
        foreach (var c in cars)
        {
            var s = c.sim;
            if (c == PlayerCar)
            {
                s.thr = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
                s.steerIn = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0) - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
                s.hb = Input.GetKey(KeyCode.Space) ? 1 : 0;
            }
            else { s.thr = 0; s.steerIn = 0; s.hb = s.Speed < 8f ? 1 : 0; }
            if (c == PlayerCar || s.Speed > .05f) s.Step(dt);
        }
        for (int i = 0; i < cars.Count; i++)
            for (int j = i + 1; j < cars.Count; j++)
                CarSim.Collide(cars[i].sim, cars[j].sim);
        foreach (var c in cars) c.Place();

        if (PlayerCar != null && player) player.position = PlayerCar.transform.position + Vector3.up * 1f;
    }

    void Enter(CarController c)
    {
        PlayerCar = c;
        c.sim.playerDriven = true;
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        player.GetComponent<PlayerController>().enabled = false;
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        if (follow) follow.Drive(c);
    }

    void Exit()
    {
        var c = PlayerCar; var s = c.sim;
        PlayerCar = null; s.playerDriven = false; s.thr = 0; s.steerIn = 0; s.hb = 1;
        float sn = Mathf.Sin(s.h), cs = Mathf.Cos(s.h);
        float gx = s.x, gz = s.z;
        foreach (var side in new[] { 1f, -1f, 2.6f, -2.6f })
        {
            float x = s.x + cs * side * (s.t.W / 2f + .9f), z = s.z - sn * side * (s.t.W / 2f + .9f);
            bool bad = false;
            foreach (var col in WorldColliders.Query(x, z, 1f)) if (WorldColliders.CircleBox(x, z, .45f, col, out _, out _, out _)) bad = true;
            if (!bad) { gx = x; gz = z; break; }
        }
        float gy = CarSim.Surface(gx, gz);
        player.position = new Vector3(-gx, gy + 1.05f, gz);
        player.rotation = Quaternion.Euler(0, -s.h * Mathf.Rad2Deg, 0);
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = true;
        player.GetComponent<PlayerController>().enabled = true;
        var model = player.GetComponent<PlayerModel>();
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = !(model && model.placeholder == r && model.Loaded);
        if (follow) follow.Walk(-s.h * Mathf.Rad2Deg);
    }
}
