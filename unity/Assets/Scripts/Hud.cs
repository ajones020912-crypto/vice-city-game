using System.Collections.Generic;
using UnityEngine;

// The browser game's HUD, drawn with IMGUI at the same CSS-pixel sizes and colours:
// top-left status panel (character, cash, clock, vehicle, rep/profile, health + armour bars, wanted stars, weapon,
// district), the local map at the bottom right (Minimap), the speedometer while driving, the [E] prompt,
// notices at the top centre, the red damage flash, and the CONTROLS list at the bottom left.
public class Hud : MonoBehaviour
{
    public Transform player;
    GUIStyle txt, bold, small, label, title, star, prompt, noticeLabel, noticeText, pill, big;
    Texture2D panelTex, barBg, white, promptTex, noticeTex, pillTex;
    float hpTrail = 100;
    bool showControls;
    Minimap map;

    void Start() { map = gameObject.AddComponent<Minimap>(); map.player = player; }

    static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    static Texture2D Rounded(int size, int radius, Color fill, Color border, int bw = 1)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + .5f, radius, size - radius), cy = Mathf.Clamp(y + .5f, radius, size - radius);
                float d = Mathf.Sqrt((x + .5f - cx) * (x + .5f - cx) + (y + .5f - cy) * (y + .5f - cy));
                float a = Mathf.Clamp01(radius - d + .5f);
                if (d < radius - .5f || (x >= radius && x < size - radius) || (y >= radius && y < size - radius)) a = 1;
                bool edge = x < bw || y < bw || x >= size - bw || y >= size - bw || d > radius - bw - .5f && (x < radius || x >= size - radius) && (y < radius || y >= size - radius);
                var c = edge && border.a > 0 ? border : fill; c.a *= a;
                px[y * size + x] = c;
            }
        t.SetPixels(px); t.Apply(); return t;
    }

    void Init()
    {
        white = Texture2D.whiteTexture;
        panelTex = Rounded(32, 12, C("#071426cc"), C("#ffffff44"));
        barBg = Rounded(16, 6, C("#ffffff14"), C("#ffffff22"));
        promptTex = Rounded(24, 10, C("#071426ee"), C("#ff83bd"));
        noticeTex = Rounded(28, 12, C("#0d1b2ef6"), C("#d8eeff24"));
        pillTex = Rounded(24, 8, C("#0c1a2be6"), C("#ffffff30"));
        txt = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = false, padding = new RectOffset(0, 0, 0, 0) };
        txt.normal.textColor = Color.white;
        bold = new GUIStyle(txt) { fontStyle = FontStyle.Bold };
        small = new GUIStyle(txt) { fontSize = 10 }; small.normal.textColor = C("#9fb3c4");
        label = new GUIStyle(txt) { fontSize = 10, fontStyle = FontStyle.Bold }; label.normal.textColor = C("#a6c4d4");
        title = new GUIStyle(txt) { fontSize = 15, fontStyle = FontStyle.Bold };
        star = new GUIStyle(txt) { fontSize = 19 };
        prompt = new GUIStyle(txt) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
        noticeLabel = new GUIStyle(txt) { fontSize = 10, fontStyle = FontStyle.Bold };
        noticeText = new GUIStyle(txt) { fontSize = 12, wordWrap = true }; noticeText.normal.textColor = C("#edf5fc");
        pill = new GUIStyle(txt) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; pill.normal.textColor = C("#e7f1f6");
        big = new GUIStyle(txt) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
    }

    static void Box(Rect r, Texture2D t, int border)
    {
        if (Event.current.type != EventType.Repaint) return;
        Graphics.DrawTexture(r, t, border, border, border, border);
    }

    void OnGUI()
    {
        var v = Vehicles.Instance;
        if (v == null || (WorldLoader.Instance != null && !WorldLoader.Instance.Ready)) return;
        if (txt == null) Init();
        if (Cutscene.Playing) return;   // cutscenes draw their own bars and subtitles
        float W = Screen.width, H = Screen.height;
        // With the ViceCity page the status panel, objective, notices, prompt, speedometer and buttons are the browser
        // game's own HTML HUD (HudBridge); IMGUI keeps the map, crosshair and banners, scaled to CSS pixels.
        bool html = HudBridge.Active;
        if (html) { float k = HudBridge.Dpr; GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1)); W /= k; H /= k; }
        float gx = player ? -player.position.x : 0, gz = player ? player.position.z : 0;
        var car = v.PlayerCar;

        // damage flash
        if (GameState.flash > 0) { GUI.color = new Color(1, 0, 0, Mathf.Min(.35f, GameState.flash) * .8f); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white; }
        // crosshair (#cross): on foot with a gun
        if (GameState.alive && car == null && GameState.weapon != "fists")
        {
            GUI.color = new Color(1, 1, 1, .85f);
            GUI.DrawTexture(new Rect(W / 2 - 1, H / 2 - 11, 2, 22), white); GUI.DrawTexture(new Rect(W / 2 - 11, H / 2 - 1, 22, 2), white);
            GUI.color = Color.white;
        }
        // WASTED / BUSTED (#big) and the respawn fade
        if (!string.IsNullOrEmpty(GameState.banner))
        {
            GUI.color = new Color(0, 0, 0, .4f); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white;
            var big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            string t = string.Join(" ", GameState.banner.ToCharArray());
            big.normal.textColor = Color.black;
            GUI.Label(new Rect(0, 4, W, H), t, big);
            big.normal.textColor = GameState.bannerColor;
            GUI.Label(new Rect(0, 0, W, H), t, big);
        }
        if (GameState.fade > 0) { GUI.color = new Color(0, 0, 0, GameState.fade); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white; }

        // ---- status panel
        if (!html) {
        var P = new Rect(12, 12, 271, 300);
        Box(P, panelTex, 12);
        float x = P.x + 16, y = P.y + 13, w = P.width - 32;
        GUI.Label(new Rect(x, y, w, 20), "<color=#ff83bd>V I C E   C I T Y</color>  <color=#c8d6e2>·</color> <color=#ff83bd>" + GameState.charName + "</color>", title);
        y += 22;
        int hh = Mathf.FloorToInt(GameState.clock), mm = Mathf.FloorToInt(GameState.clock % 1 * 60);
        GUI.Label(new Rect(x, y, w, 20), "Cash: $" + GameState.cash + "    Time: " + hh.ToString("00") + ":" + mm.ToString("00") + (TrafficAI.RushK(GameState.clock) > 0 ? "  Rush hour" : ""), txt); y += 22;
        GUI.Label(new Rect(x, y, w, 20), "Vehicle: " + (car != null ? car.sim.t.name : "On foot"), txt); y += 22;
        GUI.Label(new Rect(x, y, w, 20), "Rep: " + GameState.rep + " · " + GameState.Tier(GameState.rep) + " · Profile: " + GameState.profile, txt); y += 30;
        // health
        float hp = Mathf.Clamp(GameState.hp, 0, 100), armor = Mathf.Clamp(GameState.armor, 0, 100);
        hpTrail = hp > hpTrail ? hp : Mathf.Max(hp, hpTrail - Time.deltaTime * 25);
        GUI.Label(new Rect(x, y, w, 14), "H E A L T H", label);
        GUI.Label(new Rect(x, y - 1, w, 14), Mathf.CeilToInt(hp) + " / 100", new GUIStyle(label) { alignment = TextAnchor.UpperRight, fontSize = 11, normal = { textColor = Color.white } });
        y += 18;
        Bar(new Rect(x, y, w, 13), hp / 100f, hpTrail / 100f, hp <= 25 ? C("#e34b58") : C("#25ba86"), hp <= 25 ? C("#ff9a75") : C("#8df3ba"), true);
        y += 17;
        string regen = hp >= 100 ? "Healthy" : GameState.wanted > 0 ? "Lose the police to recover" : GameState.lastHit < 8 ? "Recovery in " + Mathf.CeilToInt(8 - GameState.lastHit) + "s" : "Regenerating +3 HP/s";
        GUI.Label(new Rect(x, y, w, 14), regen, small); y += 22;
        GUI.Label(new Rect(x, y, w, 14), "A R M O R", label);
        GUI.Label(new Rect(x, y - 1, w, 14), Mathf.CeilToInt(armor) + " / 100", new GUIStyle(label) { alignment = TextAnchor.UpperRight, fontSize = 11, normal = { textColor = Color.white } });
        y += 18;
        Bar(new Rect(x, y, w, 7), armor / 100f, armor / 100f, C("#3d8bff"), C("#8cc4ff"), false);
        y += 12;
        // wanted stars
        bool flashStars = GameState.wanted > 0 && GameState.sightT < 3 && Mathf.FloorToInt(Time.unscaledTime * 4) % 2 == 0;
        for (int i = 0; i < 6; i++)
        {
            bool lit = i < GameState.wanted;
            GUI.color = lit ? (flashStars ? C("#ff5d6e") : C("#ffd34d")) : C("#6d7a8566");
            GUI.DrawTexture(new Rect(x + i * 20, y + 2, 18, 18), StarTex);
            GUI.color = Color.white;
        }
        y += 34;
        var wpnStyle = new GUIStyle(txt); wpnStyle.normal.textColor = C("#ffe17a");
        GUI.Label(new Rect(x, y, w, 20), GameState.weapon == "fists" ? "Fists" : GameState.WEAP[GameState.weapon].name + " · " + GameState.ammo[GameState.weapon], wpnStyle); y += 24;
        var zoneStyle = new GUIStyle(txt) { fontSize = 12 }; zoneStyle.normal.textColor = C("#d7e3ea");
        GUI.Label(new Rect(x, y, w, 16), RoadNet.ZoneName(gx, gz) + (car != null ? " · HP " + Mathf.Max(0, Mathf.RoundToInt(car.hp / Mathf.Max(1, car.sim.t.hp) * 100)) + "%" : ""), zoneStyle);

        }
        // ---- minimap (full-screen map on M)
        float heading = car != null ? car.sim.h : (player ? -player.eulerAngles.y * Mathf.Deg2Rad : 0);
        if (map != null && MapOpen) { DrawFullMap(W, H, gx, gz, heading); return; }
        if (map != null)
        {
            // Neon Deco page: the map sits inside the HTML frame (#vcMap: left 26, bottom 77, 262 x 166, 2 px border)
            // phones and tablets: the page moves the map frame to the top left, clear of the touch stick and buttons
            if (html) map.Draw(TouchControls.Active ? new Rect(14, 14, 168, 104) : new Rect(28, H - 77 - 166 + 2, 258, 162), gx, gz, heading, car != null ? car.sim.Speed : 0, car != null, true, -1, true);
            else map.Draw(new Rect(W - 264 - 19, H - 222 - 19, 264, 222), gx, gz, heading, car != null ? car.sim.Speed : 0, car != null);
        }

        // ---- speedometer
        if (car != null && !html) Speedo(new Rect(W - 200 - 22, H - 216 - 128, 200, 120), car);

        // ---- prompt
        string pr = html ? null : PromptText();
        if (pr != null)
        {
            var sz = prompt.CalcSize(new GUIContent(pr));
            var r = new Rect(W / 2 - sz.x / 2 - 18, H - 130 - 36, sz.x + 36, 36);
            Box(r, promptTex, 10); GUI.Label(r, pr, prompt);
        }

        // ---- mission objective (#goal): top right, pink title over the current step
        if (!html && !string.IsNullOrEmpty(GameState.objText))
        {
            float gw = Mathf.Min(340, W - 32); string ot = Clean(GameState.objText);
            float th = noticeText.CalcHeight(new GUIContent(ot), gw - 30);
            var r = new Rect(W - gw - 19, 12, gw, th + 34);
            Box(r, panelTex, 12);
            noticeLabel.normal.textColor = C("#ff83bd");
            GUI.Label(new Rect(r.x + 15, r.y + 9, gw - 30, 14), Clean(GameState.objTitle ?? "OBJECTIVE"), noticeLabel);
            GUI.Label(new Rect(r.x + 15, r.y + 25, gw - 30, th), ot, noticeText);
        }
        // ---- showBanner (MISSION PASSED etc.): centred card, fades in and out
        var bn = GameState.CurrentBanner();
        if (bn != null && string.IsNullOrEmpty(GameState.banner))
        {
            float age = Time.unscaledTime - bn.start, life = bn.ms / 1000f, a = Mathf.Clamp01(Mathf.Min(age / .25f, (life - age) / .4f));
            var bs = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var ss = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            float by = H * .3f;
            bs.normal.textColor = new Color(0, 0, 0, .7f * a); GUI.Label(new Rect(0, by + 3, W, 60), Clean(bn.title), bs);
            bs.normal.textColor = new Color(bn.col.r, bn.col.g, bn.col.b, a); GUI.Label(new Rect(0, by, W, 60), Clean(bn.title), bs);
            if (!string.IsNullOrEmpty(bn.sub)) { ss.normal.textColor = new Color(1, 1, 1, .92f * a); GUI.Label(new Rect(0, by + 58, W, 28), Clean(bn.sub), ss); }
        }

        // ---- notices
        float ny = 64; float nw = Mathf.Min(380, W - 32);
        for (int i = GameState.notices.Count - 1; i >= 0; i--) if (GameState.notices[i].until < Time.unscaledTime) GameState.notices.RemoveAt(i);
        if (!html) foreach (var n in GameState.notices)
        {
            string nt = Clean(n.text); float th = noticeText.CalcHeight(new GUIContent(nt), nw - 30);
            var r = new Rect(W / 2 - nw / 2, ny, nw, th + 30);
            Box(r, noticeTex, 12);
            if (Event.current.type == EventType.Repaint) { GUI.color = n.tone; GUI.DrawTexture(new Rect(r.x, r.y + 4, 3, r.height - 8), white); GUI.color = Color.white; }
            noticeLabel.normal.textColor = n.tone;
            GUI.Label(new Rect(r.x + 15, r.y + 8, nw - 30, 14), n.label, noticeLabel);
            GUI.Label(new Rect(r.x + 15, r.y + 22, nw - 30, th), nt, noticeText);
            ny += r.height + 8;
        }

        // ---- controls
        if (html) return;
        var cb = new Rect(12, H - 40, 97, 28);
        Box(cb, pillTex, 8);
        if (GUI.Button(cb, "CONTROLS " + (showControls ? "▴" : "▾"), pill)) showControls = !showControls;
        if (showControls)
        {
            string[] lines = { "WASD  move / drive", "Shift  run", "Space  jump / handbrake", "E  enter / exit vehicle, doors, shops", "R  rob the register (inside, armed)", "Mouse  look around" };
            var r = new Rect(12, H - 48 - lines.Length * 20 - 16, 230, lines.Length * 20 + 16);
            Box(r, panelTex, 12);
            for (int i = 0; i < lines.Length; i++) GUI.Label(new Rect(r.x + 12, r.y + 8 + i * 20, r.width - 24, 20), lines[i], new GUIStyle(txt) { fontSize = 12 });
        }
    }

    static string PromptText()
    {
        var v = Vehicles.Instance; if (v == null) return null;
        string pr = null;
        if (!string.IsNullOrEmpty(Interiors.Prompt)) pr = Interiors.Prompt;
        else if (v.PlayerCar == null && v.NearCar != null) pr = (v.NearCar.sim.t.bike ? "[E] Ride " : "[E] Enter ") + v.NearCar.sim.t.name;
        else if (!string.IsNullOrEmpty(Terminal.Prompt)) pr = Terminal.Prompt;
        else if (!string.IsNullOrEmpty(Multiplayer.Prompt)) pr = Multiplayer.Prompt;
        else if (!string.IsNullOrEmpty(SideJobs.Prompt)) pr = SideJobs.Prompt;
        else if (!string.IsNullOrEmpty(Properties.Prompt)) pr = Properties.Prompt;
        if (Shops.Instance && Shops.Instance.Open) pr = null;
        return pr;
    }

    // ---- full-screen map (M): scroll to zoom, M or Esc to close
    public static bool MapOpen;
    float mapRange = 700;
    void MapKeys()
    {
        if (Input.GetKeyDown(KeyCode.M) && !(Shops.Instance && Shops.Instance.Open)) MapOpen = !MapOpen;
        if (MapOpen && Input.GetKeyDown(KeyCode.Escape)) MapOpen = false;
        if (MapOpen) { float w = Input.mouseScrollDelta.y; if (w != 0) mapRange = Mathf.Clamp(mapRange * (w > 0 ? .8f : 1.25f), 120, 3200); }
    }
    void DrawFullMap(float W, float H, float gx, float gz, float heading)
    {
        if (Event.current.type == EventType.Repaint) { GUI.color = new Color(.02f, .03f, .08f, .78f); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white; }
        float mw = Mathf.Min(W - 60, (H - 110) * 1.45f), mh = Mathf.Min(H - 110, mw / 1.45f);
        var R = new Rect((W - mw) / 2, (H - mh) / 2 + 10, mw, mh);
        if (Event.current.type == EventType.Repaint)
        {
            GUI.color = C("#5ff2ff"); GUI.DrawTexture(new Rect(R.x - 3, R.y - 3, R.width + 6, R.height + 6), white);
            GUI.color = C("#06102a"); GUI.DrawTexture(new Rect(R.x - 1, R.y - 1, R.width + 2, R.height + 2), white); GUI.color = Color.white;
        }
        map.Draw(R, gx, gz, heading, 0, false, true, mapRange);
        var t = new GUIStyle(title) { fontSize = 22 }; t.normal.textColor = C("#ff9ad4");
        GUI.Label(new Rect(R.x, R.y - 40, 400, 30), "Map · " + RoadNet.ZoneName(gx, gz), t);
        var hint = new GUIStyle(small) { fontSize = 13, alignment = TextAnchor.UpperRight }; hint.normal.textColor = C("#bff8ff");
        GUI.Label(new Rect(R.xMax - 400, R.y - 34, 400, 20), "Scroll to zoom  ·  M to close", hint);
        var leg = new GUIStyle(small) { fontSize = 13 }; leg.normal.textColor = C("#e6f7ff");
        float lx = R.x; float ly = R.yMax + 10;
        void Key(Color c, string s) { if (Event.current.type == EventType.Repaint) { GUI.color = c; GUI.DrawTexture(new Rect(lx, ly + 4, 10, 10), white); GUI.color = Color.white; } GUI.Label(new Rect(lx + 16, ly, 140, 18), s, leg); lx += 150; }
        Key(C("#ff4f9a"), "Objective"); Key(C("#ffe17a"), "Missions"); Key(C("#5ff2ff"), "Shops & doors"); Key(Color.white, "You");
    }

    // pushes the state the browser game's updateHUD() shows into the HTML HUD
    float pushT;
    void Update()
    {
        MapKeys();
        if (!HudBridge.Active) return;
        var v = Vehicles.Instance;
        bool ready = v != null && (WorldLoader.Instance == null || WorldLoader.Instance.Ready);
        if (!ready) return;
        var car = v.PlayerCar;
        float hp = Mathf.Clamp(GameState.hp, 0, 100), armor = Mathf.Clamp(GameState.armor, 0, 100);
        hpTrail = hp > hpTrail ? hp : Mathf.Max(hp, hpTrail - Time.deltaTime * 25);
        if (car != null)
        {
            float top = car.sim.t.top, chp = car.hp / Mathf.Max(1, car.sim.t.hp) * 100;
            HudBridge.Car("{\"speed\":" + car.sim.Speed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ",\"top\":" + top.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + ",\"hp\":" + Mathf.RoundToInt(chp) + ",\"fuel\":100,\"rev\":" + (car.sim.vf < -.5f ? "true" : "false") + "}");
        }
        pushT -= Time.unscaledDeltaTime; if (pushT > 0) return; pushT = .1f;
        float gx = player ? -player.position.x : 0, gz = player ? player.position.z : 0;
        int hh = Mathf.FloorToInt(GameState.clock), mm = Mathf.FloorToInt(GameState.clock % 1 * 60);
        string regen = hp >= 100 ? "Healthy" : GameState.wanted > 0 ? "Lose the police to recover" : GameState.lastHit < 8 ? "Recovery in " + Mathf.CeilToInt(8 - GameState.lastHit) + "s" : "Regenerating +3 HP/s";
        string wpn = GameState.weapon == "fists" ? "Fists" : GameState.WEAP[GameState.weapon].name + " · " + GameState.ammo[GameState.weapon];
        string zone = RoadNet.ZoneName(gx, gz) + (car != null ? " · HP " + Mathf.Max(0, Mathf.RoundToInt(car.hp / Mathf.Max(1, car.sim.t.hp) * 100)) + "%" : "");
        var own = v.OwnedCar != null && !v.OwnedCar.dead ? v.OwnedCar.sim.t.name : "";
        var sb = new System.Text.StringBuilder(512);
        sb.Append("{\"char\":").Append(HudBridge.Q(GameState.charName))
          .Append(",\"cash\":").Append(GameState.cash)
          .Append(",\"time\":").Append(HudBridge.Q(hh.ToString("00") + ":" + mm.ToString("00") + (TrafficAI.RushK(GameState.clock) > 0 ? "  Rush hour" : "")))
          .Append(",\"vehicle\":").Append(HudBridge.Q(car != null ? car.sim.t.name : "On foot"))
          .Append(",\"rep\":").Append(HudBridge.Q(GameState.rep + " · " + GameState.Tier(GameState.rep)))
          .Append(",\"profile\":").Append(HudBridge.Q(GameState.profile))
          .Append(",\"hp\":").Append(Mathf.RoundToInt(hp)).Append(",\"trail\":").Append(Mathf.RoundToInt(hpTrail))
          .Append(",\"armor\":").Append(Mathf.RoundToInt(armor)).Append(",\"regen\":").Append(HudBridge.Q(regen))
          .Append(",\"wanted\":").Append(GameState.wanted).Append(",\"flash\":").Append(GameState.wanted > 0 && GameState.sightT < 3 ? "true" : "false")
          .Append(",\"wpn\":").Append(HudBridge.Q(wpn)).Append(",\"zone\":").Append(HudBridge.Q(zone))
          .Append(",\"objTitle\":").Append(HudBridge.Q(GameState.objTitle)).Append(",\"objText\":").Append(HudBridge.Q(GameState.objText))
          .Append(",\"prompt\":").Append(HudBridge.Q(PromptText()))
          .Append(",\"map\":").Append(MapOpen ? "true" : "false").Append(",\"cine\":").Append(Cutscene.Playing ? "true" : "false")
          .Append(",\"car\":").Append(car != null ? "true" : "false").Append(",\"owned\":").Append(HudBridge.Q(own)).Append("}");
        HudBridge.Hud(sb.ToString());
    }

    void Bar(Rect r, float v, float trail, Color a, Color b, bool ticks)
    {
        if (Event.current.type != EventType.Repaint) return;
        Graphics.DrawTexture(r, barBg, 6, 6, 3, 3);
        if (trail > v) { GUI.color = new Color(1, 1, 1, .35f); GUI.DrawTexture(new Rect(r.x, r.y, r.width * trail, r.height), white); }
        int steps = Mathf.Max(1, Mathf.CeilToInt(r.width * v / 4));
        for (int i = 0; i < steps; i++)
        {
            float f0 = i / (float)steps, x0 = r.x + r.width * v * f0, x1 = r.x + r.width * v * (i + 1) / steps;
            GUI.color = Color.Lerp(a, b, f0);
            GUI.DrawTexture(new Rect(x0, r.y, x1 - x0 + .5f, r.height), white);
        }
        if (ticks) { GUI.color = new Color(0, 0, 0, .25f); for (int i = 1; i < 4; i++) GUI.DrawTexture(new Rect(r.x + r.width * i / 4f, r.y, 1, r.height), white); }
        GUI.color = Color.white;
    }

    // simplified port of the SVG dial: arc scaled to the vehicle's top speed, MPH readout, gear-ish km/h line
    void Speedo(Rect r, CarController car)
    {
        Box(r, Rounded24, 24);
        float mph = Mathf.Max(0, Mathf.Round(car.sim.Speed * 2.23694f)), top = Mathf.Max(60, Mathf.Ceil(car.sim.t.top * 2.23694f / 20) * 20);
        var c = new Vector2(r.center.x, r.y + 70); float rad = 56;
        if (Event.current.type == EventType.Repaint)
        {
            int segs = 48; float a0 = 210, a1 = -30, frac = Mathf.Clamp01(mph / top);
            for (int i = 0; i < segs; i++)
            {
                float f = (i + .5f) / segs, a = Mathf.Lerp(a0, a1, f) * Mathf.Deg2Rad;
                var p = c + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * rad;
                GUI.color = f <= frac ? Color.Lerp(C("#5ce1e6"), C("#ff83bd"), f) : new Color(1, 1, 1, .08f);
                var m = GUI.matrix; GUIUtility.RotateAroundPivot(-Mathf.Lerp(a0, a1, f) + 90, p);
                GUI.DrawTexture(new Rect(p.x - 4.5f, p.y - 4, 9, 8), white); GUI.matrix = m;
            }
            GUI.color = Color.white;
        }
        GUI.Label(new Rect(r.x, r.y + 44, r.width, 34), mph.ToString("0"), big);
        GUI.Label(new Rect(r.x, r.y + 80, r.width, 16), "MPH · " + Mathf.Round(car.sim.Speed * 3.6f) + " km/h", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        GUI.Label(new Rect(r.x, r.y + 97, r.width, 16), car.sim.t.name, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, normal = { textColor = C("#e7f1f6") } });
    }

    // the WebGL build's font has no star or emoji glyphs: stars become *, pictographs are dropped
    public static string Clean(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '★') sb.Append('*');
            else if (char.IsSurrogate(c) || (c >= 0x2190 && c <= 0x2BFF) || c == 0xFE0F || c == 0x200D) continue;
            else sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    // five-pointed star, drawn once into a texture (supersampled point-in-polygon)
    static Texture2D starTex;
    static Texture2D StarTex
    {
        get
        {
            if (starTex) return starTex;
            const int N = 48; starTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pts = new Vector2[10];
            for (int k = 0; k < 10; k++) { float a = Mathf.PI / 2 + k * Mathf.PI / 5, r = k % 2 == 0 ? .5f : .2f; pts[k] = new Vector2(.5f + Mathf.Cos(a) * r, .48f + Mathf.Sin(a) * r); }
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                    {
                        float u = (x + (sx + .5f) / 4) / N, v = (y + (sy + .5f) / 4) / N; bool inside = false;
                        for (int i = 0, j = 9; i < 10; j = i++)
                            if ((pts[i].y > v) != (pts[j].y > v) && u < (pts[j].x - pts[i].x) * (v - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
                        if (inside) hit++;
                    }
                    px[y * N + x] = new Color(1, 1, 1, hit / 16f);
                }
            starTex.SetPixels(px); starTex.Apply();
            return starTex;
        }
    }

    Texture2D rounded24;
    Texture2D Rounded24 => rounded24 ? rounded24 : (rounded24 = Rounded(56, 24, C("#0a1323f2"), C("#ffffff1f")));
}
