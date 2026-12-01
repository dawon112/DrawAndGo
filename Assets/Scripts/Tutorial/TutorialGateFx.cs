using UnityEngine;

// What a tutorial zone gate looks like. The gate itself is an invisible wall that holds Dudu
// in the step he is on; at the exhibition players took it for a bug. While it is shut it is a
// dotted crayon fence up the wall with a padlock over Dudu's head: walking into it wiggles the
// padlock, and when the step is done the padlock pops open and the fence fades away. Both
// views show it (Haru's room and Dudu's page).
public sealed class TutorialGateFx : MonoBehaviour
{
    private const float DashSpacing = 0.3f;
    private const float FenceHeight = 2.7f;
    private const float LockHeight = 1.45f;
    private const float FadeSpeed = 5f;
    private const float PopDuration = 0.45f;
    private const float WiggleDuration = 0.45f;
    private const int SortingOrder = 23;

    private static readonly Color FenceColor = new Color(0.32f, 0.42f, 0.6f, 0.75f);
    private static readonly Color LockColor = new Color(0.32f, 0.42f, 0.6f, 1f);
    private static readonly Color BackingColor = new Color(1f, 0.98f, 0.94f, 0.95f);

    private SpriteRenderer[] dashes;
    private SpriteRenderer lockIcon, backing;
    private Transform lockHolder;
    private float shown;
    private bool closed = true;
    private float poppedAt = float.NegativeInfinity, wiggledAt = float.NegativeInfinity, nextBump;

    public static TutorialGateFx Build(Transform parent, DuduSurface surface, float x, float groundY)
    {
        GameObject holder = new GameObject("Gate Fence");
        holder.transform.SetParent(parent, false);
        holder.transform.SetPositionAndRotation(FxWall.Point(surface, new Vector2(x, groundY)), FxWall.Rotation(surface));
        TutorialGateFx fx = holder.AddComponent<TutorialGateFx>();
        fx.Create();
        return fx;
    }

    private void Create()
    {
        int count = Mathf.FloorToInt(FenceHeight / DashSpacing);
        dashes = new SpriteRenderer[count];
        Sprite dash = FxArt.Get(FxShape.Disc);
        for (int i = 0; i < count; i++)
        {
            dashes[i] = Part("Dash " + i, dash, new Vector3(0f, 0.12f + i * DashSpacing, 0f),
                new Vector3(0.07f, 0.17f, 1f), SortingOrder);
        }
        lockHolder = new GameObject("Padlock").transform;
        lockHolder.SetParent(transform, false);
        lockHolder.localPosition = new Vector3(0f, LockHeight, -0.01f);
        backing = Part("Backing", FxArt.Get(FxShape.Disc), Vector3.zero, Vector3.one * 0.62f, SortingOrder + 1, lockHolder);
        lockIcon = Part("Lock", FxArt.Get(FxShape.Lock), new Vector3(0f, 0f, -0.005f), Vector3.one * 0.42f, SortingOrder + 2, lockHolder);
        shown = 1f;
        Apply(1f, 1f, 0f);
    }

    private SpriteRenderer Part(string name, Sprite sprite, Vector3 localPosition, Vector3 scale, int order, Transform parent = null)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent != null ? parent : transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = FxArt.SolidMaterial;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        DuduCameraController.RegisterRuntimeRenderer(renderer);
        return renderer;
    }

    // Shut (holding Dudu in) or open. Opening pops the padlock.
    public void SetClosed(bool value)
    {
        if (value == closed) return;
        closed = value;
        if (!closed)
        {
            poppedAt = Time.time;
            FxSound.Play(FxClip.Chime, lockHolder.position, 0.55f);
        }
    }

    // Dudu is walking into the shut gate: the padlock wiggles (not every frame he pushes).
    public void Bump()
    {
        if (!closed || Time.time < nextBump) return;
        nextBump = Time.time + 0.9f;
        wiggledAt = Time.time;
        FxSound.Play(FxClip.Clack, lockHolder.position, 0.45f);
    }

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, closed ? 1f : 0f, Time.deltaTime * FadeSpeed);
        float pop = Mathf.Clamp01((Time.time - poppedAt) / PopDuration);
        float popScale = !closed && pop < 1f ? 1f + 0.6f * pop : 1f;
        float popAlpha = !closed && pop < 1f ? 1f - pop : shown;
        float wiggle = Mathf.Clamp01((Time.time - wiggledAt) / WiggleDuration);
        float angle = wiggle < 1f ? Mathf.Sin(wiggle * Mathf.PI * 5f) * 18f * (1f - wiggle) : 0f;
        float punch = wiggle < 1f ? 1f + 0.18f * Mathf.Sin(wiggle * Mathf.PI) : 1f;
        Apply(shown, closed ? 1f : popAlpha, angle);
        lockHolder.localScale = Vector3.one * popScale * punch;
    }

    private void Apply(float fence, float padlock, float angle)
    {
        foreach (SpriteRenderer dash in dashes)
        {
            dash.enabled = fence > 0.01f;
            dash.color = new Color(FenceColor.r, FenceColor.g, FenceColor.b, FenceColor.a * fence);
        }
        bool lockVisible = padlock > 0.01f;
        backing.enabled = lockIcon.enabled = lockVisible;
        backing.color = new Color(BackingColor.r, BackingColor.g, BackingColor.b, BackingColor.a * padlock);
        lockIcon.color = new Color(LockColor.r, LockColor.g, LockColor.b, LockColor.a * padlock);
        lockHolder.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
