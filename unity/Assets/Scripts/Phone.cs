using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// The in-game phone (P, or the ☎ touch button): held in the character's hand, seen in first person (FollowCamera moves
// into their eyes while it is open, unless the phone's Settings turn that off: FirstPerson). A few apps:
//   GPS       set a waypoint (pink on the minimap) to a landmark, the next story mission or your safehouse
//   Taxi      a cab takes you there: the screen fades and you arrive, paying a fare by distance
//   Mechanic  Deke drops your last car at the kerb next to you, repaired
//   Contacts  Marisol (where the next job is), Pim (wipes one wanted star, once in a while, for a fee)
//   Property  what you own and what it earns
// Up/Down or W/S choose, Enter/E/Space open, Backspace/Esc go back, P closes. Clicks and taps work too.
// With the ViceCity web page the phone is the browser game's own HTML phone (WebGLTemplates/ViceCity/phone.js):
// this script sends it the game state while it is open and runs the commands its apps send back (Cmd).
// The page draws it in the hand (phone-handset.js) and adds Camera / Gallery / Settings: 'photo' grabs the frame (Snap).
public class Phone : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void VC_Phone(string json);
    [DllImport("__Internal")] static extern void VC_PhonePhoto(string dataUrl);
#else
    static void VC_Phone(string json) { }
    static void VC_PhonePhoto(string dataUrl) { }
#endif
    public static bool FirstPerson = true;   // first-person view while the phone is out (the phone's Settings app)
    public static Phone Instance { get; private set; }
    float pushT;
    public static bool Open { get; private set; }
    public static Vector2? Waypoint;
    public static string WaypointName;

    struct Item { public string n, d; public System.Action f; }
    string screen = "home"; int sel; readonly List<Item> items = new List<Item>();
    float fade, pimReady;
    System.Action afterFade;
    Texture2D white, body;

    static readonly (string n, Vector2 p)[] Places =
    {
        ("Downtown roundabout", new Vector2(30, -150)), ("Blue Pelican Lounge", new Vector2(621, 60)), ("The Afterglow", new Vector2(218, -330)),
        ("Wrench Works", new Vector2(330, 300)), ("Midtown safehouse", new Vector2(150, 60)), ("Bayfront marina", new Vector2(600, -420)),
        ("International airport", new Vector2(810, 704)), ("Meridian Beach", new Vector2(-700, -1600)), ("Port Calusa", new Vector2(-800, 690)),
    };

    void Awake()
    {
        Instance = this;
        white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
        body = new Texture2D(1, 1); body.SetPixel(0, 0, new Color(.04f, .06f, .12f, .96f)); body.Apply();
    }

    Vector2 PlayerPos(out CarController car)
    {
        var V = Vehicles.Instance; car = V ? V.PlayerCar : null;
        if (car != null) return new Vector2(car.sim.x, car.sim.z);
        return V && V.player ? new Vector2(-V.player.position.x, V.player.position.z) : Vector2.zero;
    }

    void Build()
    {
        items.Clear();
        switch (screen)
        {
            case "home":
                items.Add(new Item { n = "GPS", d = Waypoint.HasValue ? "→ " + WaypointName : "Set a waypoint", f = () => Go("gps") });
                items.Add(new Item { n = "Taxi", d = "Ride anywhere", f = () => Go("taxi") });
                items.Add(new Item { n = "Mechanic", d = "Deke brings your car · $150", f = Mechanic });
                items.Add(new Item { n = "Contacts", d = "Marisol · Pim", f = () => Go("contacts") });
                items.Add(new Item { n = "Property", d = "What you own", f = () => Go("property") });
                if (Waypoint.HasValue) items.Add(new Item { n = "Clear waypoint", d = "", f = () => { Waypoint = null; GameState.Toast("Waypoint cleared", 1500); } });
                break;
            case "gps":
            case "taxi":
            {
                bool taxi = screen == "taxi";
                var pp = PlayerPos(out _);
                var next = NextStory();
                if (next != null) items.Add(Dest("Next job: " + next.title, new Vector2(next.giver[0], next.giver[1]), taxi, pp));
                if (taxi && Waypoint.HasValue) items.Add(Dest("Waypoint: " + WaypointName, Waypoint.Value, true, pp));
                foreach (var (n, p) in Places) items.Add(Dest(n, p, taxi, pp));
                break;
            }
            case "contacts":
            {
                var next = NextStory();
                items.Add(new Item { n = "Marisol", d = next != null ? "\"" + next.title + "\" is ready" : "\"Take some time off.\"", f = () =>
                {
                    if (next == null) { GameState.Toast("Marisol: \"Nothing right now. Enjoy the coast.\""); return; }
                    SetWaypoint(new Vector2(next.giver[0], next.giver[1]), next.title);
                    GameState.Toast("Marisol: \"Come and see me. I've marked it on your GPS.\"", 3500); Close();
                } });
                bool ready = Time.time >= pimReady;
                items.Add(new Item { n = "Pim", d = GameState.wanted > 0 ? (ready ? "Lose a star · $400" : "Busy, call back later") : "No heat to wipe", f = () =>
                {
                    if (GameState.wanted <= 0) { GameState.Toast("Pim: \"You're clean. Stop calling me.\""); return; }
                    if (Time.time < pimReady) { GameState.Toast("Pim: \"The police radio needs a few minutes to forget you.\""); return; }
                    if (GameState.cash < 400) { GameState.Toast("Pim: \"That's $400. You don't have $400.\""); return; }
                    GameState.cash -= 400; pimReady = Time.time + 120;
                    int target = Mathf.Max(0, GameState.wanted - 1);
                    if (target == 0) GameState.ClearWanted(); else GameState.crime = Mathf.Min(GameState.crime, new[] { 0, 1, 4, 8, 14, 22, 30 }[target] + .05f);
                    GameState.Toast("Pim: \"Done. You're one star lighter.\"", 3000); Close();
                } });
                items.Add(new Item { n = "Deke", d = "Mechanic · $150", f = Mechanic });
                break;
            }
            case "property":
            {
                var P = Properties.Instance; int total = 0;
                if (P != null) foreach (var p in P.props)
                    {
                        if (!p.placed) continue; var pp = p;
                        if (!p.garage && p.owned) total += p.income;
                        items.Add(new Item { n = p.name, d = p.owned ? (p.garage ? "Yours · keeps a car" : $"Yours · ${p.income:N0}/day") : $"For sale · ${p.price:N0}",
                            f = () => { SetWaypoint(pp.pos, pp.name); GameState.Toast("Waypoint set: " + pp.name, 2000); Close(); } });
                    }
                items.Insert(0, new Item { n = "Daily income", d = $"${total:N0} every morning at 6:00", f = null });
                break;
            }
        }
        if (screen != "home") items.Add(new Item { n = "‹ Back", d = "", f = () => Go("home") });
        sel = Mathf.Clamp(sel, 0, Mathf.Max(0, items.Count - 1));
    }

    Item Dest(string n, Vector2 p, bool taxi, Vector2 from)
    {
        float km = Vector2.Distance(from, p) / 1000f; int fare = Mathf.Max(15, Mathf.RoundToInt(10 + km * 40));
        return new Item { n = n, d = taxi ? $"{km:0.0} km · ${fare}" : $"{km:0.0} km", f = () => { if (taxi) Taxi(n, p, fare); else { SetWaypoint(p, n); GameState.Toast("Waypoint set: " + n, 2000); Close(); } } };
    }

    static Interiors.Mission NextStory()
    {
        if (Missions.Instance != null && Missions.Instance.Active != null) return null;
        foreach (var m in StoryMissions.All) if (!GameState.missionsDone.Contains(m.id) && StoryMissions.Unlocked(m.id)) return m;
        return null;
    }

    public static void SetWaypoint(Vector2 p, string name) { Waypoint = p; WaypointName = name; }

    void Go(string s) { screen = s; sel = 0; Build(); }

    void Taxi(string name, Vector2 p, int fare)
    {
        var V = Vehicles.Instance;
        if (V == null || !V.player) return;
        if (GameState.wanted > 0) { GameState.Toast("No cab will stop for someone the police are chasing"); return; }
        if (V.PlayerCar != null) { GameState.Toast("Get out of your vehicle to take a cab"); return; }
        if (Vehicles.InsideInterior) { GameState.Toast("Step outside first"); return; }
        if (GameState.cash < fare) { GameState.Toast($"The fare is ${fare}"); return; }
        Close();
        afterFade = () =>
        {
            GameState.cash -= fare;
            var cc = V.player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
            float y = CarSim.Surface != null ? CarSim.Surface(p.x, p.y) : 0;
            V.player.position = new Vector3(-p.x, y + 1.05f, p.y);
            if (cc) cc.enabled = true;
            GameState.clock = Mathf.Repeat(GameState.clock + .4f, 24);
            GameState.Toast($"Taxi to {name} · ${fare}", 3000);
            if (Waypoint.HasValue && Vector2.Distance(Waypoint.Value, p) < 30) Waypoint = null;
        };
        fade = .0001f;
    }

    void Mechanic()
    {
        var V = Vehicles.Instance; if (V == null) return;
        if (V.PlayerCar != null) { GameState.Toast("You're already in a vehicle"); return; }
        var c = V.OwnedCar;
        if (c == null || c.dead || c.sim.t.boat || c.sim.t.aircraft) { GameState.Toast("Deke: \"You don't have a car on record. Go steal one, I mean, buy one.\""); return; }
        if (GameState.cash < 40) { GameState.Toast("Scooter Bros: delivery is $40"); return; }
        var pp = PlayerPos(out _);
        // the nearest road lane beside the player
        Vector2 best = pp + new Vector2(4, 0); float bd = 1e9f;
        foreach (var r in RoadNet.roads)
        {
            if (r.type == "hwy") continue;
            Vector2 q = r.h ? new Vector2(Mathf.Clamp(pp.x, r.a, r.b), r.c + r.hw * .5f) : new Vector2(r.c + r.hw * .5f, Mathf.Clamp(pp.y, r.a, r.b));
            float d = Vector2.Distance(q, pp); if (d < bd && d > 3) { bd = d; best = q; }
        }
        if (bd > 60) { GameState.Toast("Deke: \"I can't get a truck out there.\""); return; }
        GameState.cash -= 40;
        c.sim.flip = null; c.sim.x = best.x; c.sim.z = best.y; c.sim.vx = c.sim.vz = 0; c.sim.y = CarSim.Surface != null ? CarSim.Surface(best.x, best.y) : 0;
        c.sim.h = Mathf.Atan2(pp.x - best.x, pp.y - best.y) + Mathf.PI / 2;
        c.hp = c.sim.t.hp > 0 ? c.sim.t.hp : 100; c.Unbend(); c.Place(); c.keep = true;
        GameState.Toast($"Scooter Bros dropped your {c.sim.t.name} nearby", 2500);
        Close();
    }

    void Toggle() { if (Open) Close(); else { Open = true; screen = "home"; sel = 0; Build(); if (HudBridge.Active) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; PushState(); } } }
    void Close() { Open = false; if (HudBridge.Active) VC_Phone("{\"open\":false}"); }

    // ---- the HTML phone: state out, commands in
    static string Q(string s) => HudBridge.Q(s);
    void PushState()
    {
        var V = Vehicles.Instance; var pp = PlayerPos(out var car);
        int hh = Mathf.FloorToInt(GameState.clock), mm = Mathf.FloorToInt(GameState.clock % 1 * 60);
        var sb = new System.Text.StringBuilder(2048);
        sb.Append("{\"open\":true,\"clock\":").Append(Q($"{hh:00}:{mm:00}")).Append(",\"hour\":").Append(GameState.clock.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
          .Append(",\"cash\":").Append(GameState.cash).Append(",\"wanted\":").Append(GameState.wanted).Append(",\"rep\":").Append(GameState.rep)
          .Append(",\"tier\":").Append(Q(GameState.Tier(GameState.rep))).Append(",\"char\":").Append(Q(GameState.charName)).Append(",\"profile\":").Append(Q(GameState.profile))
          .Append(",\"inCar\":").Append(car != null ? "true" : "false").Append(",\"missions\":").Append(GameState.missionsDone.Count);
        var W = Weather.Instance;
        sb.Append(",\"weather\":").Append(Q(W ? W.Current : "clear")).Append(",\"rain\":").Append(Mathf.RoundToInt(Weather.Rain * 100)).Append(",\"next\":").Append(W ? Mathf.CeilToInt(W.NextChange) : 0);
        var R = Radio.Instance;
        sb.Append(",\"radio\":").Append(R ? R.AllJson() : "[]").Append(",\"station\":").Append(R ? R.Dial : -1);
        var next = NextStory();
        sb.Append(",\"story\":").Append(next != null ? Q(next.title) : "null").Append(",\"waypoint\":").Append(Waypoint.HasValue ? Q(WaypointName) : "null");
        sb.Append(",\"places\":[");
        for (int i = 0; i < Places.Length; i++) { float km = Vector2.Distance(pp, Places[i].p) / 1000f; if (i > 0) sb.Append(','); sb.Append("{\"n\":").Append(Q(Places[i].n)).Append(",\"km\":").Append(km.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(",\"fare\":").Append(Fare(km)).Append('}'); }
        sb.Append("],\"props\":[");
        var P = Properties.Instance; bool first = true;
        if (P != null) foreach (var p in P.props) { if (!p.placed) continue; if (!first) sb.Append(','); first = false; sb.Append("{\"n\":").Append(Q(p.name)).Append(",\"own\":").Append(p.owned ? "true" : "false").Append(",\"price\":").Append(p.price).Append(",\"income\":").Append(p.income).Append(",\"garage\":").Append(p.garage ? "true" : "false").Append('}'); }
        sb.Append(']');
        var oc = V ? V.OwnedCar : null;
        sb.Append(",\"owned\":").Append(oc != null && !oc.dead ? Q(oc.sim.t.name) : "null");
        // WAINK: the nearest other vehicle within 28 m
        CarController near = null; float bd = 28;
        if (V) foreach (var c in V.cars) { if (c == null || c.dead || c == car) continue; float d = Vector2.Distance(pp, new Vector2(c.sim.x, c.sim.z)); if (d < bd) { bd = d; near = c; } }
        if (near != null) sb.Append(",\"scan\":{\"n\":").Append(Q(near.sim.t.name)).Append(",\"value\":").Append(Mathf.RoundToInt((near.sim.t.hp > 0 ? near.sim.t.hp : 100) * 3 + 80)).Append(",\"hp\":").Append(Mathf.RoundToInt(near.hp / Mathf.Max(1, near.sim.t.hp > 0 ? near.sim.t.hp : 100) * 100)).Append('}');
        sb.Append(",\"pim\":").Append(Time.time >= pimReady ? "true" : "false").Append('}');
        VC_Phone(sb.ToString());
    }
    static int Fare(float km) => Mathf.Max(15, Mathf.RoundToInt(10 + km * 40));

    // from phone.js: "name" or "name:arg"
    public void Cmd(string c)
    {
        string name = c, arg = ""; int k = c.IndexOf(':'); if (k >= 0) { name = c.Substring(0, k); arg = c.Substring(k + 1); }
        int.TryParse(arg, out int i);
        var pp = PlayerPos(out _);
        switch (name)
        {
            case "close": Close(); break;
            case "photo": StartCoroutine(Snap()); break;
            case "fp": FirstPerson = i != 0; break;
            case "toast": GameState.Toast(arg, 1800); break;
            case "map": Close(); Hud.MapOpen = true; break;
            case "radio": if (Radio.Instance) Radio.Instance.Select(i); break;
            case "scooter": Mechanic(); break;
            case "save": SaveGame.Save(true); break;
            case "gps": if (i >= 0 && i < Places.Length) { SetWaypoint(Places[i].p, Places[i].n); GameState.Toast("Waypoint set: " + Places[i].n, 2000); } break;
            case "taxi": if (i >= 0 && i < Places.Length) { float km = Vector2.Distance(pp, Places[i].p) / 1000f; Taxi(Places[i].n, Places[i].p, Fare(km)); } break;
            case "story": { var n = NextStory(); if (n != null) { SetWaypoint(new Vector2(n.giver[0], n.giver[1]), n.title); GameState.Toast("Marisol: \"Come and see me. It's on your GPS.\"", 3000); } break; }
            case "clearwp": Waypoint = null; break;
            case "pim": Pim(); break;
            case "prop": { var P = Properties.Instance; int j = 0; if (P != null) foreach (var p in P.props) { if (!p.placed) continue; if (j++ == i) { SetWaypoint(p.pos, p.name); GameState.Toast("Waypoint set: " + p.name, 2000); break; } } break; }
            case "race": { var J = SideJobs.Instance; Vector2? best = null; float bd = 1e9f; if (J != null) foreach (var r in J.RaceStarts) { float d = Vector2.Distance(pp, r); if (d < bd) { bd = d; best = r; } } if (best.HasValue) { SetWaypoint(best.Value, "Street race"); GameState.Toast("Nearest street race marked on your GPS", 2200); } else GameState.Toast("No street races nearby", 2000); break; }
        }
        if (Open && HudBridge.Active) PushState();
    }

    // Camera app: the frame as it is drawn (the HTML phone and HUD are not in it), 540 px wide, back to the page as a JPEG
    System.Collections.IEnumerator Snap()
    {
        yield return new WaitForEndOfFrame();
        string url = "";
        Texture2D full = null, small = null; RenderTexture rt = null;
        try
        {
            full = ScreenCapture.CaptureScreenshotAsTexture();
            int w = Mathf.Min(540, full.width), h = Mathf.Max(1, Mathf.RoundToInt(full.height * (w / (float)full.width)));
            rt = RenderTexture.GetTemporary(w, h, 0);
            Graphics.Blit(full, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            small = new Texture2D(w, h, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply();
            RenderTexture.active = prev;
            url = "data:image/jpeg;base64," + System.Convert.ToBase64String(small.EncodeToJPG(85));
        }
        catch (System.Exception e) { Debug.LogWarning("Phone camera: " + e.Message); }
        finally
        {
            if (rt) RenderTexture.ReleaseTemporary(rt);
            if (full) Destroy(full); if (small) Destroy(small);
        }
        VC_PhonePhoto(url);
    }

    void Pim()
    {
        if (GameState.wanted <= 0) { GameState.Toast("Pim: \"You're clean. Stop calling me.\""); return; }
        if (Time.time < pimReady) { GameState.Toast("Pim: \"The police radio needs a few minutes to forget you.\""); return; }
        if (GameState.cash < 400) { GameState.Toast("Pim: \"That's $400. You don't have $400.\""); return; }
        GameState.cash -= 400; pimReady = Time.time + 120;
        int target = Mathf.Max(0, GameState.wanted - 1);
        if (target == 0) GameState.ClearWanted(); else GameState.crime = Mathf.Min(GameState.crime, new[] { 0, 1, 4, 8, 14, 22, 30 }[target] + .05f);
        GameState.Toast("Pim: \"Done. You're one star lighter.\"", 3000);
    }

    void Update()
    {
        if (fade > 0)
        {
            fade += Time.unscaledDeltaTime;
            if (afterFade != null && fade > .6f) { var f = afterFade; afterFade = null; f(); }
            if (fade > 1.8f) fade = 0;
        }
        if (Cutscene.Playing || !GameState.alive) { if (Open) Close(); return; }
        if (Input.GetKeyDown(KeyCode.P) || TouchControls.PhoneDown) Toggle();
        if (!Open) return;
        if (Shops.Instance && Shops.Instance.Open) { Close(); return; }
        if (HudBridge.Active) { pushT -= Time.unscaledDeltaTime; if (pushT <= 0) { pushT = .5f; PushState(); } if (Input.GetKeyDown(KeyCode.Escape)) Close(); return; }
        if (Input.GetKeyDown(KeyCode.UpArrow)) sel = (sel - 1 + items.Count) % items.Count;
        if (Input.GetKeyDown(KeyCode.DownArrow)) sel = (sel + 1) % items.Count;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Pick(sel);
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Escape)) { if (screen == "home") Close(); else Go("home"); }
        // refresh distances and statuses now and then
        if (Time.frameCount % 30 == 0) Build();
    }

    void Pick(int i) { if (i >= 0 && i < items.Count) items[i].f?.Invoke(); }

    void OnGUI()
    {
        if (fade > 0)
        {
            GUI.matrix = Matrix4x4.identity; GUI.depth = -2000;
            float a = fade < .6f ? fade / .6f : Mathf.Clamp01(1 - (fade - .9f) / .9f);
            GUI.color = new Color(0, 0, 0, a); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white); GUI.color = Color.white;
        }
        if (!Open || HudBridge.Active) return;   // the page draws the HTML phone
        GUI.matrix = Matrix4x4.identity; GUI.depth = -500;
        float u = Mathf.Min(Screen.width, Screen.height) / 100f;
        float w = Mathf.Clamp(34 * u, 220, 340), h = w * 1.9f;
        var r = new Rect(Screen.width * .57f - w / 2, Screen.height - h - 1.5f * u, w, h);   // in the hand, first person
        GUI.color = new Color(1, .45f, .75f, 1); GUI.DrawTexture(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), white);
        GUI.color = Color.white; GUI.DrawTexture(r, body);
        var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(w * .075f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        title.normal.textColor = new Color(1, .55f, .8f);
        int hh = Mathf.FloorToInt(GameState.clock), mm = Mathf.FloorToInt(GameState.clock % 1 * 60);
        var small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(w * .045f), alignment = TextAnchor.MiddleRight }; small.normal.textColor = new Color(.7f, .9f, 1f);
        GUI.Label(new Rect(r.x + 14, r.y + 8, r.width - 28, w * .08f), $"{hh:00}:{mm:00}   ▮▮▮▯  ${GameState.cash:N0}", small);
        string head = screen == "home" ? "PHONE" : screen.ToUpperInvariant();
        GUI.Label(new Rect(r.x + 14, r.y + w * .1f, r.width - 28, w * .12f), head, title);
        float y = r.y + w * .25f, rowH = w * .15f;
        var n = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(w * .058f), fontStyle = FontStyle.Bold }; n.normal.textColor = Color.white;
        var d = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(w * .042f) }; d.normal.textColor = new Color(.7f, .85f, .95f);
        int first = Mathf.Clamp(sel - 7, 0, Mathf.Max(0, items.Count - 9));
        for (int i = first; i < items.Count && y + rowH < r.yMax - 10; i++)
        {
            var row = new Rect(r.x + 8, y, r.width - 16, rowH - 4);
            if (i == sel) { GUI.color = new Color(1, .35f, .7f, .35f); GUI.DrawTexture(row, white); GUI.color = Color.white; }
            GUI.Label(new Rect(row.x + 8, row.y + 2, row.width - 16, rowH * .5f), items[i].n, n);
            GUI.Label(new Rect(row.x + 8, row.y + rowH * .46f, row.width - 16, rowH * .45f), items[i].d, d);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) { sel = i; Pick(i); return; }
            y += rowH;
        }
    }
}
