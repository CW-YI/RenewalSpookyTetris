#if UNITY_EDITOR
using Fusion;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class FusionConfigRuntimeMirror
{
    private const string SourcePath = "Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion";
    private const string RuntimePath = "Assets/Photon/Fusion/Resources/NetworkProjectConfigRuntime.asset";
    private const string GlobalAssetLabel = "FusionDefaultGlobal";

    static FusionConfigRuntimeMirror()
    {
        EditorApplication.delayCall += EnsureRuntimeMirror;
    }

    private static void EnsureRuntimeMirror()
    {
        if (FusionMppm.Status == FusionMppmStatus.VirtualInstance)
            return;

        var source = AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(SourcePath);
        if (source == null)
            return;

        var runtime = AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(RuntimePath);
        if (runtime != null)
        {
            RemoveGlobalAssetLabel(runtime);
            return;
        }

        runtime = Object.Instantiate(source);
        runtime.name = "NetworkProjectConfigRuntime";
        AssetDatabase.CreateAsset(runtime, RuntimePath);
        RemoveGlobalAssetLabel(runtime);
        AssetDatabase.SaveAssets();
        Debug.Log("[FusionConfigRuntimeMirror] Created MPPM-safe Fusion runtime config asset.");
    }

    private static void RemoveGlobalAssetLabel(NetworkProjectConfigAsset runtime)
    {
        string[] labels = AssetDatabase.GetLabels(runtime);
        int labelIndex = System.Array.IndexOf(labels, GlobalAssetLabel);
        if (labelIndex < 0)
            return;

        ArrayUtility.RemoveAt(ref labels, labelIndex);
        AssetDatabase.SetLabels(runtime, labels);
    }

    internal sealed class ImportWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (FusionMppm.Status == FusionMppmStatus.VirtualInstance)
                return;

            foreach (string path in importedAssets)
            {
                if (path != SourcePath)
                    continue;

                var source = AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(SourcePath);
                var runtime = AssetDatabase.LoadAssetAtPath<NetworkProjectConfigAsset>(RuntimePath);
                if (source == null || runtime == null)
                    return;

                EditorUtility.CopySerialized(source, runtime);
                runtime.name = "NetworkProjectConfigRuntime";
                EditorUtility.SetDirty(runtime);
                AssetDatabase.SaveAssets();
                return;
            }
        }
    }
}
#endif
