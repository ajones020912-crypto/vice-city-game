using System.Collections.Generic;
using UnityEngine;

// Weather: clear, cloudy, rain, thunderstorm and morning fog, changing every few minutes with long blends.
// WEATHER_V2 (same as js/weather.js in the browser game): weather moves like a front (each kind picks what tends to
// follow it), clouds build before the rain starts, storms bring gusty wind and visible lightning bolts whose thunder
// arrives later the farther away they strike, and every sunrise / sunset gets its own palette and strength
// (_VCDuskA / _VCDuskB / _VCCloudLit / _VCGlowK / _VCCirrus), most vivid right after rain. The clock slows a little
// while the sun is near the horizon (ClockRate).
// It drives globals the shaders read (_VCWet: wet streets and puddles in ViceCity/Real; _VCOvercast / _VCFlash: the
// sky; _VCRain: the rain streaks), scales sunlight and ambient through Realism (Cloud), pulls the fog in, makes the
// roads slippery (CarSim.GripMul), and plays synthesized rain and thunder. Test hook: SendMessage("Weather","Set","rain").
public class Weather : MonoBehaviour
{
    public static Weather Instance;
    public static float Cloud, Rain, Fog, Wet;           // 0..1, current blended values
    public static float Storm, WindSpeed = 2, SinceRain = 1e9f; public static Vector3 Wind = new Vector3(2, 0, 1);
    public static int Day;                               // counts midnights, picks each day's sunset
    public static string SunsetName = "golden";
    public string Current { get; private set; } = "clear";
    public float NextChange => timer;   // seconds until the weather changes (phone Weather app)

    struct Kind { public string name; public float cloud, rain, fog, storm; public string msg; public string[] next; public float[] odds; }
    static readonly Kind[] Kinds =
    {
        new Kind { name = "clear", cloud = .08f, msg = "The skies are clearing up", next = new[] { "clear", "cloudy", "rain", "fog" }, odds = new[] { .38f, .47f, .07f, .08f } },
        new Kind { name = "cloudy", cloud = .65f, msg = "Clouds rolling in", next = new[] { "clear", "cloudy", "rain", "storm" }, odds = new[] { .3f, .15f, .4f, .15f } },
        new Kind { name = "rain", cloud = .9f, rain = .65f, fog = .25f, msg = "Rain is moving in", next = new[] { "cloudy", "rain", "storm", "clear" }, odds = new[] { .35f, .2f, .3f, .15f } },
        new Kind { name = "storm", cloud = 1f, rain = 1f, fog = .4f, storm = 1, msg = "Thunderstorm warning", next = new[] { "rain", "cloudy", "storm" }, odds = new[] { .55f, .35f, .1f } },
        new Kind { name = "fog", cloud = .55f, fog = 1f, msg = "Fog is rolling in off the water", next = new[] { "clear", "cloudy" }, odds = new[] { .6f, .4f } },
    };
    Kind target = Kinds[0];
    float storm, timer, flash, flashT = 8, fogEnd0 = -1, fogStart0, gustT, lastClock = -1, boltLife;
    readonly Queue<Vector2> thunder = new Queue<Vector2>();   // (time, volume)
    Mesh boltMesh; Material boltMat;
    readonly List<Vector3> bv = new List<Vector3>(); readonly List<int> bi = new List<int>();

    // sunset palettes: A = hot band at the horizon by the sun, B = colour higher up / afterglow, L = lit cloud undersides
    struct Palette { public string name; public Color A, B, L; }
    static readonly Palette[] Palettes =
    {
        new Palette { name = "golden", A = new Color(1, .6f, .22f), B = new Color(.95f, .55f, .42f), L = new Color(1, .7f, .42f) },
        new Palette { name = "fiery", A = new Color(1, .34f, .1f), B = new Color(.9f, .3f, .38f), L = new Color(1, .45f, .25f) },
        new Palette { name = "pink", A = new Color(1, .48f, .3f), B = new Color(.92f, .42f, .68f), L = new Color(1, .55f, .6f) },
        new Palette { name = "violet", A = new Color(1, .42f, .26f), B = new Color(.6f, .36f, .9f), L = new Color(.95f, .5f, .62f) },
        new Palette { name = "peach", A = new Color(1, .66f, .42f), B = new Color(.85f, .62f, .62f), L = new Color(1, .75f, .6f) },
        new Palette { name = "blood orange", A = new Color(.95f, .25f, .08f), B = new Color(.7f, .22f, .34f), L = new Color(.95f, .38f, .22f) },
    };
    static float Hash(int n) { unchecked { uint h = (uint)n ^ 0x9e3779b9u; h *= 0x85ebca6bu; h ^= h >> 13; h *= 0xc2b2ae35u; h ^= h >> 16; return h / 4294967296f; } }
    public static Color DuskA = Palettes[0].A, DuskB = Palettes[0].B, CloudLit = Palettes[0].L;
    public static float GlowK = 1;   // the day's sunset strength (with the after-rain boost)
    // slows the clock while the sun is near the horizon so sunrises and sunsets last longer (GameState.Tick)
    public static float ClockRate { get { float h = GameState.clock; float e = Mathf.Sin((h - 6f) / 12f * Mathf.PI) * .9f; float w = h >= 12 ? .22f : .13f; return 1 - (h >= 12 ? .7f : .45f) * Mathf.Exp(-(e / w) * (e / w)); } }
    Mesh rainMesh; Material rainMat;
    AudioSource rainSrc, thunderSrc; AudioClip thunderClip;

    void Awake()
    {
        Instance = this;
        timer = Random.Range(150f, 300f);           // a calm start
        rainMat = new Material(Shader.Find("ViceCity/Rain") ?? Shader.Find("Standard"));
        rainMesh = BuildRainMesh(3500);
        rainSrc = gameObject.AddComponent<AudioSource>(); rainSrc.clip = Noise("rain", 2.5f, .55f, false); rainSrc.loop = true; rainSrc.volume = 0; rainSrc.spatialBlend = 0; rainSrc.Play();
        thunderSrc = gameObject.AddComponent<AudioSource>(); thunderSrc.spatialBlend = 0;
        thunderClip = Noise("thunder", 4.5f, .02f, true);
        boltMat = new Material(Shader.Find("ViceCity/Bolt") ?? Shader.Find("Sprites/Default"));
        boltMat.SetColor("_Color", new Color(3f, 3.1f, 3.6f, 1));
        boltMesh = new Mesh { name = "Lightning" }; boltMesh.MarkDynamic();
    }

    // a jagged, branching ribbon from the cloud base to the ground, facing the camera, far out over the city
    void BuildBolt(Vector3 cam, float dist)
    {
        bv.Clear(); bi.Clear();
        float ang = Random.value * Mathf.PI * 2;
        var b = new Vector3(cam.x + Mathf.Sin(ang) * dist, 0, cam.z + Mathf.Cos(ang) * dist);
        var view = new Vector3(b.x - cam.x, 0, b.z - cam.z).normalized; var right = new Vector3(view.z, 0, -view.x);
        float top = Mathf.Min(420, 180 + dist * .35f);
        Strand(new Vector3(b.x, cam.y + top, b.z), top + 20, 1.1f + dist * .0022f, 0, right, cam.y);
        boltMesh.Clear(); boltMesh.SetVertices(bv); boltMesh.SetTriangles(bi, 0);
        boltMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
    }
    void Strand(Vector3 p, float len, float w, int depth, Vector3 right, float groundY)
    {
        int steps = depth > 0 ? 7 : 16; float dy = len / steps;
        for (int i = 0; i < steps && bv.Count < 580; i++)
        {
            var n = new Vector3(p.x + (Random.value - .5f) * dy * .9f, p.y - dy * (.7f + Random.value * .6f), p.z + (Random.value - .5f) * dy * .4f);
            float ww = w * (1 - i / (float)steps * .6f); int a = bv.Count;
            bv.Add(p - right * ww); bv.Add(p + right * ww); bv.Add(n + right * ww); bv.Add(n - right * ww);
            bi.Add(a); bi.Add(a + 1); bi.Add(a + 2); bi.Add(a); bi.Add(a + 2); bi.Add(a + 3);
            if (depth == 0 && i > 2 && i < 12 && Random.value < .28f) Strand(n, len * (.25f + Random.value * .2f), w * .5f, 1, right, groundY);
            p = n; if (p.y < groundY - 30) break;
        }
    }

    // test / debug: SendMessage("Weather", "Set", "storm")
    public void Set(string name) { foreach (var k in Kinds) if (k.name == name) { target = k; Current = k.name; timer = 600; } }

    void Pick()
    {
        float h = GameState.clock; bool morning = h > 4.5f && h < 9.5f;
        float r = Random.value; string to = "clear";
        for (int i = 0; i < target.next.Length; i++) { r -= target.odds[i]; if (r <= 0) { to = target.next[i]; break; } }
        if (to == "fog" && !morning) to = "cloudy";
        var k = Kinds[0]; foreach (var kk in Kinds) if (kk.name == to) k = kk;
        if (k.name == target.name) return;
        target = k; Current = k.name;
        GameState.Toast(k.msg);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        timer -= dt; if (timer <= 0) { timer = Random.Range(180f, 420f); Pick(); }
        // clouds lead and the rain only starts once the sky is mostly covered; clearing is a bit faster than building.
        // Streets dry out slower than they get wet.
        Cloud += (target.cloud - Cloud) * (1 - Mathf.Exp(-dt / (target.cloud > Cloud ? 16f : 22f)));
        float rainT = target.rain * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .85f, Cloud));
        Rain += (rainT - Rain) * (1 - Mathf.Exp(-dt / (rainT > Rain ? 9f : 6f)));
        Fog += (target.fog - Fog) * (1 - Mathf.Exp(-dt / 14f));
        storm += (target.storm * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.8f, .95f, Cloud)) - storm) * (1 - Mathf.Exp(-dt / 10f));
        Storm = storm;
        SinceRain = Rain > .08f ? 0 : SinceRain + dt;
        if (lastClock >= 0 && GameState.clock < lastClock - 12) Day++;
        lastClock = GameState.clock;
        // gusty wind: slowly turning, stronger and gustier in storms
        gustT += dt;
        float gust = .65f + .35f * Mathf.Sin(gustT * .7f) * Mathf.Sin(gustT * 1.9f + 1.3f) + .25f * storm * Mathf.Max(0, Mathf.Sin(gustT * .43f));
        WindSpeed = (1.5f + Cloud * 1.5f + storm * 6) * gust;
        float wa = .6f + Mathf.Sin(Time.time * .013f) * .8f;
        Wind = new Vector3(Mathf.Cos(wa), 0, Mathf.Sin(wa)) * WindSpeed;
        UpdateSunset();
        Wet = Rain > Wet ? Wet + (Rain - Wet) * (1 - Mathf.Exp(-dt / 10f)) : Wet - Mathf.Min(Wet, dt / 150f);
        bool indoors = (Interiors.Instance != null && Interiors.Instance.InsideDoor != null) || Terminal.Inside;
        float rainShown = indoors ? 0 : Rain;

        // lightning in storms: a double flash, thunder a little later (farther strikes rumble later)
        flashT -= dt;
        if (storm > .55f && flashT <= 0)
        {
            flashT = 3.5f + Random.value * 9 * (1.3f - storm);
            float dist = Random.Range(220f, 1120f);
            flash = Mathf.Max(.3f, 1 - dist / 1600);
            var cm = Camera.main;
            if (cm && !indoors) { BuildBolt(cm.transform.position, dist); boltLife = .32f; }
            // sound travels ~343 m/s: far strikes rumble later and quieter
            thunder.Enqueue(new Vector2(Time.time + dist / 343f, Mathf.Max(.25f, 1 - dist / 1300)));
        }
        if (thunder.Count > 0 && Time.time >= thunder.Peek().x) { var th = thunder.Dequeue(); thunderSrc.pitch = Random.Range(.8f, 1.15f); thunderSrc.PlayOneShot(thunderClip, (indoors ? .2f : .55f) * th.y); }
        if (boltLife > 0)
        {
            boltLife -= dt;
            float a = (Random.value < .25f ? .25f : 1) * Mathf.Clamp01(boltLife / .12f);
            boltMat.SetColor("_Color", new Color(3f, 3.1f, 3.6f, a));
            if (boltLife > 0) Graphics.DrawMesh(boltMesh, Matrix4x4.identity, boltMat, 0, null, 0, null, false, false);
        }
        float fl = flash * (Time.time % .5f < .25f ? 1 : .55f);
        flash = Mathf.Max(0, flash - dt * 4.5f);

        Shader.SetGlobalFloat("_VCWet", Wet);
        Shader.SetGlobalFloat("_VCOvercast", Cloud);
        Shader.SetGlobalFloat("_VCFlash", fl * storm);
        Shader.SetGlobalFloat("_VCRain", rainShown);
        Shader.SetGlobalVector("_VCWind", new Vector4(Wind.x, 0, Wind.z, 0));   // rain slant and the sky's cloud drift
        CarSim.GripMul = 1 - .18f * Wet;

        // fog: pull the far fog distance in
        if (fogEnd0 < 0 && RenderSettings.fogEndDistance > 1) { fogEnd0 = RenderSettings.fogEndDistance; fogStart0 = RenderSettings.fogStartDistance; }
        if (fogEnd0 > 0)
        {
            float k = Mathf.Lerp(1, .09f, Fog) * Mathf.Lerp(1, .7f, Rain);
            RenderSettings.fogEndDistance = Mathf.Max(90, fogEnd0 * k);
            RenderSettings.fogStartDistance = Mathf.Min(fogStart0, RenderSettings.fogEndDistance * .05f);
        }
        rainSrc.volume = Mathf.Lerp(rainSrc.volume, rainShown * (Vehicles.Instance && Vehicles.Instance.PlayerCar ? .12f : .2f), dt * 2);
        if (fl > 0 && RenderSettings.sun) RenderSettings.sun.intensity += fl * storm * 2.5f;   // Realism resets it every frame

        var cam = Camera.main;
        if (cam && rainShown > .01f)
        {
            Shader.SetGlobalVector("_VCRainBox", new Vector4(36, 22, 36, 0));
            Graphics.DrawMesh(rainMesh, Matrix4x4.identity, rainMat, 0, null, 0, null, false, false);
            Splashes(cam, rainShown, dt);
        }
    }

    // drops bouncing off the ground (and roofs) around the camera
    static readonly Color SPLASH = new Color(.85f, .88f, .94f), SPLASH2 = new Color(.81f, .84f, .9f);
    float splashDue;
    void Splashes(Camera cam, float rain, float dt)
    {
        splashDue += Mathf.Min(dt, .05f) * 120 * rain;
        while (splashDue >= 1)
        {
            splashDue -= 1;
            float ang = Random.value * Mathf.PI * 2, r = 2 + Mathf.Sqrt(Random.value) * 16;
            var from = cam.transform.position + new Vector3(Mathf.Sin(ang) * r, 8, Mathf.Cos(ang) * r);
            if (!Physics.Raycast(from, Vector3.down, out var hit, 40, ~0, QueryTriggerInteraction.Ignore)) continue;
            for (int i = 0; i < 2; i++)
                FX.Emit(-hit.point.x, hit.point.y + .05f, hit.point.z, Random.value - .5f, .7f + Random.value * .8f, Random.value - .5f, .22f, .05f, .03f, SPLASH, SPLASH2, 8, .65f);
        }
    }

    // the day's sunrise / sunset: palette and strength picked per half day, most vivid right after rain
    void UpdateSunset()
    {
        bool evening = GameState.clock >= 12; int key = Day * 2 + (evening ? 1 : 0);
        var P = Palettes[Mathf.Min(Palettes.Length - 1, (int)(Hash(key * 7 + 3) * Palettes.Length))];
        float k = .65f + .7f * Hash(key * 13 + 5);
        if (SinceRain < 160 && Cloud < .7f) k *= 1.4f;
        SunsetName = P.name; GlowK = k;
        // phase: the afterglow (sun just below the horizon) shifts the band toward the second colour
        float e = Mathf.Sin((GameState.clock - 6f) / 12f * Mathf.PI) * .9f;
        float after = Mathf.Clamp01(Mathf.InverseLerp(.02f, -.03f, e)) * Mathf.Clamp01(Mathf.InverseLerp(-.2f, -.08f, e));
        DuskA = Color.Lerp(P.A, P.B, after * .55f); DuskB = P.B; CloudLit = P.L;
        Shader.SetGlobalColor("_VCDuskA", DuskA); Shader.SetGlobalColor("_VCDuskB", DuskB); Shader.SetGlobalColor("_VCCloudLit", CloudLit);
        Shader.SetGlobalFloat("_VCGlowK", k);
        Shader.SetGlobalFloat("_VCCirrus", .08f + .42f * Hash(key * 29 + 11));
        Shader.SetGlobalFloat("_VCStorm", storm);
    }

    // quads with a random seed per streak (uv1: position in the box 0..1 and a 0..1 "share" that _VCRain thresholds)
    static Mesh BuildRainMesh(int n)
    {
        var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var seed = new List<Vector4>(n * 4); var t = new int[n * 6];
        var rnd = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            var s = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
            for (int k = 0; k < 4; k++) { uv[i * 4 + k] = new Vector2(k == 1 || k == 2 ? 1 : 0, k >= 2 ? 1 : 0); seed.Add(s); }
            int b = i * 4; t[i * 6] = b; t[i * 6 + 1] = b + 2; t[i * 6 + 2] = b + 1; t[i * 6 + 3] = b; t[i * 6 + 4] = b + 3; t[i * 6 + 5] = b + 2;
        }
        var m = new Mesh { name = "Rain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = v; m.uv = uv; m.SetUVs(1, seed); m.triangles = t;
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        return m;
    }

    // synthesized sounds: rain = steady filtered noise; thunder = a crack into a long low rumble
    static AudioClip Noise(string name, float seconds, float bright, bool rumble)
    {
        int rate = 22050, n = (int)(rate * seconds);
        var d = new float[n]; var rnd = new System.Random(name.GetHashCode());
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)rnd.NextDouble() * 2 - 1, tt = i / (float)rate;
            lp += (w - lp) * bright; lp2 += (lp - lp2) * (rumble ? .05f : .5f);
            float x;
            if (!rumble) x = (lp - lp2 * .6f) * 1.6f + (rnd.NextDouble() < .002 ? w * .5f : 0);        // hiss with patter
            else
            {
                float env = (tt < .08f ? tt / .08f : Mathf.Exp(-(tt - .08f) * 1.1f)) * (1 + .5f * Mathf.Sin(tt * 7.3f) * Mathf.Sin(tt * 2.1f));
                x = lp2 * 9f * env + (tt < .25f ? w * .35f * (1 - tt / .25f) : 0);
            }
            d[i] = Mathf.Clamp(x, -1, 1);
        }
        if (!rumble) { int f = rate / 10; for (int i = 0; i < f; i++) { float a = i / (float)f; d[i] = d[i] * a + d[n - f + i] * (1 - a); } }   // seamless loop
        var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
    }
}
