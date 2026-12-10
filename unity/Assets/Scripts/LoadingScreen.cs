using UnityEngine;

// Simple overlay shown while the first world tiles stream in.
public class LoadingScreen : MonoBehaviour
{
    static LoadingScreen instance;
    GUIStyle style;

    public static void Show()
    {
        if (instance) return;
        instance = new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
    }

    public static void Hide()
    {
        if (instance) Destroy(instance.gameObject);
        instance = null;
    }

    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 28, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(1f, .55f, .8f);
        }
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        int dots = (int)(Time.realtimeSinceStartup * 2) % 4;
        GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "VICE CITY\n<size=16>Loading the city" + new string('.', dots) + "</size>", style);
    }
}
