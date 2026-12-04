using UnityEngine;

// Animates the frog from its sprite sheet based on what it is doing:
//   waiting on the slingshot -> Idle (and a Croak now and then)
//   being pulled back        -> Aim (crouches, ready to jump)
//   in the air               -> Fly (leap)
//   hit something / landed   -> Hit (recoil, shocked, recover)
//   level won / lost         -> Win (hops) / Lose (shocked)
// Put it on the bird (the object with Slingshot / BirdLoadout). It only changes the sprite and
// which way the frog faces, so the colour each BirdType gives the bird still works.
// All frames should face RIGHT; the frog is flipped automatically when it flies left.
[RequireComponent(typeof(SpriteRenderer), typeof(Rigidbody2D))]
public class FrogVisual : MonoBehaviour
{
    [Header("Frames (all facing right)")]
    [Tooltip("Looped while waiting on the slingshot.")]
    public Sprite[] idle;
    [Tooltip("Played once every few seconds while waiting.")]
    public Sprite[] croak;
    [Tooltip("While being pulled back. Holds the last frame.")]
    public Sprite[] aim;
    [Tooltip("In the air. Holds the last frame.")]
    public Sprite[] fly;
    [Tooltip("After hitting something or landing. Holds the last frame.")]
    public Sprite[] hit;
    [Tooltip("Looped after the level is won.")]
    public Sprite[] win;
    [Tooltip("Shown after the level is lost. Holds the last frame.")]
    public Sprite[] lose;

    [Header("Timing")]
    public float framesPerSecond = 8f;
    [Tooltip("Random wait between croaks, in seconds (min, max).")]
    public Vector2 croakEvery = new Vector2(3f, 6f);

    [Header("Behaviour")]
    [Tooltip("Flip the frog so it faces the way it's flying.")]
    public bool faceMovement = true;
    [Tooltip("Slower than this (units per second) counts as landed.")]
    public float landedSpeed = 0.2f;

    enum State { Idle, Croak, Aim, Fly, Hit, Win, Lose }

    SpriteRenderer sr;
    Rigidbody2D rb;
    State state;
    float stateTime;
    float nextCroak;
    bool hitSomething;
    bool wasFlying;
    Vector2 restPos;          // where the frog sits on the slingshot; moved away from it = being aimed
    int result;               // 0 = playing, 1 = won, 2 = lost

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        restPos = rb.position;
        ScheduleCroak();

        var goal = FindAnyObjectByType<GoalReservoir>();
        if (goal != null)
        {
            goal.onWin.AddListener(() => result = 1);
            goal.onLose.AddListener(() => result = 2);
            goal.onContaminationLose.AddListener(() => result = 2);
        }
    }

    // LateUpdate runs after every Update, so this has the final say on the sprite each frame.
    void LateUpdate()
    {
        bool flying = rb.bodyType == RigidbodyType2D.Dynamic;
        if (flying && !wasFlying) hitSomething = false;            // a new launch
        if (!flying && wasFlying) restPos = rb.position;           // just came back to the slingshot
        wasFlying = flying;

        Vector2 v = rb.linearVelocity;
        stateTime += Time.deltaTime;

        // --- Pick what the frog is doing ---
        if (result == 1) SetState(State.Win);
        else if (result == 2) SetState(State.Lose);
        else if (flying)
            SetState(hitSomething || v.magnitude < landedSpeed ? State.Hit : State.Fly);
        else if (Vector2.Distance(rb.position, restPos) > 0.05f)
            SetState(State.Aim);
        else if (state == State.Croak && stateTime < Length(croak))
        { /* let the croak finish */ }
        else if (Time.time >= nextCroak && croak != null && croak.Length > 0)
        { SetState(State.Croak); ScheduleCroak(); }
        else
            SetState(State.Idle);

        // --- Show the right frame ---
        Sprite frame = null;
        switch (state)
        {
            case State.Idle: frame = Frame(idle, loop: true); break;
            case State.Croak: frame = Frame(croak, loop: false); break;
            case State.Aim: frame = Frame(aim, loop: false); break;
            case State.Fly: frame = Frame(fly, loop: false); break;
            case State.Hit: frame = Frame(hit, loop: false); break;
            case State.Win: frame = Frame(win, loop: true); break;
            case State.Lose: frame = Frame(lose, loop: false); break;
        }
        if (frame != null) sr.sprite = frame;

        // --- Face the way it's flying (frames face right) ---
        if (!flying) sr.flipX = false;
        else if (faceMovement && Mathf.Abs(v.x) > 0.1f) sr.flipX = v.x < 0f;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (rb.bodyType == RigidbodyType2D.Dynamic) hitSomething = true;
    }

    void SetState(State s)
    {
        if (state == s) return;
        state = s;
        stateTime = 0f;
    }

    // The frame to show for this state right now. Looping animations wrap around;
    // the others stop on their last frame.
    Sprite Frame(Sprite[] frames, bool loop)
    {
        if (frames == null || frames.Length == 0) return null;
        int i = Mathf.FloorToInt(stateTime * framesPerSecond);
        i = loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1);
        return frames[i];
    }

    float Length(Sprite[] frames) => frames == null ? 0f : frames.Length / framesPerSecond;

    void ScheduleCroak() => nextCroak = Time.time + Random.Range(croakEvery.x, croakEvery.y);
}