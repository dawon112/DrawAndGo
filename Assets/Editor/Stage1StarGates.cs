#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts a star barrier (RequiredStarGroup) just after every wall of Dudu's route that has a star:
// 0.7 m into the next wall of the route, so a missed star is never more than a wall behind
// him. Stars on the last wall need none (the door already waits for every star). Stars on the
// same wall share one barrier. Each barrier can be moved and tuned in the Inspector afterwards;
// running this again replaces them all.
public static class Stage1StarGates
{
    private const string GroupName = "Star Barriers";
    private const float IntoNextWall = 0.7f;

    [MenuItem("Tools/Draw And Go/1스테이지 별 구간 장벽 만들기")]
    private static void Build()
    {
        CornerRoomLevel level = Object.FindAnyObjectByType<CornerRoomLevel>();
        if (level == null || level.surfaces == null || level.coins == null)
        {
            Debug.LogWarning("Open Player3DScene first: no stage level with walls and stars.");
            return;
        }
        Transform old = level.transform.Find(GroupName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject root = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(root, "Star barriers");
        root.transform.SetParent(level.transform, false);

        DuduSurface[] route = level.surfaces;
        var starsByWall = new SortedDictionary<int, List<GameObject>>();
        foreach (GameObject coin in level.coins)
        {
            if (coin == null) continue;
            int wall = WallOf(route, coin.transform.position);
            if (wall < 0) continue;
            if (!starsByWall.TryGetValue(wall, out List<GameObject> list)) starsByWall[wall] = list = new List<GameObject>();
            list.Add(coin);
        }

        int made = 0;
        foreach (KeyValuePair<int, List<GameObject>> pair in starsByWall)
        {
            int next = pair.Key + 1;
            if (next >= route.Length || route[next] == null) continue;
            DuduSurface on = route[next];
            GameObject gate = new GameObject($"Star Barrier {++made:00} - after {route[pair.Key].name}");
            gate.transform.SetParent(root.transform, false);
            RequiredStarGroup group = gate.AddComponent<RequiredStarGroup>();
            group.stars = pair.Value.ToArray();
            group.surface = on;
            group.x = ClearSpot(on);
            gate.transform.position = on.SurfaceToWorld(new Vector2(group.x, 0f));
        }
        EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
        Debug.Log($"Star barriers: {made} placed for {level.coins.Length} stars.");
    }

    // Near the start of the wall (0.5-2.2 m in), where it stands furthest from the solid things
    // placed on that wall (blocks, moving obstacles, lines; zones are only areas), so it does not
    // sit inside one.
    private static float ClearSpot(DuduSurface on)
    {
        float start = -on.Width * 0.5f;
        var taken = new List<Vector2>();
        GameObject placed = GameObject.Find("Placed Level/" + on.name + " Objects");
        if (placed != null)
            foreach (Transform item in placed.transform)
            {
                Collider solid = item.GetComponentInChildren<Collider>();
                if (solid == null || solid.isTrigger) continue;
                Bounds bounds = solid.bounds;
                float a = on.WorldToSurface(bounds.min).x, b = on.WorldToSurface(bounds.max).x;
                taken.Add(new Vector2(Mathf.Min(a, b), Mathf.Max(a, b)));
            }
        float best = start + IntoNextWall, bestScore = float.NegativeInfinity;
        for (int step = 0; step <= 17; step++)
        {
            float x = start + 0.5f + step * 0.1f;
            float clear = float.PositiveInfinity;
            foreach (Vector2 span in taken)
                clear = Mathf.Min(clear, x < span.x ? span.x - x : x > span.y ? x - span.y : 0f);
            // Clear by 0.4 m is enough; then the nearer the start, the better.
            float score = Mathf.Min(clear, 0.4f) - (x - start) * 0.01f;
            if (score > bestScore) { bestScore = score; best = x; }
        }
        return best;
    }

    // The route wall a star is on: nearest to its face, and within its width and height.
    private static int WallOf(DuduSurface[] route, Vector3 at)
    {
        int best = -1;
        float bestScore = float.PositiveInfinity;
        for (int i = 0; i < route.Length; i++)
        {
            DuduSurface wall = route[i];
            if (wall == null) continue;
            Vector2 local = wall.WorldToSurface(at);
            float depth = Mathf.Abs(Vector3.Dot(at - wall.transform.position, wall.Normal.normalized));
            float outside = Mathf.Max(0f, Mathf.Abs(local.x) - wall.Width * 0.5f) +
                Mathf.Max(0f, Mathf.Abs(local.y) - wall.Height * 0.5f);
            float score = depth + outside * 2f;
            if (score < bestScore) { bestScore = score; best = i; }
        }
        return best;
    }
}
#endif
