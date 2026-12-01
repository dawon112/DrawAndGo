using UnityEngine;
using UnityEngine.InputSystem;

// Small procedural motion for the first-person hand, so it never looks frozen: breathing,
// walk bob, a lag when the view turns, a reach and wrist play while drawing, a scrub while
// erasing, a little give on jumping and landing, and a dip when the tool changes.
//
// This only works out an offset (in the camera's space). HaruDrawingArm, the one script that
// moves the first-person arm, solves the arm at rest and then applies the offset to its arm
// pivot, so nothing else writes the same transform. Drawing still aims from the camera; the
// hand's look never moves a line or a collider. It runs on Haru's own camera only: the Haru
// model the other player sees is not touched, and nothing here is sent over the network.
// Everything is subtle to begin with; every amount is in the Inspector.
[DefaultExecutionOrder(90)]
[DisallowMultipleComponent]
public sealed class HaruHandMotion : MonoBehaviour
{
    [Header("Master")]
    [Tooltip("Scales every motion below. 0 turns the hand's motion off.")]
    [SerializeField, Range(0f, 2f)] private float strength = 1f;

    [Header("Idle breathing")]
    [SerializeField, Min(0f)] private float breathHeight = 0.0035f;
    [SerializeField, Min(0f)] private float breathTilt = 0.6f;
    [SerializeField, Min(0.5f)] private float breathPeriod = 3.4f;

    [Header("Walk bob")]
    [Tooltip("Side to side, metres at walking speed.")]
    [SerializeField, Min(0f)] private float bobSide = 0.006f;
    [Tooltip("Up and down, metres at walking speed.")]
    [SerializeField, Min(0f)] private float bobHeight = 0.007f;
    [SerializeField, Min(0f)] private float bobRoll = 1.2f;
    [Tooltip("Bob cycles per metre walked.")]
    [SerializeField, Min(0f)] private float bobPerMetre = 0.34f;
    [Tooltip("Seconds to settle into or out of the bob.")]
    [SerializeField, Min(0.01f)] private float bobBlendTime = 0.18f;
    [Tooltip("Lean away from a sideways step (metres at walking speed).")]
    [SerializeField, Min(0f)] private float strafeLean = 0.006f;

    [Header("Look sway")]
    [Tooltip("Degrees of lag per 100 degrees a second the view turns.")]
    [SerializeField, Min(0f)] private float swayPerTurn = 1.4f;
    [SerializeField, Min(0f)] private float maxSway = 3f;
    [Tooltip("Seconds to settle back after the view stops turning.")]
    [SerializeField, Min(0.01f)] private float swayReturnTime = 0.14f;

    [Header("Drawing")]
    [Tooltip("Metres the hand reaches forward while drawing.")]
    [SerializeField, Min(0f)] private float drawReach = 0.018f;
    [Tooltip("Degrees the wrist follows the mouse while drawing.")]
    [SerializeField, Min(0f)] private float drawWrist = 2.5f;
    [Tooltip("Metres of the crayon's scratchy shake while it moves on the wall.")]
    [SerializeField, Min(0f)] private float drawShake = 0.0009f;
    [SerializeField, Min(0.01f)] private float drawBlendTime = 0.09f;

    [Header("Erasing")]
    [Tooltip("Metres of the eraser's back-and-forth rub.")]
    [SerializeField, Min(0f)] private float eraseRub = 0.008f;
    [SerializeField, Min(0f)] private float eraseRoll = 3f;
    [Tooltip("Rubs per second.")]
    [SerializeField, Min(0f)] private float eraseRate = 4.5f;

    [Header("Jump and landing")]
    [SerializeField, Min(0f)] private float jumpKick = 0.07f;
    [SerializeField, Min(0f)] private float landKick = 0.13f;
    [SerializeField, Min(1f)] private float springStiffness = 140f;
    [SerializeField, Min(0f)] private float springDamping = 16f;

    [Header("Tool switch")]
    [Tooltip("Metres the hand dips while the tool changes (the switch itself is not delayed).")]
    [SerializeField, Min(0f)] private float switchDip = 0.035f;
    [SerializeField, Min(0f)] private float switchTilt = 10f;
    [SerializeField, Min(0.05f)] private float switchTime = 0.3f;

    // The offset HaruDrawingArm applies, in the camera's space, about the hand.
    public Vector3 Position { get; private set; }
    public Quaternion Rotation { get; private set; } = Quaternion.identity;

    private Camera view;
    private HaruDrawingController drawing;
    private HaruDrawingArm arm;
    private Player3DMovement body;
    private GameViewManager views;

    private float active, walk, walkVelocity, bobPhase, draw, drawVelocity, erase, eraseVelocity, erasePhase;
    private Vector2 sway, swayVelocity, wrist, wristVelocity, lean, leanVelocity;
    private float bounce, bounceVelocity, switchAge = float.PositiveInfinity;
    private Quaternion lastLook;
    private bool lookKnown, wasGrounded = true;
    private DrawingTool lastTool;

    private void Start()
    {
        view = GetComponent<Camera>();
        drawing = GetComponent<HaruDrawingController>();
        arm = GetComponent<HaruDrawingArm>();
        body = GetComponentInParent<Player3DMovement>();
        views = FindAnyObjectByType<GameViewManager>();
        if (drawing != null) lastTool = drawing.CurrentTool;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Still when it is not Haru's own hand in play: settings open, a cinematic, the hand
        // lowered for the clear, or this camera not in use (Dudu's PC).
        bool inPlay = view != null && view.enabled && strength > 0f &&
            !SettingsPopupController.IsAnyOpen && (arm == null || !arm.Lowered) &&
            (views == null || views.CurrentCameraState == GameViewManager.CameraState.Gameplay);
        active = Mathf.MoveTowards(active, inPlay ? 1f : 0f, dt * 4f);

        Vector3 position = Vector3.zero;
        Vector3 euler = Vector3.zero;
        float t = Time.time;

        // Breathing.
        float breath = Mathf.Sin(t * Mathf.PI * 2f / breathPeriod);
        float quiet = 1f - 0.6f * walk;
        position.y += breath * breathHeight * quiet;
        euler.x += Mathf.Sin(t * Mathf.PI * 2f / breathPeriod + 1.1f) * breathTilt * 0.6f * quiet;
        euler.z += Mathf.Sin(t * Mathf.PI * 2f / (breathPeriod * 1.3f)) * breathTilt * 0.5f * quiet;

        // Walking.
        Vector3 velocity = body != null ? body.Velocity : Vector3.zero;
        Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
        float walkSpeed = body != null ? Mathf.Max(0.1f, body.WalkSpeed) : 5f;
        bool grounded = body == null || body.IsGrounded;
        float targetWalk = grounded ? Mathf.Clamp(flat.magnitude / walkSpeed, 0f, 1.5f) : 0f;
        walk = Mathf.SmoothDamp(walk, targetWalk, ref walkVelocity, bobBlendTime, Mathf.Infinity, dt);
        bobPhase += flat.magnitude * dt * bobPerMetre * Mathf.PI * 2f;
        position.x += Mathf.Sin(bobPhase) * bobSide * walk;
        position.y -= (1f - Mathf.Cos(bobPhase * 2f)) * 0.5f * bobHeight * walk;
        euler.z += Mathf.Sin(bobPhase) * bobRoll * walk;
        // A sideways step leans the hand the other way, a little.
        Vector3 local = transform.InverseTransformDirection(flat) / walkSpeed;
        lean = Vector2.SmoothDamp(lean, new Vector2(local.x, local.z), ref leanVelocity, 0.2f, Mathf.Infinity, dt);
        position.x -= lean.x * strafeLean;
        euler.z += lean.x * 2f;
        position.z -= Mathf.Max(0f, lean.y) * strafeLean * 0.4f;

        // The view turning: the hand lags behind, then settles.
        Quaternion look = transform.rotation;
        Vector2 turnRate = Vector2.zero;
        if (lookKnown)
        {
            Vector3 delta = (Quaternion.Inverse(lastLook) * look).eulerAngles;
            turnRate = new Vector2(Mathf.DeltaAngle(0f, delta.y), Mathf.DeltaAngle(0f, delta.x)) / dt;
        }
        lastLook = look;
        lookKnown = true;
        Vector2 swayTarget = Vector2.ClampMagnitude(-turnRate * swayPerTurn / 100f, maxSway);
        sway = Vector2.SmoothDamp(sway, swayTarget, ref swayVelocity, swayReturnTime, Mathf.Infinity, dt);
        euler.y += sway.x;
        euler.x += sway.y;
        position.x += sway.x * 0.0012f;
        position.y -= sway.y * 0.0008f;

        // Drawing: reach in, the wrist follows the stroke, and the crayon scratches.
        bool drawingNow = drawing != null && drawing.IsDrawing;
        draw = Mathf.SmoothDamp(draw, drawingNow ? 1f : 0f, ref drawVelocity, drawBlendTime, Mathf.Infinity, dt);
        Vector2 mouseDelta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        Vector2 stroke = mouseDelta / Mathf.Max(1f, Screen.height) * 60f;
        Vector2 wristTarget = drawingNow ? Vector2.ClampMagnitude(stroke, 1f) * drawWrist : Vector2.zero;
        wrist = Vector2.SmoothDamp(wrist, wristTarget, ref wristVelocity, 0.08f, Mathf.Infinity, dt);
        position.z += draw * drawReach;
        position.y += draw * drawReach * 0.25f;
        euler.z -= wrist.x;
        euler.x -= wrist.y;
        float scratch = Mathf.Clamp01(stroke.magnitude * 2f + turnRate.magnitude / 120f) * draw;
        position.x += (Mathf.PerlinNoise(t * 31f, 0.3f) - 0.5f) * 2f * drawShake * scratch;
        position.y += (Mathf.PerlinNoise(0.7f, t * 29f) - 0.5f) * 2f * drawShake * scratch;

        // Erasing: a quick back-and-forth rub, its own feel.
        bool erasingNow = drawing != null && drawing.IsErasing;
        erase = Mathf.SmoothDamp(erase, erasingNow ? 1f : 0f, ref eraseVelocity, 0.07f, Mathf.Infinity, dt);
        erasePhase += dt * eraseRate * Mathf.PI * 2f * (erasingNow ? 1f : 0.5f);
        position.x += Mathf.Sin(erasePhase) * eraseRub * erase;
        position.y += Mathf.Abs(Mathf.Cos(erasePhase)) * eraseRub * 0.3f * erase;
        position.z += erase * drawReach * 0.8f;
        euler.z += Mathf.Sin(erasePhase) * eraseRoll * erase;

        // Jumping and landing: a spring the hand rides on.
        if (body != null)
        {
            if (wasGrounded && !grounded && velocity.y > 0.5f) bounceVelocity -= jumpKick;
            if (!wasGrounded && grounded) bounceVelocity -= landKick * Mathf.Clamp01(Mathf.Abs(lastFallSpeed) / 8f + 0.35f);
            if (!grounded) lastFallSpeed = velocity.y;
            wasGrounded = grounded;
        }
        float step = Mathf.Min(dt, 0.05f);
        for (float left = dt; left > 0f; left -= step)
        {
            float h = Mathf.Min(step, left);
            bounceVelocity += (-springStiffness * bounce - springDamping * bounceVelocity) * h;
            bounce += bounceVelocity * h;
        }
        position.y += bounce;
        euler.x -= bounce * 60f;

        // Tool switch: down and back up, while the tool itself changes at once.
        if (drawing != null && drawing.CurrentTool != lastTool)
        {
            lastTool = drawing.CurrentTool;
            switchAge = 0f;
        }
        switchAge += dt;
        if (switchAge < switchTime)
        {
            float dip = Mathf.Sin(Mathf.Clamp01(switchAge / switchTime) * Mathf.PI);
            position.y -= dip * switchDip;
            euler.x += dip * switchTilt;
        }

        float amount = strength * active;
        Position = position * amount;
        Rotation = Quaternion.Euler(euler * amount);
    }

    private float lastFallSpeed;
}
