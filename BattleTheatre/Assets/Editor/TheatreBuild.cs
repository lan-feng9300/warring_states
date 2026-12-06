using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class TheatreBuild
{
    const string Stage = "Assets/Scenes/Field.unity";
    static TheatreBuild() { EditorApplication.delayCall += Prepare; }
    public static void Prepare()
    {
        var source = File.ReadAllText("../config/balance_battle_v01.json");
        const string target = "Assets/Resources/balance_battle_v01.json";
        if (!File.Exists(target) || source != File.ReadAllText(target))
        {
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText(target, source);
            AssetDatabase.ImportAsset(target);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Stage, true) };
    }

    [MenuItem("战国/构建野战试玩")]
    public static void Build()
    {
        Prepare();
        PlayerSettings.productName = "战国 · 河西列阵";
        PlayerSettings.companyName = "Warring States";
        PlayerSettings.defaultScreenWidth = 1440;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.warringstates.fieldtheatre");
        Directory.CreateDirectory("../artifacts/theatre");
        var r = BuildPipeline.BuildPlayer(new[] {Stage}, "../artifacts/theatre/河西列阵.app", BuildTarget.StandaloneOSX, BuildOptions.None);
        if (r.summary.result != BuildResult.Succeeded) throw new System.Exception(r.summary.result.ToString());
    }
}
