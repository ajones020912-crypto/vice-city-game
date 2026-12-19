using UnityEngine;

// Character dialogue. The lines, subtitles and voices live in the page (js/ped-talk.js, shared with the browser game);
// this is the thin C# side: bark a line of a given kind, and resolve "explicit|clean" cutscene text.
public static class Talk
{
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void VC_Bark(string kind, string who, string name);
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int VC_Swearing();
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void VC_Grunt(string kind, string who, float vol);

    static int cached = -1; static float checkedAt = -99;
    // refreshed every few seconds so the page's setting (VCTalk.swearing / ?clean) is picked up
    public static bool Swearing
    {
        get
        {
            if (cached < 0 || Time.realtimeSinceStartup - checkedAt > 5f)
            {
                checkedAt = Time.realtimeSinceStartup;
#if UNITY_WEBGL && !UNITY_EDITOR
                try { cached = VC_Swearing(); } catch { cached = 1; }
#else
                cached = 1;
#endif
            }
            return cached == 1;
        }
    }

    // kinds: hit carhit scared witness gang rage jacked idle me_wanted me_crash me_escape me_kill me_hurt
    public static void Bark(string kind, string who = null, string name = null)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try { VC_Bark(kind, who ?? kind, name ?? ""); } catch { }
#endif
    }

    // grunts and pain sounds (js/grunts.js): kinds effort, hit, hurt, die
    public static void Grunt(string kind, string who, float vol = 1f)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try { VC_Grunt(kind, who ?? "anon", vol); } catch { }
#endif
    }

    // "explicit text|clean text" -> the one to show (text without a '|' is shown as is)
    public static string Line(string t)
    {
        int i = t.IndexOf('|');
        return i < 0 ? t : (Swearing ? t.Substring(0, i) : t.Substring(i + 1));
    }
}
