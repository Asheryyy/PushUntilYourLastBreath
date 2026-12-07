using UnityEngine;
using UnityEngine.SceneManagement;

// Title screen (Play / Settings / Quit) -> Play opens the world map: pick a level, settings, mute,
// and the Rune board / Heroes / Upgrade buttons (not built yet).
public class MainMenu : MonoBehaviour
{
    public string firstLevel = "Map1";
    public static bool OpenMap;   // set before loading this scene to land on the world map (e.g. "Về Bản Đồ" after a match)
    bool showSettings, showMap;
    string toast; float toastUntil;

    void Awake()
    {
        Time.timeScale = 1f;
        GameSettings.Apply();
        showMap = OpenMap; OpenMap = false;
    }

    // Title art is laid out like the 1530x861 mock-up it was cut from (pixel positions in that image).
    const float RefW = 1530f, RefH = 861f;
    static readonly Rect BannerAt = new Rect(214, 35, 1045, 314), PanelAt = new Rect(505, 308, 496, 491);
    static readonly Rect[] Buttons = { new Rect(60, 58, 378, 80), new Rect(60, 165, 378, 80), new Rect(60, 272, 378, 80) };   // in MenuPanel pixels

    // World map (MapSelect.png pixels)
    static readonly Rect Gear = new Rect(162, 10, 66, 66), Sound = new Rect(254, 10, 66, 66), StartNode = new Rect(203, 560, 80, 78);
    static readonly Rect[] MapButtons = { new Rect(288, 775, 255, 175), new Rect(572, 775, 255, 175), new Rect(857, 775, 255, 175) };   // plaque + icon above it
    static readonly string[] MapButtonNames = { "Bảng Ngọc", "Tướng", "Nâng Cấp" };
    static readonly Vector2[] LockedNodes = { new Vector2(552, 291), new Vector2(430, 570), new Vector2(747, 503), new Vector2(899, 296), new Vector2(941, 411), new Vector2(1120, 460) };

    Texture2D banner, panelArt, mapArt;
    GUIStyle toastStyle;
    float unmutedVolume = 0.8f;

    // Clickable part of the menu / map art (see GameSettings.HotArt).
    static bool blocked;   // a panel (settings) is open on top: art underneath ignores the mouse
    static bool Hot(Texture2D tex, Rect at, Rect px, string key, float pop = 1.06f) { return GameSettings.HotArt(tex, at, px, key, pop, !blocked); }

    static Rect Fit(float w, float h)
    {
        float k = Mathf.Min(Screen.width / w, Screen.height / h);
        return new Rect((Screen.width - w * k) / 2f, (Screen.height - h * k) / 2f, w * k, h * k);
    }

    void Toast(string text) { toast = text; toastUntil = Time.unscaledTime + 1.8f; }

    void DrawTitle()
    {
        if (banner == null) { banner = Resources.Load<Texture2D>("UI/TitleBanner"); panelArt = Resources.Load<Texture2D>("UI/MenuPanel"); }
        var page = Fit(RefW, RefH); float k = page.width / RefW;
        System.Func<Rect, Rect> map = r => new Rect(page.x + r.x * k, page.y + r.y * k, r.width * k, r.height * k);
        GUI.DrawTexture(map(BannerAt), banner);
        var pr = map(PanelAt);
        GUI.DrawTexture(pr, panelArt);
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (!Hot(panelArt, pr, Buttons[i], "Menu" + i, 1.05f)) continue;
            if (i == 0) showMap = true;
            else if (i == 1) showSettings = true;
            else GameSettings.QuitGame();
        }
    }

    void DrawMap()
    {
        if (mapArt == null) mapArt = Resources.Load<Texture2D>("UI/MapSelect");
        GUI.color = new Color(0.06f, 0.05f, 0.05f);   // letterbox bars
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        var at = Fit(mapArt.width, mapArt.height); float k = at.width / mapArt.width;
        GUI.DrawTexture(at, mapArt);
        // wide screens: stretch the art's dark wooden edge strips over the side bars
        const float edge = 0.008f;
        GUI.color = new Color(0.35f, 0.3f, 0.28f);   // darker, so the stretched strips read as background
        GUI.DrawTextureWithTexCoords(new Rect(0, at.y, at.x + 1f, at.height), mapArt, new Rect(0, 0, edge, 1));
        GUI.DrawTextureWithTexCoords(new Rect(at.xMax - 1f, at.y, Screen.width - at.xMax + 1f, at.height), mapArt, new Rect(1 - edge, 0, edge, 1));
        GUI.color = Color.white;

        if (Hot(mapArt, at, StartNode, "Start", 1.12f)) SceneManager.LoadScene(firstLevel);
        for (int i = 0; i < LockedNodes.Length; i++)
            if (Hot(mapArt, at, new Rect(LockedNodes[i].x - 24, LockedNodes[i].y - 24, 48, 48), "Lock" + i, 1.1f)) Toast("Chưa mở khóa - hãy vượt qua màn trước");
        for (int i = 0; i < MapButtons.Length; i++)
            if (Hot(mapArt, at, MapButtons[i], "MapBtn" + i, 1.05f)) Toast(MapButtonNames[i] + ": sắp ra mắt");
        if (Hot(mapArt, at, Gear, "Gear", 1.1f)) showSettings = true;

        bool muted = GameSettings.Volume <= 0f;
        if (Hot(mapArt, at, Sound, "Sound", 1.1f))
        {
            if (muted) GameSettings.Volume = unmutedVolume > 0f ? unmutedVolume : 0.8f;
            else { unmutedVolume = GameSettings.Volume; GameSettings.Volume = 0f; }
        }
        if (muted && Event.current.type == EventType.Repaint)
        {   // red slash over the speaker
            var c = new Vector2(at.x + Sound.center.x * k, at.y + Sound.center.y * k);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-45f, c);
            GUI.color = new Color(0.85f, 0.15f, 0.1f);
            GUI.DrawTexture(new Rect(c.x - Sound.width * k * 0.45f, c.y - 3f, Sound.width * k * 0.9f, 6f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.matrix = m;
        }
    }

    void DrawToast()
    {
        if (toast == null || Time.unscaledTime > toastUntil) return;
        if (toastStyle == null) toastStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        toastStyle.fontSize = Mathf.Max(14, Screen.height / 30);
        GameSettings.Ink(toastStyle, new Color(1f, 0.93f, 0.78f));
        var size = toastStyle.CalcSize(new GUIContent(toast));
        var r = new Rect((Screen.width - size.x) / 2f - 24f, Screen.height * 0.45f, size.x + 48f, size.y + 20f);
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(r, toast, toastStyle);
    }

    void OnGUI()
    {
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            if (showSettings) showSettings = false; else if (showMap) showMap = false;
            e.Use();
        }

        blocked = showSettings;
        if (showMap) DrawMap(); else if (!showSettings) DrawTitle();
        if (showSettings && GameSettings.DrawSettings(default)) showSettings = false;
        DrawToast();
    }
}
