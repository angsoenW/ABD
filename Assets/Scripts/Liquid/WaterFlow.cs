using UnityEngine;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using JetBrains.Annotations;


// Answers "is the water still moving?" by checking the speed of every water drop.
// GoalReservoir uses it to wait until the water has stopped before showing "level failed".
// No setup needed: it finds the drops by their tag (default "Water"). Only drops with a Dynamic
// Rigidbody2D count, so a "Visual" child with the same tag is ignored.

public static class WaterFlow
{
    static readonly List<Rigidbody2D> drops = new List<Rigidbody2D>();
    static string cachedTag;
    static float nextRescan;
    static float RescanEvery = 0.5f; // picks up drops that were spawned or destroyed

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]

    static void Init()
    {
        drops.Clear();
        cachedTag = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => nextRescan = 0f;

    // How many drops are in the level right now.
    public static int Count(string tag = "Water")
    {
        Refresh(tag);
        int n = 0;
        foreach (var rb in drops)
            if (rb != null && rb.gameObject.activeInHierarchy) n++;
        return n;
    }

    /// How many drops are moving faster than minSpeed (world units per second)
    public static int CountMoving(string tag = "Water", float minSpeed = 0.35f)
    {
        Refresh(tag);
        float minSq = minSpeed * minSpeed;
        int moving = 0;
        foreach (var rb in drops)
        {
            if (rb == null || !rb.gameObject.activeInHierarchy || !rb.simulated || rb.IsSleeping()) continue;
            if (Velocity(rb).sqrMagnitude > minSq) moving++;
        }

        return moving;
    }

    /// True when the water has (nearly) stopped, Settled water alwayhs jiggles a little, so a small share of drops may still moving.
    public static bool IsStill(string tag = "Water", float minSpeed = 0.35f, float jiggleAllowed = 0.03f)
    {
        int total = Count(tag);
        if (total == 0) return true;
        int allowed = Mathf.Max(2, Mathf.CeilToInt(total * jiggleAllowed));
        return CountMoving(tag, minSpeed) <= allowed;
    }

    static void Refresh(string tag)
    {
        if (tag == cachedTag && Time.unscaledDeltaTime < nextRescan) return;
        cachedTag = tag;
        nextRescan = Time.unscaledDeltaTime + RescanEvery;
        drops.Clear();

        GameObject[] tagged;
        try { tagged = GameObject.FindGameObjectsWithTag(tag); }
        catch (UnityException) { Debug.LogWarning($"[WAterflow] Tag \"{tag}\" doesn't exit."); return; }

        foreach(var go in tagged)
        {
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) drops.Add(rb);
        }
    }

    static Vector2 Velocity(Rigidbody2D rb)
    {
        #if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
        #else
            return rb.velocity;
        #endif
    }
}
