using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class GexPlay
{
    const string Flight="Assets/GEX/Sokol/SokolFlight.unity";
    static bool ownsOverride;
    static GexPlay()
    {
        if(UnityEngine.Application.isBatchMode)return;
        EditorApplication.delayCall+=Refresh;
        EditorSceneManager.activeSceneChangedInEditMode+=OnChanged;
        EditorSceneManager.sceneDirtied+=OnDirty;
        EditorApplication.playModeStateChanged+=OnState;
        AssemblyReloadEvents.beforeAssemblyReload+=Release;
    }
    static void OnChanged(Scene from,Scene to)=>Refresh();
    static void OnDirty(Scene scene){if(!EditorApplication.isPlayingOrWillChangePlaymode)Release();}
    static void OnState(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredEditMode)Refresh();
    }
    static void Release()
    {
        if(ownsOverride && AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==Flight)
            EditorSceneManager.playModeStartScene=null;
        ownsOverride=false;
    }
    static void Refresh()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        Release();
        var scene=SceneManager.GetActiveScene();
        if(EditorSceneManager.playModeStartScene || SceneManager.sceneCount!=1 || !scene.isLoaded ||
            scene.isDirty || scene.path!="Assets/Scenes/SampleScene.unity" || scene.rootCount!=3)return;
        foreach(var root in scene.GetRootGameObjects())
            if(root.name!="Main Camera" && root.name!="Directional Light" && root.name!="Global Volume")return;
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Flight);
        ownsOverride=true;
    }
    [MenuItem("GEX/Открыть полёт")]
    static void Open()
    {
        if(!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(Flight);
    }
}
