using System.Collections;
using UnityEngine;

// Defender cannon: fires at attackers in range, preferring its priority element.
[RequireComponent(typeof(Health))]
public class Cannon : MonoBehaviour
{
    [Tooltip("Heat cannon = Fire (counters Water units), Frost cannon = Water (counters Fire units).")]
    public Element attackElement = Element.Fire;
    [Tooltip("Targets of this element are shot first (sheet column 'Ưu tiên').")]
    public Element priority = Element.None;
    public float range = 6f;
    public float interval = 1.5f;
    public float damage = 50f;
    [Tooltip("Frost cannon: hit target moves at this fraction of its speed. 1 = no slow.")]
    public float slowFactor = 1f;
    public float slowSeconds = 0f;
    [Tooltip("Heat cannon ('Khắc chế hồi phục'): hit target cannot be healed for this many seconds. 0 = off.")]
    public float healBlockSeconds = 0f;
    [Tooltip("Muzzle offset from the pivot (barrel points left).")]
    public Vector2 muzzle = new Vector2(-1.1f, 0.8f);
    public ProjectileVisual visual;

    Health hp;
    SpriteRenderer sr;
    float cooldown;
    Vector3 home;

    void Awake()
    {
        hp = GetComponent<Health>();
        sr = GetComponent<SpriteRenderer>();
        cooldown = Random.Range(0f, interval);
        home = transform.position;
        if (visual == null) Debug.LogWarning(name + ": Cannon has no ProjectileVisual assigned, it will not fire.", this);
    }

    void Update()
    {
        if (hp.IsDead || visual == null) return;
        if (sr != null) sr.color = hp.Disabled ? new Color(0.55f, 0.65f, 1f) : Color.white;   // Thunder Lock tint
        if (hp.Disabled) return;
        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;
        var target = Health.Nearest(Team.Attacker, home, range, priority);
        if (target == null) return;
        cooldown = interval;
        Projectile.Spawn((Vector2)home + muzzle, target, damage, attackElement, visual).WithSlow(slowFactor, slowSeconds).WithHealBlock(healBlockSeconds).From(hp);
        if (visual.recoil > 0f) StartCoroutine(Recoil());
    }

    // Kick back away from the muzzle, then ease home.
    IEnumerator Recoil()
    {
        Vector3 kick = -(Vector3)muzzle.normalized * visual.recoil;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            float k = t < 0.05f ? t / 0.05f : 1f - (t - 0.05f) / 0.2f;
            transform.position = home + kick * k;
            yield return null;
        }
        transform.position = home;
    }
}
