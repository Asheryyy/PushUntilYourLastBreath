using UnityEngine;

// Draws every health bar (and mana bar) from one OnGUI, instead of one OnGUI per unit:
// Unity calls OnGUI several times per frame for each script that has it, which adds up with many units.
public class HealthBars : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("HealthBars");
        go.AddComponent<HealthBars>();
        DontDestroyOnLoad(go);
    }

    static readonly Color Black = Color.black, Blue = new Color(0.3f, 0.6f, 1f), Red = new Color(0.95f, 0.25f, 0.2f),
        Frost = new Color(0.5f, 0.9f, 1f), ManaReady = new Color(0.75f, 0.5f, 1f), Mana = new Color(0.45f, 0.3f, 0.9f);

    void OnGUI()
    {
        GUI.depth = 10;   // behind the HUD and every panel
        if (Event.current.type != EventType.Repaint) return;   // bars need no input: skip layout/mouse/key passes
        var cam = Camera.main;
        if (cam == null) return;
        var tex = Texture2D.whiteTexture;
        foreach (var h in Health.All)
        {
            // soldiers always show their bar; structures only once they have taken damage
            if (h.IsDead || (!h.IsUnit && h.Hp >= h.maxHp)) continue;
            Vector3 s = cam.WorldToScreenPoint(h.transform.position + Vector3.up * h.barHeight);
            if (s.z < 0f) continue;
            float w = h.IsUnit ? 34f : 60f;
            var r = new Rect(s.x - w / 2f, Screen.height - s.y, w, 5f);
            GUI.color = Black; GUI.DrawTexture(r, tex);
            GUI.color = h.team == Team.Attacker ? Blue : Red;
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, (w - 2) * h.Hp / h.maxHp, 3f), tex);
            if (h.Slowed) { GUI.color = Frost; GUI.DrawTexture(new Rect(r.x, r.y - 3, w, 2), tex); }

            var sk = h.Skill;
            if (sk != null && sk.skill != SkillType.None)
            {
                var m = new Rect(r.x, r.y + 6f, w, 3f);
                GUI.color = Black; GUI.DrawTexture(m, tex);
                GUI.color = sk.Ready ? ManaReady : Mana;
                GUI.DrawTexture(new Rect(m.x, m.y, w * sk.Mana / sk.manaCost, 3f), tex);
            }
        }
        GUI.color = Color.white;
    }
}
