using System.Collections.Generic;
using UnityEngine;

// Story missions, ported from index.html "MISSIONS" (MISSIONS / startMission / beginStep / updateMission):
// yellow giver markers start a mission when you walk into them; a pink checkpoint ring (with a tall light beam)
// marks "go" steps; other steps steal a car, take out a target, clear the Harbor Kings, rob a register or shake
// a wanted level. Passing pays the reward and reputation and autosaves; dying, getting busted, running out of
// time or losing the mission car fails it. Mission data comes from interiors.json (exported from the browser game).
public class Missions : MonoBehaviour
{
    public static Missions Instance { get; private set; }
    public Transform player;

    class Giver { public Interiors.Mission m; public GameObject g; public Transform d; }
    readonly List<Giver> givers = new List<Giver>();
    GameObject ring;
    Transform torus;

    public Interiors.Mission Active { get; private set; }
    int i; float t; bool heatGot; int gk; float robT0;
    CarController car; Peds.Ped target; PoliceChase.Chase chase;
    bool started;

    public Vector2? Target { get; private set; }     // minimap blip for the current checkpoint / target
    public IEnumerable<Vector2> GiverSpots { get { foreach (var q in givers) if (q.g.activeSelf) yield return new Vector2(q.m.giver[0], q.m.giver[1]); } }

    void Awake() { Instance = this; Peds.GangDied += () => gk++; }

    float PX => -player.position.x;
    float PZ => player.position.z;
    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;
    static Color Col(int hex) => GameState.Hex(hex);

    void Build()
    {
        var fx = Shader.Find("ViceCity/FX"); var lamp = Shader.Find("ViceCity/Lamp");
        // checkpoint: torus r 3.4 tube .28 lying flat at 1.4 m, a thin pole and a 160 m beam
        ring = new GameObject("Mission ring"); ring.transform.SetParent(transform, false); ring.SetActive(false);
        var tor = new GameObject("Torus"); tor.transform.SetParent(ring.transform, false); tor.transform.localPosition = new Vector3(0, 1.4f, 0);
        tor.AddComponent<MeshFilter>().sharedMesh = Torus(3.4f, .28f, 36, 10);
        tor.AddComponent<MeshRenderer>().sharedMaterial = new Material(lamp) { color = Col(0xff4f9a) };
        torus = tor.transform;
        var pink = Col(0xff4f9a);
        Child(ring.transform, "Pole", Interiors.Beam(.14f, 6, 10), new Material(fx) { color = new Color(pink.r, pink.g, pink.b, .25f) }, 0);
        Child(ring.transform, "Beam", Interiors.Beam(2.4f, 160, 16), new Material(fx) { color = new Color(pink.r, pink.g, pink.b, .14f) }, 0);

        // givers: yellow octahedron .6 at 2.4 m and an open beam r 1.1, 12 m tall at 22%
        var y = Col(0xffe17a);
        var beamM = new Material(fx) { color = new Color(y.r, y.g, y.b, .22f) }; var octM = new Material(lamp) { color = y };
        var beam = Interiors.Beam(1.1f, 12, 14); var oct = Interiors.Octahedron(.6f);
        var all = new List<Interiors.Mission>(Interiors.Instance.missions); all.AddRange(StoryMissions.All);
        foreach (var cm in ChaseMissions) if (!all.Exists(q => q.id == cm.id)) all.Add(cm);
        foreach (var m in all)
        {
            if (m.giver == null || m.giver.Length < 2) continue;
            if (HasBoat(m) && !StoryMissions.IsStory(m)) continue;   // the browser game's boat missions aren't ported yet
            var g = new GameObject("Giver " + m.id); g.transform.SetParent(transform, false);
            g.transform.position = new Vector3(-m.giver[0], H(m.giver[0], m.giver[1]), m.giver[1]);
            Child(g.transform, "Beam", beam, beamM, 0);
            var d = Child(g.transform, "Icon", oct, octM, 2.4f);
            givers.Add(new Giver { m = m, g = g, d = d });
        }
        Refresh();
    }

    static bool HasBoat(Interiors.Mission m) { foreach (var s in m.steps) if (s.type == "inboat" || s.boat) return true; return false; }

    static Transform Child(Transform parent, string name, Mesh mesh, Material mat, float y)
    {
        var o = new GameObject(name); o.transform.SetParent(parent, false); o.transform.localPosition = new Vector3(0, y, 0);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return o.transform;
    }

    static Mesh Torus(float R, float r, int seg, int tube)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float u = i * Mathf.PI * 2 / seg; var c = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u));
            for (int j = 0; j <= tube; j++)
            {
                float w = j * Mathf.PI * 2 / tube; var nn = c * Mathf.Cos(w) + Vector3.up * Mathf.Sin(w);
                v.Add(c * R + nn * r); n.Add(nn);
            }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < tube; j++)
            {
                int a = i * (tube + 1) + j, b = a + tube + 1;
                t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
            }
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
    }

    // POLICE_CHASE_V2: the browser game's two chase missions (index.html m10/m11). "alarm3" on a go step raises
    // three stars when you reach it; "chase" spawns a fleeing suspect (PoliceChase.Chase).
    static readonly Interiors.Mission[] ChaseMissions =
    {
        new Interiors.Mission { id = "m10", title = "Getaway Driver", req = 30, giver = new[] { 70.4f, -178f }, reward = 3000, rep = 20, steps = new[] {
            new Interiors.Step { type = "getcar", text = "Get in the getaway car parked down the street.", tk = "sedan", color = 0x23252b, pos = new[] { 64.75f, -205f }, h = Mathf.PI },
            new Interiors.Step { type = "go", text = "Pick up the crew outside Coral Savings Bank.", pos = new[] { 120f, -210f }, r = 7, car = true, needCar = true, need = "alarm3" },
            new Interiors.Step { type = "heatrun", text = "Lose the cops.", lose = "Lose the cops! Break their line of sight and get out of the red search zone. Watch for roadblocks." },
            new Interiors.Step { type = "go", text = "Drop the crew at the lock-up in Palmetto Grove.", pos = new[] { 97f, 590f }, r = 8, car = true, needCar = true } },
            done = "Clean getaway. The crew owes you one." },
        new Interiors.Mission { id = "m11", title = "Hot Pursuit", req = 40, giver = new[] { 70.4f, -108f }, reward = 2500, rep = 18, steps = new[] {
            new Interiors.Step { type = "go", text = "Detective Ruiz needs a fast driver. Get to the stakeout point.", pos = new[] { 0f, -90f }, r = 10, car = true },
            new Interiors.Step { type = "chase", text = "Stop the suspect! Wreck their car or box it in until it stops.", time = 150 } },
            done = "Suspect in custody. Ruiz says the department could use you. Try J in a police car." },
    };

    public void Refresh() { foreach (var q in givers) q.g.SetActive(!GameState.missionsDone.Contains(q.m.id) && GameState.rep >= q.m.req && StoryMissions.Unlocked(q.m.id)); }

    void Objective(string text, string title) { GameState.objText = text; GameState.objTitle = title ?? "OBJECTIVE"; GameState.objHideAt = -1; }

    public void Start1(Interiors.Mission m)
    {
        if (Active != null) return;
        heatGot = false; GameState.ShowBanner(m.title.ToUpperInvariant(), "", Col(0xff83bd), 2600);
        Active = m; i = 0; t = m.time; car = null; target = null;
        GameState.Toast("Mission: " + m.title);
        BeginStep();
    }

    Interiors.Step Cur => Active != null && i < Active.steps.Length ? Active.steps[i] : null;

    void BeginStep()
    {
        var s = Cur; if (s == null) { Complete(); return; }
        Objective(s.text, Active.title.ToUpperInvariant());
        ring.SetActive(false); Target = null;
        var V = Vehicles.Instance;
        switch (s.type)
        {
            case "getcar":
                car = V.Spawn(s.tk, s.color, s.pos[0], 0, s.pos[1], s.h, "parked");
                if (car) car.keep = true;
                Target = new Vector2(s.pos[0], s.pos[1]);
                break;
            case "kill":
                target = Peds.Instance ? Peds.Instance.Activate(s.pos[0], s.pos[1]) : null;
                if (target != null) { target.hp = 260; target.mission = true; target.state = "idle"; target.speed = 6.8f; target.tx = target.x; target.tz = target.z; target.t = 1e9f; }
                break;
            case "gangclear":
                gk = 0;
                if (Peds.Instance)
                    for (int k = 0; k < s.n; k++)
                    {
                        float a = Random.value * Mathf.PI * 2, d = 18 + Random.value * 14;
                        var p = Peds.Instance.ActivateGang(PX + Mathf.Sin(a) * d, PZ + Mathf.Cos(a) * d);
                        if (p != null) p.hostile = true;
                    }
                break;
            case "rob": robT0 = GameState.time; break;
            case "cutscene":
            {
                var m0 = Active; int step = i;
                StoryMissions.Scenes.TryGetValue(s.need ?? "", out var sc);
                Cutscene.Play(sc, () => { if (Active == m0 && i == step) { i++; BeginStep(); } });
                break;
            }
            case "heatrun": heatGot = false; break;
            case "chase":
                chase = PoliceChase.StartChase(s.time > 0 ? s.time : 150, s.text);
                if (chase == null) { Fail("the suspect slipped away"); return; }
                break;
            default:
                ring.SetActive(true);
                ring.transform.position = new Vector3(-s.pos[0], Mathf.Max(-.3f, H(s.pos[0], s.pos[1])), s.pos[1]);
                Target = new Vector2(s.pos[0], s.pos[1]);
                break;
        }
    }

    void Complete()
    {
        var m = Active; ring.SetActive(false); Target = null;
        GameState.cash += m.reward; GameState.missionsDone.Add(m.id);
        GameState.ShowBanner("MISSION PASSED", "$" + m.reward.ToString("N0") + "  ·  +" + m.rep + " REP");
        GameState.AddRep(m.rep);
        GameState.objText = string.IsNullOrEmpty(m.done) ? "Mission passed! $" + m.reward + " earned." : m.done;
        GameState.objTitle = "MISSION PASSED"; GameState.objHideAt = Time.time + 9;
        GameState.Toast(m.title + "  +$" + m.reward, 4500);
        Release(); Active = null; Refresh();
        SaveGame.Save(false);
    }

    void Release()
    {
        if (car) { car.keep = Vehicles.Instance.OwnedCar == car; car = null; }
        if (target != null) { target.mission = false; target = null; }
        if (chase != null) { PoliceChase.Release(chase); chase = null; }
    }

    public void Fail(string why)
    {
        if (Active == null) return;
        GameState.Toast("Mission failed: " + why, 4500);
        if (why != "wasted" && why != "busted" && why != "game loaded") GameState.ShowBanner("MISSION FAILED", why, Col(0xff3b4e));
        ring.SetActive(false); Target = null;
        if (Cutscene.Instance) Cutscene.Instance.Abort();
        Release(); Active = null;
        GameState.objText = "Mission failed: " + why; GameState.objTitle = "MISSION FAILED"; GameState.objHideAt = Time.time + 7;
    }

    void Update()
    {
        if (!player || Interiors.Instance == null || !Interiors.Instance.Ready) return;
        if (!started)
        {
            started = true;
            if (SaveGame.Load() && Vehicles.Instance && Vehicles.Instance.follow) { Vehicles.Instance.follow.Walk(player.eulerAngles.y); GameState.Toast("Save loaded", 2500); }
            Build(); }   // the old auto-started welcome run is gone: the player starts free-roaming
        float dt = Time.deltaTime, px = PX, pz = PZ;
        foreach (var q in givers) if (q.g.activeSelf) { q.d.Rotate(0, dt * 115, 0, Space.Self); q.d.localPosition = new Vector3(0, 2.4f + Mathf.Sin(Time.time * 3) * .2f, 0); }
        if (ring.activeSelf) torus.Rotate(0, dt * 40, 0, Space.World);

        var V = Vehicles.Instance; var pc = V ? V.PlayerCar : null;
        if (Active == null)
        {
            if (GameState.alive && !Vehicles.InsideInterior)
                foreach (var q in givers)
                    if (q.g.activeSelf && Mathf.Abs(q.m.giver[0] - px) < 3 && Mathf.Abs(q.m.giver[1] - pz) < 3 && Mathf.Sqrt((q.m.giver[0] - px) * (q.m.giver[0] - px) + (q.m.giver[1] - pz) * (q.m.giver[1] - pz)) < 3) { Start1(q.m); break; }
            if (GameState.objHideAt > 0 && Time.time > GameState.objHideAt) { GameState.objText = null; GameState.objHideAt = -1; }
            return;
        }
        var m = Active; var s = Cur; if (s == null) return;
        if (m.time > 0)
        {
            t -= dt; if (t <= 0) { Fail("out of time"); return; }
            GameState.objText = s.text + "  [" + Mathf.CeilToInt(t) + "s]";
        }
        else if (s.car && pc == null) GameState.objText = "Get in a vehicle! " + s.text;
        else if (s.type != "gangclear" && s.type != "chase" && !(s.type == "heatrun" && heatGot)) GameState.objText = s.text;

        switch (s.type)
        {
            case "getcar":
                if (car != null) Target = new Vector2(car.sim.x, car.sim.z);
                if (pc != null && pc == car) { GameState.AddCrime(2); i++; BeginStep(); }
                else if (car == null || car.dead) Fail("the car was destroyed");
                break;
            case "kill":
            {
                var p = target;
                if (p == null || (!p.active && !p.dead)) { Fail("target escaped"); return; }
                Target = new Vector2(p.x, p.z);
                if (p.dead) { target.mission = false; target = null; i++; BeginStep(); return; }
                float d = Mathf.Sqrt((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz));
                if (d < 40 || p.state == "flee") { p.state = "flee"; p.fx = px; p.fz = pz; p.t = 1e9f; p.speed = 6.8f; }
                if (d > 150) Fail("target escaped");
                break;
            }
            case "gangclear":
                GameState.objText = s.text + "  (" + gk + "/" + s.n + ")";
                if (gk >= s.n) { i++; BeginStep(); }
                break;
            case "rob":
                if (GameState.lastRobT > robT0) { i++; BeginStep(); }
                break;
            case "cutscene": break;
            case "chase":
            {
                if (chase != null && chase.car != null) Target = new Vector2(chase.car.sim.x, chase.car.sim.z);
                var r = PoliceChase.UpdateChase(chase, dt, new Vector2(px, pz), pc, m.title.ToUpperInvariant());
                if (r == "won") { chase = null; i++; BeginStep(); }
                else if (r != null) Fail(r);
                break;
            }
            case "heatrun":
                if (!heatGot && GameState.wanted >= 2) { heatGot = true; GameState.objText = string.IsNullOrEmpty(s.lose) ? "Lose the cops! Change clothes (shop) or respray your car." : s.lose; }
                if (heatGot && GameState.wanted == 0) { i++; BeginStep(); }
                break;
            default:
            {
                float dx = px - s.pos[0], dz = pz - s.pos[1];
                if (dx * dx + dz * dz < s.r * s.r && (!s.car || pc != null) && (!s.boat || (pc != null && pc.sim.t.boat)) && (!s.needCar || (pc != null && pc == car)))
                {
                    if (s.need == "alarm3")
                    {
                        GameState.AddCrime(Mathf.Max(.1f, 8 - GameState.crime));
                        GameState.ShowBanner("SILENT ALARM", "The crew is in. Drive!", Col(0xff3b4e), 2200);
                        GameState.Toast("Three of the crew jump in with the bags. The bank alarm is going off!", 3200);
                    }
                    i++; BeginStep();
                }
                else if (s.needCar && (car == null || car.dead)) Fail("the car was destroyed");
                break;
            }
        }
        if (Active != null && pc != null && pc.dead && Cur != null && Cur.car) Fail("vehicle destroyed");
    }
}
