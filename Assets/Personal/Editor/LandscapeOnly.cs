using UnityEditor;
using UnityEngine;

/// <summary>
/// The game is landscape-only: phones and tablets may turn between the two landscape sides, never upright (Android APK,
/// iOS). On the web the page cannot lock it; <c>SkiSafe.RotateCard</c> asks the player to turn the phone instead.
/// Applied on every editor load (settings live in ProjectSettings, which is never hand-edited).
/// </summary>
[InitializeOnLoad]
static class LandscapeOnly
{
    static LandscapeOnly()
    {
        if (PlayerSettings.defaultInterfaceOrientation == UIOrientation.AutoRotation
            && PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight
            && !PlayerSettings.allowedAutorotateToPortrait && !PlayerSettings.allowedAutorotateToPortraitUpsideDown) return;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        Debug.Log("[SkiSafe] build: orientation set to landscape only");
    }
}
