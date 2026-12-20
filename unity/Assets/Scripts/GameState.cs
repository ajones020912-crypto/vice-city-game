using System.Collections.Generic;
using UnityEngine;

// The browser game's global state (G and pl in index.html) that more than one system reads:
// cash, health, armour, reputation, wanted level / crime, the clock, the equipped weapon, and on-screen notices.
public static class GameState
{
    public static float time;          // G.time: seconds of play
    public static float clock = 8f;    // G.clock: hours, 0-24 (one game hour = 16.7 s)
    public static int quality = 2;     // G.quality default (High)
    // lite mode (mobile.html, for phones): plain materials, a smaller streamed area, fewer cars and people,
    // no shadows, 30 fps, one radio stream at a time
    public static bool Lite;
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int VC_IsLite();
    public static bool DetectLite() { try { return VC_IsLite() == 1; } catch { return false; } }
#else
    public static bool DetectLite() => false;
#endif

    public static int cash = 500, rep = 0, wanted = 0;
    public static float hp = 100, armor = 0, crime = 0, profScore = 0, lastHit = 99, sightT = 0;
    // POLICE_CHASE_V2: where the police last saw you (centre of the search zone), whether you're outside it, and how
    // long out of sight it takes to drop a star
    public static Vector2? lastSeen; public static bool evadeOut; public static float evadeNeed = 14;
    public static string weapon = "fists", charName = "JASON", profile = "Professional";
    public static bool alive = true, busted;
    public static float shake;         // G.shake: camera shake 0-1

    // ---- weapons (WEAP in index.html)
    public class Weap { public string key, name; public float dmg, rate, spread; public int pellets = 1; }
    public static readonly Dictionary<string, Weap> WEAP = new Dictionary<string, Weap>
    {
        { "fists", new Weap { key = "fists", name = "Fists", dmg = 14, rate = .42f } },
        { "pistol", new Weap { key = "pistol", name = "Pistol", dmg = 30, rate = .3f, spread = .012f } },
        { "smg", new Weap { key = "smg", name = "SMG", dmg = 14, rate = .085f, spread = .03f } },
        { "shot", new Weap { key = "shot", name = "Shotgun", dmg = 13, pellets = 8, rate = .85f, spread = .07f } },
        { "rifle", new Weap { key = "rifle", name = "Rifle", dmg = 26, rate = .11f, spread = .009f } },
    };
    public static readonly string[] WeaponOrder = { "fists", "pistol", "smg", "shot", "rifle" };
    public static readonly HashSet<string> owned = new HashSet<string> { "fists" };
    public static readonly Dictionary<string, int> ammo = new Dictionary<string, int> { { "pistol", 0 }, { "smg", 0 }, { "shot", 0 }, { "rifle", 0 } };

    // ---- big centre banner (WASTED / BUSTED) and the black fade used when respawning
    public static string banner; public static Color bannerColor; public static float fade;

    // ---- inventory and progress (pl.* in index.html)
    public static int medkits = 0, shirt = -1, pants = -1;      // -1: the character's own clothes
    public static int hat = 0, glasses = 0, hair = -1;            // accessories (0 none) and hair colour (-1 own)
    public static readonly List<string> jewelry = new List<string>();
    public static readonly HashSet<string> missionsDone = new HashSet<string>();
    public static float lastRobT = -1;
    public static readonly Dictionary<string, float> robberyCooldowns = new Dictionary<string, float>();
    public static System.Action ClothesChanged;

    public static void AddRep(int n)
    {
        string before = Tier(rep); rep += n; string after = Tier(rep);
        if (after != before) ShowBanner("REPUTATION UP", after.ToUpperInvariant() + " — new gear & missions unlocked", new Color(1, .51f, .74f));
    }

    // ---- showBanner: big centre card (MISSION PASSED etc.), queued
    public class Banner { public string title, sub; public Color col; public float ms, start; }
    public static readonly List<Banner> banners = new List<Banner>();
    public static void ShowBanner(string title, string sub, Color? col = null, float ms = 3600)
    {
        banners.Add(new Banner { title = title, sub = sub ?? "", col = col ?? new Color(1, .82f, .23f), ms = ms, start = -1 });
    }
    public static Banner CurrentBanner()
    {
        while (banners.Count > 0)
        {
            var b = banners[0];
            if (b.start < 0) b.start = Time.unscaledTime;
            if (Time.unscaledTime - b.start < b.ms / 1000f) return b;
            banners.RemoveAt(0);
        }
        return null;
    }

    // ---- mission objective panel (#goal)
    public static string objTitle, objText; public static float objHideAt = -1;
    public static float flash;         // G.flash: red damage flash

    // ---- notices (toast in the game)
    public class Notice { public string text, label; public Color tone; public float until, start; }
    public static readonly List<Notice> notices = new List<Notice>();

    public static void Toast(string msg, float ms = 3200f)
    {
        if (string.IsNullOrEmpty(msg)) return;
        string label; Color tone;
        string m = msg.ToLowerInvariant();
        if (m.Contains("wanted level:") || m.Contains("speeding reported") || m.Contains("manhunt")) { label = "POLICE ALERT"; tone = new Color(1f, .36f, .42f); }
        else if (m.Contains("failed") || m.Contains("busted") || m.Contains("wasted") || m.Contains("out of ammo")) { label = "ALERT"; tone = new Color(1f, .36f, .42f); }
        else if (m.Contains("slow down") || m.Contains("not enough") || m.Contains("cannot") || m.Contains("can't") || m.Contains("please wait") || m.Contains("costs") || m.Contains("blocked") || m.Contains("locked")) { label = "WARNING"; tone = new Color(1f, .78f, .35f); }
        else if (m.Contains("saved") || m.Contains("purchased") || m.Contains("bought") || m.Contains("completed") || m.Contains("you lost the cops") || m.Contains("wanted level dropped") || m.Contains("repaired") || m.Contains("received")) { label = "SUCCESS"; tone = new Color(.4f, .9f, .6f); }
        else { label = "UPDATE"; tone = new Color(.45f, .85f, 1f); }
        notices.Insert(0, new Notice { text = msg, label = label, tone = tone, start = Time.unscaledTime, until = Time.unscaledTime + ms / 1000f });
        while (notices.Count > 4) notices.RemoveAt(notices.Count - 1);
        HudBridge.Toast(msg, ms);
    }

    // ---- reputation tiers
    static readonly (int at, string name)[] Tiers = { (0, "Nobody"), (20, "Hustler"), (50, "Known"), (100, "Respected"), (180, "Kingpin") };
    public static string Tier(int r) { var t = Tiers[0]; foreach (var x in Tiers) if (r >= x.at) t = x; return t.name; }

    // ---- wanted / crime (addCrime, starsFor)
    public static int StarsFor(float c) => c >= 30 ? 6 : c >= 22 ? 5 : c >= 14 ? 4 : c >= 8 ? 3 : c >= 4 ? 2 : c >= 1 ? 1 : 0;

    public static void AddCrime(float p)
    {
        int before = wanted; crime += p;
        wanted = Mathf.Max(wanted, StarsFor(crime));
        if (p > 0) { profScore += p * .8f; UpdateProfile(); }
        if (wanted > before && before == 0) Talk.Bark("me_wanted", "player", "You");
        if (wanted > before) Toast("Wanted level: " + new string('★', wanted) + (wanted >= 6 ? "  MANHUNT!" : ""));
        sightT = 0; lastSeen = null;   // Combat puts it back on you next frame
    }

    public static void ClearWanted() { if (wanted > 0) Talk.Bark("me_escape", "player", "You"); crime = 0; wanted = 0; sightT = 0; lastSeen = null; }

    public static void UpdateProfile()
    {
        float s = profScore;
        profile = s >= 40 ? "Irredeemable" : s >= 28 ? "Psycho" : s >= 18 ? "Violent" : s >= 8 ? "Aggressive" : "Professional";
    }

    public static void HurtPlayer(float d)
    {
        if (!alive) return;
        if (armor > 0) { float a = Mathf.Min(armor, d * .7f); armor -= a; d -= a; }
        hp -= d; lastHit = 0; flash = .35f;
        if (d >= 8 && hp > 0) Talk.Bark("me_hurt", "player", "You");
        if (d > 0) Talk.Grunt(hp <= 0 ? "die" : d >= 14 ? "hurt" : "hit", "player");
        if (hp <= 0) { hp = 0; PlayerDied?.Invoke(); }
    }
    public static System.Action PlayerDied;

    public static void Tick(float dt)
    {
        time += dt;
        clock = (clock + dt * .06f * Weather.ClockRate) % 24f;   // sunsets last a little longer (WEATHER_V2)
        lastHit += dt;
        if (flash > 0) flash -= dt;
        // regenerateHealth: +3 HP/s after 8 s without damage while not wanted
        if (alive && hp > 0 && hp < 100 && lastHit >= 8 && wanted == 0) hp = Mathf.Min(100, hp + 3 * dt);
    }

    // three r128 colours are raw linear values; Unity colour properties expect gamma values in Linear space
    public static Color Hex(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f).gamma;
}
