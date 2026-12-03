using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class DuduSurfaceMovement : MonoBehaviour
{
    // Just inside the next wall after a corner, so the same step does not cross straight back.
    private const float CornerEntryInset = 0.01f;
    private const float FinalSurfaceVisualOffset = 0.1f;
    [Header("Surface")]
    [SerializeField] private DuduSurface currentSurface;
    [SerializeField] private Vector2 characterHalfSize = new Vector2(0.4f, 0.75f);
    [SerializeField] private Vector2 surfacePosition = new Vector2(-5f, -1.65f);

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 4f;
    [SerializeField, Min(0f)] private float gravity = 18f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.4f;
    [SerializeField, Min(0f)] private float maximumFallSpeed = 20f;

    [Header("Death / Respawn")]
    [SerializeField] private Transform stageStartPoint;
    [SerializeField, Min(0f)] private float respawnDelay = 3f;
    [SerializeField, Min(0f)] private float respawnProtectionDuration = 0.75f;

    [Header("Drawn Line Walking")]
    [SerializeField, Range(0f, 60f)] private float maxWalkableSlopeAngle = 45f;
    [Tooltip("Maximum small seam height to step over on a drawn line, in world units.")]
    [SerializeField, Range(0f, 0.1f)] private float drawnLineStepHeight = 0.04f;

    [Header("Visuals")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Doodle dust kicked up when Dudu walks and lands (DuduMoveFeedback).")]
    [SerializeField] private Sprite moveDust;

    [Header("Hit Feedback")]
    [Tooltip("Dudu opacity while showing a projectile hit.")]
    [SerializeField, Range(0f, 1f)] private float hitOpacity = 0.5f;
    [Tooltip("Seconds before Dudu returns to normal opacity.")]
    [SerializeField, Min(0f)] private float hitFeedbackDuration = 0.5f;

    private Rigidbody body;
    private Collider duduCollider;
    private float horizontalInput;
    private float surfaceDepth;
    private bool inputEnabled;
    private bool dialogueInputLocked;
    private bool jumpRequested;
    private bool jumpConsumedUntilLanding;
    private float lastGroundedTime = float.NegativeInfinity;
    private float bounceHorizontalSpeed;
    private float bounceControlUntil = float.NegativeInfinity;
    private Coroutine hitFeedbackRoutine;
    private Color normalSpriteColor = Color.white;
    private bool slowEffectActive;
    private float slowEffectUntil = float.NegativeInfinity;
    private bool reverseEffectActive;
    private float reverseEffectUntil = float.NegativeInfinity;
    private float stainSpeedMultiplier = 1f;
    private bool wasFollowingDrawnLine;
    private DuduSurface startSurface;
    private Vector2 startSurfacePosition;
    private bool isRespawning;
    private float respawnProtectedUntil = float.NegativeInfinity;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int IdleStateId = Animator.StringToHash("Idle");
    private static readonly int DieStateId = Animator.StringToHash("Die");
    private static readonly int RebirthStateId = Animator.StringToHash("Rebirth");

    public bool InputEnabled => inputEnabled;
    public bool IsSlowed => slowEffectActive;
    public bool IsControlsReversed => reverseEffectActive;
    public DuduSurface CurrentSurface => currentSurface;
    public bool FacingLeft => spriteRenderer != null && spriteRenderer.flipX;
    public bool IsGrounded => Time.time - lastGroundedTime < 0.1f;
    public float HorizontalInput => horizontalInput;
    public float ReverseTimeLeft => reverseEffectActive ? Mathf.Max(0.01f, reverseEffectUntil - Time.time) : 0f;
    public float SlowTimeLeft => slowEffectActive ? Mathf.Max(0.01f, slowEffectUntil - Time.time) : 0f;
    private DuduStatusFx statusFx;

    public void SetSurface(DuduSurface surface)
    {
        currentSurface = surface;
        UpdateVisualSurfaceOffset();
        if (Application.isPlaying && body != null)
            InitializeSurfacePhysics();
        else
            ApplySurfaceTransform();
    }

    public void Configure(DuduSurface surface, Animator newAnimator, SpriteRenderer newSpriteRenderer)
    {
        currentSurface = surface;
        animator = newAnimator;
        spriteRenderer = newSpriteRenderer;
        CacheNormalSpriteColor();
        BindMoveFeedback();
        surfacePosition.y = -1.65f;
        ApplySurfaceTransform();
        UpdateVisualSurfaceOffset();
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        if (!enabled)
        {
            horizontalInput = 0f;
            jumpRequested = false;
        }
    }

    public void SetDialogueInputLocked(bool locked)
    {
        dialogueInputLocked = locked;
        if (!locked) return;
        horizontalInput = 0f;
        jumpRequested = false;
        // The host's copy of Dudu is kinematic and only follows the client's pose.
        if (body != null && !body.isKinematic && currentSurface != null)
            body.linearVelocity = Vector3.Project(body.linearVelocity, currentSurface.Up);
    }

    [System.Serializable]
    public struct NetworkVisualState
    {
        public int animation;
        public float normalizedTime;
        public float speed;
        public bool grounded;
        public Color color;
        // Dudu's PC owns his debuffs and hits; Haru's PC shows them from these.
        public float reverseLeft, slowLeft;
        public int thunderHits, eraserHits, knocks;
    }

    public NetworkVisualState CaptureNetworkVisual()
    {
        var state = new NetworkVisualState { color = spriteRenderer != null ? spriteRenderer.color : Color.white };
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            var animation = animator.IsInTransition(0)
                ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            state.animation = animation.shortNameHash;
            state.normalizedTime = animation.normalizedTime;
            state.speed = animator.GetFloat(SpeedId);
            state.grounded = animator.GetBool(GroundedId);
        }
        if (statusFx != null) statusFx.WriteNetwork(ref state);
        return state;
    }

    public void ApplyNetworkVisual(NetworkVisualState state)
    {
        if (GameSession.Current == null || !GameSession.Current.IsHost) return;
        if (spriteRenderer != null) spriteRenderer.color = state.color;
        if (statusFx != null) statusFx.ReadNetwork(state);
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            // Let the remote Animator perform its own transitions. Replaying the
            // received state every packet can keep Dudu permanently in Jump.
            animator.speed = 1f;
            animator.SetFloat(SpeedId, state.speed);
            // Haru's copy of Dudu stands where Dudu's PC put him: with his feet on a line
            // here too he is walking, whatever one sampled frame said.
            animator.SetBool(GroundedId, state.grounded || HasFooting());
            int current = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if ((state.animation == DieStateId || state.animation == RebirthStateId) &&
                current != state.animation && animator.HasState(0, state.animation))
                animator.Play(state.animation, 0, Mathf.Clamp01(state.normalizedTime));
        }
    }

    public SpriteRenderer Visual => spriteRenderer;

    private static readonly Collider[] FeetOverlaps = new Collider[16];

    // Is this drawn line the one Dudu is standing on (touching his feet)? A storm cloud below
    // him must not lose sight of him behind the very line he walks on, nor its bolt burst on it.
    public bool IsStandingOn(DrawingStroke stroke)
    {
        if (stroke == null || currentSurface == null) return false;
        if (duduCollider == null) duduCollider = GetComponent<Collider>();
        if (!(duduCollider is BoxCollider box) || !box.enabled) return false;
        Vector3 up = currentSurface.Up.normalized;
        Vector3 scale = transform.lossyScale;
        Vector3 half = Vector3.Scale(box.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 feet = transform.TransformPoint(box.center) - up * half.y;
        // A slab around his soles: a little into him and a little below, the full depth of
        // the lines in front of the wall.
        int count = Physics.OverlapBoxNonAlloc(feet - up * 0.04f, new Vector3(half.x * 0.9f, 0.1f, half.z + 0.1f),
            FeetOverlaps, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
            if (FeetOverlaps[i] != null && FeetOverlaps[i].GetComponentInParent<DrawingStroke>() == stroke)
                return true;
        return false;
    }

    // For the animation: is there something solid right under his feet (a line, the floor,
    // a block)? A thin slice of his collider is swept a few centimetres down. The wall he walks
    // on, Haru-only decor and anything he passes through do not count.
    private const float FootingReach = 0.08f;
    private static readonly RaycastHit[] FootingHits = new RaycastHit[8];

    private bool HasFooting()
    {
        if (currentSurface == null) return false;
        if (duduCollider == null) duduCollider = GetComponent<Collider>();
        if (!(duduCollider is BoxCollider box) || !box.enabled) return false;
        Vector3 up = currentSurface.Up.normalized;
        Vector3 scale = transform.lossyScale;
        Vector3 half = Vector3.Scale(box.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 center = transform.TransformPoint(box.center);
        // A slice at his feet, a little narrower than him, swept down.
        const float Slice = 0.03f;
        Vector3 start = center - up * (half.y - Slice - 0.01f);
        Vector3 sliceHalf = new Vector3(half.x * 0.85f, Slice, half.z);
        int count = Physics.BoxCastNonAlloc(start, sliceHalf, -up, FootingHits, transform.rotation,
            FootingReach + 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider other = FootingHits[i].collider;
            if (other == null || other == duduCollider || other.transform.IsChildOf(transform)) continue;
            if (other.GetComponent<DuduSurface>() != null || other.GetComponentInParent<RoomOnlyDecor>() != null) continue;
            if (Physics.GetIgnoreCollision(duduCollider, other) ||
                Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer)) continue;
            // Something he is already inside (distance 0) or a floor-like face below him.
            if (FootingHits[i].distance <= 0f || Vector3.Dot(FootingHits[i].normal, up) >= 0.35f) return true;
        }
        return false;
    }

    // The clear sequence walks Dudu from here on; nothing can hurt or move him any more.
    public void BeginCinematicWalk()
    {
        respawnProtectedUntil = float.PositiveInfinity;
        SetInputEnabled(false);
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        enabled = false;
    }

    public void SetCinematicWalking(bool walking, bool faceLeft)
    {
        if (spriteRenderer != null) spriteRenderer.flipX = faceLeft;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.SetFloat(SpeedId, walking ? 1f : 0f);
        animator.SetBool(GroundedId, true);
    }

    public void SetRemoteControlled()
    {
        SetInputEnabled(false);
        enabled = false;
        if (body == null) return;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
    }

    public void ApplyRemotePose(DuduSurface surface, Vector3 position, Quaternion rotation, bool facingLeft)
    {
        if (surface != null && currentSurface != surface)
        {
            currentSurface = surface;
            UpdateVisualSurfaceOffset();
        }

        if (body != null)
        {
            body.position = position;
            body.rotation = rotation;
        }
        transform.SetPositionAndRotation(position, rotation);
        if (spriteRenderer != null) spriteRenderer.flipX = facingLeft;
    }

    public void BounceAwayFrom(
        Vector3 sourcePosition,
        float horizontalSpeed,
        float upwardSpeed,
        float controlDuration)
    {
        if (GameSession.Current != null && GameSession.Current.IsHost) return;
        if (currentSurface == null || body == null)
            return;

        Vector3 right = currentSurface.Right.normalized;
        Vector3 up = currentSurface.Up.normalized;
        float side = Vector3.Dot(body.position - sourcePosition, right);
        if (Mathf.Abs(side) < 0.01f)
            side = horizontalInput == 0f ? 1f : -horizontalInput;

        bounceHorizontalSpeed = Mathf.Sign(side) * Mathf.Abs(horizontalSpeed);
        bounceControlUntil = Time.time + Mathf.Max(0f, controlDuration);
        float verticalSpeed = Mathf.Max(
            Vector3.Dot(body.linearVelocity, up),
            Mathf.Abs(upwardSpeed));

        body.linearVelocity = right * bounceHorizontalSpeed + up * verticalSpeed;
        jumpRequested = false;
        jumpConsumedUntilLanding = true;
        lastGroundedTime = float.NegativeInfinity;
    }

    public void ShowHitFeedback()
    {
        if (spriteRenderer == null)
            return;

        if (hitFeedbackRoutine != null)
            StopCoroutine(hitFeedbackRoutine);
        hitFeedbackRoutine = StartCoroutine(HitFeedbackRoutine());
    }

    public void ApplyStainEffect(
        DuduStainObstacle.EffectType effectType,
        float speedMultiplier,
        float duration)
    {
        if (GameSession.Current != null && GameSession.Current.IsHost) return;
        float effectEndTime = Time.time + Mathf.Max(0f, duration);
        switch (effectType)
        {
            case DuduStainObstacle.EffectType.Slow:
                slowEffectActive = true;
                slowEffectUntil = Mathf.Max(slowEffectUntil, effectEndTime);
                stainSpeedMultiplier = Mathf.Clamp(speedMultiplier, 0.1f, 1f);
                break;

            case DuduStainObstacle.EffectType.ReverseControls:
                reverseEffectActive = true;
                reverseEffectUntil = Mathf.Max(reverseEffectUntil, effectEndTime);
                break;
        }
    }

    // Things that belong to Haru's 3D room only (partition walls, stairs, room decor) stand
    // against the walls too, but are not part of Dudu's page: he passes through them.
    private void IgnoreRoomOnlyColliders()
    {
        if (duduCollider == null) return;
        foreach (RoomOnlyDecor decor in FindObjectsByType<RoomOnlyDecor>(FindObjectsInactive.Include))
            foreach (Collider other in decor.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(duduCollider, other);
    }

    // A thin wall can be two of Dudu's walls back to back (1F Walls 7 and 11, a 4 cm wall).
    // Dudu on one face walks within centimetres of the other face, and what is there reached
    // into his layer: route lines, blocks and fog placed on the other wall, and Haru's lines
    // drawn on it (their colliders reach 5 cm behind the face they are drawn on). He stood on
    // lines nobody could see. While he is on a wall with a wall behind it, the things placed on
    // that back wall ("<wall> Objects") and the lines drawn on it do not touch him. Everything
    // else is left as it was.
    private static readonly System.Collections.Generic.List<DuduSurfaceMovement> Instances =
        new System.Collections.Generic.List<DuduSurfaceMovement>();
    private DuduSurface backFaceSurface;
    private bool hasBackWall;
    private readonly System.Collections.Generic.List<Collider> backFaceIgnored = new System.Collections.Generic.List<Collider>();

    private void OnEnable()
    {
        if (!Instances.Contains(this)) Instances.Add(this);
    }

    private void OnDestroy() => Instances.Remove(this);

    // A drawn line just made a new collider piece (DrawingStroke).
    public static void NotifyStrokeCollider(Collider piece, Vector3 center, Vector3 strokeNormal)
    {
        foreach (DuduSurfaceMovement dudu in Instances)
            if (dudu != null && dudu.hasBackWall) dudu.IgnoreIfBackFaceStroke(piece, center, strokeNormal);
    }

    private void IgnoreIfBackFaceStroke(Collider piece, Vector3 center, Vector3 strokeNormal)
    {
        if (piece == null || duduCollider == null || currentSurface == null) return;
        // Drawn on the face that looks the other way, in the same thin wall.
        Vector3 normal = currentSurface.Normal.normalized;
        if (Vector3.Dot(strokeNormal.normalized, normal) > -0.9f) return;
        if (Mathf.Abs(Vector3.Dot(center - currentSurface.transform.position, normal)) > 0.3f) return;
        if (!OnThisPage(new Bounds(center, Vector3.one * 0.2f)) || Physics.GetIgnoreCollision(duduCollider, piece)) return;
        Physics.IgnoreCollision(duduCollider, piece, true);
        backFaceIgnored.Add(piece);
    }

    private bool OnThisPage(Bounds bounds)
    {
        // The back wall may be wider than this one: only what lies on this wall's page.
        Vector2 a = currentSurface.WorldToSurface(bounds.min), b = currentSurface.WorldToSurface(bounds.max);
        float halfWidth = currentSurface.Width * 0.5f, halfHeight = currentSurface.Height * 0.5f;
        return Mathf.Max(a.x, b.x) > -halfWidth && Mathf.Min(a.x, b.x) < halfWidth &&
            Mathf.Max(a.y, b.y) > -halfHeight && Mathf.Min(a.y, b.y) < halfHeight;
    }

    private void IgnoreBackFaceColliders()
    {
        if (duduCollider == null) duduCollider = GetComponent<Collider>();
        if (duduCollider == null) return;
        foreach (Collider ignored in backFaceIgnored)
            if (ignored != null) Physics.IgnoreCollision(duduCollider, ignored, false);
        backFaceIgnored.Clear();
        backFaceSurface = currentSurface;
        hasBackWall = false;
        if (currentSurface == null) return;

        Vector3 normal = currentSurface.Normal.normalized;
        Vector3 origin = currentSurface.transform.position;
        var backWalls = new System.Collections.Generic.Dictionary<string, DuduSurface>();
        // Two real walls, each with its own wall collider. A logical surface laid on the other
        // side of a wall (the tutorial's door-side surface, standing in for Wall11 the other
        // way round) has none: it walks on that wall's own objects, which must stay solid.
        Collider ownWall = currentSurface.GetComponent<Collider>();
        if (ownWall == null) return;
        foreach (DuduSurface other in FindObjectsByType<DuduSurface>(FindObjectsInactive.Include))
        {
            Collider otherWall = other.GetComponent<Collider>();
            if (other != currentSurface && otherWall != null && otherWall != ownWall &&
                Vector3.Dot(other.Normal.normalized, normal) < -0.9f &&
                Mathf.Abs(Vector3.Dot(other.transform.position - origin, normal)) < 0.3f)
                backWalls[other.name + " Objects"] = other;
        }
        if (backWalls.Count == 0) return;
        hasBackWall = true;
        // Bounds of a line made this frame are only right once transforms reach physics.
        Physics.SyncTransforms();

        foreach (Collider other in FindObjectsByType<Collider>(FindObjectsInactive.Include))
        {
            if (other == duduCollider) continue;
            DrawingStroke stroke = other.GetComponentInParent<DrawingStroke>();
            if (stroke != null)
            {
                IgnoreIfBackFaceStroke(other, other.bounds.center, stroke.SurfaceNormal);
                continue;
            }
            if (!OnBackWall(other.transform, backWalls) || !OnThisPage(other.bounds) ||
                Physics.GetIgnoreCollision(duduCollider, other))
                continue;
            Physics.IgnoreCollision(duduCollider, other, true);
            backFaceIgnored.Add(other);
        }
    }

    private static bool OnBackWall(Transform item, System.Collections.Generic.Dictionary<string, DuduSurface> backWalls)
    {
        for (Transform t = item; t != null; t = t.parent)
            if (backWalls.ContainsKey(t.name)) return true;
        return false;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();
        duduCollider = GetComponent<Collider>();
        CacheNormalSpriteColor();
        BindMoveFeedback();
        startSurface = currentSurface;
        startSurfacePosition = surfacePosition;
        if (stageStartPoint == null)
        {
            stageStartPoint = new GameObject("StageStartPoint").transform;
            stageStartPoint.position = currentSurface != null
                ? currentSurface.SurfaceToWorld(startSurfacePosition)
                : transform.position;
        }

        IgnoreRoomOnlyColliders();

        body.useGravity = false;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        InitializeSurfacePhysics();
    }

    private void BindMoveFeedback()
    {
        DuduMoveFeedback feedback = GetComponent<DuduMoveFeedback>();
        if (feedback == null) feedback = gameObject.AddComponent<DuduMoveFeedback>();
        feedback.Bind(spriteRenderer, animator, moveDust);
        statusFx = GetComponent<DuduStatusFx>();
        if (statusFx == null) statusFx = gameObject.AddComponent<DuduStatusFx>();
        statusFx.Bind(spriteRenderer, animator);
    }

    private void OnDisable()
    {
        RestoreSpriteColor();
        ResetStainEffects();
    }

    private void Update()
    {
        if (slowEffectActive && Time.time >= slowEffectUntil)
            ResetSlowEffect();
        if (reverseEffectActive && Time.time >= reverseEffectUntil)
            ResetReverseEffect();

        horizontalInput = 0f;
        Keyboard keyboard = Keyboard.current;
        if (inputEnabled && !dialogueInputLocked && keyboard != null)
        {
            bool right = CoopInputSettings.IsPressed(keyboard, CoopInputAction.DuduRight);
            bool left = CoopInputSettings.IsPressed(keyboard, CoopInputAction.DuduLeft);
            horizontalInput = (right ? 1f : 0f) - (left ? 1f : 0f);
            if (reverseEffectActive)
                horizontalInput = -horizontalInput;
            if (CoopInputSettings.WasPressed(keyboard, CoopInputAction.DuduJump) && !jumpConsumedUntilLanding &&
                Time.time - lastGroundedTime < 0.15f)
            {
                jumpRequested = true;
                // Lock immediately in Update. Ground contacts can linger for one physics
                // tick after takeoff, so time-since-grounded alone can allow a second jump.
                jumpConsumedUntilLanding = true;
            }
        }

        if (spriteRenderer != null && horizontalInput != 0f)
            spriteRenderer.flipX = horizontalInput < 0f;
        if (animator != null)
        {
            animator.SetFloat(SpeedId, Mathf.Abs(horizontalInput));
            bool grounded = Time.time - lastGroundedTime < 0.1f;
            // The contact that marks him grounded can lapse for a moment (he hovers a hair over
            // the lines he follows); with his feet still on something he is walking, not in the air.
            if (!grounded && currentSurface != null && body != null &&
                Vector3.Dot(body.linearVelocity, currentSurface.Up.normalized) < 0.3f)
                grounded = HasFooting();
            animator.SetBool(GroundedId, grounded);
        }
    }

    private void FixedUpdate()
    {
        if (currentSurface == null || body == null)
            return;
        if (currentSurface != backFaceSurface)
            IgnoreBackFaceColliders();
        if (isRespawning)
            return;

        if (currentSurface.IsAtOrBelowBottom(body.position, characterHalfSize.y))
        {
            Die();
            return;
        }

        Vector3 right = currentSurface.Right.normalized;
        Vector3 up = currentSurface.Up.normalized;
        Vector3 normal = currentSurface.Normal.normalized;
        Vector3 relativePosition = body.position - currentSurface.transform.position;

        if (TryCrossCorner())
        {
            right = currentSurface.Right.normalized;
            up = currentSurface.Up.normalized;
            normal = currentSurface.Normal.normalized;
            relativePosition = body.position - currentSurface.transform.position;
        }
        UpdateVisualSurfaceOffset();
        float horizontalPosition = Vector3.Dot(relativePosition, right);
        float horizontalMinimum = GetMinimumX(currentSurface);
        float horizontalMaximum = GetMaximumX(currentSurface);
        float clampedHorizontal = Mathf.Clamp(horizontalPosition, horizontalMinimum, horizontalMaximum);
        float normalPosition = Vector3.Dot(relativePosition, normal);
        Vector3 constraintCorrection = right * (clampedHorizontal - horizontalPosition) +
            normal * (surfaceDepth - normalPosition);
        if (constraintCorrection.sqrMagnitude > 0.00000001f)
            body.position += constraintCorrection;

        float horizontalSpeed = dialogueInputLocked ? 0f : Time.time < bounceControlUntil
            ? bounceHorizontalSpeed
            : horizontalInput * moveSpeed * stainSpeedMultiplier;
        Vector2 windVelocity = WindZone.GetSurfaceVelocity(currentSurface, body.position);
        Vector2 magnetVelocity = LineMagnet.GetSurfaceVelocity(currentSurface, body.position);
        horizontalSpeed += windVelocity.x + magnetVelocity.x;
        if ((clampedHorizontal <= horizontalMinimum && horizontalSpeed < 0f) ||
            (clampedHorizontal >= horizontalMaximum && horizontalSpeed > 0f))
            horizontalSpeed = 0f;

        float verticalSpeed = Mathf.Max(Vector3.Dot(body.linearVelocity, up), -maximumFallSpeed) +
            windVelocity.y + magnetVelocity.y * Time.fixedDeltaTime;
        bool followingDrawnLine = !jumpRequested && Time.time >= bounceControlUntil &&
            (verticalSpeed <= 0.01f || wasFollowingDrawnLine) &&
            TryFollowDrawnLine(right, up, horizontalSpeed, ref verticalSpeed);
        wasFollowingDrawnLine = followingDrawnLine;
        if (jumpRequested)
        {
            verticalSpeed = Mathf.Sqrt(2f * gravity * jumpHeight);
            jumpRequested = false;
            lastGroundedTime = float.NegativeInfinity;
        }
        body.linearVelocity = right * horizontalSpeed + up * verticalSpeed;
        if (!followingDrawnLine)
            body.AddForce(-up * gravity, ForceMode.Acceleration);
    }

    private bool TryFollowDrawnLine(Vector3 right, Vector3 up, float speed, ref float verticalSpeed)
    {
        if (!(duduCollider is BoxCollider box))
            return false;

        const float skin = 0.005f;
        Vector3 scale = transform.lossyScale;
        Vector3 half = Vector3.Scale(box.size * 0.5f,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
        Vector3 center = body.position + body.rotation * Vector3.Scale(box.center, scale);
        // Keep the full foot width: a center ray misses the leading box corner.
        // A small vertical inset lets the cast start above existing contacts.
        half.y = Mathf.Max(skin, half.y - skin);
        float probeLift = drawnLineStepHeight + skin;
        if (!TryFindSupport(center, half, up, probeLift, probeLift + skin * 4f, out RaycastHit current))
            return false;

        float minUp = Mathf.Cos(maxWalkableSlopeAngle * Mathf.Deg2Rad);
        if (Vector3.Dot(current.normal, up) < minUp)
            return false;

        if (Mathf.Abs(speed) <= 0.0001f && IsWalkableLine(current.collider))
        {
            // Stay on the verified support without repeated height corrections
            // or gravity-induced sliding while the player is not walking.
            verticalSpeed = 0f;
            jumpConsumedUntilLanding = false;
            lastGroundedTime = Time.time;
            return true;
        }

        Vector3 horizontalMove = right * speed * Time.fixedDeltaTime;
        float reach = horizontalMove.magnitude * Mathf.Tan(maxWalkableSlopeAngle * Mathf.Deg2Rad) + probeLift;
        if (!TryFindSupport(center + horizontalMove, half, up, reach, reach * 2f, out RaycastHit next) ||
            !IsWalkableLine(next.collider) ||
            Vector3.Dot(next.normal, up) < minUp)
            return false;

        // A steep segment's end cap can face upward; it must still remain a wall.
        float segmentRise = Mathf.Abs(Vector3.Dot(next.collider.transform.right, up));
        if (segmentRise > Mathf.Sin(maxWalkableSlopeAngle * Mathf.Deg2Rad) + 0.001f)
            return false;

        // Restore the inset and leave a skin-width gap for horizontal clearance.
        float rise = reach - next.distance + skin * 2f;
        if (rise > reach || rise < -reach)
            return false;

        // Travel along the slope with velocity, rather than teleporting upward
        // every tick. Only the residual above the tangent is a possible seam.
        float tangentRise = -Vector3.Dot(next.normal, horizontalMove) / Vector3.Dot(next.normal, up);
        float step = Mathf.Max(0f, rise - Mathf.Max(0f, tangentRise));
        if (step > drawnLineStepHeight)
            return false;

        Vector3 lift = up * step;
        Vector3 travel = horizontalMove + up * (rise - step);
        if (IsWalkingPathBlocked(center, half, lift))
            return false;
        if (IsWalkingPathBlocked(center + lift, half, travel))
        {
            // A box end cap can still obstruct the diagonal at a join.
            // Allow only a tiny, clearance-tested step, never a whole steep slope.
            if (rise <= 0f || rise > drawnLineStepHeight)
                return false;
            step = rise;
            lift = up * step;
            if (IsWalkingPathBlocked(center, half, lift) ||
                IsWalkingPathBlocked(center + lift, half, horizontalMove))
                return false;
        }

        if (step > 0.0001f)
            body.position += lift;
        verticalSpeed = (rise - step) / Time.fixedDeltaTime;
        jumpConsumedUntilLanding = false;
        lastGroundedTime = Time.time;
        return true;
    }

    // Lines Dudu walks along (and stands still on) without sliding: Haru's strokes, and
    // authored crayon ground lines that are tilted. Flat ground keeps plain physics.
    private bool IsWalkableLine(Collider other)
    {
        if (other.GetComponentInParent<DrawingStroke>() != null) return true;
        return other.GetComponent<CrayonRouteLine>() != null && currentSurface != null &&
            Mathf.Abs(Vector3.Dot(other.transform.right, currentSurface.Up.normalized)) > 0.01f;
    }

    private bool TryFindSupport(Vector3 center, Vector3 half, Vector3 up,
        float lift, float distance, out RaycastHit support)
    {
        support = default;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.BoxCastAll(center + up * lift, half, -up,
            body.rotation, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (IsIgnoredWalkingCollider(hit.collider) || hit.distance <= 0f || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            support = hit;
        }
        return nearest < float.PositiveInfinity;
    }

    private bool IsWalkingPathBlocked(Vector3 center, Vector3 half, Vector3 displacement)
    {
        float distance = displacement.magnitude;
        if (distance <= Mathf.Epsilon)
            return false;
        foreach (RaycastHit hit in Physics.BoxCastAll(center, half, displacement / distance,
            body.rotation, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (!IsIgnoredWalkingCollider(hit.collider))
                return true;
        }
        return false;
    }

    private bool IsIgnoredWalkingCollider(Collider other)
    {
        return other.attachedRigidbody == body || other == currentSurface.GetComponent<Collider>() ||
            Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer) ||
            Physics.GetIgnoreCollision(duduCollider, other);
    }

    // Where Dudu's centre may go on a wall: up to the very edge where a neighbouring wall
    // continues the route, but only until his body touches a dead end.
    private float GetMinimumX(DuduSurface surface) =>
        surface.previousSurface != null ? surface.GetMinimumX(0f) : surface.GetMinimumX(characterHalfSize.x);

    private float GetMaximumX(DuduSurface surface) =>
        surface.nextSurface != null ? surface.GetMaximumX(0f) : surface.GetMaximumX(characterHalfSize.x);

    private bool TryCrossCorner()
    {
        Vector2 position = currentSurface.WorldToSurface(body.position);
        float speed = Time.time < bounceControlUntil ? bounceHorizontalSpeed : horizontalInput * moveSpeed * stainSpeedMultiplier;
        int direction = dialogueInputLocked ? 0 : speed > 0f ? 1 : speed < 0f ? -1 : 0;
        DuduSurface next = direction > 0 ? currentSurface.nextSurface : direction < 0 ? currentSurface.previousSurface : null;
        if (next == null) return false;
        // Dudu walks right up to the corner (walls do not collide with him) and carries on
        // from the same spot on the next wall: the route stays continuous, no jump.
        float boundary = direction > 0 ? GetMaximumX(currentSurface) : -GetMinimumX(currentSurface);
        float overshoot = position.x * direction + Mathf.Abs(speed) * Time.fixedDeltaTime - boundary;
        if (overshoot < 0f)
            return false;
        float verticalSpeed = Vector3.Dot(body.linearVelocity, currentSurface.Up);
        DuduSurface previous = currentSurface;
        // A wall that carries straight on in the same plane (like the one climbing beside the
        // stairs) is not a corner: Dudu keeps his exact place and keeps following the line
        // he is on, slope included, instead of being set down afresh.
        if (Vector3.Dot(previous.Normal.normalized, next.Normal.normalized) > 0.999f &&
            Mathf.Abs(Vector3.Dot(next.transform.position - previous.transform.position, next.Normal.normalized)) < 0.05f)
        {
            currentSurface = next;
            InitializeSurfacePhysics();
            return true;
        }
        currentSurface = next;
        surfaceDepth = next.SurfaceOffset;
        float entryX = direction > 0
            ? -next.Width * 0.5f + CornerEntryInset
            : next.Width * 0.5f - CornerEntryInset;
        // Same height in the world, not on the wall: a wall climbing to the next floor has its
        // middle higher than the one-floor wall beside it.
        float entryY = next.WorldToSurface(previous.SurfaceToWorld(position)).y;
        body.position = next.SurfaceToWorld(new Vector2(entryX, entryY));
        body.rotation = next.transform.rotation;
        body.linearVelocity = next.Right * speed + next.Up * verticalSpeed;
        wasFollowingDrawnLine = false;
        InitializeSurfacePhysics();
        return true;
    }
    public void Die(DuduStatusFx.Hit cause = DuduStatusFx.Hit.None)
    {
        if (GameSession.Current != null && GameSession.Current.IsHost) return;
        if (isRespawning || Time.time < respawnProtectedUntil)
            return;
        if (statusFx != null) statusFx.PlayHit(cause);
        StartCoroutine(DeathAndRespawnRoutine());
    }

    public void Respawn()
    {
        RespawnAtStageStart();
    }

    // Later deaths return here instead of the stage start. A stage restart reloads
    // the scene, which clears it again.
    public bool SetCheckpoint()
    {
        if (currentSurface == null || body == null || isRespawning)
            return false;
        startSurface = currentSurface;
        startSurfacePosition = currentSurface.WorldToSurface(body.position);
        return true;
    }

    private IEnumerator DeathAndRespawnRoutine()
    {
        isRespawning = true;
        bool restoreInput = inputEnabled;
        SetInputEnabled(false);
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        if (animator != null)
            animator.Play(DieStateId, 0, 0f);
        yield return new WaitForSecondsRealtime(respawnDelay);
        RespawnAtStageStart();
        if (animator != null)
        {
            animator.Play(RebirthStateId, 0, 0f);
            yield return WaitForCurrentAnimationRealtime();
            animator.Play(IdleStateId, 0, 0f);
        }
        respawnProtectedUntil = Time.time + respawnProtectionDuration;
        isRespawning = false;
        SetInputEnabled(restoreInput);
    }

    private IEnumerator WaitForCurrentAnimationRealtime()
    {
        // Give Animator one frame to enter Rebirth, then wait for its non-looping clip.
        yield return null;
        if (animator == null)
            yield break;

        float duration = animator.GetCurrentAnimatorStateInfo(0).length;
        if (duration > 0f)
            yield return new WaitForSecondsRealtime(duration);
    }

    private void RespawnAtStageStart()
    {
        if (startSurface == null || body == null)
            return;

        currentSurface = startSurface;
        surfacePosition = startSurfacePosition;
        body.position = currentSurface.SurfaceToWorld(startSurfacePosition);
        body.rotation = currentSurface.transform.rotation;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        jumpRequested = false;
        jumpConsumedUntilLanding = false;
        lastGroundedTime = float.NegativeInfinity;
        bounceHorizontalSpeed = 0f;
        wasFollowingDrawnLine = false;
        bounceControlUntil = float.NegativeInfinity;
        ResetStainEffects();
        InitializeSurfacePhysics();
        UpdateVisualSurfaceOffset();
        DuduCameraController cameraController = FindAnyObjectByType<DuduCameraController>();
        if (cameraController != null) cameraController.SnapToTarget();
    }

    private void UpdateVisualSurfaceOffset()
    {
        if (spriteRenderer == null || currentSurface == null)
            return;

        // Keep the sprite in front of the wall's inner face in Haru's 3D view.
        // Physics remains on the authored surface plane.
        Vector3 localPosition = spriteRenderer.transform.localPosition;
        localPosition.z = -FinalSurfaceVisualOffset;
        spriteRenderer.transform.localPosition = localPosition;
    }

    // Walking into something solid (a block, not a line underfoot) gives a small knock.
    private void OnCollisionEnter(Collision collision)
    {
        if (statusFx == null || currentSurface == null || Mathf.Abs(horizontalInput) < 0.01f) return;
        if (collision.collider.GetComponent<SpriteRenderer>() == null || collision.collider.GetComponent<DuduMovingObstacle>() != null) return;
        Vector3 right = currentSurface.Right.normalized;
        foreach (ContactPoint contact in collision.contacts)
        {
            if (Mathf.Abs(Vector3.Dot(contact.normal, right)) < 0.7f) continue;
            statusFx.PlayBump(FxWall.OnWall(currentSurface, contact.point, FxWall.Depth + 0.02f), collision.collider);
            break;
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        if (currentSurface == null)
            return;

        Vector3 up = currentSurface.Up.normalized;
        Vector3 right = currentSurface.Right.normalized;
        float upwardSpeed = body != null ? Vector3.Dot(body.linearVelocity, up) : 0f;
        float minimumGroundDot = collision.collider.GetComponentInParent<DrawingStroke>() != null
            ? Mathf.Cos(maxWalkableSlopeAngle * Mathf.Deg2Rad)
            : 0.35f;
        foreach (ContactPoint contact in collision.contacts)
        {
            if (Time.time < bounceControlUntil &&
                Vector3.Dot(contact.normal, right) * bounceHorizontalSpeed < -0.3f)
            {
                // A wall has stopped the knockback. Release forced movement so
                // it cannot drive Dudu into the same collider every physics tick.
                bounceHorizontalSpeed = 0f;
                bounceControlUntil = Time.time;
            }
            if (Vector3.Dot(contact.normal, up) >= minimumGroundDot)
            {
                // Do not treat the lingering takeoff contact as a new landing.
                if (jumpConsumedUntilLanding && upwardSpeed > 0.05f)
                    continue;
                jumpConsumedUntilLanding = false;
                lastGroundedTime = Time.time;
                break;
            }
        }
    }

    private void InitializeSurfacePhysics()
    {
        if (currentSurface == null || body == null)
            return;

        surfaceDepth = Vector3.Dot(
            body.position - currentSurface.transform.position,
            currentSurface.Normal.normalized);

        Collider surfaceCollider = currentSurface.GetComponent<Collider>();
        if (surfaceCollider != null && duduCollider != null)
            Physics.IgnoreCollision(duduCollider, surfaceCollider, true);
    }

    private void ApplySurfaceTransform()
    {
        if (currentSurface == null)
            return;

        transform.position = currentSurface.SurfaceToWorld(surfacePosition);
        transform.rotation = currentSurface.transform.rotation;
    }

    private IEnumerator HitFeedbackRoutine()
    {
        Color hitColor = normalSpriteColor;
        hitColor.a = hitOpacity;
        spriteRenderer.color = hitColor;

        yield return new WaitForSeconds(hitFeedbackDuration);

        RestoreSpriteColor();
    }

    private void CacheNormalSpriteColor()
    {
        if (spriteRenderer != null)
            normalSpriteColor = spriteRenderer.color;
    }

    private void RestoreSpriteColor()
    {
        if (spriteRenderer != null)
            spriteRenderer.color = normalSpriteColor;
        hitFeedbackRoutine = null;
    }

    private void ResetStainEffects()
    {
        ResetSlowEffect();
        ResetReverseEffect();
    }

    private void ResetSlowEffect()
    {
        slowEffectActive = false;
        slowEffectUntil = float.NegativeInfinity;
        stainSpeedMultiplier = 1f;
    }

    private void ResetReverseEffect()
    {
        reverseEffectActive = false;
        reverseEffectUntil = float.NegativeInfinity;
    }
}

