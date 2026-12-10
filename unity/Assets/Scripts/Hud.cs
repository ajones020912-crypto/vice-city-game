using UnityEngine;

// Minimal HUD while the full browser-game HUD is ported: get-in prompt, vehicle name and speed in MPH.
public class Hud : MonoBehaviour
{
    GUIStyle big, small;

    void OnGUI()
    {
        var v = Vehicles.Instance;
        if (v == null || (WorldLoader.Instance != null && !WorldLoader.Instance.Ready)) return;
        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.LowerCenter };
            big.normal.textColor = Color.white; small.normal.textColor = Color.white;
        }
        float w = Screen.width, h = Screen.height;
        if (v.PlayerCar != null)
        {
            int mph = Mathf.RoundToInt(v.PlayerCar.sim.Speed * 2.237f);
            Shadowed(new Rect(w - 260, h - 110, 230, 50), mph + " MPH", big);
            Shadowed(new Rect(w - 260, h - 60, 230, 30), v.PlayerCar.sim.t.name, new GUIStyle(small) { alignment = TextAnchor.LowerRight });
            Shadowed(new Rect(0, h - 40, w, 30), "W/S throttle · A/D steer · Space handbrake · E get out", small);
        }
        else if (v.NearCar != null)
            Shadowed(new Rect(0, h - 90, w, 30), "Press E to get in the " + v.NearCar.sim.t.name, small);
    }

    static void Shadowed(Rect r, string text, GUIStyle s)
    {
        var c = s.normal.textColor;
        s.normal.textColor = new Color(0, 0, 0, .7f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
        s.normal.textColor = c;
        GUI.Label(r, text, s);
    }
}
