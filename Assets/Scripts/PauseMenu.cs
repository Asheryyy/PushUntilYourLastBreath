using UnityEngine;
using UnityEngine.SceneManagement;

// Esc pauses the match: Resume / Settings / Main menu.
public class PauseMenu : MonoBehaviour
{
    public string mainMenuScene = "MainMenu";
    public static bool Paused { get; private set; }

    bool showSettings;
    GameManager gm;

    void Awake()
    {
        gm = FindFirstObjectByType<GameManager>();
        GameSettings.Apply();
        SetPaused(false);
    }

    void OnDestroy() { if (Paused) SetPaused(false); }   // never leave the next scene frozen

    public void Open() { SetPaused(true); }   // gear button on the top bar

    void SetPaused(bool on)
    {
        Paused = on;
        Time.timeScale = on ? 0f : gm != null ? gm.Speed : 1f;   // resume at the fast-forward speed
        if (!on) showSettings = false;
    }

    void OnGUI()
    {
        GUI.depth = -10;   // draw above the HUD
        var e = Event.current;
        // Esc cancels unit placement first (GameManager handles that); otherwise it toggles the menu
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && (gm == null || !gm.IsPlacing))
        {
            if (Paused && showSettings) showSettings = false; else SetPaused(!Paused);
            e.Use();
        }
        if (!Paused) return;

        var panel = new Rect(Screen.width / 2f - 200, Screen.height / 2f - 170, 400, 340);
        if (showSettings) { if (GameSettings.DrawSettings(panel)) showSettings = false; return; }
        int pressed = GameSettings.DrawPause();
        if (pressed == 0) SetPaused(false);
        else if (pressed == 1) showSettings = true;
        else if (pressed == 2)
        {
            SetPaused(false);
            SceneManager.LoadScene(mainMenuScene);
        }
    }
}
