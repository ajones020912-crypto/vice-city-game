using System.Collections.Generic;
using UnityEngine;

// Car radio with three original stations whose music is composed and synthesized here when first tuned in
// (chord progressions, bass, pads, arps or keys, drums; no recordings). Q changes station while you drive or
// steer a boat; it plays "live" (picks up where the loop would be now) and falls silent on foot.
public class Radio : MonoBehaviour
{
    class Station { public string name; public int bpm, root; public bool minor; public int[] progA, progB; public string style; public AudioClip clip; }
    static readonly Station[] Stations =
    {
        new Station { name = "Neon Tide 88.4", style = "synth", bpm = 104, root = 45, minor = true, progA = new[] { 0, 5, 2, 6 }, progB = new[] { 5, 3, 0, 4 } },
        new Station { name = "Palmline House 101.9", style = "house", bpm = 122, root = 48, minor = true, progA = new[] { 0, 0, 5, 6 }, progB = new[] { 3, 4, 0, 6 } },
        new Station { name = "Harbor Lo-Fi 94.2", style = "lofi", bpm = 82, root = 50, minor = false, progA = new[] { 1, 4, 0, 5 }, progB = new[] { 3, 2, 1, 4 } },
    };
    int station = -1;     // -1 off
    AudioSource src; bool wasIn;
    const int RATE = 22050;

    void Awake()
    {
        src = gameObject.AddComponent<AudioSource>(); src.loop = true; src.spatialBlend = 0; src.volume = .55f;
        station = Random.Range(0, Stations.Length);
    }

    void Update()
    {
        var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        bool inVeh = car != null && GameState.alive;
        if (inVeh && Input.GetKeyDown(KeyCode.Q))
        {
            station = station + 1 >= Stations.Length ? -1 : station + 1;
            GameState.Toast(station < 0 ? "Radio off" : "Radio: " + Stations[station].name, 2200);
            Tune();
        }
        if (inVeh != wasIn)
        {
            wasIn = inVeh;
            if (inVeh) { Tune(); if (station >= 0) GameState.Toast("Radio: " + Stations[station].name + " · Q to change", 2600); }
            else src.Stop();
        }
        if (inVeh) src.volume = Mathf.Lerp(src.volume, .55f * (1 - .25f * Weather.Rain), Time.deltaTime * 2);
    }

    void Tune()
    {
        if (station < 0) { src.Stop(); return; }
        var s = Stations[station];
        if (s.clip == null) s.clip = Compose(s);
        src.clip = s.clip;
        src.timeSamples = (int)(Time.time * RATE) % s.clip.samples;   // the station has been playing all along
        src.Play();
    }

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
