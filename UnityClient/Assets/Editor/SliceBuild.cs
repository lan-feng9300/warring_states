using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
public static class SliceBuild
{
    const string Stage="Assets/Scenes/Bootstrap.unity";
    const string Field="Assets/Scenes/Field.unity";
    static SliceBuild(){ EditorApplication.delayCall+=Prepare; }
    [MenuItem("Campaign/Prepare Bootstrap")]
    public static void Prepare()
    {
        Directory.CreateDirectory("Assets/Resources");
        foreach(var file in new[]{"campaign_v01.json","realms29.json","balance_battle_v01.json"}){
        string source=Path.GetFullPath("../config/"+file);
        string target="Assets/Resources/"+file;
        if(File.ReadAllText(source)!=(File.Exists(target)?File.ReadAllText(target):"")){
            File.Copy(source,target,true); AssetDatabase.ImportAsset(target);
        }
        }
        if(!File.Exists(Stage)){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene,Stage);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Stage,true),new EditorBuildSettingsScene(Field,true)};
        PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
        PlayerSettings.productName="战国 · 强国之路 · 行军令 0.11.3";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.warringstates.campaign.march.v0113");
        PlayerSettings.bundleVersion="0.11.3";
        PlayerSettings.defaultScreenWidth=1440; PlayerSettings.defaultScreenHeight=810;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
    }
    public static void Build(){
        BuildTo("../artifacts/player/战国-强国之路-行军令-0.11.3.app");
    }
    public static void BuildHighlights()=>BuildTo("../artifacts/player/战国-战场高光.app");
    public static void BuildGateFour(){
        BuildTo("../artifacts/player/战国-强国之路-Gate4.app");
    }
    public static void BuildGateThree(){
        BuildTo("../artifacts/player/战国-强国之路-Gate3.app");
    }
    public static void BuildGateTwo(){
        BuildTo("../artifacts/player/战国-强国之路-Gate2.app");
    }
    public static void BuildGateOne(){
        BuildTo("../artifacts/player/战国-强国之路-Gate1.app");
    }
    static void BuildTo(string path){
        Prepare();
        var report=BuildPipeline.BuildPlayer(new[]{Stage,Field},path,BuildTarget.StandaloneOSX,BuildOptions.Development);
        if(report.summary.result!=BuildResult.Succeeded)throw new System.Exception(report.summary.result.ToString());
    }
}
