using System.Collections.Generic;
using UnityEngine;

// Vice City International's passenger terminal and its landside parking lot.
// - Outside: an entrance on the plaza inside the terminal's horseshoe (E to go in) and a short-stay surface lot
//   between the hotel and the terminal: painted bays, parked cars, light poles, a ticket booth and barrier.
// - Inside (a hall built out at sea like the other interiors, game x = 7300): departures board, check-in counters for
//   the game's own airlines, a security checkpoint (three walk-through scanners with guards: walking through with a
//   gun drawn sets off the alarm and brings the police), then the departure lounge with a duty-free shop, a cafe,
//   seating and the gate doors, which lead out onto the apron beside the parked airliners. E at the entrance leaves.
// Game coordinates (Unity x = -game x).
public class Terminal : MonoBehaviour
{
    public static Terminal Instance;
    public static bool Inside { get; private set; }
    public static string Prompt;

    static readonly Vector2 Curb = new Vector2(810, 704);          // plaza entrance (faces the hotel, -z)
    static readonly Vector2 Apron = new Vector2(598, 700);          // gate doors lead out here
    const float HX = 7300, HZ = -1500;                              // hall origin (entrance), hall runs +z
    const float LotX0 = 700, LotX1 = 915, LotZ0 = 646, LotZ1 = 698;
    GameObject hall, entrance, lot; Font font;
    readonly List<(Vector3 pos, Renderer light)> scanners = new List<(Vector3, Renderer)>();
    readonly List<HumanRig> guards = new List<HumanRig>();
    readonly List<CarController> lotCars = new List<CarController>();
    Material alarmOn, alarmOff, okOn; float alarmT, clearT; bool scannedThisVisit;
    AudioSource sfx; AudioClip beep, chime;
    Transform player;
    float lotCheck;

    void Awake() { Instance = this; }

    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;
    static Vector3 U(float x, float y, float z) => new Vector3(-x, y, z);

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0;
        beep = Tone("alarm", .9f, true); chime = Tone("chime", .5f, false);
    }

    // ---------------------------------------------------------------- building helpers
    static Material Mat(Color c, float gloss = .3f, float metal = 0, Color? emit = null)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", metal);
        if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
        return m;
    }
    GameObject Box(Transform parent, Vector3 gc, Vector3 size, Material m, bool collide = true, float yaw = 0)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetParent(parent, false);
        g.transform.position = U(gc.x, gc.y, gc.z); g.transform.localScale = size; g.transform.rotation = Quaternion.Euler(0, yaw, 0);
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collide) Destroy(g.GetComponent<Collider>());
        return g;
    }
    TextMesh Text(Transform parent, Vector3 gc, string s, float size, Color c, float yaw = 180, TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        var g = new GameObject("Text"); g.transform.SetParent(parent, false);
        g.transform.position = U(gc.x, gc.y, gc.z); g.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var t = g.AddComponent<TextMesh>(); t.font = font; t.text = s; t.fontSize = 64; t.characterSize = size * .1f; t.anchor = anchor; t.color = c;
        g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return t;
    }

    // ---------------------------------------------------------------- outside: entrance + parking lot
    void BuildOutside()
    {
        float gy = H(Curb.x, Curb.y);
        entrance = new GameObject("Terminal entrance"); entrance.transform.SetParent(transform, false);
        var glass = Mat(new Color(.08f, .12f, .16f, 1), .95f, .3f); var frame = Mat(new Color(.75f, .78f, .82f), .6f, .8f);
        var sign = Mat(new Color(.06f, .18f, .26f), .4f, 0, new Color(.02f, .06f, .09f));
        Box(entrance.transform, new Vector3(Curb.x, gy + 2, Curb.y + 3.2f), new Vector3(12, 4, .3f), glass, true);
        Box(entrance.transform, new Vector3(Curb.x, gy + 4.25f, Curb.y + 3.1f), new Vector3(12.4f, .5f, .5f), frame, false);
        Box(entrance.transform, new Vector3(Curb.x, gy + 5.6f, Curb.y + 3.0f), new Vector3(10, 1.6f, .3f), sign, false);
        Text(entrance.transform, new Vector3(Curb.x, gy + 5.6f, Curb.y + 2.8f), "DEPARTURES · CHECK-IN", 1.6f, new Color(1, .9f, .55f));
        var beam = new GameObject("Beam"); beam.transform.SetParent(entrance.transform, false); beam.transform.position = U(Curb.x, gy, Curb.y);
        beam.AddComponent<MeshFilter>().sharedMesh = Interiors.Beam(1.2f, 10, 14);
        var fx = Shader.Find("ViceCity/FX"); beam.AddComponent<MeshRenderer>().sharedMaterial = new Material(fx ?? Shader.Find("Standard")) { color = new Color(.35f, .9f, 1f, .22f) };

        // short-stay lot
        lot = new GameObject("Parking lot"); lot.transform.SetParent(transform, false);
        var asphalt = Mat(new Color(.13f, .135f, .14f), .25f); var paint = Mat(new Color(.92f, .92f, .88f), .2f); var pole = Mat(new Color(.55f, .58f, .6f), .5f, .7f);
        float ly = H((LotX0 + LotX1) / 2, (LotZ0 + LotZ1) / 2) + .02f;
        Box(lot.transform, new Vector3((LotX0 + LotX1) / 2, ly, (LotZ0 + LotZ1) / 2), new Vector3(LotX1 - LotX0, .04f, LotZ1 - LotZ0), asphalt, false);
        for (int row = 0; row < 2; row++)
        {
            float z0 = row == 0 ? LotZ0 + 1 : LotZ1 - 6.5f;
            for (float x = LotX0 + 4; x <= LotX1 - 4; x += 2.8f)
                Box(lot.transform, new Vector3(x, ly + .025f, z0 + 2.75f), new Vector3(.12f, .02f, 5.5f), paint, false);
        }
        Box(lot.transform, new Vector3((LotX0 + LotX1) / 2, ly + .025f, (LotZ0 + LotZ1) / 2), new Vector3(LotX1 - LotX0 - 10, .02f, .15f), paint, false);
        var lamp = Shader.Find("ViceCity/Lamp");
        var bulb = lamp ? new Material(lamp) { color = new Color(1, .9f, .7f) } : Mat(Color.white, .5f, 0, new Color(1, .9f, .7f));
        for (float x = LotX0 + 15; x < LotX1; x += 40)
            foreach (float z in new[] { (LotZ0 + LotZ1) / 2 - 3, (LotZ0 + LotZ1) / 2 + 3 })
            {
                Box(lot.transform, new Vector3(x, ly + 4, z), new Vector3(.25f, 8, .25f), pole, true);
                Box(lot.transform, new Vector3(x, ly + 8, z), new Vector3(1.4f, .25f, .5f), bulb, false);
            }
        // ticket booth and barrier at the east entrance
        var booth = Mat(new Color(.85f, .87f, .9f), .4f);
        Box(lot.transform, new Vector3(LotX1 + 3, ly + 1.3f, (LotZ0 + LotZ1) / 2 + 4), new Vector3(2.2f, 2.6f, 2.2f), booth, true);
        Box(lot.transform, new Vector3(LotX1 + 3, ly + 2.75f, (LotZ0 + LotZ1) / 2 + 4), new Vector3(2.6f, .3f, 2.6f), Mat(new Color(.1f, .35f, .55f), .4f), false);
        Box(lot.transform, new Vector3(LotX1 + 1, ly + 1.1f, (LotZ0 + LotZ1) / 2 - 2.5f), new Vector3(.2f, .15f, 7), Mat(new Color(.9f, .2f, .2f), .3f), false);
        Text(lot.transform, new Vector3(LotX1 + 3, ly + 3.4f, (LotZ0 + LotZ1) / 2 + 4), "SHORT-STAY PARKING", .9f, Color.white, 90);
        Text(lot.transform, new Vector3(LotX1 + 1.7f, ly + 3.6f, (LotZ0 + LotZ1) / 2 + 4), "P", 2.4f, new Color(.4f, .8f, 1), 90);
    }

    void FillLot()
    {
        var V = Vehicles.Instance; if (V == null) return;
        lotCars.RemoveAll(c => c == null || !V.cars.Contains(c));
        if (lotCars.Count > 0) return;
        string[] kinds = { "sedan", "suv", "taxi", "sedan", "van", "sports" }; int[] cols = { 0xf2f2f2, 0x1d1f24, 0x8a96a3, 0xb23a3a, 0x2e4f7a, 0xd8c8a0, 0x3d6b4f };
        for (int row = 0; row < 2; row++)
        {
            float z = row == 0 ? LotZ0 + 3.8f : LotZ1 - 3.8f, h = row == 0 ? 0 : Mathf.PI;
            for (float x = LotX0 + 5.4f; x <= LotX1 - 5; x += 2.8f)
            {
                if (Random.value > .45f) continue;
                var c = V.Spawn(kinds[Random.Range(0, kinds.Length)], cols[Random.Range(0, cols.Length)], x, H(x, z), z, h + Random.Range(-.03f, .03f), "parked");
                if (c != null) lotCars.Add(c);
            }
        }
    }

    // ---------------------------------------------------------------- the hall
    void BuildHall()
    {
        hall = new GameObject("Terminal hall"); hall.transform.SetParent(transform, false);
        var t = hall.transform;
        var floor = Mat(new Color(.82f, .8f, .76f), .75f); var wall = Mat(new Color(.9f, .91f, .93f), .35f); var ceil = Mat(new Color(.95f, .96f, .97f), .2f, 0, new Color(.35f, .36f, .38f));
        var dark = Mat(new Color(.08f, .09f, .1f), .5f); var steel = Mat(new Color(.7f, .72f, .75f), .7f, .9f); var wood = Mat(new Color(.55f, .4f, .28f), .4f);
        var window = Mat(new Color(.55f, .75f, .95f), .9f, 0, new Color(.35f, .5f, .7f));
        float W = 50, L = 120, Hh = 9;
        Box(t, new Vector3(HX, -.25f, HZ + L / 2), new Vector3(W, .5f, L), floor);
        Box(t, new Vector3(HX, Hh + .25f, HZ + L / 2), new Vector3(W, .5f, L), ceil, false);
        Box(t, new Vector3(HX - W / 2, Hh / 2, HZ + L / 2), new Vector3(.5f, Hh, L), wall);
        Box(t, new Vector3(HX + W / 2, Hh / 2, HZ + L / 2), new Vector3(.5f, Hh, L), wall);
        Box(t, new Vector3(HX, Hh / 2, HZ - .25f), new Vector3(W, Hh, .5f), wall);
        Box(t, new Vector3(HX, Hh / 2, HZ + L + .25f), new Vector3(W, Hh, .5f), wall);
        // big airside windows along the lounge (bright sky panels)
        for (float z = 60; z < 116; z += 9) Box(t, new Vector3(HX + W / 2 - .3f, 4.5f, HZ + z), new Vector3(.1f, 6, 7.5f), window, false);
        // entrance doors (E to leave)
        Box(t, new Vector3(HX, 2, HZ + .1f), new Vector3(8, 4, .2f), Mat(new Color(.1f, .14f, .18f), .95f, .3f), false);
        Text(t, new Vector3(HX, 4.8f, HZ + .4f), "EXIT · GROUND TRANSPORT", .9f, new Color(1, .9f, .55f), 0);

        // departures board
        var board = Box(t, new Vector3(HX, 6, HZ + 14), new Vector3(16, 4.2f, .3f), dark, false);
        Text(t, new Vector3(HX - 7.5f, 7.65f, HZ + 13.8f), "DEPARTURES", .75f, new Color(1, .85f, .3f), 0, TextAnchor.MiddleLeft);
        string[] airlines = { "PALMERA AIR", "CORAL SKY", "SUNCOAST GLOBAL", "BISCAYNE AIRWAYS", "SOLARA" };
        string[] codes = { "PA", "CS", "SG", "BA", "SL" };
        string[] dests = { "KESTREL KEYS", "PORT CALUSA", "MERIDIAN BEACH", "NORTH HAVEN", "SANDPORT", "MOUNT ORRIN", "PELICAN ISLE", "SAN AURELIO" };
        string[] status = { "ON TIME", "BOARDING", "ON TIME", "DELAYED", "ON TIME", "GATE OPEN" };
        for (int i = 0; i < 6; i++)
        {
            int a = (i * 3 + 1) % 5; float y = 7 - i * .55f;
            Text(t, new Vector3(HX - 7.5f, y, HZ + 13.8f), $"{codes[a]} {100 + i * 137 % 800}   {dests[(i * 5 + 2) % dests.Length],-15}  {10 + i}:{(i * 17) % 60:00}", .42f, new Color(.95f, .97f, 1), 0, TextAnchor.MiddleLeft);
            Text(t, new Vector3(HX + 7.4f, y, HZ + 13.8f), status[i], .42f, status[i] == "DELAYED" ? new Color(1, .4f, .35f) : new Color(.45f, 1, .6f), 0, TextAnchor.MiddleRight);
        }
        // check-in counters along the west wall, one per airline
        var counter = Mat(new Color(.78f, .8f, .83f), .5f);
        Color[] livery = { new Color(.12f, .5f, .85f), new Color(.9f, .3f, .2f), new Color(.1f, .25f, .55f), new Color(.05f, .6f, .7f), new Color(.95f, .65f, .1f) };
        for (int i = 0; i < 5; i++)
        {
            float z = 20 + i * 4;
            Box(t, new Vector3(HX - 19, .55f, HZ + z), new Vector3(2, 1.1f, 3.2f), counter);
            Box(t, new Vector3(HX - 22.5f, 3.2f, HZ + z), new Vector3(.2f, 1.2f, 3.4f), Mat(livery[i], .4f, 0, livery[i] * .4f), false);
            Text(t, new Vector3(HX - 22.3f, 3.2f, HZ + z), airlines[i], .32f, Color.white, -90);
            Box(t, new Vector3(HX - 16.8f, .2f, HZ + z), new Vector3(2.2f, .4f, 1.2f), dark, false);           // bag belt
        }
        // ---- security: a wall across the hall with three scanner lanes
        float sz = 44;
        var partition = Mat(new Color(.62f, .66f, .7f), .3f);
        float[] lanes = { -6, 0, 6 };
        float xPrev = -W / 2;
        foreach (var lx in lanes)
        {
            float a = xPrev, b = lx - 1.2f;
            Box(t, new Vector3(HX + (a + b) / 2, 1.5f, HZ + sz), new Vector3(b - a, 3, .3f), partition);
            xPrev = lx + 1.2f;
        }
        Box(t, new Vector3(HX + (xPrev + W / 2) / 2, 1.5f, HZ + sz), new Vector3(W / 2 - xPrev, 3, .3f), partition);
        alarmOn = Mat(new Color(1, .1f, .1f), .5f, 0, new Color(2.5f, .1f, .1f)); alarmOff = Mat(new Color(.2f, .22f, .25f), .5f); okOn = Mat(new Color(.1f, 1, .4f), .5f, 0, new Color(.1f, 2f, .5f));
        foreach (var lx in lanes)
        {
            // walk-through arch
            Box(t, new Vector3(HX + lx - .95f, 1.15f, HZ + sz), new Vector3(.25f, 2.3f, .6f), steel);
            Box(t, new Vector3(HX + lx + .95f, 1.15f, HZ + sz), new Vector3(.25f, 2.3f, .6f), steel);
            Box(t, new Vector3(HX + lx, 2.4f, HZ + sz), new Vector3(2.15f, .25f, .6f), steel, false);
            var light = Box(t, new Vector3(HX + lx, 2.6f, HZ + sz), new Vector3(.5f, .15f, .3f), alarmOff, false).GetComponent<Renderer>();
            scanners.Add((new Vector3(HX + lx, 0, HZ + sz), light));
            // x-ray machine and belt beside it
            Box(t, new Vector3(HX + lx - 2.4f, .9f, HZ + sz - 1.5f), new Vector3(1.3f, 1.4f, 2.4f), counter);
            Box(t, new Vector3(HX + lx - 2.4f, .45f, HZ + sz - 4.5f), new Vector3(1.1f, .9f, 3.6f), dark);
            Box(t, new Vector3(HX + lx - 2.4f, .45f, HZ + sz + 2.6f), new Vector3(1.1f, .9f, 2.4f), dark);
        }
        Text(t, new Vector3(HX, 4.3f, HZ + sz - .3f), "SECURITY CHECKPOINT · NO WEAPONS BEYOND THIS POINT", .5f, new Color(1, .9f, .5f), 0);
        // ---- departure lounge: seating, duty free, cafe, gates
        for (float z = 58; z < 104; z += 7)
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 2; k++)
                {
                    float x = s * (6 + k * 5);
                    Box(t, new Vector3(HX + x, .45f, HZ + z), new Vector3(3.6f, .12f, .55f), Mat(new Color(.12f, .35f, .55f), .5f), false);
                    Box(t, new Vector3(HX + x, .75f, HZ + z + .27f), new Vector3(3.6f, .5f, .08f), Mat(new Color(.12f, .35f, .55f), .5f), false);
                    Box(t, new Vector3(HX + x, .2f, HZ + z), new Vector3(3.4f, .4f, .3f), steel);
                }
        Box(t, new Vector3(HX - 20, 1.6f, HZ + 70), new Vector3(9, 3.2f, 14), Mat(new Color(.08f, .08f, .1f), .6f));
        Text(t, new Vector3(HX - 15.4f, 3.6f, HZ + 70), "DUTY FREE", 1.1f, new Color(1, .85f, .35f), 90);
        Box(t, new Vector3(HX - 20, 1.6f, HZ + 92), new Vector3(9, 3.2f, 12), wood);
        Text(t, new Vector3(HX - 15.4f, 3.6f, HZ + 92), "COASTLINE COFFEE", .8f, new Color(.95f, .85f, .7f), 90);
        for (int g = 0; g < 4; g++)
        {
            float x = -15 + g * 10;
            Box(t, new Vector3(HX + x, .6f, HZ + 112), new Vector3(1.6f, 1.2f, .8f), counter);
            Box(t, new Vector3(HX + x, 2.2f, HZ + 119.7f), new Vector3(4, 4.4f, .2f), Mat(new Color(.1f, .14f, .18f), .95f, .3f), false);
            Text(t, new Vector3(HX + x, 5.2f, HZ + 119.5f), "GATE D" + (g + 1), .7f, new Color(1, .9f, .55f), 0);
        }
        Text(t, new Vector3(HX, 7.2f, HZ + 119.4f), "ALL GATES · TO THE APRON", .6f, Color.white, 0);
        // lighting
        for (int i = 0; i < 4; i++)
        {
            var l = new GameObject("Hall light").AddComponent<Light>(); l.transform.SetParent(t, false);
            l.transform.position = U(HX, 7.5f, HZ + 12 + i * 30); l.type = LightType.Point; l.range = 42; l.intensity = 2.2f; l.color = new Color(1, .97f, .92f); l.shadows = LightShadows.None;
        }
        // guards at the scanners
        foreach (var lx in lanes) SpawnGuard(new Vector3(HX + lx + 1.8f, 0, HZ + sz + 1.4f));
        hall.SetActive(false);
    }

    async void SpawnGuard(Vector3 gp)
    {
        var holder = new GameObject("Guard"); holder.transform.SetParent(hall.transform, false);
        holder.transform.position = U(gp.x, gp.y, gp.z); holder.transform.rotation = Quaternion.Euler(0, 180, 0);
        var rig = await HumanModels.Spawn("officer", holder.transform);
        if (rig != null) { HumanModels.Apply(rig, HumanModels.CopLook()); guards.Add(rig); }
    }

    // ---------------------------------------------------------------- per frame
    void Update()
    {
        if (!player) { var pc = FindObjectOfType<PlayerController>(); if (pc) player = pc.transform; else return; }
        if (!RoadNet.Ready || CarSim.Surface == null) return;
        if (entrance == null) { BuildOutside(); BuildHall(); }
        Prompt = null;
        float dt = Time.deltaTime;
        var V = Vehicles.Instance;
        bool onFoot = V != null && V.PlayerCar == null && GameState.alive;
        float gx = -player.position.x, gz = player.position.z;

        lotCheck -= dt;
        if (lotCheck <= 0) { lotCheck = 3; if ((gx - 810) * (gx - 810) + (gz - 670) * (gz - 670) < 380 * 380 && !Inside) FillLot(); }

        if (!Inside)
        {
            if (onFoot && (gx - Curb.x) * (gx - Curb.x) + (gz - Curb.y) * (gz - Curb.y) < 4.5f * 4.5f)
            {
                Prompt = "[E] Enter the terminal";
                if ((Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown)) Enter();
            }
            return;
        }
        foreach (var g in guards) if (g) g.Animate(dt, 0, false);
        // security scanners: crossing the arch line in a lane
        alarmT -= dt; clearT -= dt;
        foreach (var (pos, light) in scanners)
        {
            bool inLane = Mathf.Abs(gx - pos.x) < .9f && Mathf.Abs(gz - pos.z) < .45f;
            if (inLane && !scannedThisVisit)
            {
                scannedThisVisit = true;
                bool armed = GameState.weapon != "fists";
                if (armed)
                {
                    alarmT = 4; sfx.PlayOneShot(beep, .8f);
                    GameState.Toast("WEAPON DETECTED — airport security is calling the police!");
                    GameState.AddCrime(8);
                }
                else { clearT = 1.2f; sfx.PlayOneShot(chime, .6f); GameState.Toast("Security: you're clear. Have a nice flight", 2200); }
            }
            light.sharedMaterial = alarmT > 0 ? (Time.time % .3f < .15f ? alarmOn : alarmOff) : clearT > 0 && Mathf.Abs(gx - pos.x) < 3 ? okOn : alarmOff;
        }
        if (gz < HZ + sz0 - 3) scannedThisVisit = false;
        // doors
        if (gz < HZ + 2.5f && Mathf.Abs(gx - HX) < 4) { Prompt = "[E] Leave the terminal"; if (Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown) Leave(Curb, 0); }
        else if (gz > HZ + 117) { Prompt = "[E] Go out to the gates and the apron"; if (Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown) Leave(Apron, Mathf.PI / 2); }
    }
    const float sz0 = 44;

    void Enter()
    {
        hall.SetActive(true); Inside = true; Vehicles.InsideInterior = true; scannedThisVisit = false;
        Teleport(HX, 0, HZ + 4, 0);
        GameState.Toast("Vice City International · Departures", 2400);
    }

    void Leave(Vector2 to, float h)
    {
        Inside = false; Vehicles.InsideInterior = false; hall.SetActive(false);
        Teleport(to.x, H(to.x, to.y), to.y, h);
    }

    void Teleport(float x, float y, float z, float h)
    {
        var cc = player.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        player.position = U(x, y + 1.05f, z); player.rotation = Quaternion.Euler(0, -h * Mathf.Rad2Deg, 0);
        if (cc) cc.enabled = true;
        var cam = FindObjectOfType<FollowCamera>(); if (cam) cam.SnapBehind();
    }

    static AudioClip Tone(string name, float sec, bool alarm)
    {
        int rate = 22050, n = (int)(rate * sec); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            d[i] = alarm ? Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * (t % .3f < .15f ? 880 : 660))) * .35f * Mathf.Clamp01((sec - t) * 8)
                         : (Mathf.Sin(t * 2 * Mathf.PI * (t < .18f ? 784 : 1046)) * .4f) * Mathf.Exp(-((t < .18f ? t : t - .18f)) * 6);
        }
        var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
    }
}
