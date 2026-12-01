using System.Collections.Generic;
using UnityEngine;

// Stars Dudu has to take before he may go on past this point of the course, and the barrier
// that holds him until he has (a soft barrier: always visible, never a bare invisible wall).
//
// The stars stay where the level puts them (a little up, a small detour): this does not move
// them onto his path, it only makes sure a missed one is fetched. Walking into the barrier
// with a star still out tells him so (and Haru, on her screen), shows where it is, and makes it
// pulse; going on past a star he missed for a while shows its direction too.
//
// No state of its own to sync: "taken" is the star being gone, which the stage already syncs
// (StageStateSync, the host's mask), so both PCs open the barrier at the same moment.
// Placed by Tools > Draw And Go > 1스테이지 별 구간 장벽 만들기; everything here can be tuned.
[DisallowMultipleComponent]
public sealed class RequiredStarGroup : MonoBehaviour
{
    [Tooltip("The stars this barrier waits for.")]
    public GameObject[] stars = new GameObject[0];
    [Tooltip("How many of them must be taken (0 = all).")]
    [Min(0)] public int requiredCount;
    [Tooltip("The wall the barrier stands on.")]
    public DuduSurface surface;
    [Tooltip("Where along that wall (metres from its middle).")]
    public float x;
    [Tooltip("Seconds Dudu may go on past a star he missed before its direction is shown.")]
    [Min(0f)] public float hintDelay = 10f;
    [Tooltip("After the message, walking into the barrier again only makes the stars pulse for this long.")]
    [Min(0f)] public float messageCooldown = 2.5f;

    private GameObject wall;
    private StarBarrierFx look;
    private DuduSurfaceMovement dudu;
    private CornerRoomLevel level;
    private bool unlocked;
    private float nextMessage, missedFor;
    private bool hinting;

    public bool IsComplete
    {
        get
        {
            int need = requiredCount > 0 ? Mathf.Min(requiredCount, stars.Length) : stars.Length;
            return TakenCount >= need;
        }
    }

    public int TakenCount
    {
        get
        {
            int taken = 0;
            foreach (GameObject star in stars)
                if (star == null || !star.activeSelf) taken++;
            return taken;
        }
    }

    public IEnumerable<GameObject> MissingStars
    {
        get
        {
            foreach (GameObject star in stars)
                if (star != null && star.activeSelf) yield return star;
        }
    }

    private static bool LocalPlaysDudu => GameSession.Current == null || !GameSession.Current.IsHost;

    private void Start()
    {
        dudu = FxView.Dudu;
        level = FindAnyObjectByType<CornerRoomLevel>();
        if (surface == null || dudu == null)
        {
            Debug.LogWarning($"{name}: no wall or no Dudu, so no barrier.", this);
            enabled = false;
            return;
        }
        BuildWall();
        look = StarBarrierFx.Build(transform, surface, x);
        StarHints.Register(this);
        // Already done (a restart after the stars were taken is a fresh scene, but just in case).
        if (IsComplete) Unlock(true);
    }

    private void OnDestroy() => StarHints.Unregister(this);

    // Only Dudu is held: Haru walks the room in front of the wall and draws across it.
    private void BuildWall()
    {
        wall = new GameObject("Star Barrier Wall", typeof(BoxCollider));
        wall.layer = LayerMask.NameToLayer("Ignore Raycast");
        wall.transform.SetParent(transform, false);
        wall.transform.SetPositionAndRotation(surface.SurfaceToWorld(new Vector2(x, 0f)), surface.transform.rotation);
        wall.GetComponent<BoxCollider>().size = new Vector3(0.2f, surface.Height, 0.6f);
        Collider box = wall.GetComponent<Collider>();
        Player3DMovement haru = FindAnyObjectByType<Player3DMovement>(FindObjectsInactive.Include);
        if (haru != null)
            foreach (Collider haruCollider in haru.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(box, haruCollider, true);
    }

    private void Update()
    {
        if (unlocked) return;
        if (IsComplete)
        {
            Unlock(false);
            return;
        }
        if (!LocalPlaysDudu || !dudu.isActiveAndEnabled) return;
        if (PushingInto()) Blocked();
        TrackMissed();
    }

    private bool PushingInto()
    {
        if (dudu.CurrentSurface != surface) return false;
        float push = dudu.HorizontalInput;
        float gap = surface.WorldToSurface(dudu.transform.position).x - x;
        return Mathf.Abs(gap) < 0.6f && Mathf.Abs(push) > 0.01f && Mathf.Sign(push) == -Mathf.Sign(gap);
    }

    // Held back with a star still out: say so (not on every step into it), and show it.
    private void Blocked()
    {
        look.Bump();
        RemindMissing(1.2f);
        if (Time.time < nextMessage) return;
        nextMessage = Time.time + messageCooldown;
        RemindMissing(4f);
        hinting = true;
        StarHints.DuduBlocked(this);
    }

    // Dudu has gone on a few metres past a star of this group that is still there, and has
    // not reached the barrier yet (or is waiting near it): after a while, show where it is.
    private void TrackMissed()
    {
        if (hinting || level == null || level.surfaces == null) return;
        float duduAt = RoutePosition(dudu.CurrentSurface, dudu.transform.position);
        float barrierAt = RoutePosition(surface, surface.SurfaceToWorld(new Vector2(x, 0f)));
        bool missedOne = false;
        foreach (GameObject star in MissingStars)
        {
            float starAt = RoutePosition(StarWall(star), star.transform.position);
            if (!float.IsNaN(starAt) && duduAt > starAt + 1.5f && duduAt < barrierAt + 1f) missedOne = true;
        }
        missedFor = missedOne ? missedFor + Time.deltaTime : 0f;
        if (missedFor < hintDelay) return;
        hinting = true;
        RemindMissing(4f);
        StarHints.ShowDirections(this);
    }

    public void RemindMissing(float seconds)
    {
        foreach (GameObject star in MissingStars)
            if (star.TryGetComponent(out StarGuide guide)) guide.Remind(seconds);
    }

    private void Unlock(bool quietly)
    {
        unlocked = true;
        hinting = false;
        if (wall != null) wall.SetActive(false);
        if (look != null) look.Unlock(quietly);
        StarHints.GroupDone(this);
    }

    // How far along the course (all route walls end to end) a point is; NaN off the route.
    private float RoutePosition(DuduSurface on, Vector3 world)
    {
        if (on == null) return float.NaN;
        float along = 0f;
        foreach (DuduSurface wallOnRoute in level.surfaces)
        {
            if (wallOnRoute == null) continue;
            if (wallOnRoute == on) return along + on.WorldToSurface(world).x + on.Width * 0.5f;
            along += wallOnRoute.Width;
        }
        return float.NaN;
    }

    private DuduSurface StarWall(GameObject star)
    {
        DuduSurface best = null;
        float bestScore = float.PositiveInfinity;
        Vector3 at = star.transform.position;
        foreach (DuduSurface wallOnRoute in level.surfaces)
        {
            if (wallOnRoute == null) continue;
            Vector2 local = wallOnRoute.WorldToSurface(at);
            float depth = Mathf.Abs(Vector3.Dot(at - wallOnRoute.transform.position, wallOnRoute.Normal.normalized));
            float outside = Mathf.Max(0f, Mathf.Abs(local.x) - wallOnRoute.Width * 0.5f) +
                Mathf.Max(0f, Mathf.Abs(local.y) - wallOnRoute.Height * 0.5f);
            float score = depth + outside * 2f;
            if (score < bestScore) { bestScore = score; best = wallOnRoute; }
        }
        return best;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (surface == null) return;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
        Vector3 bottom = surface.SurfaceToWorld(new Vector2(x, -surface.Height * 0.5f));
        Vector3 top = surface.SurfaceToWorld(new Vector2(x, surface.Height * 0.5f));
        Gizmos.DrawLine(bottom, top);
        foreach (GameObject star in stars)
            if (star != null) Gizmos.DrawLine((bottom + top) * 0.5f, star.transform.position);
    }
#endif
}
