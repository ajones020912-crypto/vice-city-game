using UnityEngine;

// Fighting, the wanted level and what happens when you die or get arrested, ported from the browser game
// (index.html "COMBAT", "WANTED / CRIME", "DEATH / ARREST"):
// - left mouse (with the mouse captured): punch with fists, or fire the equipped gun along the camera's aim; shots are
//   ray-cast against the ground, buildings, people (head shots x3) and cars; 1-5 or the mouse wheel switch weapons;
//   holding a gun (left or right mouse) aims: the player turns to the camera and the camera pulls in;
// - the wanted level drops a step after 14 s out of sight of every police officer and police car;
// - WASTED: respawn at the hospital, bill 10% of your cash + $50; BUSTED: respawn at the police station, fined 15% and
//   half your ammo confiscated. Game coordinates throughout (Unity x = -game x).
public class Combat : MonoBehaviour
{
    public static Combat Instance { get; private set; }
    public Transform player;
    public FollowCamera follow;

    public float fireT, punchT, aim;
    public bool Aiming => aim > .1f && GameState.weapon != "fists";
    public bool FaceCamera => Aiming || (fireT > 0 && GameState.weapon != "fists");
    bool wasLocked;
    float respawnT = -1; Vector2 respawnAt; string respawnMsg;

    static readonly Vector2 HOSP = new Vector2(90, 198), PD = new Vector2(49.6f, -120);

    void Awake() { Instance = this; GameState.PlayerDied += Died; }
    void OnDestroy() { GameState.PlayerDied -= Died; }

    float PX => -player.position.x;
    float PZ => player.position.z;
    float PY => player.position.y - 1f;
    float PH => -player.eulerAngles.y * Mathf.Deg2Rad;
    static bool InCar => Vehicles.Instance && Vehicles.Instance.PlayerCar;
    static float H(float x, float z) => CarSim.Surface != null ? CarSim.Surface(x, z) : 0;

    void Update()
    {
        if (!player || WorldLoader.Instance == null || !WorldLoader.Instance.Ready) return;
        float dt = Mathf.Min(Time.deltaTime, .05f);
        fireT -= dt; punchT -= dt;
        if (GameState.shake > 0) GameState.shake = Mathf.Max(0, GameState.shake - dt * 2.5f);
        Respawning(dt);
        bool onFoot = !InCar, alive = GameState.alive, locked = Cursor.lockState == CursorLockMode.Locked;

        // weapon select: 1-5, or the mouse wheel on foot
        for (int k = 0; k < 5; k++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + k))
            {
                var w = GameState.WeaponOrder[k];
                if (GameState.owned.Contains(w)) GameState.weapon = w; else GameState.Toast("You do not own that weapon");
            }
        float wheel = Input.mouseScrollDelta.y + (TouchControls.WeaponDown ? -1 : 0);
        if (onFoot && alive && Mathf.Abs(wheel) > .01f)
        {
            var order = new System.Collections.Generic.List<string>();
            foreach (var w in GameState.WeaponOrder) if (GameState.owned.Contains(w)) order.Add(w);
            if (order.Count > 1)
            {
                int i = Mathf.Max(0, order.IndexOf(GameState.weapon));
                i = (i + (wheel < 0 ? 1 : -1) + order.Count) % order.Count;
                GameState.weapon = order[i];
            }
        }

        bool lmb = Input.GetMouseButton(0) || TouchControls.Fire, gun = GameState.weapon != "fists";
        bool aiming = gun && onFoot && alive && (lmb || Input.GetMouseButton(1));
        aim = aiming ? 1 : Mathf.Max(0, aim - dt * 4);
        if (alive && onFoot && locked && wasLocked && lmb && !Vehicles.InsideInterior) { if (gun) Fire(); else Punch(); }
        wasLocked = locked;

        WantedDecay(dt);
    }

    // ---- castRay: ground and buildings by marching 1 m steps, people and cars by spheres
    public struct Hit { public float t; public string kind; public Peds.Ped ped; public CarController car; public bool head; }

    static float RaySphere(Vector3 o, Vector3 d, float cx, float cy, float cz, float r)
    {
        float lx = cx - o.x, ly = cy - o.y, lz = cz - o.z, tca = lx * d.x + ly * d.y + lz * d.z;
        if (tca < 0) return -1;
        float d2 = lx * lx + ly * ly + lz * lz - tca * tca;
        if (d2 > r * r) return -1;
        return tca - Mathf.Sqrt(r * r - d2);
    }

    public static Hit CastRay(Vector3 o, Vector3 d, float range, bool skipPlayerCar)
    {
        var hit = new Hit { t = range, kind = "" };
        for (float s = 1; s < hit.t; s += 1)
        {
            float x = o.x + d.x * s, y = o.y + d.y * s, z = o.z + d.z * s, gh = H(x, z);
            if (y < gh) { hit.t = s; hit.kind = "world"; break; }
            bool stop = false;
            foreach (var c in WorldColliders.Query(x, z, .2f)) if (x > c.x0 && x < c.x1 && z > c.z0 && z < c.z1 && y < c.h + gh) { stop = true; break; }
            if (stop) { hit.t = s; hit.kind = "world"; break; }
        }
        if (Peds.Instance)
            foreach (var p in Peds.Instance.peds)
            {
                if (!p.active || p.dead) continue;
                if ((p.x - o.x) * (p.x - o.x) + (p.z - o.z) * (p.z - o.z) > (hit.t + 2) * (hit.t + 2)) continue;
                float t = RaySphere(o, d, p.x, p.y + 1.62f * p.scale, p.z, .22f);
                if (t > 0 && t < hit.t) { hit.t = t; hit.kind = "ped"; hit.ped = p; hit.head = true; }
                t = RaySphere(o, d, p.x, p.y + .95f * p.scale, p.z, .55f);
                if (t > 0 && t < hit.t) { hit.t = t; hit.kind = "ped"; hit.ped = p; hit.head = false; }
            }
        if (Vehicles.Instance)
            foreach (var cc in Vehicles.Instance.cars)
            {
                if (skipPlayerCar && cc == Vehicles.Instance.PlayerCar) continue;
                var c = cc.sim;
                if ((c.x - o.x) * (c.x - o.x) + (c.z - o.z) * (c.z - o.z) > (hit.t + 4) * (hit.t + 4)) continue;
                foreach (float off in new[] { -1.3f, 0, 1.3f })
                {
                    float t = RaySphere(o, d, c.x + Mathf.Sin(c.h) * off, c.y + .85f, c.z + Mathf.Cos(c.h) * off, 1.25f);
                    if (t > 0 && t < hit.t) { hit.t = t; hit.kind = "car"; hit.car = cc; hit.ped = null; }
                }
            }
        return hit;
    }

    // ---- fireWeapon
    void Fire()
    {
        var w = GameState.WEAP[GameState.weapon];
        if (fireT > 0) return;
        if (GameState.ammo[w.key] <= 0) { GameState.Toast("Out of ammo"); fireT = .4f; return; }
        fireT = w.rate; GameState.ammo[w.key]--; GameState.shake = Mathf.Max(GameState.shake, .05f);
        var cam = Camera.main; if (!cam) return;
        Vector3 f = cam.transform.forward, camD = new Vector3(-f.x, f.y, f.z), cp = new Vector3(-cam.transform.position.x, cam.transform.position.y, cam.transform.position.z);
        float px = PX, py = PY, pz = PZ, h = PH;
        float dcam = Mathf.Sqrt((px - cp.x) * (px - cp.x) + (pz - cp.z) * (pz - cp.z)) + .8f;
        var muzzle = new Vector3(px + Mathf.Sin(h) * .6f + Mathf.Cos(h) * -.25f, py + 1.38f, pz + Mathf.Cos(h) * .6f - Mathf.Sin(h) * -.25f);
        Vector3 o = cp + camD * dcam;
        for (int i = 0; i < w.pellets; i++)
        {
            float sp = w.spread;
            var d = new Vector3(camD.x + (Random.value - .5f) * sp * 2, camD.y + (Random.value - .5f) * sp * 2, camD.z + (Random.value - .5f) * sp * 2).normalized;
            var r = CastRay(o, d, 110, true);
            // online players along the shot (closer than whatever else it hit)
            if (Multiplayer.Online && Multiplayer.Instance && Multiplayer.Instance.RayPeer(o, d, r.t, out float pt, out string pid, out var php))
            {
                FX.Tracer(muzzle, php); Gore.Shot(php, d, false, .8f);
                Multiplayer.Instance.ReportHit(pid, w.dmg * .6f, "gun");
                continue;
            }
            var hp = o + d * r.t;
            FX.Tracer(muzzle, hp);
            if (r.kind == "ped")
            {
                Peds.Instance.Hurt(r.ped, w.dmg * (r.head ? 3 : 1), px, pz, "gun", true);
                Gore.Shot(hp, d, r.head);
            }
            else if (r.kind == "car")
            {
                Vehicles.Instance.DamageCar(r.car, w.dmg * .45f, "shot");
                if (r.car.mode == "cop") GameState.AddCrime(1); else if (r.car.occ != null && r.car.occ != "player" && !r.car.suspect) GameState.AddCrime(.8f);
                for (int k = 0; k < 3; k++) FX.Emit(hp.x, hp.y, hp.z, (Random.value - .5f) * 4, Random.value * 3, (Random.value - .5f) * 4, .3f, .15f, .05f, FX.SPK, FX.FIRE2, 9, 1);
            }
            else if (r.kind == "world")
                for (int k = 0; k < 2; k++) FX.Emit(hp.x, hp.y, hp.z, (Random.value - .5f) * 3, Random.value * 2, (Random.value - .5f) * 3, .5f, .3f, .9f, FX.DUST, FX.DUST, 2, .6f);
        }
        FX.Emit(muzzle.x, muzzle.y, muzzle.z, 0, 0, 0, .07f, .6f, .3f, new Color(1, .9f, .5f), new Color(1, .5f, .1f), 0, 1);
        GunSound(px, py, pz);
        if (GameState.wanted == 0 && Peds.Instance)
            foreach (var p in Peds.Instance.peds) if (p.active && !p.dead && (p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz) < 900) Peds.Instance.Flee(p, px, pz, 8);
    }

    // ---- punch: the nearest person within 2.1 m and about 57 degrees of where you face
    void Punch()
    {
        if (fireT > 0) return;
        fireT = GameState.WEAP["fists"].rate; punchT = .35f;
        if (!Peds.Instance) return;
        float px = PX, pz = PZ, h = PH, bd = 2.1f; Peds.Ped best = null;
        foreach (var p in Peds.Instance.peds)
        {
            if (!p.active || p.dead) continue;
            float dx = p.x - px, dz = p.z - pz, d = Mathf.Sqrt(dx * dx + dz * dz); if (d > bd) continue;
            if (Mathf.Abs(TrafficAI.Wrap(Mathf.Atan2(dx, dz) - h)) < 1) { best = p; bd = d; }
        }
        if (best != null) Peds.Instance.Hurt(best, GameState.WEAP["fists"].dmg, px, pz, "punch", true);
    }

    // gunshot audio arrives with the sound batch; kept as one hook so every shooter calls the same place
    public static void GunSound(float x, float y, float z) { }

    // ---- policeLineOfSight: nothing solid between an officer's eyes and the player's chest
    public bool PoliceLineOfSight(float x, float y, float z)
    {
        float dx = PX - x, dz = PZ - z, dy = PY + 1.2f - y, d = Mathf.Sqrt(dx * dx + dz * dz);
        for (float t = 1.5f; t < d - .8f; t += 1.5f)
        {
            float f = t / d, qx = x + dx * f, qz = z + dz * f, qy = y + dy * f, gh = H(qx, qz);
            if (qy < gh + .1f) return false;
            foreach (var b in WorldColliders.Query(qx, qz, .2f)) if (qx > b.x0 && qx < b.x1 && qz > b.z0 && qz < b.z1 && qy < gh + b.h) return false;
        }
        return true;
    }

    // ---- wanted decay
    void WantedDecay(float dt)
    {
        if (GameState.wanted <= 0 || !GameState.alive) return;
        float px = PX, pz = PZ; bool seen = false;
        if (Vehicles.Instance)
            foreach (var c in Vehicles.Instance.cars)
                if (c.mode == "cop" && !c.dead && Mathf.Sqrt((c.sim.x - px) * (c.sim.x - px) + (c.sim.z - pz) * (c.sim.z - pz)) < 70 && PoliceLineOfSight(c.sim.x, c.sim.y + 1.4f, c.sim.z)) { seen = true; break; }
        if (!seen && Peds.Instance)
            foreach (var p in Peds.Instance.peds)
                if (p.active && p.cop && !p.dead && Mathf.Sqrt((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz)) < 60 && PoliceLineOfSight(p.x, p.y + 1.6f, p.z)) { seen = true; break; }
        if (seen || !GameState.lastSeen.HasValue) GameState.lastSeen = new Vector2(px, pz);
        if (seen) { GameState.sightT = 0; GameState.evadeOut = false; }
        else
        {
            // POLICE_CHASE_V2: hiding outside the search zone round your last sighting shakes them 2.2x faster
            bool outZ = Vector2.Distance(new Vector2(px, pz), GameState.lastSeen.Value) > PoliceChase.Zone(GameState.wanted);
            if (outZ && !GameState.evadeOut && GameState.sightT > 2.5f) GameState.Toast("Out of the search zone. Stay hidden!", 1600);
            GameState.evadeOut = outZ;
            float was = GameState.sightT; GameState.sightT += dt * (outZ ? 2.2f : 1);
            if (was < 2.5f && GameState.sightT >= 2.5f) GameState.Toast("The cops lost sight of you. Get out of the red search zone!", 2600);
        }
        GameState.evadeNeed = 14;
        if (GameState.sightT > 14)
        {
            GameState.sightT = 8;
            float cr = GameState.crime;
            GameState.crime = Mathf.Max(0, cr - (cr >= 22 ? 8 : cr >= 14 ? 6 : 4));
            int w = GameState.StarsFor(GameState.crime);
            if (w < GameState.wanted) { GameState.wanted = w; if (w == 0) GameState.lastSeen = null; GameState.Toast(w > 0 ? "Wanted level dropped: " + new string('★', w) : "You lost the cops!"); }
        }
    }

    // ---- playerDied / bustPlayer / respawn
    void Died()
    {
        if (respawnT >= 0) return;
        GameState.alive = false; GameState.banner = "WASTED"; GameState.bannerColor = new Color(1, .23f, .31f);
        if (player) { var pp = player; Gore.Pool(() => new Vector3(-pp.position.x, pp.position.y - 1f, pp.position.z), 1.1f); }
        if (InCar) Vehicles.Instance.Exit(true);
        int fee = Mathf.Min(GameState.cash, Mathf.RoundToInt(GameState.cash * .1f + 50));
        GameState.cash -= fee;
        Schedule(HOSP, "Hospital bill: $" + fee);
    }

    public void Bust()
    {
        if (GameState.busted || !GameState.alive) return;
        GameState.busted = true; GameState.alive = false; GameState.banner = "BUSTED"; GameState.bannerColor = new Color(.35f, .63f, 1);
        if (InCar) Vehicles.Instance.Exit(false);
        int fee = Mathf.Min(GameState.cash, Mathf.RoundToInt(GameState.cash * .15f));
        GameState.cash -= fee;
        foreach (var k in new[] { "pistol", "smg", "shot", "rifle" }) GameState.ammo[k] = GameState.ammo[k] / 2;
        Schedule(PD, "Fined $" + fee + " · half your ammo confiscated");
    }

    void Schedule(Vector2 spot, string msg) { respawnT = 0; respawnAt = spot; respawnMsg = msg; }

    // 3 s of WASTED / BUSTED, fade to black over 0.5 s, move to the hospital / station, fade back in over 0.6 s
    void Respawning(float dt)
    {
        if (respawnT < 0) { if (GameState.fade > 0) GameState.fade = Mathf.Max(0, GameState.fade - Time.deltaTime / .6f); return; }
        float before = respawnT; respawnT += Time.deltaTime;
        if (respawnT > 3) GameState.fade = Mathf.Min(1, (respawnT - 3) / .5f);
        if (before < 3.7f && respawnT >= 3.7f)
        {
            if (InCar) Vehicles.Instance.Exit(false);
            if (Interiors.Instance) Interiors.Instance.LeaveNow();
            if (Missions.Instance) Missions.Instance.Fail(GameState.busted ? "busted" : "wasted");
            float x = respawnAt.x, z = respawnAt.y;
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(-x, H(x, z) + 1.05f, z);
            player.rotation = Quaternion.Euler(0, 180, 0);
            if (cc) cc.enabled = true;
            GameState.hp = 100; GameState.alive = true; GameState.ClearWanted(); GameState.busted = false; GameState.banner = null;
            if (follow) follow.Walk(180);
            if (Peds.Instance) Peds.Instance.StandDown();
            GameState.Toast(respawnMsg, 4000);
            respawnT = -1;
        }
    }

    // test hook (browser DEVAPI.weapons): SendMessage("Vehicles", "DevWeapons") gives every gun with 999 rounds
    public void DevWeapons()
    {
        foreach (var k in new[] { "pistol", "smg", "shot", "rifle" }) { GameState.owned.Add(k); GameState.ammo[k] = Mathf.Max(GameState.ammo[k], 999); }
    }
    public void DevClock(float hour) { GameState.clock = Mathf.Repeat(hour, 24f); }   // test hook: jump to an hour
    public void DevWanted(int stars) { GameState.AddCrime(Mathf.Max(.1f, new[] { 0, 1, 4, 8, 14, 22, 30 }[Mathf.Clamp(stars, 0, 6)] - GameState.crime)); }
    // test hooks for screenshots: outfit "hat,glasses,hairHex", cash, and a vehicle spawned in front and entered
    public void DevOutfit(string s)
    {
        var a = s.Split(','); GameState.hat = int.Parse(a[0]); if (a.Length > 1) GameState.glasses = int.Parse(a[1]);
        if (a.Length > 2) GameState.hair = System.Convert.ToInt32(a[2], 16); GameState.ClothesChanged?.Invoke();
    }
    public void DevCash(int n) { GameState.cash += n; }
    // test hook: SendMessage("Vehicles", "DevTalk", "gang") makes the dialogue bridge speak one line of that kind
    public void DevTalk(string kind) { Talk.Bark(kind, "dev", null); }
    public void DevRide(string tk)
    {
        var V = Vehicles.Instance; if (V == null || !player) return;
        float h = PH, x = PX + Mathf.Sin(h) * 3, z = PZ + Mathf.Cos(h) * 3;
        var c = V.Spawn(tk, 0xc8102e, x, 0, z, h, "parked"); if (c != null) V.Enter(c);
    }
    // test hook: SendMessage("Vehicles", "DevTp", "x,z,headingDeg") in game coordinates
    public void DevTp(string s)
    {
        var a = s.Split(',');
        if (a.Length < 2 || !player || WorldLoader.Instance == null) return;
        float x = float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), z = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture);
        float h = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0;
        var cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        player.position = new Vector3(-x, WorldLoader.Instance.GroundHeight(-x, z) + 1.05f, z);
        player.rotation = Quaternion.Euler(0, -h, 0);
        if (cc) cc.enabled = true;
    }
}
