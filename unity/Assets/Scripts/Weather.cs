using System.Collections.Generic;
using UnityEngine;

// Weather: clear, cloudy, rain, thunderstorm and morning fog, changing every few minutes with long blends.
// It drives globals the shaders read (_VCWet: wet streets and puddles in ViceCity/Real; _VCOvercast / _VCFlash: the
// sky; _VCRain: the rain streaks), scales sunlight and ambient through Realism (Cloud), pulls the fog in, makes the
// roads slippery (CarSim.GripMul), and plays synthesized rain and thunder. Test hook: SendMessage("Weather","Set","rain").
public class Weather : MonoBehaviour
{
    public static Weather Instance;
    public static float Cloud, Rain, Fog, Wet;           // 0..1, current blended values
    public string Current { get; private set; } = "clear";
    public float NextChange => timer;   // seconds until the weather changes (phone Weather app)

    struct Kind { public string name; public float cloud, rain, fog, storm; public string msg; }
    static readonly Kind[] Kinds =
    {
        new Kind { name = "clear", msg = "The skies are clearing up" },
        new Kind { name = "cloudy", cloud = .65f, msg = "Clouds rolling in" },
        new Kind { name = "rain", cloud = .9f, rain = .65f, fog = .25f, msg = "Rain is moving in" },
        new Kind { name = "storm", cloud = 1f, rain = 1f, fog = .4f, storm = 1, msg = "Thunderstorm warning" },
        new Kind { name = "fog", cloud = .55f, fog = 1f, msg = "Fog is rolling in off the water" },
    };
    Kind target = Kinds[0];
    float storm, timer, flash, flashT = 8, fogEnd0 = -1, fogStart0;
    readonly Queue<float> thunder = new Queue<float>();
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
    }

    // test / debug: SendMessage("Weather", "Set", "storm")
    public void Set(string name) { foreach (var k in Kinds) if (k.name == name) { target = k; Current = k.name; timer = 600; } }

    void Pick()
    {
        float h = GameState.clock; bool morning = h > 4.5f && h < 9.5f;
        float r = Random.value;
        var k = r < .42f ? Kinds[0] : r < .62f ? Kinds[1] : r < .8f ? Kinds[2] : r < .9f ? Kinds[3] : (morning ? Kinds[4] : Kinds[1]);
        if (k.name == target.name) return;
        target = k; Current = k.name;
        GameState.Toast(k.msg);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        timer -= dt; if (timer <= 0) { timer = Random.Range(240f, 540f); Pick(); }
        // blend toward the target over ~40 s; streets dry out slower than they get wet
        float b = 1 - Mathf.Exp(-dt / 14f);
        Cloud += (target.cloud - Cloud) * b; Rain += (target.rain - Rain) * b; Fog += (target.fog - Fog) * b; storm += (target.storm - storm) * b;
        Wet = Rain > Wet ? Wet + (Rain - Wet) * (1 - Mathf.Exp(-dt / 10f)) : Wet - Mathf.Min(Wet, dt / 150f);
        bool indoors = (Interiors.Instance != null && Interiors.Instance.InsideDoor != null) || Terminal.Inside;
        float rainShown = indoors ? 0 : Rain;

        // lightning in storms: a double flash, thunder a little later (farther strikes rumble later)
        flashT -= dt;
        if (storm > .6f && flashT <= 0)
        {
            flashT = Random.Range(6f, 18f); flash = 1;
            thunder.Enqueue(Time.time + Random.Range(.4f, 3.2f));
        }
        if (thunder.Count > 0 && Time.time >= thunder.Peek()) { thunder.Dequeue(); thunderSrc.pitch = Random.Range(.8f, 1.15f); thunderSrc.PlayOneShot(thunderClip, indoors ? .2f : .5f); }
        float fl = flash * (Time.time % .5f < .25f ? 1 : .55f);
        flash = Mathf.Max(0, flash - dt * 4.5f);

        Shader.SetGlobalFloat("_VCWet", Wet);
        Shader.SetGlobalFloat("_VCOvercast", Cloud);
        Shader.SetGlobalFloat("_VCFlash", fl * storm);
        Shader.SetGlobalFloat("_VCRain", rainShown);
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
            Shader.SetGlobalVector("_VCWind", new Vector4(3 + 4 * storm, 0, 1.5f, 0));
            Graphics.DrawMesh(rainMesh, Matrix4x4.identity, rainMat, 0, null, 0, null, false, false);
        }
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
