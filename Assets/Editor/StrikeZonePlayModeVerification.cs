using UnityEditor;
using UnityEditor.SceneManagement;

public static class StrikeZonePlayModeVerification
{
    [MenuItem("Tools/Strike Zone/Run 8-Pin Play Mode Verification")]
    public static void RunPlayModeVerification()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new System.InvalidOperationException("Exit Play Mode before starting verification.");

        EditorPrefs.DeleteKey("StrikeZone.PlayModeVerificationRequested");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        EditorPrefs.SetBool("StrikeZone.PlayModeVerificationRequested", true);
        EditorApplication.isPlaying = true;
    }
}
