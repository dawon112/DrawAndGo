using UnityEngine;

// A barrier that holds Dudu, drawn the game's way: a strip of glowing tinted paper from the
// floor to the top of the wall (BarrierVeil shader: its edges breathe, light runs down it,
// glints twinkle), edged with two crayon lines that sway gently, and a few small doodles (stars,
// padlocks) drifting slowly down it and fading in and out at the ends. It covers the whole
// height, so nothing about it looks like a gap to get over.
// Shared by the star barriers and the tutorial's zone gates; each picks its colours and doodle.
public sealed class CrayonBarrierLook : MonoBehaviour
{
    public struct Style
    {
        public Color line, paper, doodle, flash;
        public FxShape doodleShape;
        // A larger doodle that stays at Dudu's head height (the tutorial's padlock); 0 for none.
        public float bigger;
    }

    private const float Width = 0.66f;
    private const float LineWidth = 0.07f;
    private const float DoodleGap = 1.5f;       // one drifting doodle per this many metres
    private const float DoodleSpeed = 0.32f;    // metres a second, downwards
    private const float DoodleFade = 0.8f;      // fades in and out over this at the ends
    private const float DoodleSize = 0.26f;
    private const int SortingOrder = 22;

    private static Sprite paperSprite;
    private static Material crayonMaterial, veilMaterial;
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private Style style;
    private DuduSurface surface;
    private float height, seed, bigIconHeight;
    private SpriteRenderer paper;
    private MaterialPropertyBlock block;
    private LineRenderer[] edges;
    private Vector3[] edgePoints;
    private float[] edgeSeed;
    private SpriteRenderer[] drifters;
    private float[] drifterOffset;
    private SpriteRenderer big;
    private float shown = 1f, bumpedAt = float.NegativeInfinity, openedAt = float.NegativeInfinity, flow;
    private bool closed = true;

    public bool Closed => closed;

    public static CrayonBarrierLook Build(Transform parent, DuduSurface surface, float x, Style style, float bigIconHeight = 1.45f)
    {
        GameObject holder = new GameObject("Barrier Look");
        holder.transform.SetParent(parent, false);
        // Its origin on the floor line of the wall, in front of everything else on the wall.
        holder.transform.SetPositionAndRotation(FxWall.Point(surface, new Vector2(x, -surface.Height * 0.5f)), FxWall.Rotation(surface));
        CrayonBarrierLook look = holder.AddComponent<CrayonBarrierLook>();
        look.style = style;
        look.surface = surface;
        look.height = surface.Height;
        look.bigIconHeight = bigIconHeight;
        look.Create();
        return look;
    }

    private void Create()
    {
        seed = Random.value * 100f;
        block = new MaterialPropertyBlock();
        paper = NewSprite("Paper", PaperSprite, new Vector3(0f, height * 0.5f, 0.01f), new Vector3(Width, height, 1f), SortingOrder - 1);
        paper.sharedMaterial = VeilMaterial;
        paper.GetPropertyBlock(block);
        block.SetVector(SizeId, new Vector4(Width, height, 0f, 0f));
        block.SetFloat(SeedId, seed);
        block.SetFloat(FlashId, 0f);
        paper.SetPropertyBlock(block);

        int points = Mathf.Max(8, Mathf.CeilToInt(height / 0.25f));
        edges = new LineRenderer[2];
        edgeSeed = new[] { seed, seed + 37f };
        edgePoints = new Vector3[points];
        for (int side = 0; side < 2; side++)
        {
            LineRenderer line = new GameObject(side == 0 ? "Crayon Edge L" : "Crayon Edge R").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Tile;
            line.numCapVertices = 3;
            line.sharedMaterial = CrayonMaterial;
            // As start/end width (Dudu's page copies those, not a multiplier).
            line.widthMultiplier = 1f;
            line.startWidth = line.endWidth = LineWidth;
            line.sortingOrder = SortingOrder;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = points;
            edges[side] = line;
            DuduCameraController.RegisterRuntimeRenderer(line);
        }

        Sprite doodle = FxArt.Get(style.doodleShape);
        int count = Mathf.Max(2, Mathf.RoundToInt(height / DoodleGap));
        drifters = new SpriteRenderer[count];
        drifterOffset = new float[count];
        for (int i = 0; i < count; i++)
        {
            drifterOffset[i] = (i + Random.Range(-0.2f, 0.2f)) * height / count;
            drifters[i] = NewSprite("Drifting " + style.doodleShape + " " + i, doodle, Vector3.zero, Vector3.one * DoodleSize, SortingOrder + 1);
        }
        if (style.bigger > 0f)
            big = NewSprite("Big " + style.doodleShape, doodle, new Vector3(0f, bigIconHeight, -0.02f), Vector3.one * style.bigger, SortingOrder + 2);
        Apply();
    }

    private SpriteRenderer NewSprite(string name, Sprite sprite, Vector3 localPosition, Vector3 scale, int order)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(transform, false);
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

    // Shut or open. Opening throws its doodles off and lets it fade; shutting draws it back in.
    public void SetClosed(bool value, bool quietly = false)
    {
        if (value == closed) return;
        closed = value;
        if (closed) return;
        openedAt = Time.time;
        if (quietly)
        {
            shown = 0f;
            Apply();
            return;
        }
        foreach (SpriteRenderer drifter in drifters)
        {
            if (!drifter.enabled || drifter.color.a < 0.1f) continue;
            FxRunner.Burst(style.doodleShape, drifter.transform.position, surface, 3, 2.4f, 0.5f, 0.18f, style.doodle, FxLayer.Front, 1f);
        }
        // A shower of sparks all the way down as it goes.
        for (float y = 0.4f; y < height; y += 0.8f)
            FxRunner.Burst(FxShape.Spark, transform.position + transform.up * y, surface, 2, 2.6f, 0.4f, 0.16f, Color.white, FxLayer.Front);
        if (big != null)
            FxRunner.Burst(style.doodleShape, big.transform.position, surface, 6, 3f, 0.6f, 0.22f, style.doodle, FxLayer.Front, 1f);
    }

    public void Bump()
    {
        if (closed) bumpedAt = Time.time;
    }

    // Where the big doodle (or the middle of Dudu's height) is, for a sound.
    public Vector3 Center => transform.position + transform.up * Mathf.Min(bigIconHeight, height * 0.5f);

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, closed ? 1f : 0f, Time.deltaTime * (closed ? 4f : 2.2f));
        float bump = Mathf.Clamp01((Time.time - bumpedAt) / 0.6f);
        // Walking into it hurries its doodles for a moment.
        flow += Time.deltaTime * DoodleSpeed * (bump < 1f ? 1f + 3f * (1f - bump) : 1f);
        Apply();
    }

    private void Apply()
    {
        float t = Time.time;
        float bump = Mathf.Clamp01((Time.time - bumpedAt) / 0.6f);
        bool bumping = bump < 1f;
        float flash = bumping ? Mathf.Sin(bump * Mathf.PI) : 0f;
        float shake = bumping ? Mathf.Sin(bump * Mathf.PI * 6f) * 0.05f * (1f - bump) : 0f;
        bool visible = shown > 0.01f;

        Color paperColor = style.paper;
        paperColor.a = style.paper.a * shown;
        paper.color = paperColor;
        paper.enabled = visible;
        paper.transform.localPosition = new Vector3(shake, height * 0.5f, 0.01f);
        paper.GetPropertyBlock(block);
        block.SetFloat(FlashId, flash);
        paper.SetPropertyBlock(block);

        // The crayon edges sway slowly, each its own way.
        Color lineColor = style.line;
        lineColor.a = style.line.a * shown;
        for (int side = 0; side < 2; side++)
        {
            LineRenderer line = edges[side];
            line.enabled = visible;
            if (!visible) continue;
            line.startColor = line.endColor = lineColor;
            float edgeX = (side == 0 ? -1f : 1f) * (Width * 0.5f - 0.03f) + shake * (side == 0 ? 1f : -1f);
            int points = edgePoints.Length;
            for (int i = 0; i < points; i++)
            {
                float y = 0.04f + (height - 0.08f) * i / (points - 1);
                float sway = (Mathf.PerlinNoise(edgeSeed[side] + t * 0.35f, y * 1.2f) - 0.5f) * 0.09f;
                edgePoints[i] = new Vector3(edgeX + sway, y, -0.005f);
            }
            line.SetPositions(edgePoints);
        }

        // Doodles drifting down, swaying a little, fading in at the top and out at the bottom.
        for (int i = 0; i < drifters.Length; i++)
        {
            SpriteRenderer drifter = drifters[i];
            float y = height - Mathf.Repeat(drifterOffset[i] + flow, height);
            float fade = Mathf.Clamp01(y / DoodleFade) * Mathf.Clamp01((height - y) / DoodleFade);
            // Not over the big one.
            if (big != null) fade *= Mathf.Clamp01((Mathf.Abs(y - bigIconHeight) - 0.25f) / 0.35f);
            float alpha = shown * fade * 0.8f;
            drifter.enabled = visible && alpha > 0.01f;
            if (!drifter.enabled) continue;
            float sway = Mathf.Sin(t * 1.1f + i * 2.1f) * 0.1f;
            drifter.transform.localPosition = new Vector3(sway + shake * 1.5f, y, -0.012f);
            drifter.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f + i) * 12f);
            float size = DoodleSize * (1f + 0.06f * Mathf.Sin(t * 2f + i)) * (bumping ? 1f + 0.35f * flash : 1f);
            drifter.transform.localScale = Vector3.one * size;
            Color color = bumping && flash > 0.5f ? style.flash : style.doodle;
            color.a = alpha;
            drifter.color = color;
        }

        if (big != null)
        {
            big.enabled = visible;
            float wiggle = bumping ? Mathf.Sin(bump * Mathf.PI * 5f) * 18f * (1f - bump) : 0f;
            float leave = closed ? 1f : 1f + 0.5f * Mathf.Clamp01((Time.time - openedAt) / 0.4f);
            big.transform.localPosition = new Vector3(shake * 1.5f, bigIconHeight + Mathf.Sin(t * 1.6f) * 0.04f, -0.02f);
            big.transform.localRotation = Quaternion.Euler(0f, 0f, wiggle);
            big.transform.localScale = Vector3.one * style.bigger * (1f + 0.25f * flash) * leave;
            Color color = style.doodle;
            color.a *= shown;
            big.color = color;
        }
    }

    // A plain white square to tint and shade: the paper strip.
    private static Sprite PaperSprite
    {
        get
        {
            if (paperSprite != null) return paperSprite;
            Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Barrier Paper" };
            Color[] pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            paperSprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
            return paperSprite;
        }
    }

    private static Material VeilMaterial
    {
        get
        {
            if (veilMaterial != null) return veilMaterial;
            Shader shader = Resources.Load<Shader>("BarrierVeil");
            veilMaterial = shader != null ? new Material(shader) { name = "Barrier Veil" } : FxArt.SolidMaterial;
            return veilMaterial;
        }
    }

    // Haru's crayon, in white so the line colour comes from the line itself.
    private static Material CrayonMaterial
    {
        get
        {
            if (crayonMaterial != null) return crayonMaterial;
            HaruDrawingController drawing = FindAnyObjectByType<HaruDrawingController>(FindObjectsInactive.Include);
            crayonMaterial = drawing != null ? drawing.CreateStrokeMaterialCopy() : new Material(FxArt.LineMaterial);
            crayonMaterial.name = "Barrier Crayon";
            if (crayonMaterial.HasProperty("_BaseColor")) crayonMaterial.SetColor("_BaseColor", Color.white);
            return crayonMaterial;
        }
    }
}
