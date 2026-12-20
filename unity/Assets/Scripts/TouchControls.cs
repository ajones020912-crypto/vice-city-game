using UnityEngine;

// On-screen controls for phones and tablets (the WebGL build gets real touches): a virtual stick on the left moves
// you on foot and drives (up/down = throttle/brake, left/right = steer), dragging anywhere else turns the camera,
// and round buttons on the right fire, jump / handbrake, sprint, get in and out, and open the phone.
// The rest of the game reads these alongside the keyboard and mouse. Shown once a touch is seen.
public class TouchControls : MonoBehaviour
{
    public static bool Active { get; private set; }
    public static Vector2 Move;              // -1..1 (x right, y forward)
    public static Vector2 Look;              // camera delta this frame, in "mouse axis" units
    public static bool Fire, Sprint, Brake;  // held
    public static bool EnterDown, JumpDown, PhoneDown, WeaponDown; // pressed this frame

    int stickId = -1, lookId = -1; Vector2 stickOrigin, stickPos, lookLast;
    readonly int[] btnId = { -1, -1, -1, -1, -1, -1 };
    static readonly string[] Labels = { "FIRE", "JUMP", "RUN", "E", "TEL", "WPN" };   // plain text: the built-in font has no ☎ / ⇄
    Texture2D circle, ring;

    void Awake()
    {
        circle = Disc(96, false); ring = Disc(96, true);
        if (Application.isMobilePlatform) Active = true;
        Input.multiTouchEnabled = true;
    }

    static Texture2D Disc(int n, bool hollow)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false); float r = n / 2f;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d);
                if (hollow) a *= Mathf.Clamp01(d - (r - 5));
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        t.Apply(); return t;
    }

    float U => Mathf.Min(Screen.width, Screen.height) / 100f;   // layout unit: 1% of the short side
    Rect Btn(int i)
    {
        float u = U, s = 15 * u, m = 4 * u;
        // a small arc of buttons in the bottom-right corner
        Vector2[] at = { new Vector2(0, 0), new Vector2(-1.15f, .2f), new Vector2(-.2f, 1.15f), new Vector2(-1.1f, 1.3f), new Vector2(0, 2.4f), new Vector2(-1.2f, 2.45f) };
        float sz = i == 0 ? s * 1.15f : s * .82f;
        float cx = Screen.width - m - s / 2 + at[i].x * s, cy = Screen.height - m - s / 2 - at[i].y * s;
        return new Rect(cx - sz / 2, cy - sz / 2, sz, sz);
    }

    void Update()
    {
        EnterDown = JumpDown = PhoneDown = WeaponDown = false; Look = Vector2.zero;
        if (Input.touchCount > 0) Active = true;
        if (Active) Input.simulateMouseWithTouches = false;   // a thumb on the stick must not fire or grab the cursor
        if (!Active) { Move = Vector2.zero; Fire = Sprint = Brake = false; return; }
        bool[] held = new bool[btnId.Length];
        for (int k = 0; k < Input.touchCount; k++)
        {
            var t = Input.GetTouch(k);
            var p = new Vector2(t.position.x, Screen.height - t.position.y);   // GUI space (y down)
            if (t.phase == TouchPhase.Began)
            {
                int hit = -1;
                for (int i = 0; i < btnId.Length; i++) if (Btn(i).Contains(p)) { hit = i; break; }
                if (hit >= 0)
                {
                    btnId[hit] = t.fingerId;
                    if (hit == 1) JumpDown = true; else if (hit == 3) EnterDown = true; else if (hit == 4) PhoneDown = true; else if (hit == 5) WeaponDown = true;
                }
                else if (p.x < Screen.width * .42f && p.y > Screen.height * .35f && stickId < 0) { stickId = t.fingerId; stickOrigin = p; stickPos = p; }
                else if (lookId < 0) { lookId = t.fingerId; lookLast = p; }
            }
            if (t.fingerId == stickId)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) stickId = -1; else stickPos = p;
            }
            else if (t.fingerId == lookId)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookId = -1;
                else { var d = p - lookLast; lookLast = p; Look += new Vector2(d.x, -d.y) * (12f / Mathf.Max(1, Screen.height)) * 6f; }
            }
            for (int i = 0; i < btnId.Length; i++)
                if (btnId[i] == t.fingerId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) btnId[i] = -1; else held[i] = true;
                }
        }
        // fingers that vanished without an Ended event
        bool StillDown(int id) { if (id < 0) return false; for (int k = 0; k < Input.touchCount; k++) if (Input.GetTouch(k).fingerId == id) return true; return false; }
        if (!StillDown(stickId)) stickId = -1;
        if (!StillDown(lookId)) lookId = -1;
        float R = 12 * U;
        Move = stickId >= 0 ? Vector2.ClampMagnitude((stickPos - stickOrigin) / R, 1) : Vector2.zero;
        Move.y = -Move.y;
        Fire = held[0]; Brake = held[1]; Sprint = held[2] || Move.magnitude > .95f;
    }

    void OnGUI()
    {
        if (!Active || Cutscene.Playing) return;
        GUI.matrix = Matrix4x4.identity; GUI.depth = -50;
        float R = 12 * U;
        // stick: a ring where the thumb went down and a knob that follows it
        if (stickId >= 0)
        {
            GUI.color = new Color(1, 1, 1, .25f); GUI.DrawTexture(new Rect(stickOrigin.x - R, stickOrigin.y - R, 2 * R, 2 * R), ring);
            var k = stickOrigin + new Vector2(Move.x, -Move.y) * R;
            GUI.color = new Color(1, .5f, .78f, .55f); GUI.DrawTexture(new Rect(k.x - R * .42f, k.y - R * .42f, R * .84f, R * .84f), circle);
        }
        else
        {
            var c = new Vector2(Screen.width * .14f, Screen.height * .75f);
            GUI.color = new Color(1, 1, 1, .14f); GUI.DrawTexture(new Rect(c.x - R, c.y - R, 2 * R, 2 * R), ring);
        }
        var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        bool inCar = Vehicles.Instance && Vehicles.Instance.PlayerCar;
        for (int i = 0; i < btnId.Length; i++)
        {
            var r = Btn(i); bool on = btnId[i] >= 0;
            GUI.color = i == 0 ? new Color(1, .3f, .45f, on ? .75f : .45f) : new Color(.2f, .9f, 1f, on ? .65f : .35f);
            GUI.DrawTexture(r, circle);
            GUI.color = Color.white; st.fontSize = Mathf.RoundToInt(r.height * (i >= 3 ? .38f : .22f));
            string label = i == 1 && inCar ? "BRAKE" : i == 2 && inCar ? "WHEELIE" : Labels[i];
            GUI.Label(r, label, st);
        }
        GUI.color = Color.white;
    }
}
