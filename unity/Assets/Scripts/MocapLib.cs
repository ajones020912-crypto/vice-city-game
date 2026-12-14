using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

// Motion-capture locomotion for the realistic (Rocketbox) characters: walk / jog / sprint cycles and a breathing
// idle from the Microsoft Rocketbox animation library (MIT), retargeted to the game rig by
// tools/unity-export/rb_anim.py and packed by pack_anims.py into StreamingAssets/World/ai/real/anims.json.
// Rotations are joint-local in glTF axes (the rig's rest rotations are identity); hip offsets are in metres.
public static class MocapLib
{
    [Serializable] public class Clip { public string name; public int fps; public float speed; public int frames; public string[] bones; public float[] rot; public float[] hip; }
    [Serializable] class Pack { public Clip[] clips; }

    public class Set { public Clip walk, jog, sprint, idle; public string[] bones; }
    static Task<Pack> task;
    static Set male, female;

    static async Task<Pack> Load()
    {
        using (var r = UnityWebRequest.Get(Application.streamingAssetsPath + "/World/ai/real/anims.json"))
        {
            var op = r.SendWebRequest();
            while (!op.isDone) await Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("anims.json missing"); return null; }
            var p = JsonUtility.FromJson<Pack>(r.downloadHandler.text);
            // glTF -> Unity (glTFast mirrors X): quaternion (x, -y, -z, w), position (-x, y, z)
            foreach (var c in p.clips)
            {
                for (int i = 0; i < c.rot.Length; i += 4) { c.rot[i + 1] = -c.rot[i + 1]; c.rot[i + 2] = -c.rot[i + 2]; }
                for (int i = 0; i < c.hip.Length; i += 3) c.hip[i] = -c.hip[i];
            }
            return p;
        }
    }

    public static async Task<Set> Get(bool isFemale)
    {
        if (task == null) task = Load();
        var p = await task;
        if (p == null) return null;
        if (male == null)
        {
            Clip C(string n) { foreach (var c in p.clips) if (c.name == n) return c; return null; }
            male = new Set { walk = C("m_walk"), jog = C("m_jog"), sprint = C("m_sprint"), idle = C("m_idle") };
            female = new Set { walk = C("f_walk"), jog = C("f_jog"), sprint = C("f_sprint"), idle = C("f_idle") };
            male.bones = male.walk.bones; female.bones = female.walk.bones;
        }
        return isFemale ? female : male;
    }

    // pose of a clip at normalized phase t (0..1, looping) -> rotations + hip offset
    public static void Sample(Clip c, float t, Quaternion[] q, out Vector3 hip)
    {
        float f = Mathf.Repeat(t, 1f) * c.frames;
        int i0 = (int)f % c.frames, i1 = (i0 + 1) % c.frames; float a = f - Mathf.Floor(f);
        int nb = c.bones.Length, o0 = i0 * nb * 4, o1 = i1 * nb * 4;
        var r = c.rot;
        for (int b = 0; b < nb; b++)
        {
            int k0 = o0 + b * 4, k1 = o1 + b * 4;
            float x1 = r[k1], y1 = r[k1 + 1], z1 = r[k1 + 2], w1 = r[k1 + 3];
            if (r[k0] * x1 + r[k0 + 1] * y1 + r[k0 + 2] * z1 + r[k0 + 3] * w1 < 0) { x1 = -x1; y1 = -y1; z1 = -z1; w1 = -w1; }
            float x = r[k0] + (x1 - r[k0]) * a, y = r[k0 + 1] + (y1 - r[k0 + 1]) * a, z = r[k0 + 2] + (z1 - r[k0 + 2]) * a, w = r[k0 + 3] + (w1 - r[k0 + 3]) * a;
            float n = 1f / Mathf.Sqrt(x * x + y * y + z * z + w * w);
            q[b] = new Quaternion(x * n, y * n, z * n, w * n);
        }
        var h = c.hip; int p0 = i0 * 3, p1 = i1 * 3;
        hip = new Vector3(h[p0] + (h[p1] - h[p0]) * a, h[p0 + 1] + (h[p1 + 1] - h[p0 + 1]) * a, h[p0 + 2] + (h[p1 + 2] - h[p0 + 2]) * a);
    }
}
