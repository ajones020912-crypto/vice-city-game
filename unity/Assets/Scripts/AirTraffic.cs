using UnityEngine;

// Scheduled airline traffic at the international airport: every couple of minutes while you're nearby, an AI
// airliner either departs from the main north-south runway (rolls, rotates, climbs out and flies off) or arrives
// (a stabilised 3-degree approach from the south, flare, touchdown, braking). Flown by the same flight model as the
// player's aircraft (CarSim.AirStep) through its autopilot inputs. Game coordinates.
public class AirTraffic : MonoBehaviour
{
    const float RX = 335, RZ0 = 520, RZ1 = 1280;          // main runway centreline (x) and ends (z), heading north
    static readonly string[] Liners = { "a321neo", "b737", "a330", "b747" };
    float timer = 40; bool nextDeparture = true;
    int active;

    void Update()
    {
        var V = Vehicles.Instance; if (V == null || !V.Ready) return;
        timer -= Time.deltaTime;
        float px = V.player ? -V.player.position.x : 0, pz = V.player ? V.player.position.z : 0;
        if (V.PlayerCar != null) { px = V.PlayerCar.sim.x; pz = V.PlayerCar.sim.z; }
        bool near = (px - 800) * (px - 800) + (pz - 900) * (pz - 900) < 3200 * 3200;
        if (timer > 0 || !near || active >= 2) return;
        timer = Random.Range(90f, 170f);
        string tk = Liners[Random.Range(0, Liners.Length)];
        if (nextDeparture)
        {
            // keep the runway start clear of the player
            if (Mathf.Abs(px - RX) < 40 && pz > RZ0 - 80 && pz < RZ0 + 200) return;
            var c = V.Spawn(tk, 0xffffff, RX, 0, RZ0, 0, "air");
            if (c == null) return;
            Setup(c); c.driver = Depart; GameState.Toast("Departure rolling on the north-south runway", 2200);
        }
        else
        {
            float z = RZ0 - 3400, alt = 3400 * .0524f + 6;
            var c = V.Spawn(tk, 0xffffff, RX, (CarSim.Surface != null ? CarSim.Surface(RX, z) : 0) + alt, z, 0, "air");
            if (c == null) return;
            Setup(c); var s = c.sim; s.airborne = true; s.airspeed = s.t.fly.vs * 1.35f; s.gear = 1; s.flaps = true; s.gam = -.05f; s.ap = -.02f;
            c.driver = Arrive;
        }
        nextDeparture = !nextDeparture;
    }

    void Setup(CarController c) { c.keep = true; c.occ = "pilot"; c.sim.aiPilot = true; active++; }
    void Done(CarController c) { active--; c.driver = null; c.keep = false; Vehicles.Instance.Remove(c); }

    float Alt(CarSim s) => s.y - ((CarSim.Surface != null ? CarSim.Surface(s.x, s.z) : 0) + .88f);
    float SteerTo(CarSim s, float tx, float tz) { float des = Mathf.Atan2(tx - s.x, tz - s.z), err = TrafficAI.Wrap(des - s.h); return Mathf.Clamp(err * 3f, -1, 1); }
    float PitchFor(CarSim s, float gamma) => Mathf.Clamp((gamma - s.ap) * 6f, -1, 1);

    void Depart(CarController c, float dt)
    {
        var s = c.sim; if (c.dead || s.crashed) { Done(c); return; }
        s.aiThrottle = 1; s.aiBrake = false; s.aiSteer = SteerTo(s, RX, s.z + 600);
        if (!s.airborne) s.aiPitch = s.airspeed > s.t.fly.vr ? 1 : 0;
        else { float alt = Alt(s); s.aiPitch = PitchFor(s, alt < 450 ? .13f : 0); }
        if (s.z > RZ1 + 4500 || Alt(s) > 900) Done(c);
    }

    void Arrive(CarController c, float dt)
    {
        var s = c.sim; if (c.dead || s.crashed) { Done(c); return; }
        float touch = RZ0 + 60;
        if (s.airborne)
        {
            float d = Mathf.Max(0, touch - s.z), want = d * .0524f, alt = Alt(s);
            float gamma = Mathf.Clamp(-.0524f + (want - alt) * .012f, -.12f, .05f);
            s.aiPitch = alt < 12 ? 0 : PitchFor(s, gamma);      // the flight model flares the last 12 m
            s.aiThrottle = alt < 12 ? 0 : Mathf.Clamp(.38f + (s.t.fly.vs * 1.3f - s.airspeed) * .06f, .1f, .9f);
            s.aiSteer = SteerTo(s, RX, s.z + 900);
        }
        else
        {
            s.aiThrottle = 0; s.aiBrake = true; s.aiPitch = 0; s.aiSteer = SteerTo(s, RX, s.z + 300);
            if (s.airspeed < 3) Done(c);
        }
    }
}
