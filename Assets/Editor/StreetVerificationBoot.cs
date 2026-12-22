using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad]
internal static class StreetVerificationBoot
{
    static StreetVerificationBoot() { EditorApplication.delayCall+=Run; EditorApplication.playModeStateChanged+=Mode; }
    private static void Run()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Temp/BuildAndVerifyStreet"))return;
        File.Delete("Temp/BuildAndVerifyStreet");
        if(!File.Exists("Assets/Scenes/Street.unity")) StreetSceneBuilder.Build();
        else EditorSceneManager.OpenScene("Assets/Scenes/WinterPotionShop.unity");
        SessionState.SetInt("MarketingQA",1);EditorApplication.EnterPlaymode();
    }
    private static void Mode(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredEditMode)return;
        int pass=SessionState.GetInt("MarketingQA",0);
        if(pass==2)EditorApplication.delayCall+=EditorApplication.EnterPlaymode;
        if(pass==3){SessionState.SetInt("MarketingQA",0);EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");}
    }
}