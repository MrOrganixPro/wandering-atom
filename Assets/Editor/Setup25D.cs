using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-time project setup for the 2.5D look, run automatically when the editor loads scripts
/// (and from Pendulum > Setup 2.5D Rendering):
///  - the URP asset renders with a Universal (3D) renderer instead of the 2D renderer, so the
///    game's 3D meshes are lit and post-processing (bloom) runs;
///  - the shaders the game builds its materials from at runtime are always included in builds
///    (nothing references them from an asset, so a build would otherwise strip them).
/// Safe to run again: it only changes what isn't set up yet.
/// </summary>
[InitializeOnLoad]
static class Setup25D
{
    const string RendererPath = "Assets/Settings/UniversalRenderer.asset";
    static readonly string[] RuntimeShaders =
    {
        "Universal Render Pipeline/Simple Lit",
        "Universal Render Pipeline/Unlit",
    };

    // The check needs the asset database, so it runs once per editor session, not after every script reload.
    const string CheckedKey = "Pendulum.Setup25D.Checked";

    static Setup25D() => EditorApplication.delayCall += () =>
    {
        if (SessionState.GetBool(CheckedKey, false)) return;
        Run(false);
        SessionState.SetBool(CheckedKey, true);
    };

    [MenuItem("Pendulum/Setup 2.5D Rendering")]
    static void RunFromMenu() => Run(true);

    static void Run(bool verbose)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        bool changed = SwitchRenderer(verbose) | IncludeShaders();
        if (changed) AssetDatabase.SaveAssets();
        else if (verbose) Debug.Log("2.5D rendering is already set up.");
    }

    /// <summary>Every URP asset in the project (the one in use may be set per quality level, not in Graphics settings).</summary>
    static bool SwitchRenderer(bool verbose)
    {
        bool changed = false;
        foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (pipeline != null) changed |= SwitchRenderer(pipeline);
        }
        if (!changed && verbose && AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Length == 0)
            Debug.LogWarning("Setup 2.5D: no URP asset found in the project.");
        return changed;
    }

    static bool SwitchRenderer(UniversalRenderPipelineAsset pipeline)
    {
        var so = new SerializedObject(pipeline);
        var list = so.FindProperty("m_RendererDataList");
        if (list == null || list.arraySize == 0) return false;
        var current = list.GetArrayElementAtIndex(0).objectReferenceValue;
        if (current is UniversalRendererData) return false;

        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AssetDatabase.CreateAsset(data, RendererPath);
        }
        list.GetArrayElementAtIndex(0).objectReferenceValue = data;
        so.FindProperty("m_DefaultRendererIndex").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
        Debug.Log("Setup 2.5D: " + pipeline.name + " now uses the Universal (3D) renderer (" + RendererPath + "). " +
                  "The old Renderer2D asset is left in place, unused.");
        return true;
    }

    static bool IncludeShaders()
    {
        var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
        if (gs == null) return false;
        var so = new SerializedObject(gs);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return false;
        bool changed = false;
        foreach (string name in RuntimeShaders)
        {
            Shader sh = Shader.Find(name);
            if (sh == null) continue;
            bool has = false;
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { has = true; break; }
            if (has) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            changed = true;
        }
        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("Setup 2.5D: added the runtime 3D shaders to Always Included Shaders.");
        }
        return changed;
    }
}
