using UnityEngine;
using UnityEngine.Rendering;

// REFLECTIONS_V1 (same idea as js/reflections.js in the browser game): the city reflected in the sea and in wet streets.
// A second camera, mirrored under the street level (y = 0), renders the scene at reduced resolution into a texture
// every other frame. Streets sit at y = 0 and the sea a few centimetres lower, so the one picture serves both:
//   ViceCity/Water ripples it with its wave normal in place of the plain sky gradient;
//   ViceCity/Real uses it as the specular reflection of up-facing ground near street level, scaled by how glossy the
//   surface is (wet asphalt and puddles from Weather.Wet, which ViceCity/Real reads as _VCWet).
// Shader globals: _VCReflTex (the picture), _VCReflVP (world -> mirror clip space, so shaders project their own world
// position into it and a frame-old picture still lines up) and _VCReflOn (0 / 1).
// Off in Lite mode and on quality 0. The water plane is on layer 4 ("Water") so the mirror never draws it.
[RequireComponent(typeof(Camera))]
public class PlanarReflection : MonoBehaviour
{
    public const int WaterLayer = 4;
    public float planeY = 0f;
    static readonly float[] ScaleByQuality = { 0, .35f, .5f, .6f }, FarByQuality = { 0, 600, 1000, 1500 };
    static readonly int ReflTexId = Shader.PropertyToID("_VCReflTex"), ReflOnId = Shader.PropertyToID("_VCReflOn"), ReflVPId = Shader.PropertyToID("_VCReflVP");

    Camera cam, refl;
    RenderTexture rt;
    int frame;
    bool rendering;

    void Start()
    {
        cam = GetComponent<Camera>();
        var go = new GameObject("Reflection camera") { hideFlags = HideFlags.HideAndDontSave };
        refl = go.AddComponent<Camera>();
        refl.enabled = false;               // rendered by hand below
        Shader.SetGlobalFloat(ReflOnId, 0);
        Shader.SetGlobalTexture(ReflTexId, Texture2D.blackTexture);
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(ReflOnId, 0);
        if (rt) { rt.Release(); Destroy(rt); rt = null; }
    }

    void OnDestroy() { if (refl) Destroy(refl.gameObject); }

    // Render the mirror just before the main camera culls, so this frame's water and roads can use it.
    void OnPreCull()
    {
        if (rendering || refl == null) return;
        int q = Mathf.Clamp(GameState.quality, 0, 3);
        if (GameState.Lite || q == 0 || cam.transform.position.y < planeY + .3f)
        {
            Shader.SetGlobalFloat(ReflOnId, 0);
            return;
        }
        if ((frame++ & 1) == 1 && rt != null) return;   // every other frame: half the cost; projected by its own matrix, so it still lines up

        int w = Mathf.Max(64, (int)(cam.pixelWidth * ScaleByQuality[q])), h = Mathf.Max(64, (int)(cam.pixelHeight * ScaleByQuality[q]));
        if (rt == null || rt.width != w || rt.height != h)
        {
            if (rt) { rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24, cam.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default)
            { name = "VCReflection", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
        }

        refl.CopyFrom(cam);
        refl.enabled = false;
        refl.targetTexture = rt;
        refl.cullingMask = cam.cullingMask & ~(1 << WaterLayer);
        refl.farClipPlane = Mathf.Min(cam.farClipPlane, FarByQuality[q]);
        refl.clearFlags = CameraClearFlags.Skybox;
        refl.allowMSAA = false;

        // mirror the view in the plane y = planeY
        var plane = new Vector4(0, 1, 0, -planeY);
        var R = ReflectionMatrix(plane);
        refl.worldToCameraMatrix = cam.worldToCameraMatrix * R;
        // oblique near plane: nothing under the street level is drawn into the mirror
        var cp = CameraSpacePlane(refl, new Vector3(0, planeY + .04f, 0), Vector3.up);
        refl.projectionMatrix = cam.CalculateObliqueMatrix(cp);

        rendering = true;
        float shadowDist = QualitySettings.shadowDistance;
        QualitySettings.shadowDistance = 0;          // no second shadow pass
        Shader.SetGlobalFloat(ReflOnId, 0);          // ground inside the mirror doesn't sample the mirror
        Shader.SetGlobalTexture(ReflTexId, Texture2D.blackTexture);
        GL.invertCulling = true;                     // the mirrored view flips triangle winding
        refl.Render();
        GL.invertCulling = false;
        QualitySettings.shadowDistance = shadowDist;
        rendering = false;

        Shader.SetGlobalTexture(ReflTexId, rt);
        // xy/w of the plain projection (the oblique clip only changes depth); OpenGL-style, so uv = ndc * .5 + .5
        Shader.SetGlobalMatrix(ReflVPId, cam.projectionMatrix * refl.worldToCameraMatrix);
        Shader.SetGlobalFloat(ReflOnId, 1);
    }

    Vector4 CameraSpacePlane(Camera c, Vector3 pos, Vector3 normal)
    {
        var m = c.worldToCameraMatrix;
        var cpos = m.MultiplyPoint(pos);
        var cnormal = m.MultiplyVector(normal).normalized;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    static Matrix4x4 ReflectionMatrix(Vector4 p)
    {
        var m = Matrix4x4.identity;
        m.m00 = 1 - 2 * p.x * p.x; m.m01 = -2 * p.x * p.y; m.m02 = -2 * p.x * p.z; m.m03 = -2 * p.w * p.x;
        m.m10 = -2 * p.y * p.x; m.m11 = 1 - 2 * p.y * p.y; m.m12 = -2 * p.y * p.z; m.m13 = -2 * p.w * p.y;
        m.m20 = -2 * p.z * p.x; m.m21 = -2 * p.z * p.y; m.m22 = 1 - 2 * p.z * p.z; m.m23 = -2 * p.w * p.z;
        m.m30 = 0; m.m31 = 0; m.m32 = 0; m.m33 = 1;
        return m;
    }
}
