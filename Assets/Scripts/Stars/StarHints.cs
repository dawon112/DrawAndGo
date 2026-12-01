using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The "there is still a star here" help for both players.
//  - Dudu, held by a star barrier: a short message at the top of his screen, and the stars it
//    waits for get a direction mark at the screen edge while they are off screen (on screen the
//    star itself pulses, see StarGuide.Remind).
//  - Haru, at the same moment (on her PC, through StageStateSync): her own message, and for a
//    few seconds a mark over each of those stars (or at the screen edge), so she can tell him.
// Nothing shows unless a barrier asked for it; taking the star takes its mark away.
public sealed class StarHints : MonoBehaviour
{
    private const string DuduMessage = "★ 이 근처에 아직 별이 남아 있어!";
    private const string HaruMessage = "★ 두두가 있는 구역에 별이 남아 있어요!";
    private const float MessageSeconds = 2.8f;
    private const float HaruMarkSeconds = 6f;
    private const float EdgeMargin = 80f;
    private const float TopMargin = 160f;
    private const float BottomMargin = 130f;
    private const int MarkPool = 6;

    private static readonly List<RequiredStarGroup> Groups = new List<RequiredStarGroup>();
    private static StarHints instance;

    // Dudu's PC tells Haru's PC "held at barrier N" by counting up (StageStateSync).
    public static int NudgeSerial { get; private set; }
    public static int NudgeGroup { get; private set; } = -1;
    private static int receivedSerial;

    private readonly HashSet<GameObject> duduTargets = new HashSet<GameObject>();
    private readonly Dictionary<GameObject, float> haruTargets = new Dictionary<GameObject, float>();
    private readonly List<GameObject> scratch = new List<GameObject>();
    private RectTransform canvasRect;
    private TutorialHintUI hint;
    private GameObject hintState;
    private float hintUntil;
    private Mark[] marks;

    private sealed class Mark
    {
        public RectTransform root, arrow;
        public Image star, arrowImage;
    }

    // ---- Groups -------------------------------------------------------------------------------

    public static void Register(RequiredStarGroup group)
    {
        if (Groups.Contains(group)) return;
        Groups.Add(group);
        // The same order on both PCs: by place in the scene.
        Groups.Sort((a, b) => string.CompareOrdinal(Path(a.transform), Path(b.transform)));
    }

    public static void Unregister(RequiredStarGroup group) => Groups.Remove(group);

    private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

    private static StarHints Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("Star Hints").AddComponent<StarHints>();
            return instance;
        }
    }

    private static bool LocalIsDuduView => FxView.LocalIsDudu;
    private static bool Online => GameSession.Current != null;

    // ---- Events from the barriers -------------------------------------------------------------

    public static void DuduBlocked(RequiredStarGroup group)
    {
        StarHints hints = Instance;
        if (LocalIsDuduView) hints.Say(DuduMessage);
        ShowDirections(group);
        NudgeGroup = Groups.IndexOf(group);
        NudgeSerial++;
        // Alone at one PC there is no one to send it to: Haru's side shows here when it is in view.
        if (!Online && !LocalIsDuduView) HaruNotice(NudgeGroup);
    }

    public static void ShowDirections(RequiredStarGroup group)
    {
        StarHints hints = Instance;
        foreach (GameObject star in group.MissingStars) hints.duduTargets.Add(star);
    }

    public static void GroupDone(RequiredStarGroup group)
    {
        if (instance == null) return;
        foreach (GameObject star in group.stars)
        {
            if (star == null) continue;
            instance.duduTargets.Remove(star);
            instance.haruTargets.Remove(star);
        }
    }

    // Haru's PC: Dudu's PC said he was held at a barrier.
    public static void ReceiveNudge(int serial, int group)
    {
        if (serial == receivedSerial || serial <= 0) return;
        receivedSerial = serial;
        HaruNotice(group);
    }

    private static void HaruNotice(int index)
    {
        if (index < 0 || index >= Groups.Count) return;
        StarHints hints = Instance;
        RequiredStarGroup group = Groups[index];
        if (!LocalIsDuduView) hints.Say(HaruMessage);
        group.RemindMissing(4f);
        foreach (GameObject star in group.MissingStars) hints.haruTargets[star] = Time.time + HaruMarkSeconds;
        FxSound.Play(FxClip.Chime, FxView.Listener, 0.4f, 0f);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        NudgeSerial = 0;
        NudgeGroup = -1;
        receivedSerial = 0;
    }

    // ---- Screen -------------------------------------------------------------------------------

    private void Say(string message)
    {
        Build();
        if (hint == null) return;
        hint.text = message;
        hintUntil = Time.unscaledTime + MessageSeconds;
        hintState.SetActive(true);
    }

    private void Build()
    {
        if (canvasRect != null) return;
        GameObject canvasObject = new GameObject("Star Hint Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = canvasObject.GetComponent<RectTransform>();

        hintState = new GameObject("Hint State");
        hintState.transform.SetParent(canvasObject.transform, false);
        hintState.SetActive(false);
        TutorialHintUI prefab = Resources.Load<TutorialHintUI>("UI/TutorialHint");
        if (prefab != null)
        {
            hint = Instantiate(prefab, canvasObject.transform, false);
            hint.Bind(hintState);
        }

        marks = new Mark[MarkPool];
        Sprite starSprite = FxArt.Get(FxShape.Star);
        Sprite arrowSprite = FxArt.Get(FxShape.Arrow);
        for (int i = 0; i < marks.Length; i++)
        {
            GameObject root = new GameObject("Star Mark " + i, typeof(RectTransform));
            root.transform.SetParent(canvasObject.transform, false);
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(64f, 64f);
            Image glow = NewImage("Glow", rect, Resources.Load<Sprite>("UI/Hud/glow"), 120f, new Color(1f, 0.8f, 0.25f, 0.55f));
            Image star = NewImage("Star", rect, starSprite, 56f, new Color(1f, 0.84f, 0.22f));
            Image arrow = NewImage("Arrow", rect, arrowSprite, 46f, new Color(1f, 0.72f, 0.12f));
            if (glow.sprite == null) glow.enabled = false;
            marks[i] = new Mark { root = rect, star = star, arrowImage = arrow, arrow = arrow.rectTransform };
            root.SetActive(false);
        }
    }

    private static Image NewImage(string name, RectTransform parent, Sprite sprite, float size, Color color)
    {
        GameObject holder = new GameObject(name, typeof(RectTransform), typeof(Image));
        holder.transform.SetParent(parent, false);
        Image image = holder.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return image;
    }

    private void Update()
    {
        if (hintState != null && hintState.activeSelf && Time.unscaledTime >= hintUntil)
        {
            hint.QuietNextHide();
            hintState.SetActive(false);
        }
        if (canvasRect == null) return;

        // Which stars to point at, for the view on this screen.
        scratch.Clear();
        bool duduView = LocalIsDuduView;
        if (duduView)
        {
            foreach (GameObject star in duduTargets) if (star != null && star.activeSelf) scratch.Add(star);
        }
        else
        {
            foreach (KeyValuePair<GameObject, float> pair in haruTargets)
                if (pair.Key != null && pair.Key.activeSelf && Time.time < pair.Value) scratch.Add(pair.Key);
        }
        duduTargets.RemoveWhere(star => star == null || !star.activeSelf);

        GameViewManager view = FxView.Current;
        Camera camera = view == null ? null : duduView ? view.DuduCamera : view.HaruCamera;
        bool gameplay = view != null && view.CurrentCameraState == GameViewManager.CameraState.Gameplay;
        int used = 0;
        if (camera != null && camera.isActiveAndEnabled && gameplay)
            foreach (GameObject star in scratch)
            {
                if (used >= marks.Length) break;
                if (Place(marks[used], star, camera, duduView)) used++;
            }
        for (int i = used; i < marks.Length; i++)
            if (marks[i].root.gameObject.activeSelf) marks[i].root.gameObject.SetActive(false);
    }

    // On screen: Dudu's star just pulses (no mark), Haru's gets a mark over it. Off screen: a
    // mark at the edge with an arrow towards it.
    private bool Place(Mark mark, GameObject star, Camera camera, bool duduView)
    {
        Vector3 world = star.transform.position;
        if (duduView)
        {
            DuduCameraController controller = camera.GetComponent<DuduCameraController>();
            if (controller != null) world = controller.MapToView(world);
        }
        Vector3 viewport = camera.WorldToViewportPoint(world);
        bool behind = viewport.z < camera.nearClipPlane;
        if (behind) viewport = new Vector3(1f - viewport.x, 1f - viewport.y, -viewport.z);
        bool onScreen = !behind && viewport.x > 0.04f && viewport.x < 0.96f && viewport.y > 0.05f && viewport.y < 0.95f;
        if (onScreen && duduView)
        {
            if (star.TryGetComponent(out StarGuide guide)) guide.Remind(0.3f);
            return false;
        }

        Vector2 size = canvasRect.rect.size;
        Vector2 point = new Vector2((viewport.x - 0.5f) * size.x, (viewport.y - 0.5f) * size.y);
        float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
        mark.root.gameObject.SetActive(true);
        if (onScreen)
        {
            // Over the star, bobbing.
            mark.root.anchoredPosition = point + new Vector2(0f, 70f + Mathf.Sin(Time.unscaledTime * 4f) * 8f);
            mark.root.localScale = Vector3.one * pulse;
            mark.arrow.gameObject.SetActive(true);
            mark.arrow.anchoredPosition = new Vector2(0f, -42f);
            mark.arrow.localRotation = Quaternion.Euler(0f, 0f, -90f);
            return true;
        }
        // Inside the screen edge, clear of the HUD along the top (stars, time, messages) and
        // the bottom (chat, controls).
        float side = size.x * 0.5f - EdgeMargin, top = size.y * 0.5f - TopMargin, bottom = size.y * 0.5f - BottomMargin;
        Vector2 direction = point.sqrMagnitude > 0.01f ? point.normalized : Vector2.down;
        float reachX = Mathf.Abs(direction.x) > 0.0001f ? side / Mathf.Abs(direction.x) : float.PositiveInfinity;
        float reachY = direction.y > 0.0001f ? top / direction.y : direction.y < -0.0001f ? bottom / -direction.y : float.PositiveInfinity;
        Vector2 edge = direction * Mathf.Min(reachX, reachY);
        edge = new Vector2(Mathf.Clamp(edge.x, -side, side), Mathf.Clamp(edge.y, -bottom, top));
        mark.root.anchoredPosition = edge;
        mark.root.localScale = Vector3.one * pulse;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        mark.arrow.gameObject.SetActive(true);
        mark.arrow.anchoredPosition = direction * 46f;
        mark.arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
        return true;
    }
}
