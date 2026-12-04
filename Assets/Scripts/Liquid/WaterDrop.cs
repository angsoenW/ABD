using UnityEngine;
using UnityEngine.SceneManagement;

// Put on the water drop prefab. Keeps a count of live drops (used to cap the total),
// counts drops that fell out of the level (for analytics), and removes them.
public class WaterDrop : MonoBehaviour
{
    public static int Alive { get; private set; }
    public static int FellOff { get; private set; }   // drops lost off the level this attempt
    static Camera cam;
    bool lostSoundPlayed;

    public float killY = -30f;   // drops below this height are deleted

    // Reset the counters when the game starts and whenever a level loads.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Alive = 0;
        FellOff = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { FellOff = 0; }

    void OnEnable() { Alive++; }
    void OnDisable() { Alive--; }

    void Update()
    {
        if (transform.position.y < killY)
        {
            FellOff++;
            Destroy(gameObject);
        }

        if (!lostSoundPlayed)
        {
            if (cam == null) cam = Camera.main;
            Vector3 vp = cam.WorldToViewportPoint(transform.position);
            if (vp.y < -0.02f || vp.x < -0.02f || vp.x > 1.02f)   // left the bottom or sides of the screen
            {
                lostSoundPlayed = true;
                Sfx.Play("waterlost", 0.35f, 0.15f, 0.25f);    // quiet, at most 4 per second
            }
        }
    }
}