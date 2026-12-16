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
#else
    static void VC_MpSend(string json) { }
    static void VC_MpChat() { }
#endif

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
