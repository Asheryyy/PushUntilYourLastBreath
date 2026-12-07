using UnityEngine;

// Code-only placeholder effects: flashes, sparks, smoke, camera shake and placeholder sprites.
// Swap in real art by assigning sprites on the ProjectileVisual assets.
public static class Vfx
{
    static Sprite dot, arrow, ball;
    static Material trailMat;

    public static Material TrailMaterial
    {
        get { if (trailMat == null) trailMat = new Material(Shader.Find("Sprites/Default")); return trailMat; }
    }

    public static Sprite Dot()
    {
        if (dot != null) return dot;
        const int N = 32;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
        tex.Apply();
        return dot = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    // Arrow pointing +X, 1 unit long.
    public static Sprite ArrowSprite()
    {
        if (arrow != null) return arrow;
        const int W = 64, H = 16;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var clear = new Color(0, 0, 0, 0);
        var shaft = new Color(0.55f, 0.36f, 0.18f, 1f);
        var head = new Color(0.85f, 0.85f, 0.9f, 1f);
        var feather = new Color(0.9f, 0.25f, 0.1f, 1f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = clear;
                float cy = Mathf.Abs(y + 0.5f - H / 2f);
                if (x >= 6 && x < 50 && cy < 1.8f) c = shaft;
                if (x >= 48 && cy < (W - x) * 0.45f) c = head;                       // triangle tip
                if (x < 14 && cy >= 1f && cy < 1f + (14 - x) * 0.45f && (x + (int)cy) % 3 != 0) c = feather;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return arrow = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W);
    }

    // Shaded white sphere (tint it per projectile).
    public static Sprite BallSprite()
    {
        if (ball != null) return ball;
        const int N = 32;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var light = new Vector2(N * 0.35f, N * 0.68f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(p, new Vector2(N / 2f, N / 2f)) / (N / 2f);
                if (d > 1f) { tex.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                float shade = Mathf.Lerp(1f, 0.35f, d * d);
                float spec = Mathf.Clamp01(1f - Vector2.Distance(p, light) / (N * 0.18f));
                float v = Mathf.Clamp01(shade + spec * 0.8f);
                float edge = Mathf.Clamp01((1f - d) * N / 2f);
                tex.SetPixel(x, y, new Color(v, v, v, edge));
            }
        tex.Apply();
        return ball = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    static VfxParticle Spawn(Vector3 pos, Color color, float size, int order)
    {
        var go = new GameObject("vfx");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Dot(); sr.color = color; sr.sortingOrder = order;
        var p = go.AddComponent<VfxParticle>();
        p.startColor = color; p.startScale = size; p.endScale = size;
        go.transform.localScale = Vector3.one * size;
        return p;
    }

    // Bright expanding glow that fades out quickly.
    public static void Flash(Vector3 pos, Color color, float size)
    {
        var p = Spawn(pos, color, size * 0.4f, 56);
        p.endScale = size; p.life = 0.18f;
    }

    // Small fast particles thrown outwards (sparks, embers, ice shards).
    public static void Burst(Vector3 pos, Color color, int count, float speed, float size, float gravity)
    {
        for (int i = 0; i < count; i++)
        {
            var dir = Random.insideUnitCircle.normalized;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;        // mostly upwards, reads better from a top-down view
            var p = Spawn(pos, color, size * Random.Range(0.6f, 1.2f), 55);
            p.velocity = dir * speed * Random.Range(0.5f, 1.1f);
            p.gravity = gravity; p.drag = 2f; p.life = Random.Range(0.3f, 0.55f); p.endScale = 0f;
        }
    }

    // Soft puffs that drift up, grow and fade.
    public static void Smoke(Vector3 pos, Color color, int count, float size)
    {
        for (int i = 0; i < count; i++)
        {
            var p = Spawn(pos + (Vector3)(Random.insideUnitCircle * size * 0.3f), color, size * 0.5f, 54);
            p.velocity = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.4f, 0.9f));
            p.drag = 1.5f; p.life = Random.Range(0.6f, 1f); p.endScale = size * Random.Range(1f, 1.5f);
        }
    }

    public static void Shake(float amount)
    {
        if (amount <= 0f || Camera.main == null) return;
        var s = Camera.main.GetComponent<CameraShake>();
        if (s == null) s = Camera.main.gameObject.AddComponent<CameraShake>();
        s.Add(amount);
    }
}

public class VfxParticle : MonoBehaviour
{
    public Vector2 velocity;
    public float gravity, drag, life = 0.4f, startScale = 0.2f, endScale = 0.2f;
    public Color startColor = Color.white;
    float t;
    SpriteRenderer sr;

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        t += Time.deltaTime;
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        velocity += Vector2.up * gravity * Time.deltaTime;
        velocity *= Mathf.Max(0f, 1f - drag * Time.deltaTime);
        transform.position += (Vector3)(velocity * Time.deltaTime);
        transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, k);
        var c = startColor; c.a *= 1f - k; sr.color = c;
    }
}

public class CameraShake : MonoBehaviour
{
    float trauma;
    Vector3 offset;

    public void Add(float amount) { trauma = Mathf.Min(0.4f, trauma + amount); }

    void LateUpdate()
    {
        transform.position -= offset;
        offset = trauma > 0f ? (Vector3)(Random.insideUnitCircle * trauma) : Vector3.zero;
        transform.position += offset;
        trauma = Mathf.Max(0f, trauma - Time.deltaTime * 1.5f);
    }
}
