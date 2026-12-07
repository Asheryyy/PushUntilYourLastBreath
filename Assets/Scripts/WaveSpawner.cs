using System.Collections;
using UnityEngine;

// Sends a wave of enemy soldiers every 'interval' seconds; each walks to a random guard post inside the
// castle or in front of the gate (cannon cover) and holds there, never crossing 'holdLineX'.
// Put it on the barracks together with a Health: waves stop once the barracks is destroyed.
public class WaveSpawner : MonoBehaviour
{
    [Tooltip("Enemy prefabs, used in order and repeated; the order carries on across waves (5 types, 6 per wave -> each wave starts where the last stopped).")]
    public GameObject[] enemies;
    public int perWave = 4;
    public float interval = 30f;
    [Tooltip("How many waves are sent in a match (the starting garrison is not counted).")]
    public int maxWaves = 5;
    public float firstWaveDelay = 30f;
    [Tooltip("Last stand: when this structure (the Keep) drops below finalWaveBelow of its HP, one extra wave of finalWaveSize is sent, even after maxWaves.")]
    public Health keep;
    public float finalWaveBelow = 0.6f;
    public int finalWaveSize = 8;
    [Tooltip("HP and damage multiplier of the final wave's soldiers (2 = +100%), instead of the per-wave growth.")]
    public float finalWaveBoost = 2f;
    [Tooltip("Soldiers already standing at their guard posts when the match starts.")]
    public int startingGuards = 4;
    [Tooltip("Seconds between soldiers inside one wave, so they leave in a line.")]
    public float spacing = 0.6f;
    [Tooltip("Each wave's soldiers get this much more HP and damage than the base unit, per wave number (0.1 = wave 1 +10%, wave 2 +20%...). The starting garrison is wave 0.")]
    public float growthPerWave = 0.1f;
    [Tooltip("Cap on that growth (0.5 = soldiers never get more than +50%), so a late push still has a chance.")]
    public float maxGrowth = 0.5f;
    [Tooltip("Guard areas (world units), filled one after another: behind each gate. Each is cut into a grid of posts.")]
    public Rect[] guardAreas = { new Rect(5.4f, -1.3f, 2f, 2.6f) };
    [Tooltip("Guard areas outside the walls (in front of each gate). Soldiers are split evenly between inside and outside posts.")]
    public Rect[] outsideAreas = { new Rect(0.8f, -1.4f, 2.2f, 2.8f), new Rect(9.2f, 6.2f, 2.4f, 1.4f) };
    [Tooltip("Outside guards never move left of this line (stay on the castle side of the river).")]
    public float outsideHoldLineX = 0.5f;
    [Tooltip("Gate each outside area is reached through (one per outside area), so soldiers don't walk through the wall.")]
    public Vector2[] outsideVia = { new Vector2(4f, 0f), new Vector2(10.4f, 5.5f) };
    [Tooltip("Size of one guard post. Every soldier gets its own post, so they never stand on top of each other.")]
    public Vector2 cellSize = new Vector2(0.75f, 0.55f);
    [Tooltip("Soldiers never move left of holdLineX / above holdLineY, even when chasing (keep both inside cannon range).")]
    public float holdLineX = 3f, holdLineY = 7.8f;
    [Tooltip("Area around each cannon (relative to its position) where no guard post is placed: a soldier's feet there would put its body on the cannon.")]
    public Rect cannonKeepOut = new Rect(-1.1f, -1.65f, 2.2f, 2.25f);

    Health hp;
    float timer;
    int nextEnemy, wave;
    Rect[] areas;                   // guardAreas then outsideAreas
    Vector2[][] cells;              // posts per guard area
    UnitController[][] occupant;    // who holds each post (null or dead = free)

    void Start()
    {
        hp = GetComponent<Health>();
        timer = firstWaveDelay;
        if (enemies == null || enemies.Length == 0) { Debug.LogWarning(name + ": WaveSpawner has no enemy prefabs.", this); return; }
        BuildGrid();
        for (int i = 0; i < startingGuards; i++) SpawnOne(true);
    }

    bool Stopped { get { return hp != null && hp.IsDead; } }

    void Update()
    {
        if (Stopped || enemies == null || enemies.Length == 0) return;
        if (!finalSent && keep != null && !keep.IsDead && keep.Hp < keep.maxHp * finalWaveBelow)
        {
            finalSent = true;
            MusicPlayer.Track("Sound/NhacCaoTrao");
            StartCoroutine(Wave(finalWaveSize, keep.transform.position));   // pour out of the keep itself: they fight at once
            var gm = FindFirstObjectByType<GameManager>();
            if (gm != null) gm.Announce("QUÂN TIẾP VIỆN CUỐI CÙNG!");
        }
        if (wave >= maxWaves) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer += interval;
        StartCoroutine(Wave(perWave));
    }

    bool finalSent;
    public bool FinalWaveSent { get { return finalSent; } }

    IEnumerator Wave(int count, Vector3? from = null)
    {
        wave++;
        if (from.HasValue)
        {   // last stand: everyone at once, in a ring around the keep, so they hit as one block
            for (int i = 0; i < count; i++)
                SpawnOne(false, from.Value + (Vector3)(Quaternion.Euler(0f, 0f, 360f * i / count) * Vector3.right * 0.8f), finalWaveBoost);
            yield break;
        }
        for (int i = 0; i < count && !Stopped; i++)
        {
            SpawnOne(false, from);
            yield return new WaitForSeconds(spacing);
        }
    }

    void BuildGrid()
    {
        var cannons = FindObjectsByType<Cannon>(FindObjectsSortMode.None);
        areas = new Rect[guardAreas.Length + outsideAreas.Length];
        guardAreas.CopyTo(areas, 0); outsideAreas.CopyTo(areas, guardAreas.Length);
        cells = new Vector2[areas.Length][]; occupant = new UnitController[areas.Length][];
        var list = new System.Collections.Generic.List<Vector2>();
        for (int a = 0; a < areas.Length; a++)
        {
            var r = areas[a];
            int cols = Mathf.Max(1, Mathf.FloorToInt(r.width / cellSize.x)), rows = Mathf.Max(1, Mathf.FloorToInt(r.height / cellSize.y));
            list.Clear();
            for (int c = 0; c < cols; c++)
                for (int k = 0; k < rows; k++)   // each column shifted by its own fraction of a row: no two posts share a y, so draw order never flips
                {
                    var post = new Vector2(r.xMin + (c + 0.5f) * cellSize.x, r.yMax - (k + 0.5f + (float)c / cols) * cellSize.y);
                    if (!OnCannon(post, cannons)) list.Add(post);
                }
            cells[a] = list.ToArray(); occupant[a] = new UnitController[cells[a].Length];
        }
    }

    // A soldier standing here would overlap a cannon's sprite (soldier is drawn up from its feet, cannon around its base).
    bool OnCannon(Vector2 post, Cannon[] cannons)
    {
        foreach (var c in cannons)
        {
            if (cannonKeepOut.Contains(post - (Vector2)c.transform.position)) return true;
        }
        return false;
    }

    // Free post in the preferred area (else any area), as far as possible from the soldiers already there,
    // so a small garrison spreads over the whole area instead of lining up. False when every post is taken.
    bool Outside(int area) { return area >= guardAreas.Length; }

    int Count(bool outside)
    {
        int n = 0;
        for (int a = 0; a < cells.Length; a++)
            if (Outside(a) == outside) for (int j = 0; j < cells[a].Length; j++) if (Taken(a, j)) n++;
        return n;
    }

    // Areas on the side (inside/outside) with fewer guards come first, so the garrison splits half and half.
    bool FreePost(int prefer, out int area, out int cell)
    {
        bool wantOutside = outsideAreas.Length > 0 && Count(true) < Count(false);
        var order = new System.Collections.Generic.List<int>();
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < cells.Length; i++)
            {
                int a = (prefer + i) % cells.Length;
                if ((Outside(a) == wantOutside) == (pass == 0)) order.Add(a);
            }
        foreach (int a2 in order)
        {
            area = a2;
            cell = -1; float best = -1f;
            for (int j = 0; j < cells[area].Length; j++)
            {
                if (Taken(area, j)) continue;
                float near = float.MaxValue;
                for (int k = 0; k < cells[area].Length; k++)
                    if (Taken(area, k)) near = Mathf.Min(near, (cells[area][k] - cells[area][j]).sqrMagnitude);
                near = near == float.MaxValue ? Random.value : near + Random.value * 0.01f;   // empty area: random post; else break ties
                if (near > best) { best = near; cell = j; }
            }
            if (cell >= 0) return true;
        }
        area = cell = -1;
        return false;
    }

    bool Taken(int area, int cell) { var o = occupant[area][cell]; return o != null && !o.GetComponent<Health>().IsDead; }

    // atPost: appear directly at the guard post (starting garrison) instead of walking out of the barracks
    // from: where a walking soldier appears (default: the barracks)
    // boost > 0: fixed HP/damage multiplier instead of the per-wave growth (final wave)
    void SpawnOne(bool atPost, Vector3? from = null, float boost = 0f)
    {
        int a, c;
        if (!FreePost(nextEnemy, out a, out c)) return;   // shortcut: a full garrison simply skips the spawn; add more areas to hold more
        var post = cells[a][c];
        var go = Instantiate(enemies[nextEnemy++ % enemies.Length], atPost ? (Vector3)post : from ?? transform.position, Quaternion.identity);
        var uc = go.GetComponent<UnitController>();
        occupant[a][c] = uc;
        int o = a - guardAreas.Length;
        uc.path = !atPost && o >= 0 && o < outsideVia.Length
            ? new Vector2[] { go.transform.position, outsideVia[o], post }
            : new Vector2[] { go.transform.position, post };
        uc.minX = Outside(a) ? outsideHoldLineX : holdLineX;
        uc.maxY = holdLineY;
        uc.guard = true;
        float k = boost > 0f ? boost : 1f + Mathf.Min(growthPerWave * (atPost ? 0 : wave), maxGrowth);
        if (k != 1f) { uc.damage *= k; go.GetComponent<Health>().ScaleHp(k); }
    }
}
