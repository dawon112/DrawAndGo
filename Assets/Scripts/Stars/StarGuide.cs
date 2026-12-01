using UnityEngine;

// Makes a star read as something to take, not part of the wall, and helps Dudu take it.
//  - Always: it bobs, breathes and has short crayon rays around it (StarShineFx adds the glow).
//  - When Dudu first comes near (attentionRadius): a chime, two little "!" marks, and from
//    then on it breathes a bit more.
//  - Right next to him (magnetRadius): it slides into him over a moment, so a star he was
//    clearly going for is never missed by a hair. Only where Dudu is played (his PC, or alone).
//  - Remind(): a strong pulse with rings, used when a barrier sends Dudu back for it.
// Added by the pickups themselves (SurfaceCoinPickup, TutorialStarCollectible).
[DisallowMultipleComponent]
public sealed class StarGuide : MonoBehaviour
{
    [Header("Ranges (metres)")]
    [Tooltip("Dudu this close: the star calls for attention once, then stays livelier.")]
    [SerializeField, Min(0f)] private float attentionRadius = 5f;
    [Tooltip("Dudu this close (centre to centre): the star slides into him.")]
    [SerializeField, Min(0f)] private float magnetRadius = 1.25f;
    [Tooltip("How long the slide takes.")]
    [SerializeField, Min(0.01f)] private float magnetDuration = 0.22f;

    [Header("Look")]
    [SerializeField, Min(0f)] private float bobHeight = 0.06f;
    [SerializeField, Min(0f)] private float pulse = 0.04f;
    [SerializeField, Min(0f)] private float attentivePulse = 0.07f;
    [SerializeField, Min(0f)] private float remindPulse = 0.12f;

    private const int RayCount = 6;
    private const float RayRadius = 0.66f;
    private const float RayLength = 0.16f;
    private static readonly Color RayColor = new Color(0.95f, 0.62f, 0.1f, 0.75f);
    private static readonly Color StarYellow = new Color(1f, 0.82f, 0.2f);

    private Vector3 restPosition, restScale;
    private Transform[] rays;
    private SpriteRenderer[] rayArt;
    private float phase, attentive, remindUntil = float.NegativeInfinity, nextRing;
    private bool noticed;
    private bool magnet;
    private float magnetStart;
    private Vector3 magnetFrom;
    private DuduSurfaceMovement dudu;

    public bool Attentive => noticed;

    private void Start()
    {
        restPosition = transform.position;
        restScale = transform.localScale;
        phase = Random.value * 10f;
        BuildRays();
    }

    private void OnDisable()
    {
        // Taken (deactivated): back where it was, for a stage restart that shows it again.
        if (magnet)
        {
            magnet = false;
            transform.position = restPosition;
        }
    }

    // Strong pulse for a while: "this one is still here".
    public void Remind(float seconds = 3f)
    {
        remindUntil = Mathf.Max(remindUntil, Time.time + seconds);
        nextRing = Time.time;
    }

    private static bool LocalPlaysDudu => GameSession.Current == null || !GameSession.Current.IsHost;

    private void Update()
    {
        if (dudu == null) dudu = FxView.Dudu;
        // Haru's PC sees Dudu where Dudu's PC puts him, so the attention shows there too.
        float distance = dudu != null && dudu.gameObject.activeInHierarchy
            ? Vector3.Distance(dudu.transform.position, restPosition) : float.PositiveInfinity;

        if (!noticed && distance <= attentionRadius) Notice();
        attentive = Mathf.MoveTowards(attentive, noticed ? 1f : 0f, Time.deltaTime * 2f);

        if (!magnet && LocalPlaysDudu && dudu != null && dudu.InputEnabled && distance <= magnetRadius &&
            Time.time >= magnetAgainAt)
        {
            magnet = true;
            magnetStart = Time.time;
            magnetFrom = transform.position;
        }

        bool reminding = Time.time < remindUntil;
        float t = Time.time + phase;
        float amount = reminding ? remindPulse : Mathf.Lerp(pulse, attentivePulse, attentive);
        float speed = reminding ? 4.5f : 2.6f;
        float breathe = 1f + amount * Mathf.Sin(t * speed);
        transform.localScale = restScale * breathe;

        if (magnet) Pull();
        else transform.position = restPosition + Up * (Mathf.Sin(t * 2.2f) * bobHeight);

        AnimateRays(t, reminding);
        // A thin ring now and then, behind the star, so the star itself stays the clearest thing.
        if (reminding && Time.time >= nextRing)
        {
            nextRing = Time.time + 1.3f;
            FxRunner.Spawn(FxArt.Get(FxShape.Ring), transform.position - Out * 0.01f, transform.rotation, Vector3.zero,
                0.9f, 0.9f, 1.7f, new Color(StarYellow.r, StarYellow.g, StarYellow.b, 0.28f), FxLayer.Behind);
        }
    }

    // Into Dudu, and if the pickup still turns it down (the tutorial before its step), back.
    private void Pull()
    {
        float k = Mathf.Clamp01((Time.time - magnetStart) / magnetDuration);
        if (dudu != null && k < 1f)
        {
            float eased = k * k * (3f - 2f * k);
            transform.position = Vector3.Lerp(magnetFrom, dudu.transform.position + Out * 0.02f, eased);
            return;
        }
        if (Time.time - magnetStart < magnetDuration + 0.4f) return;
        magnet = false;
        transform.position = restPosition;
        // Not straight away again.
        magnetAgainAt = Time.time + 1.5f;
    }

    private float magnetAgainAt;

    private void Notice()
    {
        noticed = true;
        Vector3 at = transform.position + Out * 0.03f;
        FxRunner.Spawn(FxArt.Get(FxShape.Exclaim), at + Right * -0.62f + Up * 0.45f, transform.rotation * Quaternion.Euler(0f, 0f, 14f),
            Up * 0.25f, 0.9f, 0.32f, 0.36f, StarYellow, FxLayer.Front, fadeIn: true);
        FxRunner.Spawn(FxArt.Get(FxShape.Exclaim), at + Right * 0.62f + Up * 0.45f, transform.rotation * Quaternion.Euler(0f, 0f, -14f),
            Up * 0.25f, 0.9f, 0.32f, 0.36f, StarYellow, FxLayer.Front, fadeIn: true);
        FxRunner.Spawn(FxArt.Get(FxShape.Ring), at, transform.rotation, Vector3.zero, 0.5f, 0.6f, 1.9f, StarYellow, FxLayer.Front);
        // Heard by whoever is playing Dudu, where he is.
        if (LocalPlaysDudu) FxSound.Play(FxClip.Chime, transform.position, 0.35f, 0.02f);
    }

    private Vector3 Up => transform.up;
    private Vector3 Right => transform.right;
    // Out of the wall, towards the room (sprites face away from the wall).
    private Vector3 Out => -transform.forward;

    private void BuildRays()
    {
        rays = new Transform[RayCount];
        rayArt = new SpriteRenderer[RayCount];
        SpriteRenderer star = GetComponentInChildren<SpriteRenderer>();
        float unit = 1f / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        Sprite stroke = FxArt.Get(FxShape.Streak);
        for (int i = 0; i < RayCount; i++)
        {
            GameObject ray = new GameObject("Star Ray " + i);
            ray.layer = gameObject.layer;
            ray.transform.SetParent(transform, false);
            float angle = i * 360f / RayCount + 30f;
            ray.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            SpriteRenderer art = ray.AddComponent<SpriteRenderer>();
            art.sprite = stroke;
            art.sharedMaterial = FxArt.SolidMaterial;
            art.sortingOrder = star != null ? star.sortingOrder - 1 : 19;
            art.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            art.receiveShadows = false;
            art.color = RayColor;
            rays[i] = ray.transform;
            rayArt[i] = art;
            DuduCameraController.RegisterRuntimeRenderer(art);
        }
        rayUnit = unit;
    }

    private float rayUnit = 1f;

    // Short strokes around the star that reach out and back, a little out of step.
    private void AnimateRays(float t, bool reminding)
    {
        if (rays == null) return;
        for (int i = 0; i < rays.Length; i++)
        {
            float wave = Mathf.Sin(t * (reminding ? 6f : 2.2f) + i * 1.3f) * 0.5f + 0.5f;
            float reach = RayRadius + (reminding ? 0.1f : 0.04f + 0.04f * attentive) * wave;
            float angle = (i * 360f / rays.Length + 30f + t * 6f) * Mathf.Deg2Rad;
            rays[i].localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach * rayUnit;
            rays[i].localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);
            float length = RayLength * (reminding ? 1.25f : 1f + 0.2f * attentive);
            rays[i].localScale = new Vector3(length, length * 0.45f, 1f) * rayUnit;
            Color color = RayColor;
            color.a = RayColor.a * Mathf.Lerp(0.45f, 1f, wave) * (reminding ? 1f : Mathf.Lerp(0.6f, 1f, attentive));
            rayArt[i].color = color;
        }
    }
}
