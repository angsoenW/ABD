using System.Collections.Generic;
using UnityEngine;

// One-line sound effects from anywhere:   Sfx.Play("launch");
//
// Setup: put your sound files in  Assets/Resources/SFX/  (the folder must be called exactly
// "Resources"), then play them by file name without the extension. No scene setup needed:
// it creates its own speakers the first time a sound plays, and keeps them between levels.
public static class Sfx
{
    const string Folder = "SFX/";
    const int Voices = 8;                  // up to 8 sounds at once; a 9th cuts off the oldest

    public static float masterVolume = 1f;

    static AudioSource[] voices;
    static int nextVoice;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

    // Clears everything when Play starts (also works with "Enter Play Mode Options" turned on).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        voices = null;
        nextVoice = 0;
        clips.Clear();
        lastPlayed.Clear();
    }

    /// <summary>
    /// Plays a sound once.
    /// volume: 0 to 1.
    /// pitchVariation: random pitch change each time (0.1 = up to 10% higher or lower), so repeats don't sound robotic.
    /// minGap: the same sound won't play again within this many seconds (stops 50 water drops = 50 splashes).
    /// </summary>
    public static void Play(string name, float volume = 1f, float pitchVariation = 0.1f, float minGap = 0.05f)
    {
        AudioClip clip = Get(name);
        if (clip == null || volume <= 0f) return;

        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(name, out float last) && now - last < minGap) return;
        lastPlayed[name] = now;

        AudioSource voice = NextVoice();
        voice.clip = clip;
        voice.volume = Mathf.Clamp01(volume * masterVolume);
        voice.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        voice.Play();
    }

    static AudioClip Get(string name)
    {
        if (clips.TryGetValue(name, out AudioClip clip)) return clip;

        clip = Resources.Load<AudioClip>(Folder + name);
        if (clip == null)
            Debug.LogWarning($"[Sfx] No sound called \"{name}\" in Assets/Resources/SFX/ (check the file name).");
        clips[name] = clip;                // remember misses too, so it only warns once
        return clip;
    }

    static AudioSource NextVoice()
    {
        if (voices == null || voices[0] == null)
        {
            var go = new GameObject("SFX");
            Object.DontDestroyOnLoad(go);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = go.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
            }
        }

        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % Voices;
        return voice;
    }
}