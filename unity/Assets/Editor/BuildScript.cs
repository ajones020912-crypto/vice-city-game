using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Command-line build used by GitHub Actions (GameCI calls BuildScript.BuildWebGL). It makes sure there is a scene
// to build (the starter scene is filled in at runtime by ViceCityBootstrap), sets WebGL options that work on any
// static host (gzip with a decompression fallback, so Render needs no special headers) and builds the WebGL player.
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Vice City/Build WebGL")]
    public static void BuildWebGL()
    {
        string output = Arg("-customBuildPath") ?? "Build/WebGL";

        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.productName = "Vice City 3D";
        PlayerSettings.companyName = "Vice City 3D";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        // full-window page carrying the browser game's HTML HUD (Assets/WebGLTemplates/ViceCity)
        PlayerSettings.WebGL.template = "PROJECT:ViceCity";

        // Phones (Safari above all) give pages a small call stack. Unity's default exception handling routes every
        // call that can throw through a JavaScript trampoline (invoke_*), which multiplies stack use and crashed
        // on iPhone with "Maximum call stack size exceeded". Use the browser's native WebAssembly exceptions where
        // this Unity version offers them, only explicitly thrown exceptions otherwise, and keep function names in
        // the wasm so a crash report says where it happened. Set by reflection: the names vary across versions.
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        SetWebGL("wasm2023", true);
        SetWebGL("debugSymbolMode", "Embedded");
        // Memory: start with a small heap and grow on demand instead of reserving ~600 MB at page load
        // (phones refuse or kill pages that grab that much up front); allow growth up to 2 GB on desktop.
        SetWebGL("initialMemorySize", 64);
        SetWebGL("memoryGrowthMode", "Geometric");
        SetWebGL("maximumMemorySize", 2048);
        SetWebGL("geometricMemoryGrowthStep", 0.2f);
        SetWebGL("geometricMemoryGrowthCap", 96);

        // The starter scene is built entirely in code, so the build can't see which engine parts it uses:
        // keep the engine code (colliders that CreatePrimitive adds) and always include the default shader.
        PlayerSettings.stripEngineCode = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
        AlwaysIncludeShader("Standard");
        // keep imported mesh data on the CPU (glTFast frees it by default): cars dent by moving their vertices
        {
            var wt = UnityEditor.Build.NamedBuildTarget.WebGL;
            var defs = PlayerSettings.GetScriptingDefineSymbols(wt);
            if (!defs.Contains("GLTFAST_KEEP_MESH_DATA")) PlayerSettings.SetScriptingDefineSymbols(wt, string.IsNullOrEmpty(defs) ? "GLTFAST_KEEP_MESH_DATA" : defs + ";GLTFAST_KEEP_MESH_DATA");
        }

        // Match the browser game's rendering: linear lighting (three.js linear workflow + sRGB output), WebGL 2
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

        // Shaders only looked up by name at runtime: the ported sky/water, the tone-mapping pass and glTFast's
        // materials for the streamed world tiles. glTFast picks keyword variants per material, so save one
        // material per combination in Resources to make sure each variant is compiled into the build.
        AlwaysIncludeShader("ViceCity/Sky");
        AlwaysIncludeShader("ViceCity/Water");
        AlwaysIncludeShader("Hidden/ViceCity/Tonemap");
        AlwaysIncludeShader("ViceCity/Lamp");
        AlwaysIncludeShader("ViceCity/FX");
        AlwaysIncludeShader("ViceCity/Real");
        AlwaysIncludeShader("ViceCity/SkyHDRI");
        AlwaysIncludeShader("ViceCity/Foliage");
        AlwaysIncludeShader("ViceCity/Grass");
        AlwaysIncludeShader("ViceCity/Decal");
        AlwaysIncludeShader("ViceCity/Rain");
        AlwaysIncludeShader("ViceCity/Bolt");
        AlwaysIncludeShader("ViceCity/Neon");   // NIGHT_LIGHTS_V1
        AlwaysIncludeShader("ViceCity/Glow");
        MakeGltfVariantMaterials();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });

        Debug.Log($"WebGL build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors -> {output}");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    static void MakeGltfVariantMaterials()
    {
        const string dir = "Assets/Resources/GltfVariants";
        Directory.CreateDirectory(dir);
        string[] alpha = { null, "_ALPHATEST_ON", "_ALPHABLEND_ON" };
        int n = 0;
        var pbr = Shader.Find("glTF/PbrMetallicRoughness");
        if (pbr != null)
            for (int mask = 0; mask < 16; mask++)
                foreach (var a in alpha)
                {
                    var m = new Material(pbr);
                    if ((mask & 1) != 0) m.EnableKeyword("_EMISSION");
                    if ((mask & 2) != 0) m.EnableKeyword("_TEXTURE_TRANSFORM");
                    if ((mask & 4) != 0) m.EnableKeyword("_METALLICGLOSSMAP");
                    if ((mask & 8) != 0) m.EnableKeyword("_NORMALMAP");
                    if (a != null) m.EnableKeyword(a);
                    AssetDatabase.CreateAsset(m, $"{dir}/pbr_{n++}.mat");
                }
        else Debug.LogError("glTF/PbrMetallicRoughness shader not found");
        var unlit = Shader.Find("glTF/Unlit");
        if (unlit != null)
            for (int tt = 0; tt < 2; tt++)
                foreach (var a in alpha)
                {
                    var m = new Material(unlit);
                    if (tt == 1) m.EnableKeyword("_TEXTURE_TRANSFORM");
                    if (a != null) m.EnableKeyword(a);
                    AssetDatabase.CreateAsset(m, $"{dir}/unlit_{n++}.mat");
                }
        else Debug.LogError("glTF/Unlit shader not found");
        // PalmField draws with GPU instancing from runtime materials; a saved instanced material keeps the
        // shader's instancing variants in the build (they are stripped when no material uses them)
        var foliage = Shader.Find("ViceCity/Foliage");
        if (foliage != null)
            for (int f = 0; f < 2; f++)
            {
                var m = new Material(foliage) { enableInstancing = true };
                m.SetFloat("_Frond", f);
                AssetDatabase.CreateAsset(m, $"{dir}/foliage_{f}.mat");
            }
        else Debug.LogError("ViceCity/Foliage shader not found");
        // GrassField draws instanced too: keep the grass shader's instancing variants the same way
        var grass = Shader.Find("ViceCity/Grass");
        if (grass != null) AssetDatabase.CreateAsset(new Material(grass) { enableInstancing = true }, $"{dir}/grass.mat");
        else Debug.LogError("ViceCity/Grass shader not found");
        AssetDatabase.SaveAssets();
        Debug.Log($"Created {n} glTF variant materials");
    }

    static void SetWebGL(string prop, object value)
    {
        var p = typeof(PlayerSettings.WebGL).GetProperty(prop, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
        if (p == null || !p.CanWrite) { UnityEngine.Debug.Log("[Build] PlayerSettings.WebGL." + prop + " not available"); return; }
        try
        {
            object v = value is string sv && p.PropertyType.IsEnum ? System.Enum.Parse(p.PropertyType, sv) : System.Convert.ChangeType(value, p.PropertyType);
            p.SetValue(null, v); UnityEngine.Debug.Log("[Build] PlayerSettings.WebGL." + prop + " = " + v);
        }
        catch (System.Exception e) { UnityEngine.Debug.Log("[Build] could not set " + prop + ": " + e.Message); }
    }

    static void AlwaysIncludeShader(string name)
    {
        var shader = Shader.Find(name);
        if (shader == null) { Debug.LogWarning($"Shader {name} not found"); return; }
        var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
        if (gs == null) { Debug.LogWarning("GraphicsSettings asset not found"); return; }
        var so = new SerializedObject(gs);
        var list = so.FindProperty("m_AlwaysIncludedShaders");
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
        list.InsertArrayElementAtIndex(list.arraySize);
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
    }

    static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
