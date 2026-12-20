using System.Collections.Generic;
using UnityEngine;

// Drives a character exported from the browser game (StreamingAssets/World/ai/humans/*.glb). The models keep the
// game's rig: hips / spine / headP, arms shL+elL / shR+elR, legs hpL+knL / hpR+knR and gun_* props, so this is a
// port of animHuman (walk, run, idle breathing, aim, punch incl. the lead characters' lean punch, falling dead).
// Joint angles are kept in the game's Euler XYZ convention and written as Unity rotations with X mirrored
// (x unchanged, y and z negated), the same conversion glTFast applies to the model.
public class HumanRig : MonoBehaviour
{
    Transform hips, spine, headP, pose;
    readonly Transform[] sh = new Transform[2], el = new Transform[2], hp = new Transform[2], kn = new Transform[2];
    readonly Dictionary<string, Transform> guns = new Dictionary<string, Transform>();
    readonly Dictionary<string, List<Material>> mats = new Dictionary<string, List<Material>>();
    public Transform Head => headP;
    public bool lead;          // jasonC / luciaC lean punch
    public string design = "";
    public bool realistic;     // Rocketbox model: rest pose differs, so hips / spine heights are applied as offsets
    public bool female;        // picks the female motion-capture set

    // motion capture (realistic models): MocapLib clips drive every body joint; the procedural pose above is kept
    // for aiming / punching arms and for falling down / dying, blended in by weight
    MocapLib.Set mocap;
    Transform[] mBones; bool[] mProc, mArm; Quaternion[] qa, qb, qi;
    Vector3 restHipsPos;
    float mPhase, mIdleT, mWeight, armW, locoW, gaitW;
    float restHipsY = .93f, restSpineY = .08f;

    // game-space Euler angles per joint
    Vector3 eHips, eSpine, eHead, eRoot;
    readonly Vector3[] eSh = new Vector3[2], eEl = new Vector3[2], eHp = new Vector3[2], eKn = new Vector3[2];
    float hipsY = .93f, spineY = .08f, rootY;
    float ph, phArm, dead;
    readonly Dictionary<int, float> lerps = new Dictionary<int, float>();
    bool punchActive; float punchStart, punchLast; int punchSerial, punchArm;

    public void Bind(Transform modelRoot)
    {
        pose = modelRoot;
        foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
        {
            switch (t.name)
            {
                case "hips": hips = t; break;
                case "spine": spine = t; break;
                case "headP": headP = t; break;
                case "shL": sh[0] = t; break; case "elL": el[0] = t; break;
                case "shR": sh[1] = t; break; case "elR": el[1] = t; break;
                case "hpL": hp[0] = t; break; case "knL": kn[0] = t; break;
                case "hpR": hp[1] = t; break; case "knR": kn[1] = t; break;
                default: if (t.name.StartsWith("gun_")) guns[t.name.Substring(4)] = t; break;
            }
        }
        foreach (var g in guns.Values) g.gameObject.SetActive(false);
        if (hips) { restHipsY = hips.localPosition.y; restHipsPos = hips.localPosition; }
        if (spine) restSpineY = spine.localPosition.y;
        ph = Random.value * 6f;
        // per-character material copies so each person can be recoloured
        foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var ms = r.materials;
            foreach (var m in ms)
            {
                string n = m.name.Replace(" (Instance)", "").Trim();
                if (!mats.TryGetValue(n, out var l)) mats[n] = l = new List<Material>();
                l.Add(m);
            }
        }
    }

    public bool Bound => hips != null;

    public async void UseMocap()
    {
        var set = await MocapLib.Get(female);
        if (set == null || pose == null) return;
        var byName = new Dictionary<string, Transform>();
        foreach (var t in pose.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
        int n = set.bones.Length;
        mBones = new Transform[n]; mProc = new bool[n]; mArm = new bool[n];
        qa = new Quaternion[n]; qb = new Quaternion[n]; qi = new Quaternion[n];
        for (int i = 0; i < n; i++)
        {
            string b = set.bones[i];
            byName.TryGetValue(b, out mBones[i]);
            mProc[i] = b == "hips" || b == "spine" || b == "headP" || b.Length == 3;       // joints the procedural pose writes
            mArm[i] = b == "shL" || b == "shR" || b == "elL" || b == "elR" || b.Contains("Clavicle") || b.Contains(" Hand") || b.Contains("Finger");
        }
        mIdleT = Random.value; mPhase = Random.value;
        mocap = set;
    }

    // runs after Apply(): blends the clips by speed and writes them over the procedural pose
    void ApplyMocap(float dt, float speed, bool off, bool armsProc)
    {
        mWeight = Mathf.MoveTowards(mWeight, off ? 0 : 1, dt * (off ? 5f : 3f));
        armW = Mathf.MoveTowards(armW, armsProc ? 1 : 0, dt * 9f);
        if (mWeight <= 0) { for (int i = 0; i < mBones.Length; i++) if (mBones[i] && !mProc[i]) mBones[i].localRotation = Quaternion.identity; return; }
        var S = mocap; float v = Mathf.Max(0, speed);
        // locomotion: walk -> jog -> sprint, phase-synchronised (every cycle starts on the left foot)
        MocapLib.Clip A, B; float w;
        // clean gaits at the game's speeds (peds walk ~1.4, the player jogs at 3.7 and sprints at 7.6): blends only
        // happen in the short spans between them
        if (v <= S.jog.speed * 1.25f) { A = S.walk; B = S.jog; w = Mathf.InverseLerp(S.walk.speed * 1.25f, S.jog.speed * .8f, v); }
        else { A = S.jog; B = S.sprint; w = Mathf.InverseLerp(S.jog.speed * 1.3f, S.sprint.speed * .95f, v); }
        w = w * w * (3 - 2 * w);
        gaitW = Mathf.Lerp(gaitW, w, Mathf.Min(1, dt * 8));
        float durA = A.frames / (float)A.fps, durB = B.frames / (float)B.fps, sp = Mathf.Lerp(A.speed, B.speed, gaitW);
        float rate = Mathf.Lerp(1 / durA, 1 / durB, gaitW) * Mathf.Clamp(v / sp, .7f, 1.3f);
        locoW = Mathf.MoveTowards(locoW, v > .25f ? 1 : 0, dt * 4.5f);
        if (locoW > 0) mPhase += dt * rate;
        mIdleT += dt / (S.idle.frames / (float)S.idle.fps);
        MocapLib.Sample(A, mPhase, qa, out var ha);
        MocapLib.Sample(B, mPhase, qb, out var hb);
        MocapLib.Sample(S.idle, mIdleT, qi, out var hi);
        Vector3 hipOff = Vector3.Lerp(hi, Vector3.Lerp(ha, hb, gaitW), locoW);
        for (int i = 0; i < mBones.Length; i++)
        {
            var t = mBones[i]; if (!t) continue;
            // the sprint clip flings the arms wide: at a sprint the arms keep mostly the jog's tucked swing
            float wq = mArm[i] && A == S.jog ? Mathf.Min(gaitW, .3f) : gaitW;
            var q = Quaternion.Slerp(qi[i], Quaternion.Slerp(qa[i], qb[i], wq), locoW);
            if (armW > 0 && mArm[i]) q = Quaternion.Slerp(q, mProc[i] ? t.localRotation : Quaternion.identity, armW);
            var proc = mProc[i] ? t.localRotation : Quaternion.identity;
            t.localRotation = mWeight >= 1 ? q : Quaternion.Slerp(proc, q, mWeight);
        }
        if (hips) hips.localPosition = Vector3.Lerp(hips.localPosition, restHipsPos + hipOff, mWeight);
    }

    public void SetColor(string key, int hex)
    {
        if (!mats.TryGetValue(key, out var l)) return;
        var c = GameState.Hex(hex);
        foreach (var m in l)
        {
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }

    public void SetVisible(bool v) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = v; }

    float LerpA(int key, float target, float rate, float dt)
    {
        float t = lerps.TryGetValue(key, out var prev) ? prev + (target - prev) * Mathf.Min(1f, dt * rate) : target;
        lerps[key] = t; return t;
    }

    // s = {speed, dead, aim, punch, weapon} as in animHuman(h, dt, s)
    public void Animate(float dt, float speed, bool isDead, bool aim = false, float punch = 0f, string weapon = null, float downTilt = 0f)
    {
        if (!hips) return;
        if (!(punch > 0)) punchActive = false;
        float spd = Mathf.Max(0, speed);
        float moveW = Mathf.Clamp01(spd / 1.15f), runW = Mathf.Clamp01((spd - 4.25f) / 3.1f), walkW = moveW * (1 - runW);
        float cadence = (2.05f + walkW * .35f + runW * 1.05f) * moveW;
        ph += dt * (cadence * 2.35f);
        phArm += (ph - phArm) * Mathf.Min(1f, dt * 18f);
        float s1 = Mathf.Sin(ph), c1 = Mathf.Cos(ph), sArm = Mathf.Sin(phArm);

        if (isDead)
        {
            dead = Mathf.Min(1f, dead + dt * 3.2f); float d = dead;
            eRoot = new Vector3(-d * Mathf.PI / 2f * .97f, 0, 0); rootY = d * .16f;
            eSh[0] = new Vector3(-.5f * d, 0, .9f * d); eSh[1] = new Vector3(-.3f * d, 0, -.9f * d);
            eHp[0].x = -.3f * d; eHp[1].x = .2f * d; eKn[0].x = .2f * d; eKn[1].x = .15f * d;
            Apply(); if (mocap != null) ApplyMocap(dt, 0, true, false); return;
        }
        dead = 0; eRoot = downTilt != 0 ? new Vector3(downTilt, 0, 0) : Vector3.zero; rootY = downTilt != 0 ? .15f : 0f;

        float hipAmp = (.34f + .42f * runW) * moveW, fwdK = 1 + .3f * runW, backK = 1 - .25f * runW;   // run: reach forward, fold the knee
        float legL = s1 * hipAmp * (s1 < 0 ? fwdK : backK), legR = -s1 * hipAmp * (-s1 < 0 ? fwdK : backK);
        float kneeAmp = (.48f + 1.05f * runW) * moveW;
        float kneeL = Mathf.Max(0, c1) * kneeAmp + .12f * runW, kneeR = Mathf.Max(0, -c1) * kneeAmp + .12f * runW;
        float plantL = Mathf.Max(0, -c1) * moveW * .025f, plantR = Mathf.Max(0, c1) * moveW * .025f;
        eHp[0] = new Vector3(LerpA(0, legL, 18, dt), 0, 0); eHp[1] = new Vector3(LerpA(1, legR, 18, dt), 0, 0);
        eKn[0].x = LerpA(2, kneeL + plantL * 2, 16, dt); eKn[1].x = LerpA(3, kneeR + plantR * 2, 16, dt);

        float idleBreath = Mathf.Sin(ph * .85f) * .006f * (1 - moveW);
        float gaitBounce = Mathf.Abs(Mathf.Sin(ph * 2)) * (.012f + .03f * runW) * moveW - .03f * runW;
        hipsY = LerpA(4, .93f + idleBreath + gaitBounce, 24, dt);
        eHips = Vector3.zero;

        float lean = .02f + runW * .24f + moveW * .03f;
        eSpine = new Vector3(LerpA(5, lean + Mathf.Sin(ph * .9f) * .01f * (1 - moveW * .5f), 12, dt), LerpA(7, -s1 * .07f * moveW, 10, dt), LerpA(6, s1 * .03f * moveW, 12, dt));
        spineY = .08f;
        eHead = new Vector3(LerpA(8, Mathf.Sin(ph * .85f + .6f) * .02f * (1 - moveW * .7f), 10, dt), eHead.y, LerpA(9, -c1 * .02f * moveW, 10, dt));

        float armAmp = (.48f + .3f * runW) * moveW;
        float aL = -sArm * armAmp, aR = sArm * armAmp, idleSway = Mathf.Sin(ph * .8f) * .035f * (1 - moveW);
        float shx0 = LerpA(10, aL + idleSway, 18, dt), shx1 = LerpA(11, aR - idleSway, 18, dt);
        float elbowL = -(.08f + .18f * moveW + 1.05f * runW + Mathf.Max(0, sArm) * (.10f + .25f * runW));
        float elbowR = -(.08f + .18f * moveW + 1.05f * runW + Mathf.Max(0, -sArm) * (.10f + .25f * runW));
        eSh[0] = new Vector3(shx0 - .12f * runW, 0, .035f + .025f * moveW + .06f * runW); eSh[1] = new Vector3(shx1 - .12f * runW, 0, -.035f - .025f * moveW - .06f * runW);
        eEl[0].x = LerpA(12, elbowL, 16, dt); eEl[1].x = LerpA(13, elbowR, 16, dt);

        foreach (var kv in guns) { bool on = kv.Key == weapon; if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on); }

        bool armsProc = false;
        if (aim && !string.IsNullOrEmpty(weapon) && weapon != "fists")
        {
            armsProc = true;
            bool lng = weapon != "pistol";
            eSh[1] = new Vector3(-1.5f, 0, -.04f); eEl[1].x = -.08f;
            eSh[0] = new Vector3(-1.25f - (lng ? .1f : 0), 0, lng ? .35f : .5f); eEl[0].x = -.4f;
            eSpine.x = .04f;
        }
        else if (punch > 0)
        {
            armsProc = true;
            if (lead) LeadPunch(punch);
            else
            {
                float p = Mathf.Sin(Mathf.Min(punch, 1f) * Mathf.PI);
                eSh[1] = new Vector3(-1.45f * p, 0, -.1f); eEl[1].x = -.2f - .1f * p;
                eSh[0].x = .4f * p; eSpine.y = -.5f * p;
            }
        }
        Apply();
        if (mocap != null) ApplyMocap(dt, spd, downTilt != 0, armsProc);
    }

    static readonly float[][] Frames = {
        new[]{0f,-.60f,-1.30f,.02f,.01f,0f}, new[]{.20f,-.40f,-1.55f,.22f,.08f,-.24f}, new[]{.30f,-.65f,-1.10f,.15f,.04f,-.12f},
        new[]{.46f,-1.62f,-.08f,-.32f,-.12f,.20f}, new[]{.55f,-1.58f,-.12f,-.30f,-.11f,.17f}, new[]{.78f,-.85f,-1.30f,.04f,.02f,-.04f}, new[]{1f,0f,-.15f,0f,0f,0f} };

    // applyLeadLeanPunch
    void LeadPunch(float p)
    {
        if (!punchActive || p > punchLast + .05f) { punchActive = true; punchStart = Mathf.Max(.001f, p); punchSerial++; punchArm = (punchSerial - 1) % 2; }
        punchLast = p;
        float t = Mathf.Clamp01(1 - p / punchStart);
        int k = 0; while (k < Frames.Length - 2 && t > Frames[k + 1][0]) k++;
        var a = Frames[k]; var b = Frames[k + 1];
        float r = Mathf.Clamp01((t - a[0]) / (b[0] - a[0])), ease = r * r * (3 - 2 * r);
        var q = new float[6]; for (int i = 0; i < 6; i++) q[i] = a[i] + (b[i] - a[i]) * ease;
        float w = Mathf.Min(1, t / .10f) * Mathf.Min(1, (1 - t) / .15f);
        int arm = punchArm; float sign = arm == 1 ? 1 : -1; int guard = 1 - arm;
        float Blend(float x, float y) => x + (y - x) * w;
        eSh[arm] = new Vector3(Blend(eSh[arm].x, q[1]), Blend(eSh[arm].y, 0), Blend(eSh[arm].z, -sign * .10f)); eEl[arm].x = Blend(eEl[arm].x, q[2]);
        eSh[guard].x = Blend(eSh[guard].x, -.85f); eSh[guard].z = Blend(eSh[guard].z, sign * .13f); eEl[guard].x = Blend(eEl[guard].x, -1.40f);
        eSpine.y += sign * q[3] * w; eHips.y += sign * q[4] * w; eSpine.x += q[5] * w; eHead.x -= q[5] * w * .35f;
    }

    // seated on a motorbike (Vehicles: sport 0, scooter 1, dirt 2): thighs forward, feet on the pegs or the floor,
    // hands on the bars; the procedural pose replaces the motion capture while riding
    public void Ride(float dt, int style, float lean)
    {
        if (!hips) return;
        dead = 0; punchActive = false;
        float thigh = style == 3 ? -.9f : style == 1 ? -1.42f : style == 0 ? -1.15f : -1.25f, knee = style == 3 ? 1.3f : style == 1 ? 1.45f : style == 0 ? 1.85f : 1.6f;
        float back = style == 3 ? .25f : style == 0 ? .55f : style == 2 ? .28f : .06f, arm = style == 3 ? -.4f : style == 0 ? -1.05f : style == 2 ? -1.15f : -1.0f;
        float splay = style == 3 ? .35f : .14f, armOut = style == 3 ? .12f : .3f, elbow = style == 3 ? -.12f : -.45f;   // 3: jet ski (knees apart, feet in the footwells)
        eRoot = Vector3.zero; rootY = 0; hipsY = .93f; spineY = .08f;
        eHips = new Vector3(0, 0, 0);
        eHp[0] = new Vector3(thigh, 0, splay); eHp[1] = new Vector3(thigh, 0, -splay);
        eKn[0].x = knee; eKn[1].x = knee;
        eSpine = new Vector3(back, 0, lean * .35f);
        eHead = new Vector3(-back * .7f, 0, -lean * .3f);
        eSh[0] = new Vector3(arm, 0, armOut); eSh[1] = new Vector3(arm, 0, -armOut);
        eEl[0].x = elbow; eEl[1].x = elbow;
        Apply();
        if (mocap != null) ApplyMocap(dt, 0, true, false);
    }

    static Quaternion Q(Vector3 e) =>
        Quaternion.AngleAxis(e.x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-e.y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(-e.z * Mathf.Rad2Deg, Vector3.forward);

    void Apply()
    {
        var hpPos = hips.localPosition; hpPos.y = restHipsY + (hipsY - .93f); hips.localPosition = hpPos; hips.localRotation = Q(eHips);
        if (spine) { var sp = spine.localPosition; sp.y = restSpineY + (spineY - .08f); spine.localPosition = sp; spine.localRotation = Q(eSpine); }
        if (headP) headP.localRotation = Q(eHead);
        for (int i = 0; i < 2; i++)
        {
            if (sh[i]) sh[i].localRotation = Q(eSh[i]);
            if (el[i]) el[i].localRotation = Q(eEl[i]);
            if (hp[i]) hp[i].localRotation = Q(eHp[i]);
            if (kn[i]) kn[i].localRotation = Q(eKn[i]);
        }
        if (pose) { pose.localRotation = Q(eRoot); var p = pose.localPosition; p.y = rootY + poseBaseY; pose.localPosition = p; }
    }

    public float poseBaseY;
}
