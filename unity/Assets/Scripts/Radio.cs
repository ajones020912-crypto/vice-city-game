using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

// Car radio. In the browser build the dial starts with real internet radio from SomaFM (listener-supported stations
// that license their own music; the browser's <audio> element plays the stream through RadioBridge.jslib), then six
// original stations. In the browser build those are the same full song rotations as the browser game (js/radio-songs.js,
// composed in code, played by the page with a now-playing card); in the editor a loop is composed and synthesized here.
// Hand-picked country streams (Kickin' Country, Outlaw Country, Country Gold, bluegrass...) follow SomaFM on the dial.
// Q changes station while you drive or steer a boat; a live station that can't be reached is skipped. Silent on foot.
public class Radio : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void VC_RadioPlay(string url, float vol);
    [DllImport("__Internal")] static extern void VC_RadioStop();
    [DllImport("__Internal")] static extern void VC_RadioPreload(string urls);
    [DllImport("__Internal")] static extern void VC_RadioVolume(float vol);
    [DllImport("__Internal")] static extern void VC_RadioWheel(string json);
    [DllImport("__Internal")] static extern void VC_RadioNow(string json);
    [DllImport("__Internal")] static extern void VC_SongPlay(int station, float vol);
    [DllImport("__Internal")] static extern void VC_SongStop();
    [DllImport("__Internal")] static extern void VC_SongVolume(float vol);
    const bool LiveOK = true;
#else
    static void VC_SongPlay(int station, float vol) { }
    static void VC_SongStop() { }
    static void VC_SongVolume(float vol) { }
    static void VC_RadioWheel(string json) { }
    static void VC_RadioNow(string json) { }
    static void VC_RadioPlay(string url, float vol) { }
    static void VC_RadioStop() { }
    static void VC_RadioPreload(string urls) { }
    static void VC_RadioVolume(float vol) { }
    const bool LiveOK = false;
#endif
    class Live { public string name, url, genre, color; public bool failed; }
    static readonly List<Live> LiveStations = new List<Live>
    {
        new Live { name = "Underground 80s", genre = "80s new wave · SomaFM", color = "#ff4fa3", url = "https://ice1.somafm.com/u80s-128-mp3" },
        new Live { name = "Vaporwaves", genre = "Vaporwave · SomaFM", color = "#b47bff", url = "https://ice1.somafm.com/vaporwaves-128-mp3" },
        new Live { name = "Fluid", genre = "Instrumental hip hop · SomaFM", color = "#ffb347", url = "https://ice1.somafm.com/fluid-128-mp3" },
        new Live { name = "Groove Salad", genre = "Chill electronic · SomaFM", color = "#5ff2a8", url = "https://ice1.somafm.com/groovesalad-128-mp3" },
        new Live { name = "PopTron", genre = "Electropop · SomaFM", color = "#ff6ec7", url = "https://ice6.somafm.com/poptron-128-mp3" },
        new Live { name = "Beat Blender", genre = "Deep house · SomaFM", color = "#3fd0ff", url = "https://ice6.somafm.com/beatblender-128-mp3" },
        new Live { name = "Heavyweight Reggae", genre = "Reggae & ska · SomaFM", color = "#7dd84a", url = "https://ice4.somafm.com/reggae-128-mp3" },
        new Live { name = "Seven Inch Soul", genre = "Classic soul · SomaFM", color = "#ff9f43", url = "https://ice4.somafm.com/7soul-128-mp3" },
        new Live { name = "Left Coast 70s", genre = "70s rock · SomaFM", color = "#f7c548", url = "https://ice4.somafm.com/seventies-128-mp3" },
        new Live { name = "Digitalis", genre = "Alternative rock · SomaFM", color = "#9aa7ff", url = "https://ice2.somafm.com/digitalis-128-mp3" },
        new Live { name = "Secret Agent", genre = "Spy lounge · SomaFM", color = "#c9a66b", url = "https://ice6.somafm.com/secretagent-128-mp3" },
        new Live { name = "Bossa Beyond", genre = "Bossa nova · SomaFM", color = "#ffd27a", url = "https://ice5.somafm.com/bossa-256-mp3" },
        new Live { name = "Dub Step Beyond", genre = "Dubstep · SomaFM", color = "#a64dff", url = "https://ice6.somafm.com/dubstep-128-mp3" },
        new Live { name = "Sonic Universe", genre = "Jazz · SomaFM", color = "#4fc3c8", url = "https://ice4.somafm.com/sonicuniverse-128-mp3" },
        new Live { name = "Metal Detector", genre = "Metal · SomaFM", color = "#d6d6d6", url = "https://ice2.somafm.com/metal-128-mp3" },
        new Live { name = "Boot Liquor", genre = "Country & Americana · SomaFM", color = "#e8a25a", url = "https://ice6.somafm.com/bootliquor-128-mp3" },
        // country: hand-picked streams (checked live), ordered so stations on the same server stay apart on the dial
        new Live { name = "KICKIN' COUNTRY", genre = "Modern country · Country", color = "#e8a25a", url = "https://listen.181fm.com/181-kickincountry_128k.mp3" },
        new Live { name = "OUTLAW COUNTRY", genre = "Outlaw & honky tonk · Country", color = "#d9774b", url = "https://r.bgp.rodeo/listen/outlaw/radio.mp3" },
        new Live { name = "COUNTRY GOLD", genre = "Classic country · Country", color = "#f2c46b", url = "https://bigrradio.cdnstream1.com/5110_128" },
        new Live { name = "HOTMIX COUNTRY HITS", genre = "Country hits · Country", color = "#ff9f43", url = "https://streaming.hotmixradio.com/hotmix-country-hits-en-mp3" },
        new Live { name = "THE OUTLAW", genre = "Legends & young guns · Country", color = "#c9824a", url = "https://live.amperwave.net/direct/saga-wzidhd3mp3-ibc2" },
        new Live { name = "TRADITIONAL COUNTRY", genre = "Classic country · Country", color = "#e0b36a", url = "https://us2.maindigitalstream.com/ssl/7713" },
        new Live { name = "NEW COUNTRY", genre = "Country hits · Country", color = "#ff8f5a", url = "https://bigrradio.cdnstream1.com/5113_128" },
        new Live { name = "BLUEGRASS JAMBOREE", genre = "Bluegrass · Country", color = "#9bd16a", url = "https://the-bluegrass-jamboree.radiocult.fm/stream" },
        new Live { name = "CLASSIC COUNTRY JUNCTION", genre = "Classic country · Country", color = "#d6a15a", url = "https://ccjunction.duckdns.org/listen/classic_country_junction/radio.mp3" },
        new Live { name = "RADIO COUNTRY LIVE", genre = "Country hits · Country", color = "#f2a65a", url = "https://streaming.radiostreamlive.com/radiocountrylive_devices" },
        new Live { name = "COUNTRYHITS.FM", genre = "Country hits · Country", color = "#e8794a", url = "https://country-high.rautemusik.fm/" },
        new Live { name = "FRONT PORCH", genre = "Bluegrass & folk · Country", color = "#b5c96a", url = "https://listen.181fm.com/181-frontporch_128k.mp3" },
    };

    // Country: the most-voted country stations from the Radio Browser directory (radio-browser.info), fetched at
    // start-up and added to the dial after SomaFM (HTTPS MP3 streams only, broken ones filtered out by the directory)
    [System.Serializable] class RbStation { public string name, url_resolved; }
    [System.Serializable] class RbList { public RbStation[] items; }
    System.Collections.IEnumerator FetchCountry()
    {
        // a spread of genres from the directory, so the dial isn't only SomaFM (or only country) if a source is blocked
        yield return FetchGenre("hip hop", "Hip hop", 2, new[] { "#ff5470", "#ffb000" });
        yield return FetchGenre("pop", "Pop hits", 2, new[] { "#ff8fc7", "#7fd1ff" });
        yield return FetchGenre("rnb", "R&B", 2, new[] { "#c77dff", "#ff6f91" });
        yield return FetchGenre("latin", "Latin", 2, new[] { "#ff7849", "#2ec4b6" });
        yield return FetchGenre("reggaeton", "Reggaeton", 1, new[] { "#ffd23f" });
        yield return FetchGenre("dance", "Dance", 2, new[] { "#3fd0ff", "#a64dff" });
        yield return FetchGenre("rock", "Rock", 2, new[] { "#e94f37", "#9aa7ff" });
        yield return FetchGenre("80s", "80s hits", 1, new[] { "#ff4fa3" });
        yield return FetchGenre("jazz", "Jazz", 1, new[] { "#4fc3c8" });
        PreloadAll();
    }
    static string Host(string url) { try { return new System.Uri(url).Host; } catch { return url; } }
    System.Collections.IEnumerator FetchGenre(string tag, string genre, int CountryStations, string[] colors)
    {
        string api = "https://all.api.radio-browser.info/json/stations/search?tag=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(tag).Replace("+", "%20") + "&tagExact=true&codec=MP3&is_https=true&hidebroken=true&order=votes&reverse=true&limit=12";
        using (var r = UnityEngine.Networking.UnityWebRequest.Get(api))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { Debug.LogWarning("[Radio] " + tag + " directory unreachable: " + r.error); yield break; }
            var list = JsonUtility.FromJson<RbList>("{\"items\":" + r.downloadHandler.text + "}");
            if (list?.items == null) yield break;
            int added = 0; var seen = new HashSet<string>(); int before = LiveStations.Count;
            foreach (var st in list.items)
            {
                if (added >= CountryStations || string.IsNullOrEmpty(st.url_resolved) || !st.url_resolved.StartsWith("https://")) continue;
                string n = (st.name ?? genre).Trim(); if (n.Length > 34) n = n.Substring(0, 34).Trim() + "…";
                // one station per server: some broadcasters (181.FM) give each listener one session, so a second
                // background stream from the same host cuts the first one off
                string host = Host(st.url_resolved);
                if (!seen.Add(n.ToLowerInvariant()) || LiveStations.Exists(l => l.url == st.url_resolved || l.name.ToLowerInvariant() == n.ToLowerInvariant() || (!l.url.Contains("somafm.com") && Host(l.url) == host))) continue;
                LiveStations.Add(new Live { name = n, genre = genre, color = colors[added % colors.Length], url = st.url_resolved }); added++;
            }
            if (dial >= before) dial += added;          // stay on the same generated station / off
            Debug.Log("[Radio] added " + added + " " + tag + " stations");
        }
    }
    int dial;            // 0..live-1 live stations, then generated ones, then off
    bool liveOn; float liveVol = -1;
    class Station { public string name, genre, color; public int bpm, root; public bool minor; public int[] progA, progB; public string style; public AudioClip clip; }
    // names, genres and colours match js/radio-songs.js (station i there = Stations[i] here); the style / key fields are
    // only for the editor's fallback loop
    static readonly Station[] Stations =
    {
        new Station { name = "NEON FM 89.7", genre = "Synthwave", color = "#ff4fa3", style = "synth", bpm = 104, root = 45, minor = true, progA = new[] { 0, 5, 2, 6 }, progB = new[] { 5, 2, 6, 4 } },
        new Station { name = "PALM BEAT 98", genre = "Reggaeton", color = "#ffd23f", style = "house", bpm = 94, root = 45, minor = true, progA = new[] { 0, 5, 2, 6 }, progB = new[] { 3, 0, 6, 4 } },
        new Station { name = "BASS COAST 105", genre = "Miami Bass", color = "#3fe0ff", style = "house", bpm = 128, root = 40, minor = true, progA = new[] { 0, 0, 5, 6 }, progB = new[] { 0, 3, 5, 6 } },
        new Station { name = "GULF LO-FI 92", genre = "Chillhop", color = "#7dffc8", style = "lofi", bpm = 82, root = 50, minor = false, progA = new[] { 1, 4, 0, 5 }, progB = new[] { 3, 2, 1, 4 } },
        new Station { name = "CALLE SOL 101", genre = "Salsa", color = "#ff7849", style = "house", bpm = 96, root = 45, minor = true, progA = new[] { 0, 3, 4, 0 }, progB = new[] { 0, 3, 4, 4 } },
        new Station { name = "MIRRORBALL 106", genre = "Disco & Funk", color = "#c77dff", style = "house", bpm = 120, root = 40, minor = true, progA = new[] { 0, 3, 0, 3 }, progB = new[] { 5, 4, 0, 3 } },
    };
    bool songOn; float songVol = -1;
    AudioSource src; bool wasIn;
    const int RATE = 22050;

    public static Radio Instance { get; private set; }
    // the phone's Radio app: every station (and off) as JSON, which one is tuned, and picking one
    public string AllJson() { var sb = new System.Text.StringBuilder("["); for (int d = 0; d < DialSize; d++) { if (d > 0) sb.Append(','); sb.Append(Entry(d)); } return sb.Append(']').ToString(); }
    public int Dial => dial;
    public void Select(int d)
    {
        dial = Mathf.Clamp(d, 0, DialSize - 1);
        if (wasIn) { Tune(); Announce(); } else GameState.Toast("📻 " + (Name(dial) ?? "Radio off") + " · plays in vehicles", 2200);
    }

    void Awake()
    {
        Instance = this;
        src = gameObject.AddComponent<AudioSource>(); src.loop = true; src.spatialBlend = 0; src.volume = .55f;
        dial = LiveOK ? 0 : LiveCount;
        if (LiveOK) { PreloadAll(); StartCoroutine(FetchCountry()); }
    }
    // every live station streams silently from the start, so tuning in never starts with a station's pre-roll ad
    static void PreloadAll() { var sb = new System.Text.StringBuilder(); foreach (var l in LiveStations) if (!l.failed) sb.Append(l.url).Append('\n'); VC_RadioPreload(sb.ToString()); }
    static int LiveCount => LiveOK ? LiveStations.Count : 0;
    int DialSize => LiveCount + Stations.Length + 1;              // + off
    string Name(int d) => d < LiveCount ? LiveStations[d].name : d < LiveCount + Stations.Length ? Stations[d - LiveCount].name : null;

    // ---- the radio wheel: tap Q for the next station; hold Q to open the wheel (time slows, the camera holds still),
    // point at a station with the mouse or A / D, let go to tune in. The page draws it (index.html vcRadioWheel).
    public static bool WheelOpen { get; private set; }
    float qHeld = -1; int wheelSel; Vector2 aim; string lastWheel;
    string Genre(int d) => d < LiveCount ? LiveStations[d].genre : d < LiveCount + Stations.Length ? Stations[d - LiveCount].genre : "";
    string Color(int d) => d < LiveCount ? LiveStations[d].color : d < LiveCount + Stations.Length ? Stations[d - LiveCount].color : "#8a94a6";
    static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    string Entry(int d) => "{\"n\":" + Q(Name(d) ?? "Radio off") + ",\"g\":" + Q(Genre(d)) + ",\"c\":" + Q(Color(d)) + ",\"x\":" + (d < LiveCount && LiveStations[d].failed ? 1 : 0) + "}";
    void PushWheel()
    {
        var sb = new System.Text.StringBuilder("{\"open\":").Append(WheelOpen ? 1 : 0).Append(",\"sel\":").Append(wheelSel).Append(",\"cur\":").Append(dial).Append(",\"items\":[");
        for (int d = 0; d < DialSize; d++) { if (d > 0) sb.Append(','); sb.Append(Entry(d)); }
        var j = sb.Append("]}").ToString(); if (j == lastWheel) return; lastWheel = j; VC_RadioWheel(j);
    }
    // the page's carousel: the previous station, this one (big, in the middle) and the next, with album-style covers
    int lastDir;
    int Prev(int d) { for (int i = 0; i < DialSize; i++) { d = (d - 1 + DialSize) % DialSize; if (d >= LiveCount || !LiveStations[d].failed) return d; } return DialSize - 1; }
    void Announce() { VC_RadioNow("{\"prev\":" + Entry(Prev(dial)) + ",\"cur\":" + Entry(dial) + ",\"next\":" + Entry(Next(dial)) + ",\"dir\":" + lastDir + "}"); lastDir = 0; }

    void Update()
    {
        var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        bool inVeh = car != null && GameState.alive;
        if (inVeh && Input.GetKeyDown(KeyCode.Q)) qHeld = 0;
        if (qHeld >= 0)
        {
            qHeld += Time.unscaledDeltaTime;
            if (!inVeh) { CloseWheel(); qHeld = -1; }
            else if (!WheelOpen && qHeld > .22f) { WheelOpen = true; wheelSel = dial; aim = Vector2.zero; Time.timeScale = .3f; }
            if (WheelOpen)
            {
                aim += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 3f;
                if (aim.magnitude > 1) aim = aim.normalized * Mathf.Min(aim.magnitude, 6);
                if (aim.magnitude > 1.2f) { float a = Mathf.Atan2(aim.x, aim.y); if (a < 0) a += Mathf.PI * 2; wheelSel = Mathf.RoundToInt(a / (Mathf.PI * 2) * DialSize) % DialSize; }
                if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { wheelSel = (wheelSel + 1) % DialSize; aim = Vector2.zero; }
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { wheelSel = (wheelSel + DialSize - 1) % DialSize; aim = Vector2.zero; }
                PushWheel();
            }
            if (Input.GetKeyUp(KeyCode.Q))
            {
                if (WheelOpen) { if (wheelSel != dial && !(wheelSel < LiveCount && LiveStations[wheelSel].failed)) { dial = wheelSel; Tune(); } Announce(); CloseWheel(); }
                else { dial = Next(dial); lastDir = 1; Tune(); Announce(); }
                qHeld = -1;
            }
        }
        if (inVeh != wasIn)
        {
            wasIn = inVeh;
            if (inVeh) { Tune(); Announce(); }
            else { Silence(); CloseWheel(); }
        }
        float vol = .55f * (1 - .25f * Weather.Rain);
        if (inVeh) src.volume = Mathf.Lerp(src.volume, vol, Time.deltaTime * 2);
        if (liveOn && Mathf.Abs(vol - liveVol) > .02f) { liveVol = vol; VC_RadioVolume(vol); }
        if (songOn && Mathf.Abs(vol - songVol) > .02f) { songVol = vol; VC_SongVolume(vol); }
    }

    void CloseWheel()
    {
        if (!WheelOpen) return;
        WheelOpen = false; Time.timeScale = 1; PushWheel();
    }

    int Next(int d) { for (int i = 0; i < DialSize; i++) { d = (d + 1) % DialSize; if (d >= LiveCount || !LiveStations[d].failed) return d; } return DialSize - 1; }

    void Silence() { src.Stop(); if (liveOn) { VC_RadioStop(); liveOn = false; } if (songOn) { VC_SongStop(); songOn = false; } }

    void Tune()
    {
        Silence();
        // a station that failed while you were away (on foot) is skipped instead of playing silence
        if (dial < LiveCount && LiveStations[dial].failed) dial = Next(dial);
        if (dial < LiveCount)
        {
            liveVol = .55f * (1 - .25f * Weather.Rain);
            VC_RadioPlay(LiveStations[dial].url, liveVol); liveOn = true;
            return;
        }
        int g = dial - LiveCount;
        if (g >= Stations.Length) return;                   // off
        if (LiveOK) { songVol = .55f * (1 - .25f * Weather.Rain); VC_SongPlay(g, songVol); songOn = true; return; }   // browser build: the page plays the song rotation
        var s = Stations[g];
        if (s.clip == null) s.clip = Compose(s);
        src.clip = s.clip;
        src.timeSamples = (int)(Time.time * RATE) % s.clip.samples;   // the station has been playing all along
        src.Play();
    }

    // from RadioBridge.jslib: a live stream couldn't be reached -> skip it from now on and move along the dial
    public void OnStreamError(string url)
    {
        for (int i = 0; i < LiveStations.Count; i++)
            if (LiveStations[i].url == url && !LiveStations[i].failed)
            {
                LiveStations[i].failed = true;
                if (liveOn && dial == i && wasIn) { GameState.Toast("Can't reach " + LiveStations[i].name + " — next station", 2200); dial = Next(dial); Tune(); Announce(); }
            }
    }
    public void OnStreamPlaying(string url) { }

    // ---------------------------------------------------------------- the composer / synth
    static float Midi(float n) => 440f * Mathf.Pow(2, (n - 69) / 12f);
    static readonly int[] MINOR = { 0, 2, 3, 5, 7, 8, 10 }, MAJOR = { 0, 2, 4, 5, 7, 9, 11 };

    static AudioClip Compose(Station st)
    {
        var rnd = new System.Random(st.name.GetHashCode());
        float beat = 60f / st.bpm; int bars = 16; int n = (int)(bars * 4 * beat * RATE);
        var buf = new float[n];
        int[] scale = st.minor ? MINOR : MAJOR;
        int Deg(int d, int oct = 0) { int o = d / 7; d %= 7; return st.root + scale[d] + 12 * (o + oct); }
        int[] Chord(int degree, bool seventh) { var c = new List<int> { Deg(degree), Deg(degree + 2), Deg(degree + 4) }; if (seventh) c.Add(Deg(degree + 6)); return c.ToArray(); }
        bool lofi = st.style == "lofi", house = st.style == "house", synth = st.style == "synth";
        float swing = lofi ? .16f : 0;
        float T(float beats) { float b = Mathf.Floor(beats * 2) / 2, f = beats - b; if (Mathf.Abs(f - .25f) < .01f || Mathf.Abs(f - .75f) < .01f) beats += swing * .25f; return beats * beat; }

        for (int bar = 0; bar < bars; bar++)
        {
            int[] prog = (bar / 4) % 2 == 0 ? st.progA : st.progB;
            int deg = prog[bar % 4]; var chord = Chord(deg, lofi || house);
            float t0 = bar * 4 * beat;
            // pads / keys: the chord, held for the bar
            foreach (var note in chord)
                if (lofi) Keys(buf, t0, 4 * beat * .95f, Midi(note), .09f);
                else Pad(buf, t0, 4 * beat, Midi(note), synth ? .055f : .04f, synth ? .35f : .2f);
            // bass
            int bassN = Deg(deg, -2);
            if (synth) for (int e = 0; e < 8; e++) Bass(buf, t0 + e * beat / 2, beat * .45f, Midi(bassN + (e % 4 == 3 ? 12 : 0)), .22f, .5f);
            else if (house) for (int e = 0; e < 4; e++) Bass(buf, t0 + (e + .5f) * beat, beat * .4f, Midi(bassN), .26f, .35f);
            else { Bass(buf, t0, beat * 2.6f, Midi(bassN), .28f, .12f); Bass(buf, t0 + T(2.75f), beat * 1.1f, Midi(bassN + (bar % 2 == 0 ? 7 : 5)), .22f, .12f); }
            // arps / stabs / melody
            if (synth)
                for (int e = 0; e < 16; e++) { var a = chord[(e * 3 + bar) % chord.Length] + (e % 8 >= 4 ? 12 : 0) + 12; Pluck(buf, t0 + e * beat / 4, beat * .22f, Midi(a), .06f, true); }
            else if (house)
            { for (int e = 0; e < 4; e++) if (e != 0 || bar % 2 == 1) foreach (var note in chord) Pluck(buf, t0 + (e + .5f) * beat, beat * .25f, Midi(note + 12), .035f, false); }
            else if (bar % 2 == 1 || rnd.NextDouble() < .5)
                for (int e = 0; e < 4; e++) if (rnd.NextDouble() < .7) { var a = chord[rnd.Next(chord.Length)] + 12; Keys(buf, t0 + T(e + (rnd.NextDouble() < .5 ? .5f : 0)), beat * .9f, Midi(a), .07f); }
            // drums
            for (int s16 = 0; s16 < 16; s16++)
            {
                float bt = s16 / 4f, tt = t0 + T(bt);
                bool kick = house ? s16 % 4 == 0 : synth ? (s16 == 0 || s16 == 8 || s16 == 10) : (s16 == 0 || s16 == 7 || s16 == 10);
                bool snare = s16 == 4 || s16 == 12;
                if (kick) Kick(buf, tt, lofi ? .6f : .85f);
                if (snare) Snare(buf, tt, house ? .35f : .45f, lofi);
                if (house ? s16 % 4 == 2 : synth ? true : s16 % 2 == 0) Hat(buf, tt, house ? .16f : synth ? (s16 % 2 == 0 ? .09f : .05f) : .06f, house ? .09f : .025f);
            }
        }
        if (lofi) { var r2 = new System.Random(9); for (int i = 0; i < n; i++) if (r2.NextDouble() < .0004) buf[i] += ((float)r2.NextDouble() - .5f) * .25f; }   // vinyl crackle
        // gentle master: soft clip, short crossfade so the loop is seamless
        for (int i = 0; i < n; i++) buf[i] = (float)System.Math.Tanh(buf[i] * 1.2f) * .9f;
        int f = RATE / 20; for (int i = 0; i < f; i++) { float a = i / (float)f; buf[i] = buf[i] * a + buf[n - f + i] * (1 - a); }
        var clip = AudioClip.Create(st.name, n, 1, RATE, false); clip.SetData(buf, 0); return clip;
    }

    static void Add(float[] buf, float t0, float dur, System.Func<float, float, float> f)
    {
        int a = Mathf.Max(0, (int)(t0 * RATE)), b = Mathf.Min(buf.Length, (int)((t0 + dur) * RATE));
        for (int i = a; i < b; i++) { float t = (i - a) / (float)RATE; buf[i] += f(t, dur); }
    }
    static float Env(float t, float dur, float att, float rel) => Mathf.Clamp01(t / att) * Mathf.Clamp01((dur - t) / rel);

    static void Pad(float[] b, float t0, float dur, float hz, float vol, float bright)
    {
        float p1 = 0, p2 = 0, lp = 0;
        Add(b, t0, dur, (t, d) => { p1 += hz * 1.003f / RATE; p2 += hz * .997f / RATE; float saw = (p1 % 1 - .5f) + (p2 % 1 - .5f); lp += (saw - lp) * bright * .3f; return lp * vol * Env(t, d, .35f, .5f); });
    }
    static void Bass(float[] b, float t0, float dur, float hz, float vol, float bright)
    {
        float ph = 0, lp = 0;
        Add(b, t0, dur, (t, d) => { ph += hz / RATE; float saw = (ph % 1) * 2 - 1, sq = Mathf.Sin(ph * 2 * Mathf.PI); lp += (Mathf.Lerp(sq, saw, bright) - lp) * .25f; return lp * vol * Env(t, d, .005f, .05f); });
    }
    static void Pluck(float[] b, float t0, float dur, float hz, float vol, bool square)
    {
        float ph = 0, lp = 0;
        Add(b, t0, dur, (t, d) => { ph += hz / RATE; float w = square ? ((ph % 1) < .5f ? 1 : -1) : (ph % 1) * 2 - 1; float cut = .08f + .6f * Mathf.Exp(-t * 18); lp += (w - lp) * cut; return lp * vol * Mathf.Exp(-t * 7) * Env(t, d, .002f, .03f); });
    }
    static void Keys(float[] b, float t0, float dur, float hz, float vol)
    {
        float ph = 0;
        Add(b, t0, dur, (t, d) => { ph += hz / RATE; float x = ph * 2 * Mathf.PI; float w = Mathf.Sin(x + .9f * Mathf.Exp(-t * 4) * Mathf.Sin(x * 2)) * (1 + .1f * Mathf.Sin(t * 30)); return w * vol * Mathf.Exp(-t * 1.8f) * Env(t, d, .004f, .2f); });
    }
    static void Kick(float[] b, float t0, float vol)
    {
        float ph = 0;
        Add(b, t0, .35f, (t, d) => { float hz = 48 + 110 * Mathf.Exp(-t * 28); ph += hz / RATE; return Mathf.Sin(ph * 2 * Mathf.PI) * vol * Mathf.Exp(-t * 9); });
    }
    static readonly System.Random NR = new System.Random(1);
    static void Snare(float[] b, float t0, float vol, bool soft)
    {
        float lp = 0;
        Add(b, t0, .25f, (t, d) => { float w = (float)NR.NextDouble() * 2 - 1; lp += (w - lp) * (soft ? .35f : .6f); return (lp * .8f + Mathf.Sin(t * 2 * Mathf.PI * 190) * .35f * Mathf.Exp(-t * 30)) * vol * Mathf.Exp(-t * (soft ? 16 : 20)); });
    }
    static void Hat(float[] b, float t0, float vol, float len)
    {
        float prev = 0;
        Add(b, t0, len, (t, d) => { float w = (float)NR.NextDouble() * 2 - 1; float hp = w - prev; prev = w; return hp * vol * Mathf.Exp(-t / (len * .35f)); });
    }
}
