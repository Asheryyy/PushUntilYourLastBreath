using UnityEngine;
using UnityEngine.SceneManagement;

// One persistent music source: menu music on the main menu, battle music everywhere else.
// Keeps playing while paused (AudioSource ignores timeScale). Volume = GameSettings.Music × master volume.
public static class MusicPlayer
{
    static AudioSource src, sfx;
    static AudioClip target;   // track we are playing or fading towards
    static Fader fader;
    class Fader : MonoBehaviour { }   // only runs the fade coroutine (MusicPlayer is static)
    const float FadeSeconds = 1.5f;   // each way: old track fades out, then the new one fades in
    static readonly System.Collections.Generic.Dictionary<AudioClip, float> lastPlayed = new System.Collections.Generic.Dictionary<AudioClip, float>();
    static AudioListener ear;   // used only in scenes whose camera has no listener (Map1)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        var go = new GameObject("Music");
        Object.DontDestroyOnLoad(go);
        target = null;   // statics survive play sessions when domain reload is off
        src = go.AddComponent<AudioSource>();
        src.loop = true;
        src.spatialBlend = 0f;
        ear = go.AddComponent<AudioListener>();
        fader = go.AddComponent<Fader>();
        sfx = go.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.volume = GameSettings.Effects;
        SceneManager.sceneLoaded += (s, m) => Play(s.name);
        Play(SceneManager.GetActiveScene().name);
    }

    static void Play(string scene)
    {
        bool other = false;
        foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) other |= l != ear && l.enabled;
        ear.enabled = !other;
        Track(scene == "MainMenu" ? "Sound/Nhacnen" : "Sound/Nhactrongame");
    }

    // Switch to another looping track (e.g. the keep's last stand); a reload goes back to the scene's own track.
    // loop = false: play once and stay silent after (win / lose jingle).
    public static void Track(string path, bool loop = true)
    {
        var clip = Resources.Load<AudioClip>(path);
        if (src == null || target == clip) return;   // same track (e.g. restarting the level): don't restart it
        target = clip;
        fader.StopAllCoroutines();
        fader.StartCoroutine(Fade(clip, loop));
    }

    // Unscaled time: the pause menu must not freeze a fade halfway. Reads GameSettings.Music each frame so the slider still works.
    static System.Collections.IEnumerator Fade(AudioClip clip, bool loop)
    {
        float from = src.volume;
        if (src.clip != null && (src.isPlaying || src.time > 0f))   // time > 0: paused audio still counts; a finished jingle (time 0) needs no fade-out
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime) { src.volume = from * (1f - t / FadeSeconds); yield return null; }
        src.clip = clip;
        src.loop = loop;
        src.Play();
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime) { src.volume = GameSettings.Music * t / FadeSeconds; yield return null; }
        src.volume = GameSettings.Music;
    }

    // Sound effect from Resources/Sound (volume = master volume via AudioListener).
    public static void Sfx(string name) { Sfx(Resources.Load<AudioClip>("Sound/" + name)); }
    public static void Sfx(AudioClip clip)
    {
        if (clip == null || sfx == null) return;
        float last;
        if (lastPlayed.TryGetValue(clip, out last) && Time.unscaledTime - last < 0.06f) return;   // a whole squad striking on one frame = one sound, not a deafening stack
        lastPlayed[clip] = Time.unscaledTime;
        sfx.PlayOneShot(clip);
    }

    public static void SetVolume(float v) { if (src != null) src.volume = v; }
    public static void SetEffectsVolume(float v) { if (sfx != null) sfx.volume = v; }
}
