using UnityEngine;

// Flies from A to the target (following it while it lives) on an arc, then deals damage (and an optional slow).
// All looks come from a ProjectileVisual asset.
public class Projectile : MonoBehaviour
{
    Health target, source;
    Vector3 start, end, last;
    float damage, duration, t, slowFactor = 1f, slowSeconds, splash, healBlock;
    Element element;
    ProjectileVisual vis;

    public static Projectile Spawn(Vector2 from, Health target, float damage, Element element, ProjectileVisual vis)
    {
        var go = new GameObject("Projectile");
        go.transform.position = from;
        go.transform.localScale = Vector3.one * vis.size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = vis.GetSprite(); sr.color = vis.tint; sr.sortingOrder = 50;
        if (vis.trailTime > 0f)
        {
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = vis.trailTime; tr.minVertexDistance = 0.05f;
            tr.widthCurve = AnimationCurve.Linear(0f, vis.trailWidth, 1f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(vis.trailColor, 0f), new GradientColorKey(vis.trailColor, 1f) },
                      new[] { new GradientAlphaKey(vis.trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.material = Vfx.TrailMaterial; tr.sortingOrder = 49;
        }
        var p = go.AddComponent<Projectile>();
        p.target = target; p.start = p.last = from; p.damage = damage; p.element = element; p.vis = vis;
        p.end = AimPoint(target);
        MusicPlayer.Sfx(vis.fireSound);
        p.duration = Mathf.Max(0.1f, Vector2.Distance(from, p.end) / vis.speed);
        if (vis.muzzleFlash)
        {
            Vfx.Flash(from, vis.muzzleColor, 1f);
            Vfx.Smoke(from, vis.smokeColor, 3, 0.5f);
        }
        return p;
    }

    public Projectile From(Health shooter) { source = shooter; return this; }

    public Projectile WithHealBlock(float seconds) { healBlock = seconds; return this; }

    public Projectile WithSplash(float radius) { splash = radius; return this; }

    public Projectile WithSlow(float factor, float seconds) { slowFactor = factor; slowSeconds = seconds; return this; }

    static Vector3 AimPoint(Health h) { return h.transform.position + Vector3.up * h.aimHeight; }

    void Update()
    {
        if (target != null && !target.IsDead && target.gameObject.activeInHierarchy) end = AimPoint(target);
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        Vector3 p = Vector3.Lerp(start, end, k);
        p.y += vis.arc * 4f * k * (1f - k);
        transform.position = p;
        if (vis.alignToVelocity && (p - last).sqrMagnitude > 1e-6f)
        {
            var d = p - last;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        last = p;
        if (k < 1f) return;

        Vfx.Flash(p, vis.impactColor, vis.impactSize);
        if (vis.sparks > 0) Vfx.Burst(p, vis.impactColor, vis.sparks, vis.sparkSpeed, 0.18f, vis.sparkGravity);
        if (vis.smokePuffs > 0) Vfx.Smoke(p, vis.smokeColor, vis.smokePuffs, vis.impactSize * 0.8f);
        Vfx.Shake(vis.shake);
        if (target != null)
        {
            if (splash > 0f)
            {
                Health.DamageArea(target.team, target.transform.position, splash, damage, element, target, source);
                Vfx.Flash(target.transform.position, vis.impactColor, splash * 2f);
            }
            target.Damage(damage, element, source);
            if (slowSeconds > 0f && !target.IsDead) target.Slow(slowFactor, slowSeconds);
            if (healBlock > 0f && !target.IsDead) target.BlockHeal(healBlock);
        }
        Destroy(gameObject);
    }
}
