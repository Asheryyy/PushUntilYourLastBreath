using System.Collections;
using UnityEngine;

// Unit of either team: walks its path, stops to attack the nearest enemy (other team) in range.
[RequireComponent(typeof(Health))]
public class UnitController : MonoBehaviour
{
    [Tooltip("Gold needed to summon this unit (sheet column 'VÀNG').")]
    public int goldCost = 15;
    [Tooltip("Sheet column 'Điểm quân' (not used by the rules yet).")]
    public int unitPoints = 15;
    [Tooltip("Units per second (sheet 'Move/s').")]
    public float speed = 2.5f;
    public float range = 6f;
    [Tooltip("Leave the road and walk to a defender structure within this distance (melee units need it to reach cannons/core).")]
    public float aggroRange = 4f;
    public float damage = 50f;
    [Tooltip("Sheet 'Attack/s'.")]
    public float attacksPerSecond = 1f;
    [Tooltip("Hit frame: seconds into the attack animation when damage lands (frame / 12 fps).")]
    public float releaseDelay = 0.45f;
    public Element attackElement = Element.Fire;
    [Tooltip("Projectile look for ranged units. Leave empty for melee: damage is applied directly at the hit frame.")]
    public ProjectileVisual arrowVisual;

    [HideInInspector] public Vector2[] path;
    [HideInInspector] public float minX = float.NegativeInfinity, maxY = float.PositiveInfinity;   // enemy guards stay right of / below these lines (set by WaveSpawner)
    [Tooltip("Guards only (set by WaveSpawner): keep chasing whoever hit them for this long after the last hit.")]
    public float revengeSeconds = 6f;
    [Tooltip("Guards only: run to help a structure of their team hit in the last revengeSeconds if its attacker is within this distance.")]
    public float defendRange = 12f;
    [Tooltip("Idle units (no order left to walk) join the fight: they run at whatever an ally within this distance is attacking, or at whoever shoots them.")]
    public float assistRange = 7f;
    [Tooltip("Allies closer than this push each other apart, so a fight doesn't pile them onto one spot.")]
    public float personalSpace = 0.5f;
    [HideInInspector] public bool guard;   // enemy garrison: hold the post (last path point), only chase the attacker, then walk back   // enemy guards never step left of this line (set by WaveSpawner)
    [HideInInspector] public float nextHitMultiplier = 1f, nextHitSplash;   // set by UnitSkill (Flame Arrow), used once
    public Health CurrentTarget { get; private set; }
    public Health ChaseTarget { get; private set; }
    int next = 1;
    Health hp;
    Animator anim;
    SpriteRenderer sr;
    float cooldown;

    void Awake()
    {
        hp = GetComponent<Health>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        hp.Died += OnDied;
    }

    // Draw order: lower on screen = in front, so overlapping units don't swap places every frame (flicker).
    // All units sit a little in front of the z = 0 map art, as before.
    void LateUpdate()
    {
        var p = transform.position;
        p.z = -0.5f + p.y * 0.001f;
        transform.position = p;
    }

    void Update()
    {
        if (hp.IsDead) return;
        Act();
        Separate();
    }

    void Act()
    {
        cooldown -= Time.deltaTime;
        sr.color = hp.Slowed ? new Color(0.65f, 0.85f, 1f) : Color.white;   // frosted while slowed

        Team foe = hp.team == Team.Attacker ? Team.Defender : Team.Attacker;
        if (focus != null && focus.IsDead) focus = null;
        bool focusInRange = focus != null && InReach(focus);
        // focused units ignore other enemies, except whatever blocks the way (gates) and whoever is hitting them right now
        // otherwise soldiers first: a soldier close by (in range, or within aggro to run at) beats any cannon / gate / keep
        Health soldier = null, target, mt = null;
        if (focusInRange) target = focus;
        else if (focus != null) target = HitBy(range) ?? Blocker(foe);
        else if ((mt = MeleeTarget()) != null)   // ranged: shoot whatever our melee is hitting (walk up if too far), one target for the squad
            target = InReach(mt) ? mt : null;
        else
        {
            var cur = CurrentTarget != null && !CurrentTarget.IsDead && CurrentTarget.team == foe && InReach(CurrentTarget) ? CurrentTarget : null;
            soldier = cur != null && cur.IsUnit ? cur : Health.Nearest(foe, transform.position, Mathf.Max(range, aggroRange), true);   // stick to the one we're hitting
            bool soldierInRange = soldier != null && InReach(soldier);
            target = soldier != null ? (soldierInRange ? soldier : null) : cur ?? Health.Nearest(foe, transform.position, range);
            if (soldier != null && !soldierInRange)
            {   // don't run through a standing gate after a soldier behind it: break the gate first
                var gate = Blocker(foe);
                if (gate != null && gate.hideOnDeath && ((Vector2)(gate.transform.position - transform.position)).sqrMagnitude
                        < ((Vector2)(soldier.transform.position - transform.position)).sqrMagnitude) { target = gate; soldier = null; }
            }
        }
        CurrentTarget = target;
        ChaseTarget = target != null ? null : guard ? GuardChase(foe) : focus != null ? HitBy(aggroRange) : mt ?? soldier ?? Health.Nearest(foe, transform.position, aggroRange) ?? Assist();
        if (target != null)
        {
            anim.SetBool("isRunning", false);
            Face(target.transform.position.x);
            if (cooldown <= 0f)
            {
                cooldown = 1f / Mathf.Max(0.01f, attacksPerSecond);
                anim.SetTrigger("Shoot");
                StartCoroutine(Release(target));
            }
            return;
        }

        var chase = ChaseTarget;
        if (chase != null)
        {
            Face(chase.transform.position.x);
            transform.position = Leash(Vector2.MoveTowards(transform.position, chase.transform.position, speed * hp.SpeedMultiplier * Time.deltaTime));
            anim.SetBool("isRunning", true);
            return;
        }

        if (guard && path != null && path.Length > 0) { MoveTo(path[path.Length - 1]); return; }   // back to the post

        if (focus != null && (path == null || next >= path.Length))
        {   // close the last gap, but not ahead of the tanks
            if (HeldBack()) anim.SetBool("isRunning", false); else MoveTo(focus.transform.position);
            return;
        }
        if (path == null || next >= path.Length || HeldBack()) { anim.SetBool("isRunning", false); return; }
        Vector2 pos = transform.position;
        next = Ahead(next);
        Vector2 step = Vector2.MoveTowards(pos, path[next], speed * hp.SpeedMultiplier * Time.deltaTime);
        Face(path[next].x);
        transform.position = Leash(step);
        anim.SetBool("isRunning", true);
        // Separate() keeps allies apart, so several can't touch one shared point (road waypoints, or two
        // orders to the same spot): close enough counts, tighter for the final formation slot
        float reach = next < path.Length - 1 ? personalSpace : personalSpace * 0.5f;
        if ((step - path[next]).sqrMagnitude < reach * reach) next++;
    }

    public bool IsMelee { get { return arrowVisual == null; } }
    [Tooltip("Tank: leads group orders; the other units in the same order stay behind it (a lone order still goes anywhere).")]
    public bool tank;

    // Player order: walk this route (first point = current position), fighting whatever comes in range.
    // lag = how far behind the squad's front line this unit's spot is; screen = melee of the same order to stay behind.
    // focus = enemy to attack first (player's focus order); null for a plain move.
    public void MoveAlong(Vector2[] route, int squad = 0, float lag = 0f, UnitController[] screen = null, Health focus = null)
    {
        path = route; next = 1; this.squad = squad; this.lag = lag; this.screen = screen; this.focus = focus;
    }

    public Health Focus { get { return focus; } }
    public bool Arrived { get { return path == null || next >= path.Length; } }   // no order left to walk
    Health focus;

    int squad; float lag; UnitController[] screen;

    float Remaining
    {
        get
        {
            if (path == null || next >= path.Length) return 0f;
            int k = Ahead(next);
            float d = Vector2.Distance(transform.position, path[k]);
            for (int i = k + 1; i < path.Length; i++) d += Vector2.Distance(path[i - 1], path[i]);
            return d;
        }
    }

    // Enemy that hit this unit in the last 2 s and is within 'within', else null (focused units fight back, then resume).
    Health HitBy(float within)
    {
        var a = hp.LastAttacker;
        if (a == null || a.IsDead || a.team == hp.team || Time.time - hp.LastHitTime > 2f) return null;
        return ((Vector2)(a.transform.position - transform.position)).sqrMagnitude <= within * within ? a : null;
    }

    // Idle and nothing in aggro range: the enemy that shot us, else the nearest enemy an ally close by is attacking
    // (soldiers before structures).
    // Only when idle, so a player's move order is never hijacked.
    Health Assist()
    {
        if (speed <= 0f || (path != null && next < path.Length)) return null;
        var shooter = HitBy(assistRange);
        if (shooter != null) return shooter;
        Health best = null; float bestD = float.MaxValue, r2 = assistRange * assistRange;
        Vector2 me = transform.position;
        foreach (var h in Health.All)
        {
            if (h.team != hp.team || h == hp || h.IsDead || !h.IsUnit || ((Vector2)h.transform.position - me).sqrMagnitude > r2) continue;
            var t = h.Unit.CurrentTarget;
            if (t == null || t.IsDead || !t.gameObject.activeInHierarchy) continue;
            float d = ((Vector2)t.transform.position - me).sqrMagnitude;
            bool better = best == null || (t.IsUnit && !best.IsUnit) || (t.IsUnit == best.IsUnit && d < bestD);
            if (better) { bestD = d; best = t; }
        }
        return best;
    }

    // Soft push away from allies standing too close (enemies are left alone: melee needs to reach them).
    // In attack range. The target already being hit keeps counting a bit further (personalSpace), so a nudge from
    // an ally doesn't flip the unit between attacking and running every few frames (looked like jittery animation).
    bool InReach(Health t)
    {
        float r = range + (t == CurrentTarget ? personalSpace : 0f);
        return ((Vector2)(t.transform.position - transform.position)).sqrMagnitude <= r * r;
    }

    void Separate()
    {
        if (speed <= 0f) return;   // gold producers stay put (others still step around them)
        Vector2 me = transform.position, push = Vector2.zero;
        float r2 = personalSpace * personalSpace;
        foreach (var h in Health.All)
        {
            if (h == hp || h.team != hp.team || h.IsDead || !h.IsUnit) continue;
            Vector2 d = me - (Vector2)h.transform.position;
            float m = d.sqrMagnitude;
            if (m >= r2) continue;
            if (m < 1e-6f) { float a = GetInstanceID() * 2.4f; d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }   // exactly stacked: a fixed direction per unit (random each frame shook)
            push += d.normalized * (personalSpace - Mathf.Sqrt(m));
        }
        // a unit busy attacking stands its ground: it gives way slowly, the ones walking around it make the room
        if (push != Vector2.zero) transform.position = Leash(me + push * Mathf.Min(1f, (CurrentTarget != null ? 1.5f : 6f) * Time.deltaTime));
    }

    // Ranged unit: the target of the nearest melee ally within assistRange, else null.
    Health MeleeTarget()
    {
        if (IsMelee) return null;
        Health best = null; float bestD = assistRange * assistRange;
        Vector2 me = transform.position;
        foreach (var h in Health.All)
        {
            if (h.team != hp.team || h == hp || h.IsDead || !h.IsUnit || !h.Unit.IsMelee) continue;
            var t = h.Unit.CurrentTarget;
            if (t == null || t.IsDead) continue;
            float d = ((Vector2)h.transform.position - me).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = t; }
        }
        return best;
    }

    // While focused: ignore soldiers, only stop for a structure in range (a gate in the way).
    Health Blocker(Team foe)
    {
        Health best = null; float bestD = range * range;
        foreach (var h in Health.All)
        {
            if (h.team != foe || h.IsDead || h.IsUnit) continue;
            float d = ((Vector2)(h.transform.position - transform.position)).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = h; }
        }
        return best;
    }

    // After chasing off the road the unit may already be past waypoint k: skip it instead of walking back.
    int Ahead(int k)
    {
        Vector2 pos = transform.position;
        while (k < path.Length - 1 && Vector2.Dot(path[k] - pos, path[k] - path[k - 1]) <= 0f) k++;
        return k;
    }

    // One order can split a group over both roads; progress along different roads can't be compared, so only wait
    // for melee on the same road: the routes share a road point (straight routes, 2 points, have none).
    bool SameRoad(UnitController m)
    {
        if (path == null || m.path == null) return false;
        if (path.Length < 3 || m.path.Length < 3) return path.Length < 3 && m.path.Length < 3;
        for (int i = 1; i < path.Length - 1; i++)
            for (int j = 1; j < m.path.Length - 1; j++)
                if ((path[i] - m.path[j]).sqrMagnitude < 0.01f) return true;
        return false;
    }

    // Ranged unit about to pass the rearmost melee of its squad (compared by progress along the march): wait.
    bool HeldBack()
    {
        if (screen == null) return false;
        float rear = float.NegativeInfinity;
        foreach (var m in screen)
            if (m != null && !m.hp.IsDead && m.squad == squad && SameRoad(m)) rear = Mathf.Max(rear, m.lag + m.Remaining);
        return lag + Remaining < rear + 0.5f;
    }

    IEnumerator Release(Health target)
    {
        yield return new WaitForSeconds(releaseDelay);
        if (hp.IsDead || target == null || target.IsDead) yield break;
        float dmg = damage * nextHitMultiplier, splash = nextHitSplash;
        nextHitMultiplier = 1f; nextHitSplash = 0f;
        if (arrowVisual == null)   // melee hit
        {
            MusicPlayer.Sfx("TiengChemKiem");
            var tc = target.GetComponent<UnitController>();
            if (tc != null && tc.tank && target.team == Team.Attacker) MusicPlayer.Sfx("TiengDanhTrungKhien");   // player's tank blocks the blade
            if (splash > 0f) Health.DamageArea(target.team, target.transform.position, splash, dmg, attackElement, target, hp);
            target.Damage(dmg, attackElement, hp);
            yield break;
        }
        float side = sr.flipX ? 0.45f : -0.45f;
        Projectile.Spawn((Vector2)transform.position + new Vector2(side, 0.9f), target, dmg, attackElement, arrowVisual).WithSplash(splash).From(hp);
    }

    Health Revenge()
    {
        var a = hp.LastAttacker;
        return a != null && !a.IsDead && a.team != hp.team && Time.time - hp.LastHitTime < revengeSeconds ? a : null;
    }

    // Guard: whoever hit it, else the nearest foe within aggro range, but only if it can get into attack range
    // without crossing its leash lines (otherwise it would pace at the line); none = walk back to the post.
    Health GuardChase(Team foe)
    {
        var r = Revenge();
        if (r != null && Reachable(r)) return r;
        Health best = null; float bestD = defendRange * defendRange;
        foreach (var s in Health.All)
        {   // a cannon/gate/keep under attack: go help, even from the posts outside the walls
            if (s.team != hp.team || s.IsDead || s.IsUnit || Time.time - s.LastHitTime > revengeSeconds) continue;
            var a = s.LastAttacker;
            if (a == null || a.IsDead || !Reachable(a)) continue;
            float d = ((Vector2)(a.transform.position - transform.position)).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = a; }
        }
        if (best != null) return best;
        bestD = aggroRange * aggroRange;
        foreach (var h in Health.All)
        {
            if (h.team != foe || h.IsDead || !h.IsUnit || !Reachable(h)) continue;
            float d = ((Vector2)(h.transform.position - transform.position)).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = h; }
        }
        return best;
    }

    bool Reachable(Health h)
    {
        Vector2 p = h.transform.position;
        return p.x >= minX - range && p.y <= maxY + range;
    }

    void MoveTo(Vector2 p)
    {
        Vector2 pos = transform.position;
        bool far = (p - pos).sqrMagnitude > 0.0025f;
        if (far) { Face(p.x); transform.position = Leash(Vector2.MoveTowards(pos, p, speed * hp.SpeedMultiplier * Time.deltaTime)); }
        anim.SetBool("isRunning", far);
    }

    Vector2 Leash(Vector2 p) { p.x = Mathf.Max(p.x, minX); p.y = Mathf.Min(p.y, maxY); return p; }

    // Sprites face left by default.
    void Face(float x)
    {
        if (Mathf.Abs(x - transform.position.x) > 0.05f) sr.flipX = x > transform.position.x;
    }

    void OnDied(Health h)
    {
        sr.color = Color.white;   // Health darkens dead Defender structures; enemy soldiers play Die instead
        anim.SetBool("isRunning", false);
        anim.SetTrigger("Die");
        if (hp.team == Team.Defender) MusicPlayer.Sfx("TiengLichDichChet");
        Destroy(gameObject, 1.6f);
    }
}
