using System;
using UnityEngine;

// Short in-engine cutscenes for the story missions: the HUD steps aside, black bars slide in, the camera cuts between
// a few slow-moving shots around the player and the crew member they're talking to, and the dialogue plays as
// subtitles. Space, Enter or a click skips a line; Esc skips the scene. Game coordinates (Unity x = -game x).
public class Cutscene : MonoBehaviour
{
    public static Cutscene Instance { get; private set; }
    public static bool Playing => Instance != null && Instance.scene != null;

    public class Line { public string who, text; public Color col; }
    public class Scene { public string actor; public Line[] lines; }

    Scene scene; Action done; int li; float lt, lineDur, bars;
    Vector3 focus, actorPos; float yaw0;
    Peds.Ped actor;
    Camera cam; FollowCamera follow; PlayerController pc;
    Texture2D black;

    void Awake() { Instance = this; black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }

    public static void Play(Scene s, Action onDone)
    {
        if (Instance == null || s == null) { onDone?.Invoke(); return; }
        Instance.Begin(s, onDone);
    }

    void Begin(Scene s, Action onDone)
    {
        var V = Vehicles.Instance;
        if (V == null || !V.player) { onDone?.Invoke(); return; }
        scene = s; done = onDone; li = 0; lt = 0; bars = 0;
        cam = Camera.main; follow = V.follow; pc = V.player.GetComponent<PlayerController>();
        if (follow) follow.enabled = false;
        if (pc) pc.enabled = false;
        var car = V.PlayerCar;
        Vector3 pp = car != null ? car.transform.position : V.player.position;
        yaw0 = (car != null ? car.transform.eulerAngles.y : V.player.eulerAngles.y) * Mathf.Deg2Rad;
        focus = pp + Vector3.up * 1.5f;
        // the crew member stands a couple of metres in front, facing the player
        Vector3 fwd = new Vector3(Mathf.Sin(yaw0), 0, Mathf.Cos(yaw0));
        actorPos = pp + fwd * (car != null ? 4.5f : 2.2f);
        actor = null;
        if (!string.IsNullOrEmpty(s.actor) && Peds.Instance != null)
        {
            var look = HumanModels.StoryLook(s.actor);
            actor = look != null ? Peds.Instance.ActivateLook(-actorPos.x, actorPos.z, look) : Peds.Instance.Activate(-actorPos.x, actorPos.z);
            if (actor != null)
            {
                actor.mission = true; actor.state = "idle"; actor.t = 1e9f; actor.tx = actor.x; actor.tz = actor.z; actor.speed = 0;
                actor.dir = Mathf.Atan2(actorPos.x - pp.x, pp.z - actorPos.z);   // game coords: x flipped
            }
        }
        if (V.PlayerCar == null) V.player.rotation = Quaternion.LookRotation(new Vector3(actorPos.x - pp.x, 0, actorPos.z - pp.z));
        lineDur = Dur(s.lines[0]);
    }

    static float Dur(Line l) => 1.8f + Talk.Line(l.text).Length * .055f;

    void End()
    {
        var d = done; scene = null; done = null;
        if (actor != null) { actor.mission = false; actor.t = 2; actor.speed = 1.4f; actor = null; }
        if (follow) follow.enabled = true;
        if (pc) pc.enabled = true;
        d?.Invoke();
    }

    public void Abort() { if (scene == null) return; done = null; End(); }

    void LateUpdate()
    {
        if (scene == null) return;
        if (!GameState.alive) { Abort(); return; }
        float dt = Time.unscaledDeltaTime;
        bars = Mathf.MoveTowards(bars, 1, dt * 2);
        lt += dt;
        bool next = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
        if (Input.GetKeyDown(KeyCode.Escape)) { End(); return; }
        if (lt > lineDur || (next && lt > .25f))
        {
            li++; lt = 0;
            if (li >= scene.lines.Length) { End(); return; }
            lineDur = Dur(scene.lines[li]);
        }
        // shots: alternate over-the-shoulder angles, with a wide establishing shot first; each drifts slowly
        if (!cam) return;
        Vector3 mid = (focus + actorPos + Vector3.up * 1.5f) * .5f;
        Vector3 axis = actorPos - (focus - Vector3.up * 1.5f); axis.y = 0; if (axis.sqrMagnitude < .01f) axis = Vector3.forward; axis.Normalize();
        Vector3 side = new Vector3(axis.z, 0, -axis.x);
        float drift = lt * .25f;
        Vector3 camPos; Vector3 look;
        int shot = li == 0 ? 0 : 1 + (li - 1) % 3;
        switch (shot)
        {
            case 0: camPos = mid + side * (9 + drift) + Vector3.up * (4.5f - drift * .3f) - axis * 3; look = mid; break;
            case 1: camPos = focus - axis * 2.4f + side * .9f + Vector3.up * .1f + side * drift * .2f; look = actorPos + Vector3.up * 1.55f; break;
            case 2: camPos = actorPos + Vector3.up * 1.6f + axis * 2.4f - side * .9f - side * drift * .2f; look = focus; break;
            default: camPos = mid - side * (5.5f + drift * .5f) + Vector3.up * 2.2f; look = mid; break;
        }
        cam.transform.position = camPos;
        cam.transform.rotation = Quaternion.LookRotation(look - camPos);
    }

    void OnGUI()
    {
        if (scene == null) return;
        GUI.depth = -1000;
        float W = Screen.width, H = Screen.height, bh = H * .12f * bars;
        GUI.DrawTexture(new Rect(0, 0, W, bh), black);
        GUI.DrawTexture(new Rect(0, H - bh, W, bh), black);
        if (li >= scene.lines.Length) return;
        var l = scene.lines[li];
        float fs = Mathf.Clamp(H * .028f, 15, 30);
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(fs), alignment = TextAnchor.UpperCenter, wordWrap = true, richText = true };
        st.normal.textColor = Color.white;
        string who = string.IsNullOrEmpty(l.who) ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(l.col)}><b>{l.who.ToUpperInvariant()}</b></color>  ";
        var r = new Rect(W * .12f, H - bh + bh * .18f, W * .76f, bh * .8f);
        var sh = new GUIStyle(st); sh.normal.textColor = new Color(0, 0, 0, .8f);
        string shown = Talk.Line(l.text);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), who.Length > 0 ? $"<b>{l.who.ToUpperInvariant()}</b>  " + shown : shown, sh);
        GUI.Label(r, who + shown, st);
        var hint = new GUIStyle(st) { fontSize = Mathf.RoundToInt(fs * .5f), alignment = TextAnchor.UpperRight };
        hint.normal.textColor = new Color(1, 1, 1, .55f);
        GUI.Label(new Rect(W * .6f, bh * .3f, W * .37f, 30), "SPACE next  ·  ESC skip", hint);
    }
}
