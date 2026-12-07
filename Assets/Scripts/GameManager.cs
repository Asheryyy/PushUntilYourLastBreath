using System.Collections.Generic;
using UnityEngine;

// Unit card UI + drop placement: click a card, then click a free spot on the camp side of the bridge.
public class GameManager : MonoBehaviour
{
    [System.Serializable]
    public class UnitCard
    {
        public string displayName = "Unit";
        public GameObject prefab;
        public Texture2D icon;
    }

    [Tooltip("Top bar art (gold slot, timer slot, gear button). Numbers are drawn on top of it.")]
    public Texture2D topBar;
    [Tooltip("Summonable units shown as cards, left to right.")]
    public UnitCard[] cards;
    [Tooltip("Road waypoints from the camp to the keep (world units).")]
    public Vector2[] path;
    [Tooltip("Second road (north gate). Move orders that leave the camp side follow whichever road is shorter.")]
    public Vector2[] path2;
    public Health keep;
    public float spawnCooldown = 0.3f;

    [Header("Match rules")]
    public int startGold = 100;
    [Tooltip("Passive income while the match runs (0.5 = +1 gold every 2 s), so a lost push can be rebuilt.")]
    public float goldPerSecond = 0f;
    [Tooltip("Most gold producers (GoldProducer units) on the field at once.")]
    public int maxProducers = 4;
    [Tooltip("Match length in seconds (10 minutes). Running out of time without destroying the core is a loss.")]
    public float matchSeconds = 600f;

    [Header("Drop zone")]
    public float mapMinX = -16.8f, mapMaxX = 16.8f, mapMinY = -9.4f, mapMaxY = 9.4f;
    [Tooltip("Free space needed around trees, rocks and tents (units).")]
    public float obstacleRadius = 0.75f;
    [Tooltip("River centre in Blender metres: x = -11 + 1.4*sin(y/3.5); this is its half width incl. banks, plus margin.")]
    public float riverHalfWidth = 2.6f;

    const float UnitsPerMetre = 0.7407f, GroundYScale = 0.6067f, CamCentreX = -2f; // Blender ground -> Unity
    const int IconSize = 90, CardGap = 14;   // unit cards along the bottom

    float cooldown, timeLeft, income;
    bool won, lost;
    int selected = -1, gold;
    bool placing { get { return selected >= 0; } }
    public bool IsPlacing { get { return placing; } }
    string loseReason = "";
    Vector2 mouseWorld;
    readonly List<Vector2> obstacles = new List<Vector2>();
    SpriteRenderer zoneOverlay, cursor;

    void Start()
    {
        gold = startGold;
        timeLeft = matchSeconds;
        if (keep != null) keep.Died += h => { if (!lost) { won = true; MusicPlayer.Track("Sound/NhacThang", false); } };
        Health.AnyDied += OnAnyDied;
        var props = GameObject.Find("Map1/Props");
        if (props != null)
            foreach (Transform t in props.transform)
                if (t.name.StartsWith("Tree") || t.name.StartsWith("Rock") || t.name.StartsWith("CampTent"))
                    obstacles.Add(t.position);
        BuildZoneOverlay();
        showGuide = !guideSeen;
        cursor = MakeSprite("DropCursor", Circle(64), 0.9f, 60);
    }

    int Cost(int i) { return cards[i].prefab != null ? cards[i].prefab.GetComponent<UnitController>().goldCost : int.MaxValue; }
    int MinCost { get { int m = int.MaxValue; for (int i = 0; i < cards.Length; i++) m = Mathf.Min(m, Cost(i)); return m; } }
    bool CanSummon(int i) { return !won && !lost && cooldown <= 0f && gold >= Cost(i) && !(IsProducer(i) && Producers >= maxProducers); }
    bool IsProducer(int i) { return cards[i].prefab != null && cards[i].prefab.GetComponent<GoldProducer>() != null; }
    int Producers { get { int n = 0; foreach (var h in Health.All) if (!h.IsDead && h.GetComponent<GoldProducer>() != null) n++; return n; } }

    // Gold from producers; false once the match is over (nothing to spend it on).
    public bool AddGold(int amount) { if (won || lost) return false; gold += amount; return true; }

    void Update()
    {
        if (showGuide && !PauseMenu.Paused) Time.timeScale = 0f;   // the match waits until "Bắt Đầu"
        cooldown -= Time.deltaTime;
        if (won || lost) return;
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f) { timeLeft = 0f; Lose("Hết thời gian!"); return; }
        income += goldPerSecond * Time.deltaTime;   // deltaTime is 0 while paused or in the guide
        if (income >= 1f) { int g = (int)income; gold += g; income -= g; }
        bool anyAlive = false;
        foreach (var h in Health.All) if (h.team == Team.Attacker && !h.IsDead) { anyAlive = true; break; }
        if (!anyAlive && gold < MinCost && goldPerSecond <= 0f) Lose("Hết quân và hết vàng!");   // with income the player can always rebuild
    }

    void OnDestroy() { Health.AnyDied -= OnAnyDied; }   // static event: unhook before the scene reloads
    void OnAnyDied(Health h) { if (h.team == Team.Defender && !won && !lost) gold += h.goldReward; }

    void Lose(string reason) { lost = true; selected = -1; loseReason = reason; MusicPlayer.Track("Sound/NhacThua", false); }

    // ---------- placement rules ----------
    // Inside the map, left of the river bank (where units may be dropped; obstacles ignored).
    public bool DropSide(Vector2 p)
    {
        if (p.x < mapMinX || p.x > mapMaxX || p.y < mapMinY || p.y > mapMaxY) return false;
        float wy = p.y / GroundYScale;
        float riverX = (-11f + 1.4f * Mathf.Sin(wy / 3.5f) - riverHalfWidth - CamCentreX) * UnitsPerMetre;
        return p.x <= riverX;
    }

    public bool IsValidDrop(Vector2 p)
    {
        if (!DropSide(p)) return false;
        float r2 = obstacleRadius * obstacleRadius;
        foreach (var o in obstacles) if ((o - p).sqrMagnitude < r2) return false;
        return true;
    }

    public void Spawn(int card, Vector2 at)
    {
        if (card < 0 || card >= cards.Length || !CanSummon(card)) return;
        cooldown = spawnCooldown;
        gold -= Cost(card);
        Instantiate(cards[card].prefab, FreeSpot(at), Quaternion.identity);   // stands where dropped until ordered
    }

    // Nearest valid drop point around 'at' with no own unit closer than 0.8 (gold producers never move, so
    // dropping two on one spot would stack them for good).
    Vector2 FreeSpot(Vector2 at)
    {
        for (int ring = 0; ring <= 8; ring++)
        {
            int n = ring == 0 ? 1 : 8 * ring;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var c = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * 0.55f;
                if (ring > 0 && !IsValidDrop(c)) continue;
                bool free = true;
                foreach (var h in Health.All)
                    if (h.team == Team.Attacker && h.IsUnit && !h.IsDead && ((Vector2)h.transform.position - c).sqrMagnitude < 0.64f) { free = false; break; }
                if (free) return c;
            }
        }
        return at;
    }

    // ---------- unit control: drag / click to select, right-click to move ----------
    readonly List<UnitController> picked = new List<UnitController>();
    Vector2 dragFrom; bool dragging;
    Vector2 orderAt; float orderUntil;
    Texture2D ring;
    GUIStyle focusStyle;

    bool CampSide(Vector2 p)
    {
        float riverX = (-11f + 1.4f * Mathf.Sin(p.y / GroundYScale / 3.5f) - CamCentreX) * UnitsPerMetre;
        return p.x < riverX;
    }

    // Straight line on the camp side; anything across the river goes along the shorter road (bridges, gates).
    Vector2[] Route(Vector2 from, Vector2 to)
    {
        if (CampSide(from) && CampSide(to)) return new[] { from, to };
        List<Vector2> best = null; float bestLen = float.MaxValue;
        foreach (var road in new[] { path, path2 })
        {
            if (road == null || road.Length == 0) continue;
            int i = Nearest(road, from), j = Nearest(road, to), d = j >= i ? 1 : -1;
            var r = new List<Vector2> { from };
            for (int k = i; k != j + d; k += d) r.Add(road[k]);
            r.Add(to);
            // don't walk past the target to a road point and back (same at the start)
            if (r.Count > 3 && Vector2.Dot(r[r.Count - 1] - r[r.Count - 2], r[r.Count - 2] - r[r.Count - 3]) < 0f) r.RemoveAt(r.Count - 2);
            if (r.Count > 3 && Vector2.Dot(r[2] - r[1], r[1] - r[0]) < 0f) r.RemoveAt(1);
            float len = 0f; for (int k = 1; k < r.Count; k++) len += Vector2.Distance(r[k - 1], r[k]);
            if (len < bestLen) { bestLen = len; best = r; }
        }
        return best != null ? best.ToArray() : new[] { from, to };
    }

    static int Nearest(Vector2[] road, Vector2 p)
    {
        int n = 0;
        for (int k = 1; k < road.Length; k++) if ((road[k] - p).sqrMagnitude < (road[n] - p).sqrMagnitude) n = k;
        return n;
    }

    static Vector2 ToScreen(Camera cam, Vector3 world) { var s = cam.WorldToScreenPoint(world); return new Vector2(s.x, Screen.height - s.y); }

    static Rect Box(Vector2 a, Vector2 b) { return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)); }

    // Drag box: every own soldier inside. Plain click: the soldier under the cursor (or none).
    void SelectIn(Camera cam, Rect box)
    {
        picked.Clear();
        bool click = box.width < 8f && box.height < 8f;
        UnitController closest = null; float closestD = 30f;   // px
        foreach (var h in Health.All)
        {
            if (h.team != Team.Attacker || h.IsDead || h.GetComponent<GoldProducer>() != null) continue;   // producers stay put
            var uc = h.GetComponent<UnitController>();
            if (uc == null) continue;
            var s = ToScreen(cam, h.transform.position + Vector3.up * 0.5f);
            if (!click) { if (box.Contains(s)) picked.Add(uc); }
            else { float d = Vector2.Distance(s, box.center); if (d < closestD) { closestD = d; closest = uc; } }
        }
        if (closest != null) picked.Add(closest);
    }

    void SelectAll()
    {
        picked.Clear();
        foreach (var h in Health.All)
        {
            var uc = h.GetComponent<UnitController>();
            if (h.team == Team.Attacker && !h.IsDead && uc != null && h.GetComponent<GoldProducer>() == null) picked.Add(uc);
        }
    }

    // Enemy unit or structure under the cursor (structures have a bigger click area), or null.
    Health EnemyAt(Camera cam, Vector2 mouse)
    {
        Health best = null; float bestD = float.MaxValue;
        foreach (var h in Health.All)
        {
            if (h.team != Team.Defender || h.IsDead) continue;
            float d = Vector2.Distance(ToScreen(cam, h.transform.position + Vector3.up * (h.IsUnit ? 0.5f : 0.8f)), mouse);
            if (d < (h.IsUnit ? 30f : 60f) && d < bestD) { bestD = d; best = h; }
        }
        return best;
    }

    void Order(Vector2 to, Health focus = null)
    {
        orderFocus = focus;
        if (focus != null) to = focus.transform.position;
        picked.RemoveAll(u => u == null || u.GetComponent<Health>().IsDead);
        if (picked.Count == 0) return;
        var c = Vector2.zero;
        foreach (var u in picked) c += (Vector2)u.transform.position;
        var probe = Route(c / picked.Count, to);
        var dir = (to - probe[probe.Length - 2]).normalized;   // facing of the last stretch of the march
        if (dir == Vector2.zero) dir = Vector2.right;
        // rows: tanks first, then other melee, then ranged; each group stays behind every group before it
        var groups = new[] { picked.FindAll(u => u.tank), picked.FindAll(u => !u.tank && u.IsMelee), picked.FindAll(u => !u.tank && !u.IsMelee) };
        squadId++;
        float back = 0f;
        var ahead = new List<UnitController>();
        foreach (var g in groups)
        {
            if (g.Count == 0) continue;
            int rows = Lay(g, to, dir, back, ahead.Count > 0 ? ahead.ToArray() : null);
            back += rows * RowGap + 0.4f;
            ahead.AddRange(g);
        }
        orderAt = to; orderUntil = Time.unscaledTime + 0.6f;
    }

    int squadId;
    Health orderFocus;
    bool rallyMode;   // flag button: next left-click sends every soldier there
    Texture2D rallyIcon;
    const int Cols = 4;
    const float Gap = 0.7f, RowGap = 0.6f;

    // Lines the group up in rows of 4 across the march direction, starting 'back' behind the order point.
    int Lay(List<UnitController> g, Vector2 to, Vector2 dir, float back, UnitController[] screen)
    {
        var side = new Vector2(-dir.y, dir.x);
        for (int n = 0; n < g.Count; n++)
        {
            int row = n / Cols, inRow = Mathf.Min(Cols, g.Count - row * Cols);
            float lag = back + row * RowGap;
            var p = to + side * ((n % Cols - (inRow - 1) / 2f) * Gap) - dir * lag;
            g[n].MoveAlong(Route(g[n].transform.position, p), squadId, lag, screen, orderFocus);
        }
        return (g.Count + Cols - 1) / Cols;
    }

    void UnitControl(Event e, Camera cam)
    {
        // rally flag button, right of the unit cards
        var rally = new Rect(20 + (cards != null ? cards.Length : 0) * (IconSize + CardGap) + 10, Screen.height - 24 - 42 - 38, 76, 76);
        if (e.type == EventType.MouseDown && e.button == 0 && rally.Contains(e.mousePosition)) { rallyMode = !rallyMode; e.Use(); }
        else if (rallyMode && e.type == EventType.MouseDown)
        {   // left-click: whole army marches to the spot; right-click cancels
            if (e.button == 0) { SelectAll(); Order(mouseWorld); }
            rallyMode = false; e.Use();
        }
        else if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Q) { SelectAll(); e.Use(); }
        else if (e.type == EventType.MouseDown && e.button == 0) { dragFrom = e.mousePosition; dragging = true; e.Use(); }
        else if (e.type == EventType.MouseUp && e.button == 0 && dragging) { dragging = false; SelectIn(cam, Box(dragFrom, e.mousePosition)); e.Use(); }
        else if (e.type == EventType.MouseDown && e.button == 1 && picked.Count > 0) { Order(mouseWorld, EnemyAt(cam, e.mousePosition)); e.Use(); }

        if (e.type != EventType.Repaint) return;
        if (ring == null) ring = Circle(64).texture;
        if (focusStyle == null) focusStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        if (rallyIcon == null) rallyIcon = Resources.Load<Texture2D>("UI/RallyButton");
        float pulse = rallyMode ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 8f) : rally.Contains(e.mousePosition) ? 1.06f : 1f;
        var rr = new Rect(rally.center.x - rally.width * pulse / 2f, rally.center.y - rally.height * pulse / 2f, rally.width * pulse, rally.height * pulse);
        if (rallyMode) { GUI.color = new Color(0.4f, 0.75f, 1f, 0.6f); GUI.DrawTexture(new Rect(rr.x - 8, rr.y - 8, rr.width + 16, rr.height + 16), ring); GUI.color = Color.white; }
        if (rallyIcon != null) GUI.DrawTexture(rr, rallyIcon);
        if (rallyMode)
        {
            var hint = new Rect(0, Screen.height - 24 - IconSize - 50, Screen.width, 30);   // above the unit cards
            Shadowed(hint, "Bấm vào bản đồ để toàn quân tiến tới đó — chuột phải để huỷ", BarText, focusStyle);
        }
        // red ring on every enemy a selected soldier is focused on
        GUI.color = new Color(1f, 0.25f, 0.2f, 0.9f);
        var shown = new HashSet<Health>();
        foreach (var u in picked)
        {
            if (u == null || u.Focus == null || !shown.Add(u.Focus)) continue;
            var s = ToScreen(cam, u.Focus.transform.position);
            float w = u.Focus.IsUnit ? 44f : 110f;
            GUI.DrawTexture(new Rect(s.x - w / 2f, s.y - w * 0.2f, w, w * 0.4f), ring);
        }
        GUI.color = new Color(0.3f, 1f, 0.4f, 0.9f);
        foreach (var u in picked)
        {
            if (u == null || u.GetComponent<Health>().IsDead) continue;
            var s = ToScreen(cam, u.transform.position);
            GUI.DrawTexture(new Rect(s.x - 22f, s.y - 9f, 44f, 18f), ring);
        }
        if (Time.unscaledTime < orderUntil)
        {
            var s = ToScreen(cam, orderAt); float k = 1f + (orderUntil - Time.unscaledTime) * 1.5f;
            GUI.DrawTexture(new Rect(s.x - 16f * k, s.y - 7f * k, 32f * k, 14f * k), ring);
        }
        if (dragging)
        {
            var b = Box(dragFrom, e.mousePosition);
            GUI.color = new Color(0.3f, 1f, 0.4f, 0.15f);
            GUI.DrawTexture(b, Texture2D.whiteTexture);
            GUI.color = new Color(0.3f, 1f, 0.4f, 0.8f);
            GUI.DrawTexture(new Rect(b.x, b.y, b.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(b.x, b.yMax - 1, b.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(b.x, b.y, 1, b.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(b.xMax - 1, b.y, 1, b.height), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    // ---------- top bar ----------
    // TopBar.png (807 x 134) is drawn as two pieces: gold panel top-left, timer + gear top-right.
    // Pixel rects in the image (x, y from top, w, h).
    const float BarW = 807f, BarH = 134f, GoldCut = 392f, TimeCut = 388f;
    static readonly Rect GoldSlot = new Rect(196, 44, 165, 42), TimeSlot = new Rect(535, 44, 146, 42), GearSlot = new Rect(714, 32, 74, 68);
    static readonly Color BarText = new Color(0.98f, 0.92f, 0.78f), BarTextLow = new Color(1f, 0.45f, 0.35f);
    [Tooltip("Card cost badge (9-slice frame cut from the top bar art) and the coin icon used on it.")]
    public Texture2D costBadge, coinIcon;
    [Tooltip("Width of the gold piece as a fraction of the screen width; the timer piece uses the same scale.")]
    public float topBarScale = 0.16f;
    GUIStyle barStyle;   // cached: no per-frame allocation

    // Draws image columns [x0, x1) at 'at' (top-left) with 'scale' screen px per image px.
    void DrawPiece(Vector2 at, float x0, float x1, float scale)
    {
        var dest = new Rect(at.x, at.y, (x1 - x0) * scale, BarH * scale);
        GUI.DrawTextureWithTexCoords(dest, topBar, new Rect(x0 / BarW, 0f, (x1 - x0) / BarW, 1f));
    }

    static Rect Map(Rect px, Vector2 at, float x0, float scale)
    {
        return new Rect(at.x + (px.x - x0) * scale, at.y + px.y * scale, px.width * scale, px.height * scale);
    }

    Rect DrawTopBar(string goldText, string timeText, bool timeLow, Event e)
    {
        if (topBar == null) return new Rect(0, 0, Screen.width, 0);
        float scale = Screen.width * topBarScale / GoldCut;
        var goldAt = new Vector2(4f, 0f);
        var timeAt = new Vector2(Screen.width - 4f - (BarW - TimeCut) * scale, 0f);
        DrawPiece(goldAt, 0f, GoldCut, scale);
        DrawPiece(timeAt, TimeCut, BarW, scale);
        if (barStyle == null) barStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow };
        barStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(GoldSlot.height * scale * 0.78f));
        Shadowed(Map(GoldSlot, goldAt, 0f, scale), goldText, BarText);
        Shadowed(Map(TimeSlot, timeAt, TimeCut, scale), timeText, timeLow ? BarTextLow : BarText);
        if (e.type == EventType.MouseDown && e.button == 0 && Map(GearSlot, timeAt, TimeCut, scale).Contains(e.mousePosition))
        {
            var pm = GetComponent<PauseMenu>();
            if (pm != null && !won && !lost) { selected = -1; pm.Open(); }
            e.Use();
        }
        return new Rect(0f, 0f, Screen.width, BarH * scale);
    }

    void Shadowed(Rect r, string text, Color c) { Shadowed(r, text, c, barStyle); }

    // ---------- fast-forward button (right of the gold panel) ----------
    // Pixel rects in SpeedButton.png (347 x 211): the "x1" slot and the clickable gold frame.
    static readonly Rect SpeedLabel = new Rect(112, 66, 86, 58), SpeedHit = new Rect(66, 44, 270, 106);
    float speed = 1f;
    public float Speed { get { return speed; } }   // PauseMenu resumes at this time scale
    Texture2D speedTex;
    GUIStyle speedStyle;

    void DrawSpeed(Rect bar, Event e)
    {
        if (speedTex == null) speedTex = Resources.Load<Texture2D>("UI/SpeedButton");
        if (speedTex == null) return;
        float scale = Screen.width * topBarScale / GoldCut;   // same scale as DrawTopBar
        float w = Screen.width * 0.075f, k = w / speedTex.width;
        float goldMidY = (GoldSlot.y + GoldSlot.height / 2f) * scale;
        var at = new Vector2(4f + (GoldCut - 20f) * scale, goldMidY - (SpeedHit.y + SpeedHit.height / 2f) * k);
        var hit = new Rect(at.x + SpeedHit.x * k, at.y + SpeedHit.y * k, SpeedHit.width * k, SpeedHit.height * k);
        bool hover = hit.Contains(e.mousePosition);
        if (e.type == EventType.MouseDown && e.button == 0 && hover)
        {
            speed = speed > 1f ? 1f : 2f;
            if (!PauseMenu.Paused && !showGuide) Time.timeScale = speed;
            e.Use();
        }
        if (e.type != EventType.Repaint) return;
        GUI.color = hover ? new Color(1.15f, 1.15f, 1.15f) : Color.white;
        GUI.DrawTexture(new Rect(at.x, at.y, w, speedTex.height * k), speedTex);
        GUI.color = Color.white;
        if (speedStyle == null) speedStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        speedStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(SpeedLabel.height * k * 0.75f));
        Shadowed(new Rect(at.x + SpeedLabel.x * k, at.y + SpeedLabel.y * k, SpeedLabel.width * k, SpeedLabel.height * k), "×" + speed, speed > 1f ? new Color(1f, 0.85f, 0.3f) : BarText, speedStyle);
    }

    static void Shadowed(Rect r, string text, Color c, GUIStyle st)
    {
        GameSettings.Ink(st, new Color(0f, 0f, 0f, 0.6f));
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);
        GameSettings.Ink(st, c);
        GUI.Label(r, text, st);
    }

    GUIStyle badgeStyle, costText, countStyle;   // cached

    // Cost under a unit card, in the same look as the gold panel: framed badge, coin, cream number (red when short).
    void DrawCost(Rect r, int cost, bool affordable)
    {
        if (badgeStyle == null)
        {
            badgeStyle = new GUIStyle { border = new RectOffset(20, 20, 8, 8) };
            badgeStyle.normal.background = costBadge;
            costText = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }
        if (Event.current.type == EventType.Repaint && costBadge != null) badgeStyle.Draw(r, false, false, false, false);
        else if (costBadge == null) GUI.Box(r, GUIContent.none);
        float c = r.height - 8f;
        if (coinIcon != null)
        {
            GUI.color = affordable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
            GUI.DrawTexture(new Rect(r.x + 10f, r.y + 4f, c, c), coinIcon, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
        }
        Shadowed(new Rect(r.x + 10f + c, r.y, r.width - 20f - c, r.height), cost.ToString(), affordable ? BarText : BarTextLow, costText);
    }

    // ---------- visuals ----------
    void BuildZoneOverlay()
    {
        const float cell = 0.2f;
        int w = Mathf.CeilToInt((mapMaxX - mapMinX) / cell), h = Mathf.CeilToInt((mapMaxY - mapMinY) / cell);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var ok = new Color(0.2f, 1f, 0.3f, 0.28f);
        var bad = new Color(0f, 0f, 0f, 0f);  // invalid area stays untinted; only the cursor turns red there
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, IsValidDrop(new Vector2(mapMinX + (x + 0.5f) * cell, mapMinY + (y + 0.5f) * cell)) ? ok : bad);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, 1f / cell);
        zoneOverlay = MakeSprite("DropZone", sprite, 1f, 40);
        zoneOverlay.transform.position = new Vector3(mapMinX, mapMinY, 0f);
    }

    static Sprite Circle(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) * 12f);
                float fill = d < 0.85f ? 0.35f : 0f;
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Max(ring, fill)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    SpriteRenderer MakeSprite(string name, Sprite s, float scale, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.sortingOrder = order;
        go.SetActive(false);
        return sr;
    }

    void LateUpdate()
    {
        zoneOverlay.gameObject.SetActive(placing);
        cursor.gameObject.SetActive(placing);
        if (!placing) return;
        cursor.transform.position = mouseWorld;
        cursor.color = IsValidDrop(mouseWorld) ? new Color(0.3f, 1f, 0.4f, 0.9f) : new Color(1f, 0.25f, 0.2f, 0.9f);
    }

    // ---------- announcements (big centred text, e.g. the keep's last stand) ----------
    string announceText; float announceStart = -1f, announceSeconds;
    GUIStyle announceStyle;

    public void Announce(string text, float seconds = 3.5f)
    {
        announceText = text; announceStart = Time.time; announceSeconds = seconds;
    }

    void DrawAnnouncement(Rect bar)
    {
        if (announceText == null || Event.current.type != EventType.Repaint) return;
        float t = Time.time - announceStart;
        if (t > announceSeconds) { announceText = null; return; }
        if (announceStyle == null)
        {
            announceStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, wordWrap = false };
        }
        float pop = t < 0.25f ? Mathf.Lerp(1.6f, 1f, t / 0.25f) : 1f;   // punch in, then hold
        float a = t > announceSeconds - 0.8f ? (announceSeconds - t) / 0.8f : 1f;   // fade out
        announceStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.07f * pop);
        var r = new Rect(0f, Screen.height * 0.3f, Screen.width, Screen.height * 0.12f);
        GUI.color = new Color(0f, 0f, 0f, 0.45f * a);
        GUI.DrawTexture(new Rect(0f, r.y - 8f, Screen.width, r.height + 16f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float pulse = 0.75f + 0.25f * Mathf.PingPong(t * 4f, 1f);
        Shadowed(r, announceText, new Color(1f, 0.35f * pulse + 0.2f, 0.15f, a), announceStyle);
    }

    // ---------- UI + input (IMGUI works with either input system) ----------
    void OnGUI()
    {
        var e = Event.current;
        if (PauseMenu.Paused && (e.isMouse || e.isKey)) return;   // the pause menu owns input while open
        if ((showGuide || won || lost) && e.type != EventType.Repaint && e.type != EventType.Layout)
        {   // a panel is open: only it gets the input
            if (won || lost) DrawEnd(); else DrawGuide();
            return;
        }
        var cam = Camera.main;
        if (cam != null && (e.type == EventType.MouseMove || e.type == EventType.MouseDrag || e.type == EventType.Repaint || e.type == EventType.MouseDown))
        {
            var w = cam.ScreenToWorldPoint(new Vector3(e.mousePosition.x, Screen.height - e.mousePosition.y, -cam.transform.position.z));
            mouseWorld = w;
        }

        // unit cards, left to right along the bottom
        Rect iconRect = new Rect(20, Screen.height - IconSize - 24, IconSize, IconSize);
        for (int i = 0; cards != null && i < cards.Length; i++)
        {
            iconRect = new Rect(20 + i * (IconSize + CardGap), Screen.height - IconSize - 24, IconSize, IconSize);
            bool ready = CanSummon(i);
            if (selected == i)
            {
                GUI.color = new Color(1f, 0.85f, 0.2f, 0.6f + 0.4f * Mathf.PingPong(Time.unscaledTime * 2f, 1f));
                GUI.DrawTexture(new Rect(iconRect.x - 6, iconRect.y - 6, iconRect.width + 12, iconRect.height + 12), Texture2D.whiteTexture);
            }
            GUI.color = ready ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f);
            if (cards[i].icon != null) GUI.DrawTexture(iconRect, cards[i].icon, ScaleMode.ScaleToFit);
            GUI.color = Color.white;
            if (cooldown > 0f && !won && !lost)
            {
                var s = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                GUI.Label(iconRect, cooldown.ToString("0.0"), s);
            }
            DrawCost(new Rect(iconRect.center.x - 31, iconRect.yMax - 12, 62, 25), Cost(i), gold >= Cost(i));
            if (IsProducer(i))
            {   // how many producers are out, top-right of the card
                if (countStyle == null) countStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                var cr = new Rect(iconRect.xMax - 38, iconRect.y + 2, 36, 21);
                GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.DrawTexture(cr, Texture2D.whiteTexture); GUI.color = Color.white;
                Shadowed(cr, Producers + "/" + maxProducers, Producers >= maxProducers ? BarTextLow : BarText, countStyle);
            }
            if (e.type == EventType.MouseDown && e.button == 0 && iconRect.Contains(e.mousePosition))
            {
                if (ready) selected = selected == i ? -1 : i;
                e.Use();
            }
        }

        // top bar: gold + timer drawn into the slots of the bar art, gear opens the pause menu
        int m = Mathf.FloorToInt(timeLeft / 60f), sec = Mathf.FloorToInt(timeLeft % 60f);
        var barRect = DrawTopBar(gold.ToString(), m.ToString("00") + ":" + sec.ToString("00"), timeLeft < 60f, e);
        DrawSpeed(barRect, e);
        DrawAnnouncement(barRect);

        if (placing)
        {
            var hint = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.UpperCenter };
            GUI.Label(new Rect(0, barRect.yMax + 4, Screen.width, 30), "Chọn chỗ thả " + cards[selected].displayName + " (vùng xanh) — chuột phải / Esc để huỷ", hint);
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (IsValidDrop(mouseWorld)) { Spawn(selected, mouseWorld); selected = -1; }
                e.Use();
            }
            else if ((e.type == EventType.MouseDown && e.button == 1) || (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape))
            {
                selected = -1; e.Use();
            }
        }
        else if (cam != null && !won && !lost && !showGuide) UnitControl(e, cam);

        if (won || lost) DrawEnd();
        else if (showGuide) DrawGuide();
    }

    // ---------- start-of-match guide + end screen (art panels from GameSettings) ----------
    static bool guideSeen;   // once per game session: restarting the level doesn't show it again
    bool showGuide;

    void DrawGuide()
    {
        var art = GameSettings.BeginPanel("PanelGuide");
        var cream = new Color(1f, 0.93f, 0.78f);
        GameSettings.ArtText(art, new Rect(120, 238, 850, 290),
            "1. Chọn thẻ tướng ở góc dưới (tốn vàng).\n" +
            "2. Bấm vào vùng sáng bên trái sông để thả quân, quân sẽ đứng tại chỗ.\n" +
            "3. Kéo chuột trái để chọn quân (Q: chọn tất cả), chuột phải: đi tới / đánh mục tiêu. Lính đánh xa bắn theo mục tiêu của lính cận chiến. Nút cờ: toàn quân tiến tới chỗ bấm.\n" +
            "4. Thả Thợ Vàng ở trại để kiếm vàng (tối đa 4). Phá ụ súng, hạ lính địch được thêm ít vàng.\n" +
            "5. Phá thành chính trước khi hết giờ để chiến thắng.  Esc: tạm dừng.", 27, cream, TextAnchor.MiddleLeft);
        if (GameSettings.ArtButton(art, 540, "Bắt Đầu", false)) { showGuide = false; guideSeen = true; Time.timeScale = speed; }
    }

    void DrawEnd()
    {
        var art = GameSettings.BeginPanel(won ? "PanelWin" : "PanelLose");
        int used = Mathf.RoundToInt(matchSeconds - timeLeft);
        GameSettings.ArtText(art, new Rect(130, 262, 820, 60), won ? "Thành chính đã bị phá huỷ!" : loseReason, 38,
            won ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.45f, 0.38f), TextAnchor.MiddleCenter);
        GameSettings.ArtText(art, new Rect(130, 322, 820, 50), "Thời gian: " + (used / 60).ToString("00") + ":" + (used % 60).ToString("00") + "    Vàng còn lại: " + gold,
            28, new Color(1f, 0.93f, 0.78f), TextAnchor.MiddleCenter);
        if (GameSettings.ArtButton(art, 400, "Chơi Lại", false))
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (GameSettings.ArtButton(art, 506, "Về Bản Đồ", true))
        {
            MainMenu.OpenMap = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }
}
