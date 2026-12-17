using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// Online play in the browser game's shared city (server.js, Socket.IO). The WebGL page owns the connection, the
// Online panel and chat (WebGLTemplates/ViceCity/index.html); this sends our position ~15 times a second through
// window.vcMpSend and shows everyone else: a walking character (Jason or Lucia) with a name tag, or their car.
// Server coordinates are the browser game's (game x = -Unity x); h is the game heading (rotation.y).
public class Multiplayer : MonoBehaviour
{
    [Serializable] public class State
    {
        public string id, name, weapon, tk, anim;
        public float x, y, z, h, spd;
        public string @char;
        public bool vehicle, tp;
        public int color, vcol;
        public float rx, rz;
    }
    [Serializable] class Snapshot { public State[] players; public int count; public string name, ch; }
    [Serializable] class Outgoing
    {
        public float x, y, z, h, spd; public string @char, weapon, tk, name; public bool vehicle; public int health, wanted, vcol;
    }

    class Peer
    {
        public State s; public GameObject root; public HumanRig rig; public bool rigLoading;
        public Vector3 pos, target; public float yaw, targetYaw, speed;
        public GameObject car; public string carTk; public bool carLoading, seen;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void VC_MpSend(string json);
    [DllImport("__Internal")] static extern void VC_MpChat();
    [DllImport("__Internal")] static extern void VC_MpHit(string target, float dmg, string kind);
    [DllImport("__Internal")] static extern void VC_MpDown(string by);
#else
    static void VC_MpSend(string json) { }
    static void VC_MpChat() { }
    static void VC_MpHit(string target, float dmg, string kind) { }
    static void VC_MpDown(string by) { }
#endif
    public static Multiplayer Instance;
    public static string Prompt;
    void Awake() { Instance = this; }

    // ---- player vs player: Combat asks for the nearest online player along a shot; we report hits to the server
    [Serializable] class PvpHit { public string from, name, kind; public float dmg; }
    public bool RayPeer(Vector3 gameOrigin, Vector3 gameDir, float maxT, out float t, out string id, out Vector3 gameHit)
    {
        t = maxT; id = null; gameHit = Vector3.zero;
        foreach (var kv in peers)
        {
            var p = kv.Value; if (p.s == null || p.root == null || !p.root.activeSelf) continue;
            var c = new Vector3(-p.pos.x, p.pos.y, p.pos.z);            // game space
            bool car = p.car && p.car.activeSelf; float r = car ? 1.4f : .45f, top = car ? 1.6f : 1.85f;
            // ray vs vertical capsule-ish cylinder
            var o = gameOrigin - c; var d = gameDir;
            float a = d.x * d.x + d.z * d.z, b = 2 * (o.x * d.x + o.z * d.z), cc = o.x * o.x + o.z * o.z - r * r;
            if (a < 1e-6f) continue;
            float disc = b * b - 4 * a * cc; if (disc < 0) continue;
            float tt = (-b - Mathf.Sqrt(disc)) / (2 * a); if (tt < 0) tt = (-b + Mathf.Sqrt(disc)) / (2 * a);
            if (tt < 0 || tt >= t) continue;
            float y = o.y + d.y * tt; if (y < 0 || y > top) continue;
            t = tt; id = kv.Key; gameHit = gameOrigin + gameDir * tt;
        }
        return id != null;
    }
    public void ReportHit(string id, float dmg, string kind) { if (Online && id != null) VC_MpHit(id, dmg, kind); }
    public void OnPvpHit(string json)
    {
        var h = JsonUtility.FromJson<PvpHit>(json); if (h == null || !GameState.alive) return;
        GameState.HurtPlayer(h.dmg);
        if (player) Gore.Shot(new Vector3(-player.position.x, player.position.y + .35f, player.position.z), Vector3.up * .3f + UnityEngine.Random.insideUnitSphere * .5f, false, .5f);
        if (!GameState.alive) { VC_MpDown(h.from); GameState.Toast(h.name + " wasted you"); }
    }

    // ---- riding along in another player's car (G)
    string rideWith; Vector3 rideOffset;
    public bool Riding => rideWith != null;

    public static bool Online { get; private set; }
    public static int Count { get; private set; }
    readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
    string myName = "Player", myChar = "jason";
    float sendT;
    Transform player;
    GUIStyle tag, tagShadow;

    // ---- from the page
    public void SetCapture(string on)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        WebGLInput.captureAllKeyboardInput = on == "on";
#endif
    }

    public void OnJoined(string json)
    {
        Debug.Log("[MP] joined " + json);
        var d = JsonUtility.FromJson<Snapshot>(json);
        Online = true; Count = d.count;
        if (!string.IsNullOrEmpty(d.name)) myName = d.name;
        if (!string.IsNullOrEmpty(d.ch)) myChar = d.ch;
        foreach (var id in new List<string>(peers.Keys)) Remove(id);
        if (d.players != null) foreach (var p in d.players) Upsert(p);
    }

    int upserts;
    public void OnUpsert(string json)
    {
        try { var s = JsonUtility.FromJson<State>(json); if (s != null) Upsert(s); if (upserts++ < 3) Debug.Log("[MP] upsert " + json); }
        catch (Exception e) { Debug.LogError("[MP] OnUpsert: " + e); }
    }
    public void OnLeft(string id) => Remove(id);
    public void OnLeftWorld() { Online = false; foreach (var id in new List<string>(peers.Keys)) Remove(id); }

    void Upsert(State s)
    {
        if (string.IsNullOrEmpty(s.id)) return;
        var target = new Vector3(-s.x, s.y, s.z);
        if (!peers.TryGetValue(s.id, out var p))
        {
            p = new Peer { root = new GameObject("Online " + s.name), pos = target, yaw = -s.h * Mathf.Rad2Deg };
            p.root.transform.SetParent(transform, false);
            peers[s.id] = p;
        }
        bool snap = s.tp || (target - p.pos).sqrMagnitude > 40 * 40;
        p.s = s; p.target = target; p.targetYaw = -s.h * Mathf.Rad2Deg;
        if (snap) { p.pos = target; p.yaw = p.targetYaw; }
        p.speed = s.spd;
    }

    void Remove(string id)
    {
        if (!peers.TryGetValue(id, out var p)) return;
        if (p.root) Destroy(p.root);
        peers.Remove(id);
    }

    // ---- every frame
    void Update()
    {
        if (!player) { var pc = FindObjectOfType<PlayerController>(); if (pc) player = pc.transform; }
        if (Online && Input.GetKeyDown(KeyCode.T) && !Hud.MapOpen) VC_MpChat();
        float dt = Time.deltaTime;
        foreach (var p in peers.Values)
            try { Drive(p, dt); } catch (Exception e) { Debug.LogError("[MP] Drive: " + e); }
        Prompt = null;
        if (Online && player != null) RideUpdate();
        if (!Online || player == null) return;
        sendT += dt; if (sendT < .066f) return; sendT = 0;
        var o = new Outgoing { name = myName, @char = myChar, weapon = GameState.weapon, health = Mathf.RoundToInt(GameState.hp), wanted = GameState.wanted };
        var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        if (car != null && car.sim != null)
        {
            o.x = car.sim.x; o.y = car.sim.y; o.z = car.sim.z; o.h = car.sim.h; o.vehicle = true; o.tk = car.tk; o.vcol = car.color; o.spd = Mathf.Round(car.sim.Speed);
        }
        else
        {
            var pc = player.GetComponent<PlayerController>();
            o.x = -player.position.x; o.y = player.position.y - 1f; o.z = player.position.z; o.h = -player.eulerAngles.y * Mathf.Deg2Rad;
            o.spd = pc ? Mathf.Round(pc.GroundSpeed * 100) / 100 : 0;
        }
        VC_MpSend(JsonUtility.ToJson(o));
    }

    void RideUpdate()
    {
        var pc = player.GetComponent<PlayerController>();
        bool onFoot = Vehicles.Instance && Vehicles.Instance.PlayerCar == null && GameState.alive;
        if (rideWith != null)
        {
            if (!peers.TryGetValue(rideWith, out var p) || p.s == null || !p.s.vehicle || Input.GetKeyDown(KeyCode.G) || !GameState.alive) { StopRide(p); return; }
            player.position = p.pos + p.root.transform.rotation * rideOffset + Vector3.up * 1.0f;
            player.rotation = Quaternion.Euler(0, p.yaw, 0);
            Prompt = "[G] Get out (riding with " + p.s.name + ")";
            return;
        }
        if (!onFoot) return;
        foreach (var kv in peers)
        {
            var p = kv.Value; if (p.s == null || !p.s.vehicle || p.car == null || !p.car.activeSelf) continue;
            if ((p.pos - player.position).sqrMagnitude > 5.5f * 5.5f) continue;
            Prompt = "[G] Ride with " + p.s.name;
            if (Input.GetKeyDown(KeyCode.G))
            {
                rideWith = kv.Key; rideOffset = new Vector3(-.45f, .1f, .2f);
                var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
                if (pc) pc.enabled = false;
                foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
                GameState.Toast("Riding with " + p.s.name + " · G to get out");
            }
            break;
        }
    }

    void StopRide(Peer p)
    {
        rideWith = null;
        if (p != null && p.root) player.position = p.pos + p.root.transform.right * 2.4f + Vector3.up * 1.05f;
        var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = true;
        var pc = player.GetComponent<PlayerController>(); if (pc) pc.enabled = true;
        var model = player.GetComponent<PlayerModel>();
        foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = !(model && model.placeholder == r && model.Loaded);
    }

    void Drive(Peer p, float dt)
    {
        var s = p.s; if (s == null || p.root == null) return;
        // the server starts everyone at the origin until their first position arrives
        bool placed = p.seen || !(Mathf.Abs(s.x) < .01f && Mathf.Abs(s.z) < .01f);
        p.seen = placed; p.root.SetActive(placed);
        if (!placed) return;
        float k = 1 - Mathf.Exp(-10f * dt);
        p.pos = Vector3.Lerp(p.pos, p.target, k);
        p.yaw = Mathf.LerpAngle(p.yaw, p.targetYaw, 1 - Mathf.Exp(-12f * dt));
        p.root.transform.SetPositionAndRotation(p.pos, Quaternion.Euler(0, p.yaw, 0));
        if (p.car && s.vehicle) p.car.transform.localRotation = Quaternion.Euler(s.rx * Mathf.Rad2Deg, 0, -s.rz * Mathf.Rad2Deg);

        bool inCar = s.vehicle && !string.IsNullOrEmpty(s.tk);
        // their car (a model without physics), swapped when they change vehicles
        if (inCar && p.carTk != s.tk && !p.carLoading && Vehicles.Instance) LoadCar(p, s.tk, s.vcol);
        if (p.car) p.car.SetActive(inCar);
        // their character
        if (p.rig == null && !p.rigLoading) LoadBody(p, s.@char);
        if (p.rig != null)
        {
            bool show = !(inCar && p.car);
            p.rig.SetVisible(show);
            if (show) p.rig.Animate(Mathf.Min(dt, .05f), inCar ? 0 : p.speed, s.anim == "dead");
        }
    }

    async void LoadCar(Peer p, string tk, int col)
    {
        p.carLoading = true;
        try
        {
            if (p.car) Destroy(p.car);
            var g = await Vehicles.Instance.Ghost(tk, col, p.root.transform);
            if (g == null && (tk.Contains("boat") || tk.Contains("ski"))) g = await Vehicles.Instance.Ghost("speedboat", col, p.root.transform);
            if (g == null && PlaneSize(tk) > 0) g = BuildPlane(tk, p.root.transform);
            if (p.root == null) { if (g) Destroy(g); return; }
            p.car = g; p.carTk = tk;
        }
        catch (Exception e) { Debug.LogError("[MP] car: " + e); p.carTk = tk; }
        finally { p.carLoading = false; }
    }

    async void LoadBody(Peer p, string ch)
    {
        p.rigLoading = true;
        try
        {
            var holder = new GameObject("Body").transform; holder.SetParent(p.root.transform, false);
            var rig = await HumanModels.Spawn(ch == "lucia" ? "luciaC" : "jasonC", holder);
            if (p.root == null) return;
            p.rig = rig;
            Debug.Log("[MP] body ready " + (rig != null));
        }
        catch (Exception e) { Debug.LogError("[MP] body: " + e); }
        finally { p.rigLoading = false; }
    }

    // other players' aircraft: a generic airliner / jet / prop shape sized for the type (not a replica)
    static float PlaneSize(string tk)
    {
        switch (tk) { case "b747": return 70; case "a330": return 59; case "concorde": return 60; case "a321neo": return 44; case "b737": return 38;
            case "smallJet": return 17; case "fighterJet": return 17; case "propPlane": return 9; default: return 0; }
    }
    static GameObject BuildPlane(string tk, Transform parent)
    {
        float L = PlaneSize(tk), s = L / 40f; bool fighter = tk == "fighterJet", prop = tk == "propPlane";
        var root = new GameObject("Plane " + tk); root.transform.SetParent(parent, false);
        Material M(Color c, float gl) { var m = new Material(Shader.Find("Standard")) { color = c }; m.SetFloat("_Glossiness", gl); return m; }
        var body = M(fighter ? new Color(.45f, .5f, .55f) : new Color(.93f, .94f, .96f), .6f); var dark = M(new Color(.12f, .14f, .18f), .5f); var accent = M(new Color(.1f, .55f, .8f), .5f);
        void P(PrimitiveType t, Vector3 pos, Vector3 sc, Material m, Vector3 rot = default)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos * s; g.transform.localScale = sc * s; g.transform.localRotation = Quaternion.Euler(rot); g.GetComponent<Renderer>().sharedMaterial = m;
        }
        float r = fighter ? 1.4f : prop ? 2.2f : 2.6f;
        P(PrimitiveType.Capsule, new Vector3(0, r, 0), new Vector3(r * 2, 20, r * 2), body, new Vector3(90, 0, 0));
        P(PrimitiveType.Cube, new Vector3(0, r * .9f, fighter ? -4 : 1), new Vector3(fighter ? 18 : 36, .5f, fighter ? 9 : 6), body, new Vector3(0, 0, 0));
        P(PrimitiveType.Cube, new Vector3(0, r * 2.4f, -17), new Vector3(.5f, 7, 4.5f), fighter ? body : accent);
        P(PrimitiveType.Cube, new Vector3(0, r * 1.3f, -17.5f), new Vector3(12, .4f, 3.5f), body);
        P(PrimitiveType.Cube, new Vector3(0, r * 1.45f, 16.5f), new Vector3(r * 1.2f, .7f, 2.2f), dark);
        if (!fighter && !prop) for (int k = -1; k <= 1; k += 2) P(PrimitiveType.Cylinder, new Vector3(k * 8, r * .2f, 2.5f), new Vector3(2.4f, 2.4f, 2.4f), dark, new Vector3(90, 0, 0));
        if (prop) P(PrimitiveType.Cube, new Vector3(0, r, 20.6f), new Vector3(11, .5f, .3f), dark);
        return root;
    }

    // ---- name tags
    void OnGUI()
    {
        if (!Online || peers.Count == 0 || Event.current.type != EventType.Repaint) return;
        var cam = Camera.main; if (!cam) return;
        if (tag == null)
        {
            tag = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 14 };
            tag.normal.textColor = Color.white;
            tagShadow = new GUIStyle(tag); tagShadow.normal.textColor = new Color(0, 0, 0, .75f);
        }
        var m = GUI.matrix; GUI.matrix = Matrix4x4.identity;
        foreach (var p in peers.Values)
        {
            if (p.s == null || p.root == null || !p.root.activeSelf) continue;
            var w = p.pos + Vector3.up * (p.s.vehicle ? 2.3f : 2.15f);
            var sp = cam.WorldToScreenPoint(w);
            if (sp.z < 0 || sp.z > 180) continue;
            float x = sp.x, y = Screen.height - sp.y;
            var c = GameState.Hex(p.s.color != 0 ? p.s.color : 0x5ff2ff);
            tag.normal.textColor = c;
            var r = new Rect(x - 100, y - 12, 200, 24);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), p.s.name, tagShadow);
            GUI.Label(r, p.s.name, tag);
        }
        GUI.matrix = m;
    }
}
