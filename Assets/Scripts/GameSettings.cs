using UnityEngine;

// Settings shared by the main menu and the in-game pause menu.
public static class GameSettings
{
    const string VolumeKey = "volume", MusicKey = "music", EffectsKey = "effects";

    public static float Volume
    {
        get { return PlayerPrefs.GetFloat(VolumeKey, 0.8f); }
        set { value = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, value); AudioListener.volume = value; }
    }

    // Background music level; read it from the music AudioSource once the game has music.
    public static float Music
    {
        get { return PlayerPrefs.GetFloat(MusicKey, 0.6f); }
        set { value = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, value); MusicPlayer.SetVolume(value); }
    }

    // Sound effects level (swords, shields, spells, cannons...).
    public static float Effects
    {
        get { return PlayerPrefs.GetFloat(EffectsKey, 0.8f); }
        set { value = Mathf.Clamp01(value); PlayerPrefs.SetFloat(EffectsKey, value); MusicPlayer.SetEffectsVolume(value); }
    }

    public static void Apply() { AudioListener.volume = Volume; }

    // Same colour in every state: GUI.Label switches to the skin's hover colour under the mouse,
    // which turned both the shadow and the text light grey (blurry doubled text).
    public static void Ink(GUIStyle s, Color c) { s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = c; }

    public static void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- settings panel (art from Resources/UI) ----------
    // Positions are pixels in SettingsPanel.png (1076 x 833, three slider rows): x, y from the top.
    // The other panels (pause, win/lose, guide) are 1076 x 737.
    const float ArtW = 1076f, ArtH = 737f, SetH = 833f;
    const float KnobX0 = 475f, KnobRange = 337.5f, RowStep = 96f;   // knob centre x at 0% / span to 100%; second row is 96 px lower
    const float TrackY = 311.5f, FillX = 459f, FillY = 299f, FillH = 29f, FillCapW = 13f;
    static readonly Rect PercentText = new Rect(870, 296, 100, 32), BackButton = new Rect(184, 629, 316, 96), QuitButton = new Rect(584, 629, 326, 96);
    static Texture2D panelTex, fillTex, knobTex;
    static GUIStyle percentStyle;

    static Rect Px(Rect art, float x, float y, float w, float h) { float k = art.width / ArtW; return new Rect(art.x + x * k, art.y + y * k, w * k, h * k); }

    // Settings panel (sound + music sliders, back, quit), centred on screen over a dimmed backdrop.
    // Returns true when "Quay Lại" is pressed.
    public static bool DrawSettings(Rect unused)
    {
        if (panelTex == null)
        {
            panelTex = Resources.Load<Texture2D>("UI/SettingsPanel");
            fillTex = Resources.Load<Texture2D>("UI/SliderFill");
            knobTex = Resources.Load<Texture2D>("UI/Knob");
        }
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float w = Mathf.Min(Screen.width * 0.7f, Screen.height * 0.9f * ArtW / SetH, ArtW);
        var art = new Rect((Screen.width - w) / 2f, (Screen.height - w * SetH / ArtW) / 2f, w, w * SetH / ArtW);
        if (panelTex != null) GUI.DrawTexture(art, panelTex);

        if (percentStyle == null) percentStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
        percentStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(28f * art.width / ArtW));
        float v = Slider(art, 0, Volume); if (!Mathf.Approximately(v, Volume)) Volume = v;
        float m = Slider(art, 1, Music); if (!Mathf.Approximately(m, Music)) Music = m;
        float fx = Slider(art, 2, Effects); if (!Mathf.Approximately(fx, Effects)) Effects = fx;

        if (HotArt(panelTex, art, QuitButton, "SetQuit", 1.05f, true)) QuitGame();
        return HotArt(panelTex, art, BackButton, "SetBack", 1.05f, true);
    }

    // ---------- art panels (pause, win/lose, guide): settings frame with its own title, art buttons ----------
    // All share SettingsPanel.png's layout: positions below are pixels in that 1076 x 737 art.
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> tex = new System.Collections.Generic.Dictionary<string, Texture2D>();
    static GUIStyle artText;

    static Texture2D Tex(string name)
    {
        Texture2D t;
        if (!tex.TryGetValue(name, out t) || t == null) tex[name] = t = Resources.Load<Texture2D>("UI/" + name);
        return t;
    }

    // Dims the screen and draws the named panel centred; returns its screen rect (pass it to ArtButton / ArtText).
    public static Rect BeginPanel(string panel)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float w = Mathf.Min(Screen.width * 0.7f, Screen.height * 0.85f * ArtW / ArtH, ArtW);
        var art = new Rect((Screen.width - w) / 2f, (Screen.height - w * ArtH / ArtW) / 2f, w, w * ArtH / ArtW);
        GUI.DrawTexture(art, Tex(panel));
        return art;
    }

    // ---------- button micro-animation (menu, map, panels) ----------
    static readonly System.Collections.Generic.Dictionary<string, Vector2> anim = new System.Collections.Generic.Dictionary<string, Vector2>();   // x = hover, y = press
    static string pressedKey;
    static Texture2D glowTex;

    // Mouse handling for an art button: click = released over the button it was pressed on.
    // hover / press come back eased 0..1 (they glide in and out instead of snapping).
    public static bool Hover(string key, Rect hit, bool enabled, out float hover, out float press)
    {
        var e = Event.current;
        bool over = enabled && hit.Contains(e.mousePosition), clicked = false;
        if (over && e.type == EventType.MouseDown && e.button == 0) { pressedKey = key; e.Use(); }
        else if (e.type == EventType.MouseUp && e.button == 0 && pressedKey == key) { pressedKey = null; clicked = over; e.Use(); }
        Vector2 a;
        anim.TryGetValue(key, out a);
        if (e.type == EventType.Repaint)
        {   // unscaled: menus animate while the game is paused
            float dt = Time.unscaledDeltaTime;
            a.x = Mathf.MoveTowards(a.x, over ? 1f : 0f, dt * 6f);
            a.y = Mathf.MoveTowards(a.y, over && pressedKey == key ? 1f : 0f, dt * 14f);
            anim[key] = a;
        }
        hover = a.x * a.x * (3f - 2f * a.x);
        press = a.y * a.y * (3f - 2f * a.y);
        return clicked;
    }

    // r scaled by s about its centre, then moved down by dy.
    public static Rect Scaled(Rect r, float s, float dy)
    {
        return new Rect(r.center.x - r.width * s / 2f, r.center.y - r.height * s / 2f + dy, r.width * s, r.height * s);
    }

    // Soft warm halo behind a hovered button.
    public static void Glow(Rect r, float amount)
    {
        if (amount <= 0.001f) return;
        if (glowTex == null)
        {
            glowTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Mathf.Clamp01(new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f);
                    glowTex.SetPixel(x, y, new Color(1f, 1f, 1f, (1f - d) * (1f - d)));
                }
            glowTex.Apply();
        }
        GUI.color = new Color(1f, 0.82f, 0.45f, 0.55f * amount);
        GUI.DrawTexture(Scaled(r, 1.3f, 0f), glowTex);
        GUI.color = Color.white;
    }

    // Clickable area 'px' of an art texture drawn at 'at' (screen). True when clicked.
    // Hover lifts a soft-edged cut-out of that part (Resources/UI/Hover/<key>, centred on px) up to 'pop' larger,
    // with a glow and drop shadow, easing in and out; pressing sinks it back.
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> cuts = new System.Collections.Generic.Dictionary<string, Texture2D>();
    public static bool HotArt(Texture2D tex, Rect at, Rect px, string key, float pop, bool enabled)
    {
        float k = at.width / tex.width;
        var r = new Rect(at.x + px.x * k, at.y + px.y * k, px.width * k, px.height * k);
        float h, p;
        bool clicked = Hover(key, r, enabled, out h, out p);
        if (Event.current.type != EventType.Repaint || h + p < 0.001f) return clicked;
        Texture2D cut;
        if (!cuts.TryGetValue(key, out cut)) cuts[key] = cut = Resources.Load<Texture2D>("UI/Hover/" + key);
        float s = 1f + (pop - 1f) * h - 0.04f * p;
        var size = cut != null ? new Vector2(cut.width, cut.height) * k : r.size;
        var d = Scaled(new Rect(r.center - size / 2f, size), s, r.height * (0.02f * p - 0.04f * h));
        Glow(d, h);
        if (cut == null)
        {   // no cut-out: old behaviour (crop of the art)
            GUI.DrawTextureWithTexCoords(d, tex, new Rect(px.x / tex.width, 1f - px.yMax / tex.height, px.width / tex.width, px.height / tex.height));
            return clicked;
        }
        GUI.color = new Color(0f, 0f, 0f, 0.4f * h);
        GUI.DrawTexture(new Rect(d.x, d.y + r.height * 0.07f, d.width, d.height), cut);
        GUI.color = Color.white;
        GUI.DrawTexture(d, cut);
        return clicked;
    }

    // 460 x 84 art button centred horizontally at art y; brown or red. True when clicked.
    // Hover: lifts, grows a little, glows and fades into the bright art; press: sinks back.
    public static bool ArtButton(Rect art, float y, string label, bool red)
    {
        var r = Px(art, 308, y, 460, 84);
        float h, p;
        bool clicked = Hover(label, r, true, out h, out p);
        if (Event.current.type != EventType.Repaint) return clicked;
        float s = 1f + 0.04f * h - 0.05f * p, cap = 40f * art.width / ArtW * s;
        var d = Scaled(r, s, r.height * (0.04f * p - 0.05f * h));
        string tex = red ? "BtnRed" : "BtnBrown";
        Glow(d, h);
        if (h > 0.001f) { GUI.color = new Color(0f, 0f, 0f, 0.35f * h); ThreeSlice(new Rect(d.x, d.y + r.height * 0.08f, d.width, d.height), Tex(tex), cap); }
        GUI.color = Color.white;
        ThreeSlice(d, Tex(tex), cap);
        if (h > 0.001f) { GUI.color = new Color(1f, 1f, 1f, h); ThreeSlice(d, Tex(tex + "Hover"), cap); GUI.color = Color.white; }
        ScreenText(new Rect(d.x, d.y - 2f * art.width / ArtW, d.width, d.height), label, 34f * art.width / ArtW * s, new Color(1f, 0.93f, 0.78f), TextAnchor.MiddleCenter);
        return clicked;
    }

    // Shadowed, word-wrapped text in an art-pixel rect; size is in art pixels too.
    public static void ArtText(Rect art, Rect px, string text, int size, Color color, TextAnchor anchor)
    {
        ScreenText(Px(art, px.x, px.y, px.width, px.height), text, size * art.width / ArtW, color, anchor);
    }

    static void ScreenText(Rect r, string text, float size, Color color, TextAnchor anchor)
    {
        if (artText == null) artText = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, clipping = TextClipping.Overflow, richText = true };
        artText.fontSize = Mathf.Max(11, Mathf.RoundToInt(size));
        artText.alignment = anchor;
        Ink(artText, new Color(0f, 0f, 0f, 0.6f));
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, artText);
        Ink(artText, color);
        GUI.Label(r, text, artText);
    }

    // Returns the pressed button: 0 = resume, 1 = settings, 2 = main menu, -1 = none.
    public static int DrawPause()
    {
        var art = BeginPanel("PausePanel");
        int pressed = -1;
        if (ArtButton(art, 296, "Tiếp Tục", false)) pressed = 0;
        if (ArtButton(art, 402, "Cài Đặt", false)) pressed = 1;
        if (ArtButton(art, 508, "Về Menu Chính", true)) pressed = 2;
        return pressed;
    }

    // Stretches only the middle of a button texture so its gold corners keep their shape at any width.
    static void ThreeSlice(Rect r, Texture2D tex, float capScreen)
    {
        float capUV = 40f / tex.width;
        GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, capScreen, r.height), tex, new Rect(0, 0, capUV, 1));
        GUI.DrawTextureWithTexCoords(new Rect(r.x + capScreen - 1f, r.y, r.width - 2 * capScreen + 2f, r.height), tex, new Rect(capUV, 0, 1 - 2 * capUV, 1));   // 1 px overlap: no hairline gap at fractional sizes
        GUI.DrawTextureWithTexCoords(new Rect(r.xMax - capScreen, r.y, capScreen, r.height), tex, new Rect(1 - capUV, 0, capUV, 1));
    }

    // One slider row: gold fill up to the knob, diamond knob, percentage; click or drag anywhere on the track.
    static float Slider(Rect art, int row, float value)
    {
        float dy = row * RowStep, k = art.width / ArtW;
        var hit = Px(art, KnobX0 - 20f, TrackY + dy - 30f, KnobRange + 40f, 60f);
        int id = GUIUtility.GetControlID(FocusType.Passive);
        var e = Event.current;
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (e.button == 0 && hit.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); goto case EventType.MouseDrag; }
                break;
            case EventType.MouseDrag:
                if (GUIUtility.hotControl == id)
                {
                    float x0 = art.x + KnobX0 * k;
                    value = Mathf.Clamp01((e.mousePosition.x - x0) / (KnobRange * k));
                    value = Mathf.Round(value * 100f) / 100f;
                    GUI.changed = true; e.Use();
                }
                break;
            case EventType.MouseUp:
                if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
                break;
        }
        float knobX = KnobX0 + value * KnobRange;
        if (fillTex != null)
        {
            float capFrac = FillCapW / fillTex.width;
            GUI.DrawTextureWithTexCoords(Px(art, FillX, FillY + dy, FillCapW, FillH), fillTex, new Rect(0f, 0f, capFrac, 1f));
            if (knobX > FillX + FillCapW)
                GUI.DrawTextureWithTexCoords(Px(art, FillX + FillCapW, FillY + dy, knobX - FillX - FillCapW, FillH), fillTex, new Rect(capFrac, 0f, 1f - capFrac, 1f));
        }
        if (knobTex != null) GUI.DrawTexture(Px(art, knobX - knobTex.width / 2f, TrackY + dy - knobTex.height / 2f, knobTex.width, knobTex.height), knobTex);
        var pr = Px(art, PercentText.x, PercentText.y + dy, PercentText.width, PercentText.height);
        Ink(percentStyle, new Color(0f, 0f, 0f, 0.6f));
        GUI.Label(new Rect(pr.x + 2, pr.y + 2, pr.width, pr.height), Mathf.RoundToInt(value * 100f) + "%", percentStyle);
        Ink(percentStyle, new Color(0.98f, 0.92f, 0.78f));
        GUI.Label(pr, Mathf.RoundToInt(value * 100f) + "%", percentStyle);
        return value;
    }
}
