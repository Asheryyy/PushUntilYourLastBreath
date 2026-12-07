using System.Collections.Generic;
using UnityEngine;

public enum Element { None, Fire, Water, Earth, Wind, Lightning }
public enum Team { Attacker, Defender }

// Hit points, defense, element, gold reward and slow status for both units and structures.
public class Health : MonoBehaviour
{
    public static readonly List<Health> All = new List<Health>();

    [Tooltip("Design ID from the balance sheet, e.g. U_FIRE, B_FROST.")]
    public string id = "";
    public Team team = Team.Defender;
    public Element element = Element.None;
    public float maxHp = 100f;
    [Tooltip("Damage taken = dmg * 100 / (100 + defense).")]
    public float defense = 0f;
    [Tooltip("Gold the attacker player earns when this dies (defenders and, later, enemy soldiers).")]
    public int goldReward = 0;
    [Tooltip("Height above the pivot that projectiles aim at (units).")]
    public float aimHeight = 0.8f;
    [Tooltip("Height of the health bar above the pivot (units).")]
    public float barHeight = 1.8f;
    [Tooltip("Structures only: hide the object when destroyed (gate), otherwise darken it.")]
    public bool hideOnDeath;

    public const float CounterMultiplier = 2f;

    public float Hp { get; private set; }
    public bool IsDead { get { return Hp <= 0f; } }
    public event System.Action<Health> Died;
    public Health LastAttacker { get; private set; }   // who hit us last (guards strike back at it)
    public float LastHitTime { get; private set; }
    public static event System.Action<Health> AnyDied;   // fires for every death, including soldiers spawned later

    float slowUntil, slowFactor = 1f, hasteUntil, hasteFactor = 1f, guardUntil, guardFactor = 1f, disabledUntil, healBlockUntil;
    public bool Slowed { get { return Time.time < slowUntil; } }
    public float SpeedMultiplier { get { return (Slowed ? slowFactor : 1f) * (Time.time < hasteUntil ? hasteFactor : 1f); } }
    public bool Guarded { get { return Time.time < guardUntil; } }
    // structures (cannons) stop working while disabled (Thunder Lock)
    public bool Disabled { get { return Time.time < disabledUntil; } }

    // cached once: checked every frame by targeting, skills and the bar drawer
    public bool IsUnit { get; private set; }      // soldier of either team (has a UnitController); otherwise a structure
    public UnitController Unit { get; private set; }
    public bool IsCannon { get; private set; }
    public UnitSkill Skill { get; private set; }

    void Awake()
    {
        Hp = maxHp;
        Unit = GetComponent<UnitController>();
        IsUnit = Unit != null;
        IsCannon = GetComponent<Cannon>() != null;
        Skill = GetComponent<UnitSkill>();
    }
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // Heat cannon (Fire) counters Water units, Frost cannon (Water) counters Fire units.
    public static float Multiplier(Element attack, Element target)
    {
        bool counters = (attack == Element.Fire && target == Element.Water) || (attack == Element.Water && target == Element.Fire);
        return counters ? CounterMultiplier : 1f;
    }

    // Balance sheet formula. 'baseDamage' already includes the skill multiplier (Flame Arrow) when one applies.
    //   Damage Output    = Base DMG x Skill x Buff x Counter
    //   Damage Reduction = Defense / (100 + Defense)
    //   Damage Taken     = Damage Output x (1 - Damage Reduction)
    public static float DamageTaken(float baseDamage, float skill, float buff, float counter, float defense)
    {
        float output = baseDamage * skill * buff * counter;
        float reduction = Mathf.Max(0f, defense) / (100f + Mathf.Max(0f, defense));
        return output * (1f - reduction);
    }

    public void Damage(float amount, Element attackElement, Health source = null)
    {
        if (IsDead) return;
        if (source != null) { LastAttacker = source; LastHitTime = Time.time; }
        Hp -= DamageTaken(amount, 1f, Guarded ? guardFactor : 1f, Multiplier(attackElement, element), defense);
        if (Hp > 0f) return;
        Hp = 0f;
        if (!IsUnit) MusicPlayer.Sfx("TiengDanhSapUSung");   // cannon, gate, keep
        if (team == Team.Defender)
        {
            if (hideOnDeath) gameObject.SetActive(false);
            else { var sr = GetComponent<SpriteRenderer>(); if (sr) sr.color = new Color(0.3f, 0.3f, 0.3f, 1f); }
        }
        if (Died != null) Died(this);
        if (AnyDied != null) AnyDied(this);
    }

    // Stronger copy (enemy waves): multiplies max HP and refills it.
    public void ScaleHp(float k) { maxHp *= k; Hp = maxHp; }

    public bool HealBlocked { get { return Time.time < healBlockUntil; } }
    public void Heal(float amount) { if (!IsDead && !HealBlocked) Hp = Mathf.Min(maxHp, Hp + amount); }
    public void BlockHeal(float seconds) { healBlockUntil = Mathf.Max(healBlockUntil, Time.time + seconds); }
    public void Guard(float damageTakenFactor, float seconds) { guardFactor = damageTakenFactor; guardUntil = Time.time + seconds; }
    public void Haste(float factor, float seconds) { hasteFactor = factor; hasteUntil = Time.time + seconds; }
    public void Disable(float seconds) { disabledUntil = Mathf.Max(disabledUntil, Time.time + seconds); }

    // Splash damage to every 'team' member within 'radius' of 'centre', except 'skip' (already hit).
    public static void DamageArea(Team team, Vector2 centre, float radius, float amount, Element element, Health skip, Health source = null)
    {
        foreach (var h in All.ToArray())   // copy: a kill can disable the object and edit All
            if (h != skip && h.team == team && !h.IsDead && ((Vector2)h.transform.position - centre).sqrMagnitude <= radius * radius)
                h.Damage(amount, element, source);
    }

    // Keeps the strongest slow if several overlap.
    public void Slow(float factor, float seconds)
    {
        if (Time.time >= slowUntil || factor < slowFactor) slowFactor = factor;
        slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
    }

    // soldiersOnly: units of that team, no structures.
    public static Health Nearest(Team team, Vector3 from, float range, bool soldiersOnly)
    {
        Health best = null;
        float bestD = range * range;
        foreach (var h in All)
        {
            if (h.team != team || h.IsDead || (soldiersOnly && !h.IsUnit)) continue;
            float d = ((Vector2)(h.transform.position - from)).sqrMagnitude;
            if (d <= bestD) { best = h; bestD = d; }
        }
        return best;
    }

    public static Health Nearest(Team team, Vector3 from, float range)
    {
        return Nearest(team, from, range, Element.None);
    }

    // Nearest target in range; if 'priority' is set, any target of that element wins over the others.
    public static Health Nearest(Team team, Vector3 from, float range, Element priority)
    {
        Health best = null;
        float bestD = float.MaxValue, r2 = range * range;
        bool bestIsPriority = false;
        foreach (var h in All)
        {
            if (h.team != team || h.IsDead) continue;
            float d = ((Vector2)(h.transform.position - from)).sqrMagnitude;
            if (d > r2) continue;
            bool isPriority = priority != Element.None && h.element == priority;
            if (best == null || (isPriority && !bestIsPriority) || (isPriority == bestIsPriority && d < bestD))
            { best = h; bestD = d; bestIsPriority = isPriority; }
        }
        return best;
    }
}
