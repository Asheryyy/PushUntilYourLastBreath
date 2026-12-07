using UnityEngine;

// Look of one kind of shot. Leave 'sprite' empty to use the code-drawn placeholder;
// drop real art in later and nothing else needs to change.
[CreateAssetMenu(menuName = "Game/Projectile Visual")]
public class ProjectileVisual : ScriptableObject
{
    public enum Placeholder { Arrow, Ball }

    [Header("Sprite (empty = placeholder)")]
    public Sprite sprite;
    public Placeholder placeholder = Placeholder.Ball;
    public Color tint = Color.white;
    [Tooltip("World size of the projectile (units).")]
    public float size = 0.35f;
    [Tooltip("Rotate the sprite along its flight direction (arrows). Sprite must point to +X.")]
    public bool alignToVelocity;

    [Header("Flight")]
    public float speed = 9f;
    [Tooltip("Height of the arc (units). 0 = straight line.")]
    public float arc = 1.2f;

    [Header("Trail")]
    public Color trailColor = new Color(1f, 0.6f, 0.2f, 0.7f);
    public float trailTime = 0.2f;
    public float trailWidth = 0.15f;

    [Header("Muzzle (when fired)")]
    public bool muzzleFlash;
    public Color muzzleColor = new Color(1f, 0.8f, 0.4f, 1f);
    public float recoil = 0f;
    [Tooltip("Played when the shot is fired (bow, cannon, spell).")]
    public AudioClip fireSound;

    [Header("Impact")]
    public Color impactColor = new Color(1f, 0.6f, 0.2f, 1f);
    public float impactSize = 0.8f;
    public int sparks = 8;
    public float sparkSpeed = 4f;
    public float sparkGravity = -6f;
    public int smokePuffs = 0;
    public Color smokeColor = new Color(0.35f, 0.33f, 0.3f, 0.6f);
    public float shake = 0f;

    public Sprite GetSprite()
    {
        if (sprite != null) return sprite;
        return placeholder == Placeholder.Arrow ? Vfx.ArrowSprite() : Vfx.BallSprite();
    }
}
