
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class LevelHint : MonoBehaviour
{
    public enum AdvanceCondition
    {
        SelectProjectile,
        ShotLaunched,
        AirborneProjectileDone,
        ClickAnywhere
    }

    [Serializable]
    public class HintStep
    {
        [TextArea(2, 3)]
        public string instructionText;

        [Header("Optional UI Card Highlight")]
        public string uiCardTextMatch;
        public int hotkeyNumber;

        [Header("Optional World Highlight")]
        public GameObject worldHighlight;

        [Header("When to Complete Step")]
        public AdvanceCondition advanceOn =
            AdvanceCondition.AirborneProjectileDone;
    }

    [Header("Sequential Hint Steps")]
    public List<HintStep> steps = new List<HintStep>();

    [Header("Progressive Hints")]
    [Tooltip("Each hint must be requested separately.")]
    public bool useProgressiveHints = false;

    [Header("Hint Counter Bubble")]
    [Tooltip("Assign your Circle sprite here.")]
    public Sprite counterSprite;

    public Color counterColor =
        new Color(1f, 0.847f, 0.353f, 1f);

    public Color counterTextColor =
        new Color(0.22f, 0.16f, 0.05f, 1f);

    public float counterSize = 24f;

    [Tooltip("Position relative to the Hint button's top-right corner.")]
    public Vector2 counterOffset = Vector2.zero;

    [Header("Hollow Outline / Arc & Pulse Settings")]
    public Color outlineColor =
        new Color(1f, 0.9f, 0.1f, 1f);

    public float outlineThickness = 0.08f;
    public float pulseSpeed = 5f;
    public float pulseAmount = 0.12f;

    private Slingshot slingshot;
    private GameObject bannerPanel;
    private TMP_Text bannerText;

    private Button hintButton;
    private GameObject counterObject;
    private TMP_Text counterText;

    private int currentStepIndex = -1;
    private int nextHintIndex = 0;

    private bool hintFinished;
    private bool hintActive;

    private RectTransform activeCardRT;
    private Vector3 activeCardBaseScale = Vector3.one;
    private GameObject activeCardOverlay;
    private Button activeCardButton;

    private Vector3 activeWorldBaseScale = Vector3.one;
    private bool activeHighlightIsPath;
    private float activeLineWidth = 1f;

    private int shotsAtStepStart;
    private bool matchingCardClicked;
    private bool sawAirborneProjectile;

    private float counterSearchTimer;

    private void Start()
    {
        slingshot = FindAnyObjectByType<Slingshot>();

        foreach (HintStep step in steps)
        {
            if (step.worldHighlight == null)
                continue;

            SetupWorldHighlight(step.worldHighlight);
            step.worldHighlight.SetActive(false);
        }

        if (useProgressiveHints)
            TryCreateHintCounter();
    }

    private void Update()
    {
        // HUD buttons may be created after Start.
        if (useProgressiveHints && counterObject == null)
        {
            counterSearchTimer -= Time.deltaTime;

            if (counterSearchTimer <= 0f)
            {
                counterSearchTimer = 0.25f;
                TryCreateHintCounter();
            }
        }

        if (currentStepIndex < 0 ||
            hintFinished ||
            currentStepIndex >= steps.Count)
            return;

        HintStep step = steps[currentStepIndex];

        float wave = Mathf.Sin(Time.time * pulseSpeed);
        float pulse = 1f + wave * pulseAmount;

        if (activeCardRT != null)
        {
            activeCardRT.localScale =
                activeCardBaseScale * pulse;
        }

        if (step.worldHighlight != null &&
            step.worldHighlight.activeSelf)
        {
            if (activeHighlightIsPath)
            {
                LineRenderer lr =
                    step.worldHighlight.GetComponent<LineRenderer>();

                if (lr != null)
                {
                    lr.widthMultiplier =
                        activeLineWidth *
                        (1f + wave * 0.25f);

                    Color color = outlineColor;

                    color.a = Mathf.Lerp(
                        0.55f,
                        1f,
                        (wave + 1f) * 0.5f
                    );

                    lr.startColor = color;
                    lr.endColor = color;
                }
            }
            else
            {
                step.worldHighlight.transform.localScale =
                    activeWorldBaseScale * pulse;
            }
        }

        if (IsStepComplete(step))
        {
            if (useProgressiveHints)
                CompleteCurrentHint();
            else
                EnterStep(currentStepIndex + 1);
        }
    }

    // Called by the existing Hint button.
    public void ActivateHint()
    {
        if (steps == null || steps.Count == 0)
            return;

        if (useProgressiveHints)
        {
            if (hintActive || nextHintIndex >= steps.Count)
                return;
        }
        else if (currentStepIndex >= 0 && !hintFinished)
        {
            return;
        }

        CreateHintBannerIfNeeded();

        if (bannerPanel == null || bannerText == null)
        {
            Debug.LogWarning(
                "LevelHint: LevelHUD Canvas not found."
            );
            return;
        }

        hintFinished = false;
        bannerPanel.SetActive(true);

        if (useProgressiveHints)
        {
            hintActive = true;

            int index = nextHintIndex;
            nextHintIndex++;

            EnterStep(index);
            UpdateHintCounter();
        }
        else
        {
            EnterStep(0);
        }
    }

    private void EnterStep(int index)
    {
        CleanupCurrentStep();

        if (index >= steps.Count)
        {
            FinishHint();
            return;
        }

        currentStepIndex = index;
        HintStep step = steps[index];

        // Only the instruction. No numbering.
        bannerText.text = step.instructionText;

        shotsAtStepStart =
            slingshot != null ? slingshot.ShotsUsed : 0;

        matchingCardClicked = false;
        sawAirborneProjectile = false;

        if (!string.IsNullOrEmpty(step.uiCardTextMatch))
        {
            FindAndHighlightCard(step.uiCardTextMatch);

            if (step.advanceOn ==
                AdvanceCondition.SelectProjectile &&
                IsProjectileAlreadyActive(step.uiCardTextMatch))
            {
                if (useProgressiveHints)
                    CompleteCurrentHint();
                else
                    EnterStep(currentStepIndex + 1);

                return;
            }
        }

        if (step.worldHighlight != null)
        {
            activeHighlightIsPath =
                step.worldHighlight.transform.childCount >= 2;

            activeWorldBaseScale =
                step.worldHighlight.transform.localScale;

            if (activeHighlightIsPath)
                BuildSmoothArc(step.worldHighlight);

            LineRenderer lr =
                step.worldHighlight.GetComponent<LineRenderer>();

            if (lr != null)
                activeLineWidth = lr.widthMultiplier;

            step.worldHighlight.SetActive(true);
        }
    }

    private void CompleteCurrentHint()
    {
        CleanupCurrentStep();

        currentStepIndex = -1;
        hintActive = false;

        if (bannerPanel != null)
            bannerPanel.SetActive(false);
    }

    private bool IsStepComplete(HintStep step)
    {
        switch (step.advanceOn)
        {
            case AdvanceCondition.SelectProjectile:

                if (matchingCardClicked)
                    return true;

                if (step.hotkeyNumber > 0 &&
                    WasNumberKeyPressed(step.hotkeyNumber))
                    return true;

                if (!string.IsNullOrEmpty(step.uiCardTextMatch) &&
                    IsProjectileAlreadyActive(step.uiCardTextMatch))
                    return true;

                return false;

            case AdvanceCondition.ShotLaunched:

                return slingshot != null &&
                    slingshot.ShotsUsed > shotsAtStepStart;

            case AdvanceCondition.AirborneProjectileDone:

                bool airborneNow = AnyProjectileAirborne();

                if (airborneNow)
                    sawAirborneProjectile = true;

                return sawAirborneProjectile && !airborneNow;

            case AdvanceCondition.ClickAnywhere:

                return WasMouseClicked();

            default:
                return false;
        }
    }

    private void CleanupCurrentStep()
    {
        if (activeCardRT != null)
        {
            activeCardRT.localScale = activeCardBaseScale;
            activeCardRT = null;
        }

        if (activeCardButton != null)
        {
            activeCardButton.onClick.RemoveListener(
                OnMatchedCardClicked
            );

            activeCardButton = null;
        }

        if (activeCardOverlay != null)
        {
            Destroy(activeCardOverlay);
            activeCardOverlay = null;
        }

        if (currentStepIndex >= 0 &&
            currentStepIndex < steps.Count)
        {
            GameObject previous =
                steps[currentStepIndex].worldHighlight;

            if (previous != null)
            {
                previous.transform.localScale =
                    activeWorldBaseScale;

                LineRenderer lr =
                    previous.GetComponent<LineRenderer>();

                if (lr != null)
                    lr.widthMultiplier = activeLineWidth;

                previous.SetActive(false);
            }
        }
    }

    private void FinishHint()
    {
        CleanupCurrentStep();

        currentStepIndex = -1;
        hintFinished = true;
        hintActive = false;

        if (bannerPanel != null)
            bannerPanel.SetActive(false);
    }

    private void OnDisable()
    {
        CleanupCurrentStep();

        if (bannerPanel != null)
            bannerPanel.SetActive(false);

        currentStepIndex = -1;
        hintActive = false;
    }

    // ----------------------------------------
    // ROUND HINT COUNTER
    // ----------------------------------------

    private void TryCreateHintCounter()
    {
        if (counterObject != null)
            return;

        // Find the Hint button belonging to an
        // active LevelHUD Canvas.
        Button[] buttons =
            FindObjectsByType<Button>(
                FindObjectsSortMode.None
            );

        Button bestButton = null;
        int bestSortingOrder = int.MinValue;

        foreach (Button button in buttons)
        {
            if (button.name != "HintButton")
                continue;

            Canvas canvas =
                button.GetComponentInParent<Canvas>();

            if (canvas == null ||
                canvas.name != "LevelHUD" ||
                !canvas.isActiveAndEnabled)
                continue;

            // Prefer the HUD rendered on top.
            Canvas rootCanvas = canvas.rootCanvas;

            int order = rootCanvas != null
                ? rootCanvas.sortingOrder
                : canvas.sortingOrder;

            if (bestButton == null ||
                order >= bestSortingOrder)
            {
                bestButton = button;
                bestSortingOrder = order;
            }
        }

        if (bestButton == null)
            return;

        hintButton = bestButton;

        CreateHintCounter(hintButton);
        UpdateHintCounter();
    }

    private void CreateHintCounter(Button button)
    {
        RectTransform buttonRT =
            button.GetComponent<RectTransform>();

        if (buttonRT == null)
            return;

        counterObject = new GameObject(
            "HintsRemainingBubble",
            typeof(RectTransform),
            typeof(Image),
            typeof(CanvasGroup)
        );

        counterObject.transform.SetParent(
            buttonRT,
            false
        );

        RectTransform rt =
            counterObject.GetComponent<RectTransform>();

        // Top-right corner.
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        rt.sizeDelta =
            new Vector2(counterSize, counterSize);

        rt.anchoredPosition = counterOffset;

        Image image =
            counterObject.GetComponent<Image>();

        // Use the actual Circle sprite from Unity.
        image.sprite = counterSprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = counterColor;
        image.raycastTarget = false;

        if (counterSprite == null)
        {
            Debug.LogWarning(
                "LevelHint: Assign a Circle sprite " +
                "to Counter Sprite in the Inspector."
            );
        }

        CanvasGroup group =
            counterObject.GetComponent<CanvasGroup>();

        group.interactable = false;
        group.blocksRaycasts = false;

        GameObject numberObject = new GameObject(
            "Count",
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );

        numberObject.transform.SetParent(
            counterObject.transform,
            false
        );

        RectTransform numberRT =
            numberObject.GetComponent<RectTransform>();

        numberRT.anchorMin = Vector2.zero;
        numberRT.anchorMax = Vector2.one;
        numberRT.offsetMin = Vector2.zero;
        numberRT.offsetMax = Vector2.zero;

        counterText =
            numberObject.GetComponent<TextMeshProUGUI>();

        counterText.fontSize = 15;
        counterText.fontStyle = FontStyles.Bold;
        counterText.alignment =
            TextAlignmentOptions.Center;

        counterText.color = counterTextColor;
        counterText.raycastTarget = false;
    }

    private void UpdateHintCounter()
    {
        if (!useProgressiveHints ||
            counterText == null)
            return;

        int remaining = Mathf.Max(
            0,
            steps.Count - nextHintIndex
        );

        counterText.text = remaining.ToString();
    }

    // ----------------------------------------
    // WORLD HIGHLIGHTS
    // ----------------------------------------

    private void SetupWorldHighlight(GameObject target)
    {
        if (target.transform.childCount >= 2)
            BuildSmoothArc(target);
        else
            ConvertToHollowOutline(target);
    }

    private void BuildSmoothArc(GameObject target)
    {
        int count = target.transform.childCount;
        var pts = new List<Vector3>(count);

        for (int i = 0; i < count; i++)
        {
            Vector3 p = target.transform.GetChild(i).position;
            p.z = 0f;
            pts.Add(p);
        }

        var smoothPoints = new List<Vector3>();
        int subdivisions = 14;

        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(i - 1, 0)];
            Vector3 p1 = pts[i];
            Vector3 p2 = pts[i + 1];
            Vector3 p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];

            for (int step = 0; step < subdivisions; step++)
            {
                float t = step / (float)subdivisions;

                smoothPoints.Add(
                    CatmullRom(p0, p1, p2, p3, t)
                );
            }
        }

        smoothPoints.Add(pts[pts.Count - 1]);

        LineRenderer lr =
            target.GetComponent<LineRenderer>();

        if (lr == null)
            lr = target.AddComponent<LineRenderer>();

        lr.useWorldSpace = true;
        lr.loop = false;
        lr.positionCount = smoothPoints.Count;
        lr.SetPositions(smoothPoints.ToArray());

        lr.startWidth = outlineThickness * 1.25f;
        lr.endWidth = outlineThickness * 1.25f;
        lr.numCapVertices = 6;
        lr.sortingOrder = 50;

        if (lr.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");

            if (shader != null)
                lr.material = new Material(shader);
        }

        lr.startColor = outlineColor;
        lr.endColor = outlineColor;
    }

    private static Vector3 CatmullRom(
        Vector3 p0, Vector3 p1,
        Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            (2f * p1) +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    private void ConvertToHollowOutline(GameObject target)
    {
        SpriteRenderer sr =
            target.GetComponent<SpriteRenderer>();

        if (sr != null)
            sr.enabled = false;

        LineRenderer lr =
            target.GetComponent<LineRenderer>();

        if (lr == null)
            lr = target.AddComponent<LineRenderer>();

        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = 4;
        lr.numCornerVertices = 4;

        lr.startWidth = outlineThickness;
        lr.endWidth = outlineThickness;
        lr.sortingOrder = 50;

        if (lr.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");

            if (shader != null)
                lr.material = new Material(shader);
        }

        lr.startColor = outlineColor;
        lr.endColor = outlineColor;

        lr.SetPositions(new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f)
        });
    }

    // ----------------------------------------
    // UI CARD HIGHLIGHT
    // ----------------------------------------

    private void FindAndHighlightCard(string matchText)
    {
        string lowerMatch = matchText.ToLower();

        foreach (TMP_Text text in
            FindObjectsByType<TMP_Text>(
                FindObjectsSortMode.None))
        {
            if (text.text == null ||
                !text.text.ToLower().Contains(lowerMatch))
                continue;

            Button button =
                text.GetComponentInParent<Button>();

            if (button == null)
                continue;

            activeCardRT =
                button.GetComponent<RectTransform>();

            activeCardBaseScale =
                activeCardRT.localScale;

            activeCardButton = button;

            button.onClick.AddListener(
                OnMatchedCardClicked
            );

            activeCardOverlay = new GameObject(
                "HintCardGlow",
                typeof(RectTransform),
                typeof(Image)
            );

            activeCardOverlay.transform.SetParent(
                activeCardRT,
                false
            );

            RectTransform rt =
                activeCardOverlay.GetComponent<RectTransform>();

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4, -4);
            rt.offsetMax = new Vector2(4, 4);

            Image img =
                activeCardOverlay.GetComponent<Image>();

            img.color =
                new Color(1f, 0.85f, 0.2f, 0.35f);

            img.raycastTarget = false;
            return;
        }
    }

    private void OnMatchedCardClicked()
    {
        matchingCardClicked = true;
    }

    private bool IsProjectileAlreadyActive(string matchText)
    {
        string lower = matchText.ToLower();

        foreach (Rigidbody2D rb in
            FindObjectsByType<Rigidbody2D>(
                FindObjectsSortMode.None))
        {
            if (rb.gameObject.activeInHierarchy &&
                rb.name.ToLower().Contains(lower))
                return true;
        }

        return false;
    }

    private bool AnyProjectileAirborne()
    {
        foreach (Rigidbody2D rb in
            FindObjectsByType<Rigidbody2D>(
                FindObjectsSortMode.None))
        {
            if (!rb.gameObject.activeInHierarchy ||
                rb.bodyType != RigidbodyType2D.Dynamic)
                continue;

            string n = rb.name.ToLower();

            if (n.Contains("water") ||
                n.Contains("drop"))
                continue;

            if (rb.linearVelocity.sqrMagnitude > 0.15f)
                return true;
        }

        return false;
    }

    // ----------------------------------------
    // INPUT
    // ----------------------------------------

    private bool WasNumberKeyPressed(int number)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;

        if (kb != null)
        {
            if (number == 1 &&
                kb.digit1Key.wasPressedThisFrame)
                return true;

            if (number == 2 &&
                kb.digit2Key.wasPressedThisFrame)
                return true;

            if (number == 3 &&
                kb.digit3Key.wasPressedThisFrame)
                return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(
            KeyCode.Alpha0 + number))
            return true;
#endif

        return false;
    }

    private bool WasMouseClicked()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
            return true;
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0))
            return true;
#endif

        return false;
    }

    // ----------------------------------------
    // HINT BANNER
    // ----------------------------------------

    private void CreateHintBannerIfNeeded()
    {
        if (bannerPanel != null)
            return;

        Canvas hudCanvas = null;

        foreach (Canvas canvas in
            FindObjectsByType<Canvas>(
                FindObjectsSortMode.None))
        {
            if (canvas.name == "LevelHUD")
            {
                hudCanvas = canvas;
                break;
            }
        }

        if (hudCanvas == null)
            return;

        bannerPanel = new GameObject(
            "HintBanner",
            typeof(RectTransform),
            typeof(Image)
        );

        bannerPanel.transform.SetParent(
            hudCanvas.transform,
            false
        );

        RectTransform rt =
            bannerPanel.GetComponent<RectTransform>();

        rt.anchorMin = rt.anchorMax =
            new Vector2(0.5f, 1f);

        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(840, 68);
        rt.anchoredPosition =
            new Vector2(0, -104);

        bannerPanel.GetComponent<Image>().color =
            new Color(0.10f, 0.13f, 0.21f, 0.92f);

        GameObject textObject = new GameObject(
            "HintText",
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );

        textObject.transform.SetParent(
            bannerPanel.transform,
            false
        );

        RectTransform textRT =
            textObject.GetComponent<RectTransform>();

        textRT.anchorMin = Vector2.zero;
        textRT.anchorMax = Vector2.one;
        textRT.offsetMin = new Vector2(18, 8);
        textRT.offsetMax = new Vector2(-18, -8);

        bannerText =
            textObject.GetComponent<TextMeshProUGUI>();

        bannerText.fontSize = 24;
        bannerText.color = Color.white;
        bannerText.alignment =
            TextAlignmentOptions.Center;
    }
}
