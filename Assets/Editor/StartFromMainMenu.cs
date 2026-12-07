using UnityEditor;
using UnityEditor.SceneManagement;

// Pressing Play in the editor always starts at the main menu, like the built game (first scene in Build Settings).
[InitializeOnLoad]
static class StartFromMainMenu
{
    static StartFromMainMenu()
    {
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
    }
}
