using System.Collections.Generic;
using UnityEngine;

// Side jobs for cash. Press J in a vehicle:
//   taxi  -> TAXI: pick up fares at the kerb and drop them off before the meter runs out; streaks pay a bonus
//   van   -> PARAMEDIC: race patients to the hospital
//   police -> VIGILANTE: chase down fleeing suspects; wreck them or box them in (PoliceChase.Chase), pay rises per level
//   other -> COURIER: three deliveries against the clock
// Street races: drive into a cyan start ring (shown on the map) to race three AI drivers through checkpoints.
// One ring + beam marks the current goal and shows on the minimap (Target). Game coordinates (Unity x = -game x).
public class SideJobs : MonoBehaviour
{
    public static SideJobs Instance;
    public static string Prompt;                 // shown by the HUD when nothing else is prompting
    public Vector2? Target { get; private set; }
    public Color TargetColor { get; private set; } = Color.yellow;

    enum Job { None, Taxi, Paramedic, Courier, Race, Vigilante }
    PoliceChase.Chase vChase; int vLvl, vCaught, vCash; float vGap;
    Job job; int stage; float timer, streak; int done, deliveriesLeft;
    Vector2 goal, from; GameObject ring; Material ringMat, beamMat; HumanRig fare; GameObject fareGo;
    string savedTitle, savedText;
    static readonly Vector2 HOSP = new Vector2(90, 198);
    // street race starts (game space, on long roads) and the AI racers
    readonly List<Vector2> raceStarts = new List<Vector2>();
    readonly List<GameObject> startRings = new List<GameObject>();
    readonly List<Vector2> checkpoints = new List<Vector2>();
    readonly List<CarController> racers = new List<CarController>();
    readonly Dictionary<CarController, int> racerCp = new Dictionary<CarController, int>();
    int playerCp; float countdown; bool racing;

    void Awake() { Instance = this; }

    void Start()
    {
        var fx = Shader.Find("ViceCity/FX"); var lamp = Shader.Find("ViceCity/Lamp");
        ringMat = new Material(lamp ?? Shader.Find("Standard")); beamMat = new Material(fx ?? Shader.Find("Standard"));
        ring = MakeRing(ringMat, beamMat); ring.SetActive(false);
    }

    GameObject MakeRing(Material rm, Material bm)
    {
        var g = new GameObject("Job ring"); g.transform.SetParent(transform, false);
        var tor = new GameObject("Torus"); tor.transform.SetParent(g.transform, false); tor.transform.localPosition = new Vector3(0, 1.2f, 0);
        tor.AddComponent<MeshFilter>().sharedMesh = Torus(3.6f, .26f, 36, 8); tor.AddComponent<MeshRenderer>().sharedMaterial = rm;
        var b = new GameObject("Beam"); b.transform.SetParent(g.transform, false);
        b.AddComponent<MeshFilter>().sharedMesh = Interiors.Beam(2.6f, 140, 16); b.AddComponent<MeshRenderer>().sharedMaterial = bm;
        return g;
    }

    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;
    static Vector3 U(Vector2 g) => new Vector3(-g.x, H(g.x, g.y), g.y);

    void SetGoal(Vector2 g, Color c)
    {
        goal = g; Target = g; TargetColor = c;
        ring.SetActive(true); ring.transform.position = U(g);
        ringMat.color = c; beamMat.color = new Color(c.r, c.g, c.b, .16f);
    }

    // a kerbside point on a random road between dMin and dMax from p
    static Vector2 RoadPoint(Vector2 p, float dMin, float dMax)
    {
        var roads = RoadNet.roads;
        for (int i = 0; i < 400 && roads.Length > 0; i++)
        {
            var r = roads[Random.Range(0, roads.Length)];
            if (r.type == "hwy" || r.type == "dirt" || r.b - r.a < 30) continue;
            float s = Random.Range(r.a + 10, r.b - 10), off = (r.w / 2 - 1.8f) * (Random.value < .5f ? -1 : 1);
            var q = r.o == "h" ? new Vector2(s, r.c + off) : new Vector2(r.c + off, s);
            float d = Vector2.Distance(p, q);
            if (d < dMin || d > dMax || H(q.x, q.y) < CarSim.WaterLevel + .3f) continue;
            return q;
        }
        return p + new Vector2(dMin, 0);
    }

    void Objective(string title, string text)
    {
        if (savedTitle == null) { savedTitle = GameState.objTitle ?? ""; savedText = GameState.objText ?? ""; }
        GameState.objTitle = title; GameState.objText = text;
    }

    void End(string msg)
    {
        if (!string.IsNullOrEmpty(msg)) GameState.Toast(msg);
        if (vChase != null) { PoliceChase.Release(vChase); vChase = null; }
        job = Job.None; stage = 0; Target = null; ring.SetActive(false); racing = false;
        if (fareGo) Destroy(fareGo); fare = null;
        foreach (var r in racers) if (r != null && Vehicles.Instance) { r.keep = false; r.driver = null; Vehicles.Instance.Remove(r); }
        racers.Clear(); racerCp.Clear();
        if (savedTitle != null) { GameState.objTitle = savedTitle == "" ? null : savedTitle; GameState.objText = savedText == "" ? null : savedText; savedTitle = null; }
    }

    Vector2 PlayerPos(out CarController car)
    {
        car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        if (car != null) return new Vector2(car.sim.x, car.sim.z);
        var pc = FindObjectOfType<PlayerController>();
        return pc ? new Vector2(-pc.transform.position.x, pc.transform.position.z) : Vector2.zero;
    }

    void Update()
    {
        if (Vehicles.Instance == null || !RoadNet.Ready) return;
        float dt = Time.deltaTime;
        var p = PlayerPos(out var car);
        if (raceStarts.Count == 0) PlaceRaceStarts(p);
        Prompt = null;

        if (job == Job.None)
        {
            if (car != null && GameState.alive && !car.sim.t.boat)
            {
                string kind = car.tk == "taxi" ? "taxi fares" : car.tk == "van" ? "paramedic runs" : IsCop(car) ? "vigilante: chase down criminals" : "deliveries";
                Prompt = "[J] Start " + kind;
                if (Input.GetKeyDown(KeyCode.J)) StartJob(car, p);
            }
            // race start rings
            foreach (var g in startRings) g.SetActive(car != null && !car.sim.t.boat);
            if (car != null && !car.sim.t.boat) for (int i = 0; i < raceStarts.Count; i++)
                    if (Vector2.Distance(p, raceStarts[i]) < 7) { StartRace(car, i); break; }
            return;
        }
        foreach (var g in startRings) g.SetActive(false);
        if (job != Job.Race && (car == null || !GameState.alive)) { End("Job over — you left the vehicle"); return; }
        if (job != Job.Race && Input.GetKeyDown(KeyCode.J)) { End(job == Job.Vigilante ? VigSummary() : "You clocked off"); return; }
        ring.transform.GetChild(0).localRotation *= Quaternion.Euler(0, 60 * dt, 0);
        float d = Vector2.Distance(p, goal), spd = car != null ? car.sim.Speed : 0;

        switch (job)
        {
            case Job.Taxi:
            case Job.Paramedic:
                timer -= dt;
                string who = job == Job.Taxi ? "fare" : "patient";
                if (stage == 0)
                {
                    Objective(job == Job.Taxi ? "TAXI" : "PARAMEDIC", $"Pick up the {who} ({Mathf.CeilToInt(timer)}s)");
                    if (timer < 0) { streak = 0; GameState.Toast($"The {who} gave up waiting"); NextPickup(p); break; }
                    if (d < 7 && spd < 3)
                    {
                        if (fareGo) Destroy(fareGo);
                        from = goal; stage = 1;
                        var dest = job == Job.Taxi ? RoadPoint(p, 260, 850) : HOSP;
                        float dist = Vector2.Distance(p, dest);
                        timer = dist / (job == Job.Taxi ? 9.5f : 11f) + 18;
                        SetGoal(dest, job == Job.Taxi ? new Color(1, .82f, .25f) : new Color(1, .3f, .32f));
                        GameState.Toast(job == Job.Taxi ? "Fare in. Take them to the marker" : "Patient aboard — get to the hospital!");
                    }
                }
                else
                {
                    Objective(job == Job.Taxi ? "TAXI" : "PARAMEDIC", (job == Job.Taxi ? "Drop off the fare" : "Get to the hospital") + $" ({Mathf.CeilToInt(Mathf.Max(0, timer))}s)");
                    if (timer < 0 && job == Job.Paramedic) { streak = 0; GameState.Toast("The patient didn't make it"); NextPickup(p); break; }
                    if (d < 7 && spd < 3)
                    {
                        float dist = Vector2.Distance(from, goal);
                        int pay = Mathf.RoundToInt((job == Job.Taxi ? 18 : 40) + dist * (job == Job.Taxi ? .07f : .09f) + Mathf.Max(0, timer) * 1.5f);
                        if (timer < 0) pay /= 2;
                        streak++; done++;
                        int bonus = streak % 5 == 0 ? 150 * (int)(streak / 5) : 0;
                        GameState.cash += pay + bonus;
                        GameState.Toast($"Received ${pay}" + (bonus > 0 ? $" + ${bonus} streak bonus ({streak} in a row)" : timer < 0 ? " (late)" : ""));
                        NextPickup(p);
                    }
                }
                break;

            case Job.Courier:
                timer -= dt;
                Objective("COURIER", $"Deliver the package — {deliveriesLeft} left ({Mathf.CeilToInt(Mathf.Max(0, timer))}s)");
                if (timer < 0) { End("Too slow — the customers cancelled"); break; }
                if (d < 7 && spd < 4)
                {
                    deliveriesLeft--; int pay = 35 + Mathf.RoundToInt(timer * 2); GameState.cash += pay;
                    if (deliveriesLeft <= 0) { GameState.cash += 120; End($"Received ${pay} + $120 for the full round"); break; }
                    GameState.Toast($"Received ${pay}");
                    var next = RoadPoint(p, 220, 600); timer += Vector2.Distance(p, next) / 10f + 10; SetGoal(next, new Color(1, .55f, .15f));
                }
                break;

            case Job.Race: RaceUpdate(p, car, dt); break;
            case Job.Vigilante: VigilanteUpdate(p, car, dt); break;
        }
    }

    // ---- POLICE_CHASE_V2: Vigilante (same rules as index.html: $250 x level, +$1000 every fifth level)
    static bool IsCop(CarController c) => c != null && (c.tk == "police" || c.tk == "airportPolice");
    string VigSummary() => "Vigilante ended: " + vCaught + " criminal" + (vCaught == 1 ? "" : "s") + " stopped, $" + vCash.ToString("N0") + " earned";
    void VigilanteUpdate(Vector2 p, CarController car, float dt)
    {
        if (!IsCop(car) || car.dead) { End(VigSummary()); return; }
        if (vChase == null)
        {
            Target = null; vGap -= dt; if (vGap > 0) return;
            vChase = PoliceChase.StartChase(80 + vLvl * 10, "Stop the suspect! Wreck their car or box it in.");
            if (vChase == null) { vGap = 2; return; }
            if (savedTitle == null) { savedTitle = GameState.objTitle ?? ""; savedText = GameState.objText ?? ""; }
            GameState.Toast("Dispatch: suspect vehicle fleeing nearby. Level " + vLvl, 2600); return;
        }
        if (vChase.car != null) { Target = new Vector2(vChase.car.sim.x, vChase.car.sim.z); TargetColor = new Color(1, .23f, .23f); }
        var r = PoliceChase.UpdateChase(vChase, dt, p, car, "VIGILANTE · LEVEL " + vLvl);
        if (r == null) return;
        if (r == "won")
        {
            int pay = 250 * vLvl + (vLvl % 5 == 0 ? 1000 : 0); GameState.cash += pay; vCash += pay; vCaught++;
            GameState.ShowBanner("SUSPECT STOPPED", "$" + pay.ToString("N0") + (vLvl % 5 == 0 ? "  ·  LEVEL " + vLvl + " BONUS" : ""), new Color(.35f, .63f, 1f), 2200);
            GameState.AddRep(2); vLvl++; vChase = null; vGap = 4; return;
        }
        PoliceChase.Release(vChase); vChase = null; End("Vigilante failed: " + r + ". " + VigSummary());
    }

    void StartJob(CarController car, Vector2 p)
    {
        if (IsCop(car))
        {
            if (GameState.wanted > 0) { GameState.Toast("Lose your wanted level first", 2200); return; }
            job = Job.Vigilante; vLvl = 1; vCaught = 0; vCash = 0; vGap = 1.5f; vChase = null;
            GameState.ShowBanner("VIGILANTE", "Chase down criminals in your cruiser · J to stop", new Color(.35f, .63f, 1f), 2600); return;
        }
        job = car.tk == "taxi" ? Job.Taxi : car.tk == "van" ? Job.Paramedic : Job.Courier;
        streak = 0; done = 0;
        if (job == Job.Courier)
        {
            deliveriesLeft = 3; var g = RoadPoint(p, 200, 550); timer = Vector2.Distance(p, g) / 10f + 25;
            SetGoal(g, new Color(1, .55f, .15f)); GameState.Toast("Courier job: three packages, one clock. J to quit");
        }
        else { NextPickup(p); GameState.Toast(job == Job.Taxi ? "On duty. J to clock off" : "Paramedic on call. J to clock off"); }
    }

    async void NextPickup(Vector2 p)
    {
        stage = 0;
        var g = RoadPoint(p, 120, 420); timer = Vector2.Distance(p, g) / 10f + 30;
        SetGoal(g, job == Job.Taxi ? new Color(1, .9f, .3f) : new Color(1, .35f, .35f));
        // someone waiting at the kerb
        if (fareGo) Destroy(fareGo);
        fareGo = new GameObject("Fare"); fareGo.transform.SetParent(transform, false); fareGo.transform.position = U(g);
        var holder = fareGo.transform;
        fare = await HumanModels.Spawn(job == Job.Taxi ? HumanModels.DesignFor("casual") : "tourist", holder);
        if (fare != null && holder != null) { var look = HumanModels.RandomLook(g.x, g.y); HumanModels.Apply(fare, look); }
    }

    void LateUpdate()
    {
        if (fare != null && fareGo) fare.Animate(Time.deltaTime, 0, job == Job.Paramedic && stage == 0, false, 0, null, job == Job.Paramedic && stage == 0 ? -1.3f : 0);
    }

    // ---- street races
    void PlaceRaceStarts(Vector2 p)
    {
        // up to four starts on long city roads near where the game began
        var roads = RoadNet.roads;
        foreach (var r in roads)
        {
            if (raceStarts.Count >= 4) break;
            if (r.type == "dirt" || r.b - r.a < 500) continue;
            float s = r.a + 40; var q = r.o == "h" ? new Vector2(s, r.c) : new Vector2(r.c, s);
            if (Vector2.Distance(q, p) > 1500) continue;
            bool near = false; foreach (var e in raceStarts) if (Vector2.Distance(e, q) < 300) near = true;
            if (near) continue;
            raceStarts.Add(q);
            var cyan = new Color(.3f, .95f, 1f);
            var rm = new Material(ringMat) { color = cyan }; var bm = new Material(beamMat) { color = new Color(cyan.r, cyan.g, cyan.b, .16f) };
            var g = MakeRing(rm, bm); g.transform.position = U(q); g.SetActive(false); startRings.Add(g);
        }
    }
    public IEnumerable<Vector2> RaceStarts => raceStarts;

    void StartRace(CarController car, int i)
    {
        var start = raceStarts[i];
        var a = RoadNet.NodeNear(start.x, start.y);
        // the finish: a node 900-1600 m away by road
        RoadNet.Node b = null;
        for (int k = 0; k < 60 && b == null; k++)
        {
            var n = RoadNet.nodes[Random.Range(0, RoadNet.nodes.Length)];
            float dd = Vector2.Distance(new Vector2(n.x, n.z), start);
            if (dd > 900 && dd < 1600) b = n;
        }
        var path = a != null && b != null ? RoadNet.AStar(a, b) : null;
        if (path == null || path.Count < 3) return;
        checkpoints.Clear();
        foreach (var n in path)
        {
            var q = new Vector2(n.x, n.z);
            if (checkpoints.Count == 0 || Vector2.Distance(checkpoints[checkpoints.Count - 1], q) > 90) checkpoints.Add(q);
        }
        if (Vector2.Distance(checkpoints[checkpoints.Count - 1], new Vector2(b.x, b.z)) > 1) checkpoints.Add(new Vector2(b.x, b.z));
        job = Job.Race; racing = false; countdown = 3.5f; playerCp = 0;
        // three rivals on the grid around you
        float h = car.sim.h, sn = Mathf.Sin(h), cs = Mathf.Cos(h);
        car.sim.vx = car.sim.vz = 0;
        string[] kinds = { "sports", "rareCoupe", "sedan" };
        for (int k = 0; k < 3; k++)
        {
            float side = (k == 1 ? -1 : 1) * 3.4f, back = k == 2 ? -7 : 0;
            float x = car.sim.x + cs * side + sn * back, z = car.sim.z - sn * side + cs * back;
            var rc = Vehicles.Instance.Spawn(kinds[k], new[] { 0xd62d2d, 0x2d6bd6, 0xf0c44d }[k], x, H(x, z), z, h, "race");
            if (rc == null) continue;
            rc.keep = true; rc.occ = "racer"; racers.Add(rc); racerCp[rc] = 0;
            rc.driver = RacerDrive;
        }
        SetGoal(checkpoints[0], new Color(.3f, .95f, 1));
        GameState.Toast("Street race! Get ready…");
    }

    void RaceUpdate(Vector2 p, CarController car, float dt)
    {
        if (!racing)
        {
            countdown -= dt;
            Objective("STREET RACE", countdown > .5f ? Mathf.CeilToInt(countdown - .5f).ToString() : "GO!");
            if (car != null) { car.sim.thr = 0; car.sim.vx *= .8f; car.sim.vz *= .8f; }
            if (countdown <= 0) { racing = true; GameState.Toast("GO!"); }
            return;
        }
        if (car == null || !GameState.alive) { End("You quit the race"); return; }
        // checkpoints
        if (Vector2.Distance(p, checkpoints[playerCp]) < 14)
        {
            playerCp++;
            if (playerCp >= checkpoints.Count)
            {
                int place = 1; foreach (var r in racers) if (r != null && racerCp[r] >= checkpoints.Count) place++;
                int prize = place == 1 ? 600 : place == 2 ? 250 : place == 3 ? 100 : 0;
                GameState.cash += prize; if (place == 1) GameState.rep += 3;
                End(place == 1 ? $"You won the race! +${prize}" : $"Finished {place}{(place == 2 ? "nd" : place == 3 ? "rd" : "th")}" + (prize > 0 ? $" · +${prize}" : ""));
                return;
            }
            SetGoal(checkpoints[playerCp], new Color(.3f, .95f, 1));
        }
        // position
        int pos = 1; float myD = Vector2.Distance(p, checkpoints[Mathf.Min(playerCp, checkpoints.Count - 1)]);
        foreach (var r in racers)
        {
            if (r == null) continue; int cp = racerCp[r];
            if (cp > playerCp || cp == playerCp && Vector2.Distance(new Vector2(r.sim.x, r.sim.z), checkpoints[Mathf.Min(cp, checkpoints.Count - 1)]) < myD) pos++;
        }
        Objective("STREET RACE", $"Position {pos}/{racers.Count + 1} · checkpoint {playerCp + 1}/{checkpoints.Count}");
    }

    // AI racer: pure pursuit to its next checkpoint, braking for sharp turns
    void RacerDrive(CarController c, float dt)
    {
        var s = c.sim;
        if (!racing || c.dead) { s.thr = 0; s.hb = 1; s.steerIn = 0; return; }
        int cp = racerCp[c];
        if (cp >= checkpoints.Count) { s.thr = 0; s.hb = 1; return; }
        var t = checkpoints[cp];
        if (Vector2.Distance(new Vector2(s.x, s.z), t) < 14) { racerCp[c] = ++cp; if (cp >= checkpoints.Count) return; t = checkpoints[cp]; }
        float des = Mathf.Atan2(t.x - s.x, t.y - s.z), err = TrafficAI.Wrap(des - s.h);
        s.steerIn = Mathf.Clamp(err * 2f, -1, 1);
        float turn = 0;
        if (cp + 1 < checkpoints.Count)
        {
            var n = checkpoints[cp + 1];
            turn = Mathf.Abs(TrafficAI.Wrap(Mathf.Atan2(n.x - t.x, n.y - t.y) - des));
        }
        float dist = Vector2.Distance(new Vector2(s.x, s.z), t);
        float vmax = s.t.top * .9f * (dist < 45 ? Mathf.Lerp(.42f, 1, 1 - turn / Mathf.PI) : 1) * (1 - Mathf.Clamp01(Mathf.Abs(err) - .35f) * .6f);
        s.thr = s.vf < vmax ? 1 : -.6f; s.hb = 0;
    }

    static Mesh Torus(float R, float r, int seg, int tube)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float u = i * Mathf.PI * 2 / seg; var c = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u));
            for (int j = 0; j <= tube; j++) { float w = j * Mathf.PI * 2 / tube; v.Add(c * (R + r * Mathf.Cos(w)) + Vector3.up * r * Mathf.Sin(w)); }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < tube; j++)
            {
                int a = i * (tube + 1) + j, b = a + tube + 1;
                t.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
            }
        var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); return m;
    }
}
