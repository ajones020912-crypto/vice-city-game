using UnityEngine;

// Full-screen ACES filmic tone mapping (the curve three.js uses), so colours match the browser game.
[RequireComponent(typeof(Camera))]
public class Tonemap : MonoBehaviour
{
    public float exposure = 1f;
    Material mat;

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null)
        {
            var sh = Shader.Find("Hidden/ViceCity/Tonemap");
            if (sh == null) { Graphics.Blit(src, dst); return; }
            mat = new Material(sh);
        }
        mat.SetFloat("_Exposure", exposure);
        Graphics.Blit(src, dst, mat);
    }
}
