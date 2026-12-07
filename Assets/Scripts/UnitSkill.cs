using UnityEngine;

public enum SkillType { None, FlameArrow, HealingWave, ShieldWall, WindDash, ThunderLock }

// One active skill per unit (sheet "Kỹ năng"). Mana regenerates over time; the skill casts itself
// as soon as there is enough mana, the cooldown is over and the situation fits.
[RequireComponent(typeof(UnitController))]
public class UnitSkill : MonoBehaviour
{
    public SkillType skill = SkillType.None;
    [Tooltip("Sheet 'Giá trị': FlameArrow = x DMG, HealingWave = HP, ShieldWall = damage reduction (0.6 = 60% less), WindDash = extra speed (0.5 = +50%), ThunderLock = seconds.")]
    public float value = 1.5f;
    [Tooltip("Sheet 'Duration (s)' (ShieldWall, WindDash).")]
    public float duration;
    public float cooldown = 8f;
    [Tooltip("Mana needed per cast; also the mana cap.")]
    public float manaCost = 15f;
    public float manaRegen = 1f;
    [Tooltip("Area of the skill: splash (FlameArrow), allies healed/shielded, cannon search range (ThunderLock).")]
    public float radius = 2f;

    public float Mana { get; private set; }
    float cdLeft;
    public bool Ready { get { return Mana >= manaCost && cdLeft <= 0f; } }
    Health hp;
    UnitController uc;

    void Awake() { hp = GetComponent<Health>(); uc = GetComponent<UnitController>(); }

    void Update()
    {
        if (hp.IsDead || skill == SkillType.None) return;
        Mana = Mathf.Min(manaCost, Mana + manaRegen * Time.deltaTime);
        cdLeft -= Time.deltaTime;
        if (cdLeft > 0f || Mana < manaCost) return;
        if (!TryCast()) return;
        Mana -= manaCost;
        cdLeft = cooldown;
    }

    bool TryCast()
    {
        Vector2 me = transform.position;
        switch (skill)
        {
            case SkillType.FlameArrow:   // next attack hits x value and splashes
                if (uc.CurrentTarget == null || uc.nextHitSplash > 0f) return false;
                uc.nextHitMultiplier = value; uc.nextHitSplash = radius;
                Fx(new Color(1f, 0.45f, 0.1f));
                return true;

            case SkillType.HealingWave:  // only when an ally is missing a fair amount of HP
            {
                bool needed = false;
                foreach (var h in Health.All) if (Ally(h) && h.maxHp - h.Hp >= value * 0.5f) { needed = true; break; }
                if (!needed) return false;
                foreach (var h in Health.All.ToArray()) if (Ally(h)) h.Heal(value);
                Fx(new Color(0.3f, 0.75f, 1f));
                return true;
            }

            case SkillType.ShieldWall:   // when the fight starts
                if (uc.CurrentTarget == null) return false;
                foreach (var h in Health.All) if (Ally(h)) h.Guard(1f - value, duration);
                Fx(new Color(0.75f, 0.6f, 0.3f));
                return true;

            case SkillType.WindDash:     // charge at an enemy that is close but not yet in range
                if (uc.ChaseTarget == null) return false;
                hp.Haste(1f + value, duration);
                Fx(new Color(0.7f, 1f, 0.8f));
                return true;

            case SkillType.ThunderLock:  // silence the nearest working cannon
            {
                Health best = null; float bestD = radius * radius;
                foreach (var h in Health.All)
                {
                    if (h.team == hp.team || h.IsDead || h.Disabled || !h.IsCannon) continue;
                    float d = ((Vector2)h.transform.position - me).sqrMagnitude;
                    if (d <= bestD) { best = h; bestD = d; }
                }
                if (best == null) return false;
                best.Disable(value);
                Vfx.Flash(best.transform.position + Vector3.up * 0.8f, new Color(1f, 0.95f, 0.4f), 2f);
                Vfx.Burst(best.transform.position + Vector3.up * 0.8f, new Color(1f, 0.95f, 0.4f), 12, 3f, 0.15f, 0f);
                Fx(new Color(1f, 0.95f, 0.4f));
                return true;
            }
        }
        return false;
    }

    bool Ally(Health h)
    {
        return h.team == hp.team && !h.IsDead && h.IsUnit
            && ((Vector2)(h.transform.position - transform.position)).sqrMagnitude <= radius * radius;
    }

    void Fx(Color c)
    {
        MusicPlayer.Sfx("TiengCastChieuPhapSu");
        var p = transform.position + Vector3.up * 0.7f;
        Vfx.Flash(p, c, 1.6f);
        Vfx.Burst(p, c, 10, 2.5f, 0.14f, -1f);
    }
}
