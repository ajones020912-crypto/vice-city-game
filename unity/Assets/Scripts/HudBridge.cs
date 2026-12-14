using System.Runtime.InteropServices;
using UnityEngine;

// The WebGL page (WebGLTemplates/ViceCity) carries the browser game's own HTML HUD; this sends it the game state.
// Active is false in the editor or with another page template, and Hud then draws its IMGUI copy instead.
public static class HudBridge
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int VC_HasHud();
    [DllImport("__Internal")] static extern void VC_Hud(string json);
    [DllImport("__Internal")] static extern void VC_Car(string json);
    [DllImport("__Internal")] static extern void VC_Toast(string msg, int ms);
    [DllImport("__Internal")] static extern float VC_Dpr();
    static int has = -1;
    public static bool Active { get { if (has < 0) has = VC_HasHud(); return has == 1; } }
    public static void Hud(string json) { if (Active) VC_Hud(json); }
    public static void Car(string json) { if (Active) VC_Car(json); }
    public static void Toast(string msg, float ms) { if (Active) VC_Toast(msg, Mathf.RoundToInt(ms)); }
    public static float Dpr => Mathf.Max(1f, VC_Dpr());
#else
    public static bool Active => false;
    public static void Hud(string json) { }
    public static void Car(string json) { }
    public static void Toast(string msg, float ms) { }
    public static float Dpr => 1f;
#endif
    public static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";
}
