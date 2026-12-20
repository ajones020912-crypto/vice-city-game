using UnityEngine;

// Full-screen post: optional bloom (bright-pass, 5-level down/up chain) then ACES filmic tone mapping
// (the curve three.js uses) and, in the realistic look, a light filmic grade and vignette.
[RequireComponent(typeof(Camera))]
public class Tonemap : MonoBehaviour
{
    public float exposure = 1f;
    public float bloom = 0f, threshold = 1.1f, grade = 0f, vignette = 0f, sharpen = 0f;
    Material mat;
    readonly RenderTexture[] chain = new RenderTexture[6];

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null)
        {
            var sh = Shader.Find("Hidden/ViceCity/Tonemap");
            if (sh == null) { Graphics.Blit(src, dst); return; }
            mat = new Material(sh);
        }
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_Grade", grade);
        mat.SetFloat("_Vignette", vignette);
        mat.SetFloat("_Sharpen", sharpen);
        RenderTexture bloomTex = null;
        if (bloom > 0)
        {
            mat.SetFloat("_Threshold", threshold);
            int w = src.width / 2, h = src.height / 2, n = 0;
            var fmt = src.format;
            for (; n < chain.Length && w >= 8 && h >= 8; n++, w /= 2, h /= 2)
            {
                chain[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                chain[n].filterMode = FilterMode.Bilinear;
                Graphics.Blit(n == 0 ? src : chain[n - 1], chain[n], mat, n == 0 ? 1 : 2);
            }
            for (int i = n - 1; i > 0; i--) Graphics.Blit(chain[i], chain[i - 1], mat, 3);
            bloomTex = chain[0];
            for (int i = 1; i < n; i++) { RenderTexture.ReleaseTemporary(chain[i]); chain[i] = null; }
        }
        mat.SetTexture("_BloomTex", bloomTex ? (Texture)bloomTex : Texture2D.blackTexture);
        mat.SetFloat("_Bloom", bloomTex ? bloom : 0);
        Graphics.Blit(src, dst, mat, 0);
        if (bloomTex) { RenderTexture.ReleaseTemporary(bloomTex); chain[0] = null; }
    }
}
