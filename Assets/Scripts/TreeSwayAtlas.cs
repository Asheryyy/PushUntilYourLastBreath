using UnityEngine;

// Trees use Custom/SpriteSway, which needs each sprite's own 0..1 height. Packed in a sprite atlas, uv.y is in atlas
// space, so this writes every swaying sprite's uv range (bottom, top) into its vertex colour once per scene.
// Vertex colours survive sprite batching, so all trees can draw in a few batches instead of one each.
public static class TreeSwayAtlas
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Apply();
        Apply();
    }

    static void Apply()
    {
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            if (sr.sprite == null || sr.sharedMaterial == null || sr.sharedMaterial.shader.name != "Custom/SpriteSway") continue;
            float lo = 1f, hi = 0f;
            foreach (var uv in sr.sprite.uv) { lo = Mathf.Min(lo, uv.y); hi = Mathf.Max(hi, uv.y); }
            // vertex colour is 8-bit: round outward so the base never ends up with a negative height
            sr.color = new Color(Mathf.Floor(lo * 255f) / 255f, Mathf.Ceil(hi * 255f) / 255f, 1f, sr.color.a);
        }
    }
}
