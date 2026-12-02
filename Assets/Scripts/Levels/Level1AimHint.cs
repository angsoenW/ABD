using UnityEngine;

// Level 1 only. Put it on the "Left Click, hold and drag!" text.
// The text is shown when the level starts. The moment the first bird is really launched
// (Slingshot.ShotsUsed goes up; clicking or dragging alone does not count) it fades out and stays hidden.
// Restarting the level reloads the scene, so the text is back for the next attempt.
// It only READS the Slingshot: launching, shots and everything else are untouched.
[RequireComponent(typeof(CanvasGroup))]
public class Level1AimHint : MonoBehaviour
{
    public Slingshot slingshot;                 // found automatically if left empty
    [Min(0.01f)] public float fadeDuration = 0.3f;

    [Header("Placement (off = keep the RectTransform exactly as authored)")]
    public bool placeAboveBall;                 // keep the text above the slingshot anchor at any screen size
    [Min(0f)] public float gapAboveBall = 1.4f; // world units from the anchor up to the bottom of the text
    [Min(0f)] public float screenMargin = 20f;  // keeps the text inside the canvas edges (canvas units)

    CanvasGroup group;
    float fadeT = -1f;                          // < 0 = not fading yet
    bool done;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.blocksRaycasts = false;           // a hint must never swallow clicks meant for the bird
        group.interactable = false;
    }

    void Start()
    {
        if (slingshot == null) slingshot = FindAnyObjectByType<Slingshot>();
    }

    void LateUpdate()
    {
        if (!placeAboveBall || done || slingshot == null || slingshot.anchor == null) return;

        Camera cam = Camera.main;
        var rt = transform as RectTransform;
        var parent = rt != null ? rt.parent as RectTransform : null;
        if (cam == null || parent == null) return;

        // Anchor to the parent's pivot so the local point below maps 1:1 to anchoredPosition.
        rt.anchorMin = rt.anchorMax = parent.pivot;
        rt.pivot = new Vector2(0.5f, 0f);       // bottom-centre of the text sits above the ball

        Vector3 world = slingshot.anchor.position + Vector3.up * gapAboveBall;
        Vector2 screen = cam.WorldToScreenPoint(world);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out Vector2 local)) return;

        // Clamp so the whole text stays visible on narrow / short screens.
        Rect r = parent.rect;
        Vector2 half = new Vector2(rt.rect.width * 0.5f, 0f);
        float minX = r.xMin + half.x + screenMargin;
        float maxX = r.xMax - half.x - screenMargin;
        float maxY = r.yMax - rt.rect.height - screenMargin;
        float minY = r.yMin + screenMargin;
        local.x = Mathf.Clamp(local.x, Mathf.Min(minX, maxX), Mathf.Max(minX, maxX));
        local.y = Mathf.Clamp(local.y, Mathf.Min(minY, maxY), Mathf.Max(minY, maxY));
        rt.anchoredPosition = local;
    }

    void Update()
    {
        if (done) return;

        if (fadeT < 0f)
        {
            if (slingshot != null && slingshot.ShotsUsed > 0) fadeT = 0f;
            else return;
        }

        // unscaled so the fade still plays if something pauses the game
        fadeT += Time.unscaledDeltaTime / fadeDuration;
        group.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fadeT));
        if (fadeT >= 1f)
        {
            done = true;
            gameObject.SetActive(false);
        }
    }
}
