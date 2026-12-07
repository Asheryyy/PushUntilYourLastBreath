using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Economy unit (like a sunflower): stays where it was dropped and adds gold every few seconds. It doesn't fight
// and can't be selected; enemies can still kill it. GameManager caps how many can be on the field.
// Looks busy: walks to the nearest free tree of the map (camp side), then chops it forever: its idle clip is the
// axe chop (override controller) and the tree shakes on every hit, never falls. No tree nearby: chops where it stands.
[RequireComponent(typeof(Health))]
public class GoldProducer : MonoBehaviour
{
    public int amount = 5;
    public float interval = 5f;
    [Tooltip("Looks for a map tree (Map1/Props/Tree_*) within this distance of the drop point.")]
    public float searchRadius = 6f;
    [Tooltip("Stands this far left of the trunk, axe side facing it.")]
    public float standOff = 0.45f;
    public float walkSpeed = 1.6f;
    [Tooltip("Point of the chop clip (0..1) where the axe hits the tree.")]
    public float hitPoint = 0.55f;

    static Sprite coinSprite;
    float timer;
    Health hp;
    GameManager gm;
    static readonly List<Transform> claimed = new List<Transform>();   // one chopper per tree
    Transform coin, tree;
    Quaternion treeRot;
    Vector2 spot;
    float coinHeight = 1.95f, shake, lastPhase;
    bool walking;
    Animator anim;
    UnitController uc;

    void Start()
    {
        hp = GetComponent<Health>();
        gm = FindFirstObjectByType<GameManager>();
        timer = interval;
        anim = GetComponent<Animator>();
        uc = GetComponent<UnitController>();
        PickTree();
        if (gm != null && gm.coinIcon != null)
        {   // small bobbing coin over the head: tells producers apart from fighters at a glance
            if (coinSprite == null) coinSprite = Sprite.Create(gm.coinIcon, new Rect(0, 0, gm.coinIcon.width, gm.coinIcon.height), new Vector2(0.5f, 0.5f), gm.coinIcon.width / 0.32f);
            var go = new GameObject("Coin");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = coinSprite; sr.sortingOrder = 50;
            coin = go.transform;
            var body = GetComponent<SpriteRenderer>();   // just above the idle sprite's top, whatever the art
            if (body != null && body.sprite != null) coinHeight = body.sprite.bounds.max.y + 0.3f;   // clears the HP bar
        }
    }

    void Update()
    {
        if (hp.IsDead) { if (coin != null) Destroy(coin.gameObject); return; }
        if (walking && uc.Arrived)
        {   // UnitController stops a little short of a final point: take the last steps to the trunk ourselves
            uc.speed = 0f;
            transform.position = Vector2.MoveTowards(transform.position, spot, walkSpeed * Time.deltaTime);
            if (((Vector2)transform.position - spot).sqrMagnitude < 1e-4f) { walking = false; GetComponent<SpriteRenderer>().flipX = false; }   // face the tree
        }
        if (!walking) Chop();
        if (coin != null) coin.localPosition = new Vector3(0f, coinHeight + Mathf.Sin(Time.time * 3f) * 0.06f, 0f);
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer += interval;
        if (gm != null && gm.AddGold(amount)) StartCoroutine(Popup("+" + amount));
    }

    // Nearest unclaimed map tree whose chopping spot is on the camp side; walk there (UnitController moves it).
    void PickTree()
    {
        var props = GameObject.Find("Map1/Props");
        if (props == null || gm == null || uc == null) return;
        claimed.RemoveAll(t => t == null);   // trees of an unloaded scene
        float best = searchRadius * searchRadius;
        Vector2 me = transform.position;
        foreach (Transform t in props.transform)
        {
            if (!t.name.StartsWith("Tree") || claimed.Contains(t)) continue;
            var s = (Vector2)t.position + Vector2.left * standOff;   // tree pivot = trunk base
            float d = (s - me).sqrMagnitude;
            if (d < best && gm.DropSide(s)) { best = d; tree = t; spot = s; }
        }
        if (tree == null) return;
        claimed.Add(tree);
        treeRot = tree.localRotation;
        uc.speed = walkSpeed;
        uc.MoveAlong(new[] { me, spot });
        walking = true;
    }

    void OnDestroy()
    {
        if (tree == null) return;
        claimed.Remove(tree);
        tree.localRotation = treeRot;
    }

    // Shake the tree when the looping chop clip passes the hit frame; the shake dies out in ~0.3 s.
    void Chop()
    {
        if (tree == null || anim == null) return;
        float phase = anim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
        if (lastPhase < hitPoint && phase >= hitPoint) shake = 1f;
        lastPhase = phase;
        shake = Mathf.Max(0f, shake - Time.deltaTime / 0.3f);
        tree.localRotation = treeRot * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 50f) * 2f * shake);   // rocks on its trunk base
    }

    // "+5" in gold that rises and fades over the producer.
    IEnumerator Popup(string text)
    {
        var go = new GameObject("GoldPopup");
        go.transform.position = transform.position + new Vector3(0f, 1.6f, 0f);
        var tm = go.AddComponent<TextMesh>();
        tm.text = text; tm.fontSize = 48; tm.characterSize = 0.06f; tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = tm.font.material; mr.sortingOrder = 60;
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            go.transform.position += new Vector3(0f, Time.deltaTime * 0.8f, 0f);
            tm.color = new Color(1f, 0.85f, 0.25f, 1f - t * t);
            yield return null;
        }
        Destroy(go);
    }
}
