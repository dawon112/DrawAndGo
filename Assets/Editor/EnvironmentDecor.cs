#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// The rooms' dressing, so they look lived in: a child's room in the tutorial, a playroom on the
// stage's ground floor, a drawing-and-making room upstairs.
//  - Crayon doodles (sun, clouds, rainbow, a bear's face, flowers, moon, stars) drawn thin and
//    soft, so they never pass for Haru's lines; no long level strokes that could look like a
//    ledge; stars in blue and lilac, never the yellow of the stars to collect.
//  - Paper drawings taped up, a cork board, toys, cushions, a sketchbook, pencils, and paper
//    mobiles that sway (GentleSway).
// Only on walls Dudu does not walk (partitions, the window wall, the walls by the stairs), on
// the floor and from the ceiling. Haru's room only (RoomOnlyDecor) and no colliders: nothing
// to bump into, nothing in the way of drawing, nothing on Dudu's page. Rebuilt in the open
// scene by Tools > Draw And Go > 환경 장식 다시 놓기 (열린 씬).
public static class EnvironmentDecor
{
    private const string GroupName = "Environment Decor";
    private const string Folder = "Assets/Art/Decor";
    private const string Props = "Assets/VNB - Home Set/Prefabs/";
    private const float FloorTwo = 6.2f;

    // Soft crayon colours for doodles.
    private static readonly Color Blue = new Color(0.42f, 0.55f, 0.78f, 0.8f);
    private static readonly Color Coral = new Color(0.86f, 0.52f, 0.46f, 0.8f);
    private static readonly Color Sunny = new Color(0.92f, 0.72f, 0.32f, 0.85f);
    private static readonly Color Green = new Color(0.46f, 0.66f, 0.5f, 0.8f);
    private static readonly Color Brown = new Color(0.5f, 0.38f, 0.32f, 0.8f);
    private static readonly Color Lilac = new Color(0.64f, 0.54f, 0.78f, 0.8f);

    private enum Shape { Sun, Cloud, Star, Flower, Rainbow, Bear, Moon, Heart, House }

    private struct Stroke
    {
        public Vector2[] points;
        public bool loop;
        public Color color;
    }

    // One face of an upright box (a partition, a wall): its middle, which way is out, which
    // way is right as you face it, and its floor.
    private struct Face
    {
        public Vector3 middle, outward, right;
        public float floor;
        public Vector3 At(float along, float height) => new Vector3(middle.x, floor + height, middle.z) + right * along + outward * 0.012f;
    }

    private static Material crayon, paper, tape, cork, corkFrame, edgeTrim;

    [MenuItem("Tools/Draw And Go/환경 장식 다시 놓기 (열린 씬)")]
    private static void Rebuild()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform root = Fresh(scene);
        if (scene.name == "Player3DScene") BuildStage(root);
        else if (scene.name == "Tutorial") BuildTutorial(root);
        else
        {
            Object.DestroyImmediate(root.gameObject);
            Debug.LogWarning("Environment decor is made for Tutorial and Player3DScene.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static Transform Fresh(Scene scene)
    {
        foreach (GameObject top in scene.GetRootGameObjects())
            if (top.name == GroupName) Undo.DestroyObjectImmediate(top);
        GameObject root = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(root, "Environment decor");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<RoomOnlyDecor>();
        LoadMaterials();
        return root.transform;
    }

    // ---- Stage 1 -----------------------------------------------------------------------------

    private static void BuildStage(Transform root)
    {
        Transform level = GameObject.Find("Stage 1 Level")?.transform;
        if (level == null) throw new InvalidOperationException("No Stage 1 Level in the open scene.");
        Transform first = Child(root, "1F Playroom"), second = Child(root, "2F Art Room");

        // 1F: the playroom. The partition facing the rug room is its landmark: a big bear, the
        // sun and a cloud.
        Face p2North = PartitionFace(level, "1F/Partitions/Partition 2", new Vector3(28.8f, 0f, 14f));
        // The landmark reads from across the room: a bolder line than the small doodles.
        Doodle(first, "Bear", p2North.At(0.1f, 1.55f), p2North, 1.2f, Shape.Bear, new Color(0.46f, 0.33f, 0.27f, 0.95f), 0.065f);
        Doodle(first, "Sun", p2North.At(1.15f, 2.4f), p2North, 0.62f, Shape.Sun, Sunny, 0.055f);
        Doodle(first, "Cloud", p2North.At(-0.95f, 2.5f), p2North, 0.55f, Shape.Cloud, Blue);
        Face p1North = PartitionFace(level, "1F/Partitions/Partition 1", new Vector3(22.9f, 0f, 14f));
        Doodle(first, "Rainbow", p1North.At(-0.35f, 1.7f), p1North, 1.1f, Shape.Rainbow, Coral);
        Doodle(first, "Star A", p1North.At(-1.05f, 2.4f), p1North, 0.28f, Shape.Star, Lilac);
        Doodle(first, "Star B", p1North.At(0.55f, 2.55f), p1North, 0.22f, Shape.Star, Blue);
        Face p1South = PartitionFace(level, "1F/Partitions/Partition 1", new Vector3(22.9f, 0f, 8f));
        Doodle(first, "Cloud", p1South.At(0.1f, 2.2f), p1South, 0.55f, Shape.Cloud, Blue);
        Doodle(first, "Flower", p1South.At(0.9f, 1.2f), p1South, 0.5f, Shape.Flower, Coral);
        Face p2South = PartitionFace(level, "1F/Partitions/Partition 2", new Vector3(28.8f, 0f, 8f));
        Drawing(first, "Taped Drawing", p2South, -0.6f, 1.9f, 0.62f, 0.78f, -4f, Shape.House, Blue);
        Face p3East = PartitionFace(level, "1F/Partitions/Partition 3", new Vector3(23f, 0f, 8.9f));
        Doodle(first, "Flower", p3East.At(-1.0f, 1.1f), p3East, 0.55f, Shape.Flower, Green);
        Doodle(first, "Sun", p3East.At(-0.1f, 2.3f), p3East, 0.48f, Shape.Sun, Sunny);
        Face p3West = PartitionFace(level, "1F/Partitions/Partition 3", new Vector3(16f, 0f, 8.9f));
        Doodle(first, "Heart", p3West.At(0f, 1.8f), p3West, 0.42f, Shape.Heart, Coral);
        Face p4West = PartitionFace(level, "1F/Partitions/Partition 4", new Vector3(16f, 0f, 2.1f));
        Doodle(first, "Moon", p4West.At(0.4f, 2.2f), p4West, 0.6f, Shape.Moon, Lilac);
        Doodle(first, "Star", p4West.At(-0.5f, 2.55f), p4West, 0.26f, Shape.Star, Blue);
        Doodle(first, "Star", p4West.At(-0.2f, 1.75f), p4West, 0.2f, Shape.Star, Lilac);
        // The plain walls by the stairs.
        Face stairWall = WallFace(level, "1F/Walls/1F Stair Wall 1", new Vector3(4f, 0f, 8f));
        Doodle(first, "Cloud", stairWall.At(-1.6f, 3.3f), stairWall, 0.7f, Shape.Cloud, Blue);
        Doodle(first, "Star", stairWall.At(0.6f, 3.7f), stairWall, 0.3f, Shape.Star, Lilac);

        // Toys: block stacks, cushions by the rug, a paper mobile over it.
        Blocks(first, "Toy Blocks", new Vector3(23.6f, 0f, 12.6f), 20f);
        Blocks(first, "Toy Blocks", new Vector3(17.9f, 0f, 2.7f), -35f);
        Prop(first, "Gaming Room/Puff", "Cushion", new Vector3(23.9f, 0f, 19.1f), 30f, 1.3f, _ => Solid("Decor Cushion Lilac", new Color(0.72f, 0.64f, 0.82f)));
        Prop(first, "Gaming Room/Puff", "Cushion", new Vector3(28.2f, 0f, 16.2f), -50f, 1.2f, _ => Solid("Decor Cushion Sage", new Color(0.64f, 0.76f, 0.62f)));
        Prop(first, "Kid Room/Toy House", "Toy House", new Vector3(5.6f, 0f, 13.4f), 25f, 3f, _ => Solid("Decor Toy Coral", new Color(0.86f, 0.56f, 0.48f)));
        Mobile(first, "Mobile", new Vector3(26f, 5.88f, 17.5f), new[] { Shape.Star, Shape.Cloud, Shape.Moon, Shape.Star },
            new[] { Blue, Lilac, Sunny, Coral });
        Mobile(first, "Mobile", new Vector3(4.2f, 5.88f, 12f), new[] { Shape.Cloud, Shape.Star, Shape.Heart },
            new[] { Blue, Lilac, Coral });

        // 2F: the drawing room. A cork board, drawings taped up, a sketchbook and pencils.
        Face p1NorthUp = PartitionFace(level, "2F/Partitions/Partition 1", new Vector3(30.2f, FloorTwo, 18f));
        CorkBoard(second, "Cork Board", p1NorthUp, -0.4f, 1.7f, 1.9f, 1.25f);
        Drawing(second, "Taped Drawing", p1NorthUp, 1.65f, 1.95f, 0.6f, 0.75f, 5f, Shape.Flower, Green);
        Face p2EastUp = PartitionFace(level, "2F/Partitions/Partition 2", new Vector3(30f, FloorTwo, 3.2f));
        Drawing(second, "Taped Drawing", p2EastUp, -1.4f, 1.85f, 0.7f, 0.85f, -3f, Shape.Sun, Sunny);
        Drawing(second, "Taped Drawing", p2EastUp, 0.1f, 2.05f, 0.62f, 0.8f, 4f, Shape.Bear, Brown);
        Drawing(second, "Taped Drawing", p2EastUp, 1.5f, 1.75f, 0.75f, 0.6f, -2f, Shape.Rainbow, Coral);
        Face p2WestUp = PartitionFace(level, "2F/Partitions/Partition 2", new Vector3(22f, FloorTwo, 3.2f));
        Drawing(second, "Taped Drawing", p2WestUp, -0.9f, 1.9f, 0.66f, 0.82f, 3f, Shape.House, Blue);
        Drawing(second, "Taped Drawing", p2WestUp, 0.8f, 2.0f, 0.6f, 0.6f, -5f, Shape.Heart, Coral);
        Face stairUp = WallFace(level, "2F/Walls/2F Stair Wall 1", new Vector3(20f, FloorTwo, -2f));
        Drawing(second, "Taped Drawing", stairUp, 0f, 2f, 0.62f, 0.8f, 3f, Shape.Moon, Lilac);
        Prop(second, "Decoration/Book (Open)", "Sketchbook", new Vector3(25.2f, FloorTwo, 3.4f), 70f, 2.4f, _ => Solid("Decor Sketchbook", new Color(0.95f, 0.93f, 0.86f)));
        Pencils(second, new Vector3(24.7f, FloorTwo, 4.6f));
        PaperScraps(second, new Vector3(25.4f, FloorTwo, 2.6f), 5, 1.2f);
        PaperScraps(second, new Vector3(31.2f, FloorTwo, 13.2f), 4, 1f);
        Mobile(second, "Mobile", new Vector3(24.3f, FloorTwo + 5.98f, 13.8f), new[] { Shape.Star, Shape.Heart, Shape.Star, Shape.Cloud },
            new[] { Lilac, Coral, Blue, Blue });

        // Where the upper floor stops over a hole: a dark edge under its red rim, so the drop reads.
        Transform edges = level.Find("2F/Hole Edges");
        if (edges != null) HoleTrims(Child(second, "Hole Trims"), edges);
    }

    // ---- Tutorial ----------------------------------------------------------------------------

    private static void BuildTutorial(Transform root)
    {
        // The window wall (Dudu never walks it). Windows at z 8.3, 0.8 and -6.6, 1.6-3.8 m up.
        Transform windows = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Wall3 (Windows)") windows = t;
        if (windows == null) throw new InvalidOperationException("No window wall in the open scene.");
        Face wall = WallFace(windows, new Vector3(-6f, 0f, 1f));
        Transform room = Child(root, "Child's Room");
        // Between the windows: drawings taped up; above them: sun, clouds, stars.
        Drawing(room, "Taped Drawing", FaceAlong(wall, 4.6f), 0f, 2.6f, 0.7f, 0.9f, -4f, Shape.House, Blue);
        Drawing(room, "Taped Drawing", FaceAlong(wall, -2.9f), -0.4f, 2.4f, 0.62f, 0.78f, 3f, Shape.Bear, Brown);
        Drawing(room, "Taped Drawing", FaceAlong(wall, -2.9f), 0.5f, 3.2f, 0.5f, 0.5f, -6f, Shape.Heart, Coral);
        Doodle(room, "Sun", FaceAlong(wall, 8.3f).At(0.9f, 4.6f), wall, 0.75f, Shape.Sun, Sunny);
        Doodle(room, "Cloud", FaceAlong(wall, 0.8f).At(-0.3f, 4.55f), wall, 0.7f, Shape.Cloud, Blue);
        Doodle(room, "Cloud", FaceAlong(wall, -6.6f).At(0.5f, 4.6f), wall, 0.55f, Shape.Cloud, Blue);
        Doodle(room, "Star", FaceAlong(wall, 4.6f).At(-0.8f, 4.4f), wall, 0.26f, Shape.Star, Lilac);
        Doodle(room, "Star", FaceAlong(wall, -2.9f).At(0.9f, 4.7f), wall, 0.22f, Shape.Star, Blue);
        // Kept off the ends of the wall, where it meets Dudu's walls (his start is by the far one).
        Doodle(room, "Flower", FaceAlong(wall, -4.3f).At(0f, 1.1f), wall, 0.5f, Shape.Flower, Green);

        // On the floor along it: a toy box, a crayon box and crayons, a sketchbook.
        Vector3 Floor(float z, float off) => new Vector3(wall.middle.x, 0f, z) + wall.outward * off;
        Prop(room, "Other/Box", "Toy Box", Floor(4.6f, 0.55f), 0f, 1.25f, _ => Solid("Decor Toy Box", new Color(0.62f, 0.74f, 0.86f)));
        Prop(room, "Kid Room/Toy Car 2", "Toy Car", Floor(3.3f, 0.9f), 40f, 3f, _ => Solid("Decor Toy Coral", new Color(0.86f, 0.56f, 0.48f)));
        Prop(room, "Decoration/Small Box", "Crayon Box", Floor(-2.6f, 0.45f), 15f, 2.4f, i => i == 0 ? Solid("Decor Crayon Box", new Color(0.95f, 0.8f, 0.4f)) : Solid("Decor Toy Coral", new Color(0.86f, 0.56f, 0.48f)));
        Prop(room, "Kid Room/Crayon", "Crayon", Floor(-3.2f, 0.85f), 0f, 3.4f, _ => Solid("Decor Crayon Blue", new Color(0.4f, 0.55f, 0.82f)), lying: 80f);
        Prop(room, "Kid Room/Crayon", "Crayon", Floor(-2.0f, 1.0f), 0f, 3.4f, _ => Solid("Decor Crayon Green", new Color(0.46f, 0.7f, 0.5f)), lying: 115f);
        Prop(room, "Decoration/Book (Open)", "Sketchbook", Floor(-4.6f, 1.0f), 100f, 2.4f, _ => Solid("Decor Sketchbook", new Color(0.95f, 0.93f, 0.86f)));
        Mobile(room, "Mobile", new Vector3(-7.2f, 5.9f, 4.6f), new[] { Shape.Cloud, Shape.Star, Shape.Moon },
            new[] { Blue, Lilac, Sunny });
    }

    // The window wall's face, moved along it to a given z (it runs along z).
    private static Face FaceAlong(Face wall, float z)
    {
        Face moved = wall;
        moved.middle = new Vector3(wall.middle.x, wall.middle.y, z);
        return moved;
    }

    // ---- Faces -------------------------------------------------------------------------------

    private static Face PartitionFace(Transform level, string path, Vector3 roomSide)
    {
        Transform partition = level.Find(path);
        if (partition == null) throw new InvalidOperationException($"{path} is missing.");
        return WallFace(partition, roomSide);
    }

    private static Face WallFace(Transform level, string path, Vector3 roomSide)
    {
        Transform wall = level.Find(path);
        if (wall == null) throw new InvalidOperationException($"{path} is missing.");
        return WallFace(wall, roomSide);
    }

    // The face of an upright, axis-aligned slab that looks towards roomSide.
    private static Face WallFace(Transform wall, Vector3 roomSide)
    {
        Renderer art = wall.GetComponentInChildren<Renderer>();
        Bounds bounds = art.bounds;
        foreach (Renderer part in wall.GetComponentsInChildren<Renderer>()) if (part.transform == wall) bounds = part.bounds;
        bool thinX = bounds.size.x < bounds.size.z;
        Vector3 outward = thinX
            ? (roomSide.x > bounds.center.x ? Vector3.right : Vector3.left)
            : (roomSide.z > bounds.center.z ? Vector3.forward : Vector3.back);
        float half = thinX ? bounds.extents.x : bounds.extents.z;
        return new Face
        {
            middle = bounds.center + outward * half,
            outward = outward,
            right = Vector3.Cross(Vector3.up, -outward),
            floor = bounds.min.y
        };
    }

    // ---- Doodles -----------------------------------------------------------------------------

    private static void Doodle(Transform parent, string name, Vector3 at, Face face, float size, Shape shape, Color color, float width = 0.04f)
    {
        GameObject holder = new GameObject(name + " Doodle");
        holder.transform.SetParent(parent, false);
        holder.transform.SetPositionAndRotation(at + face.outward * 0.004f, Quaternion.LookRotation(-face.outward, Vector3.up));
        DrawShape(holder.transform, shape, size, color, width);
    }

    private static void DrawShape(Transform holder, Shape shape, float size, Color color, float width)
    {
        // A steady seed from where it is, so a rebuild draws the same wobble.
        Vector3 at = holder.position;
        int seed = Mathf.RoundToInt(at.x * 37f + at.y * 53f + at.z * 71f) & 0x7fff;
        foreach (Stroke stroke in Strokes(shape, color))
        {
            LineRenderer line = new GameObject("Line").AddComponent<LineRenderer>();
            line.transform.SetParent(holder, false);
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Tile;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.loop = stroke.loop;
            line.sharedMaterial = crayon;
            line.widthMultiplier = 1f;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = stroke.color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            Vector3[] points = new Vector3[stroke.points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                // A hand-drawn wobble.
                Vector2 p = stroke.points[i] * size;
                float n = Mathf.PerlinNoise(seed * 0.013f + i * 0.21f, p.y * 1.7f) - 0.5f;
                points[i] = new Vector3(p.x + n * 0.025f, p.y + n * 0.02f, 0f);
            }
            line.positionCount = points.Length;
            line.SetPositions(points);
        }
    }

    // Shapes about one unit across, centred on (0, 0).
    private static List<Stroke> Strokes(Shape shape, Color color)
    {
        var strokes = new List<Stroke>();
        void Add(Vector2[] points, bool loop, Color? tint = null) =>
            strokes.Add(new Stroke { points = points, loop = loop, color = tint ?? color });

        switch (shape)
        {
            case Shape.Sun:
                Add(Circle(Vector2.zero, 0.27f), true);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * Mathf.PI * 2f / 9f + 0.2f;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Add(new[] { d * 0.36f, d * 0.5f }, false);
                }
                break;
            case Shape.Cloud:
                Add(Arcs(new[] { new Vector3(-0.3f, -0.02f, 0.18f), new Vector3(-0.05f, 0.1f, 0.24f), new Vector3(0.25f, 0.02f, 0.2f) },
                    new Vector2(-0.46f, -0.12f), new Vector2(0.43f, -0.12f)), true);
                break;
            case Shape.Star:
                Vector2[] star = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                    float r = i % 2 == 0 ? 0.5f : 0.21f;
                    star[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
                Add(star, true);
                break;
            case Shape.Flower:
                Add(Circle(new Vector2(0f, 0.2f), 0.07f), true, new Color(0.92f, 0.72f, 0.32f, color.a));
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Add(Circle(new Vector2(0f, 0.2f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.15f, 0.08f), true);
                }
                Add(new[] { new Vector2(0f, 0.1f), new Vector2(0.02f, -0.1f), new Vector2(-0.01f, -0.3f), new Vector2(0.01f, -0.48f) }, false, Green);
                Add(new[] { new Vector2(0f, -0.25f), new Vector2(0.12f, -0.18f), new Vector2(0.2f, -0.2f) }, false, Green);
                break;
            case Shape.Rainbow:
                Color[] bands = { Coral, Sunny, Green, Blue };
                for (int i = 0; i < bands.Length; i++)
                    Add(Arc(new Vector2(0f, -0.25f), 0.5f - i * 0.08f, 10f, 170f), false, bands[i]);
                break;
            case Shape.Bear:
                Add(Circle(new Vector2(-0.24f, 0.25f), 0.1f), true);
                Add(Circle(new Vector2(0.24f, 0.25f), 0.1f), true);
                Add(Circle(Vector2.zero, 0.3f), true);
                Add(Circle(new Vector2(-0.1f, 0.06f), 0.025f), true);
                Add(Circle(new Vector2(0.1f, 0.06f), 0.025f), true);
                Add(Circle(new Vector2(0f, -0.07f), 0.08f), true);
                Add(Arc(new Vector2(0f, -0.06f), 0.05f, 200f, 340f), false);
                break;
            case Shape.Moon:
                var moon = new List<Vector2>(Arc(Vector2.zero, 0.36f, 60f, 300f));
                var inner = Arc(new Vector2(0.14f, 0f), 0.28f, 295f, 65f, true);
                moon.AddRange(inner);
                Add(moon.ToArray(), true);
                break;
            case Shape.Heart:
                var heart = new List<Vector2>();
                for (int i = 0; i <= 24; i++)
                {
                    float t = i / 24f * Mathf.PI * 2f;
                    heart.Add(new Vector2(16f * Mathf.Pow(Mathf.Sin(t), 3f),
                        13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) / 34f);
                }
                Add(heart.ToArray(), true);
                break;
            case Shape.House:
                Add(new[] { new Vector2(-0.28f, -0.32f), new Vector2(-0.28f, 0.05f), new Vector2(0f, 0.32f), new Vector2(0.28f, 0.05f), new Vector2(0.28f, -0.32f) }, true);
                Add(new[] { new Vector2(-0.07f, -0.32f), new Vector2(-0.07f, -0.1f), new Vector2(0.07f, -0.1f), new Vector2(0.07f, -0.32f) }, false, Brown);
                Add(Circle(new Vector2(0.15f, -0.02f), 0.05f), true, Sunny);
                break;
        }
        return strokes;
    }

    private static Vector2[] Circle(Vector2 centre, float radius, int points = 22)
    {
        Vector2[] circle = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            circle[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }
        return circle;
    }

    private static Vector2[] Arc(Vector2 centre, float radius, float fromDegrees, float toDegrees, bool backwards = false)
    {
        float span = Mathf.Repeat(toDegrees - fromDegrees, 360f);
        if (backwards) span = -(360f - span);
        int points = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(span) / 12f));
        Vector2[] arc = new Vector2[points + 1];
        for (int i = 0; i <= points; i++)
        {
            float a = (fromDegrees + span * i / points) * Mathf.Deg2Rad;
            arc[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }
        return arc;
    }

    // A cloud: bumps (x, y, radius) along its top between two bottom corners, closed by a soft belly.
    private static Vector2[] Arcs(Vector3[] bumps, Vector2 left, Vector2 right)
    {
        var points = new List<Vector2> { left };
        foreach (Vector3 bump in bumps) points.AddRange(Arc(new Vector2(bump.x, bump.y), bump.z, 170f, 10f, true));
        points.Add(right);
        points.AddRange(Arc(new Vector2((left.x + right.x) * 0.5f, left.y + 0.25f), (right.x - left.x) * 0.55f, 300f, 240f, true));
        return points.ToArray();
    }

    // ---- Paper, tape, cork ---------------------------------------------------------------------

    // A child's drawing taped up a little crooked.
    private static void Drawing(Transform parent, string name, Face face, float along, float height, float width, float tall, float tilt, Shape shape, Color color)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.SetPositionAndRotation(face.At(along, height), Quaternion.LookRotation(-face.outward, Vector3.up) * Quaternion.Euler(0f, 0f, tilt));
        // A pale coloured sheet with a faint shadow under it, so it stands off a white wall too.
        Material[] sheets =
        {
            paper, Solid("Decor Paper Yellow", new Color(0.99f, 0.93f, 0.74f)),
            Solid("Decor Paper Blue", new Color(0.84f, 0.91f, 0.98f)), Solid("Decor Paper Pink", new Color(0.98f, 0.87f, 0.85f))
        };
        Material sheet = sheets[Mathf.Abs((int)shape * 7 + Mathf.RoundToInt(along * 10f)) % sheets.Length];
        Piece(holder.transform, "Shadow", new Vector3(0.025f, -0.03f, 0.001f), new Vector3(width + 0.02f, tall + 0.02f, 0.002f),
            Solid("Decor Paper Shadow", new Color(0.62f, 0.57f, 0.52f)));
        Piece(holder.transform, "Paper", new Vector3(0f, 0f, -0.002f), new Vector3(width, tall, 0.004f), sheet);
        Piece(holder.transform, "Tape L", new Vector3(-width * 0.36f, tall * 0.5f - 0.02f, -0.006f), new Vector3(0.16f, 0.05f, 0.002f), tape, 25f);
        Piece(holder.transform, "Tape R", new Vector3(width * 0.36f, tall * 0.5f - 0.02f, -0.006f), new Vector3(0.16f, 0.05f, 0.002f), tape, -25f);
        GameObject art = new GameObject("Drawing");
        art.transform.SetParent(holder.transform, false);
        art.transform.localPosition = new Vector3(0f, -0.02f, -0.008f);
        DrawShape(art.transform, shape, Mathf.Min(width, tall) * 0.78f, color, 0.026f);
    }

    private static void CorkBoard(Transform parent, string name, Face face, float along, float height, float width, float tall)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.SetPositionAndRotation(face.At(along, height), Quaternion.LookRotation(-face.outward, Vector3.up));
        Piece(holder.transform, "Frame", new Vector3(0f, 0f, -0.01f), new Vector3(width + 0.1f, tall + 0.1f, 0.02f), corkFrame);
        Piece(holder.transform, "Cork", new Vector3(0f, 0f, -0.022f), new Vector3(width, tall, 0.008f), cork);
        Color[] notes = { new Color(0.97f, 0.95f, 0.88f), new Color(0.98f, 0.9f, 0.62f), new Color(0.72f, 0.84f, 0.95f), new Color(0.95f, 0.78f, 0.74f) };
        Vector3[] spots = { new Vector3(-0.6f, 0.22f, 4f), new Vector3(0.05f, 0.28f, -5f), new Vector3(0.6f, 0.15f, 3f), new Vector3(-0.2f, -0.3f, -3f) };
        for (int i = 0; i < spots.Length; i++)
        {
            Material note = Solid("Decor Note " + i, notes[i]);
            Transform sheet = Piece(holder.transform, "Note " + i, new Vector3(spots[i].x, spots[i].y, -0.03f), new Vector3(0.42f, 0.46f, 0.003f), note, spots[i].z);
            Piece(holder.transform, "Pin " + i, new Vector3(spots[i].x, spots[i].y + 0.18f, -0.036f), new Vector3(0.045f, 0.045f, 0.01f),
                Solid(i % 2 == 0 ? "Decor Pin Red" : "Decor Pin Blue", i % 2 == 0 ? new Color(0.85f, 0.35f, 0.3f) : new Color(0.35f, 0.5f, 0.8f)));
            GameObject scribble = new GameObject("Scribble");
            scribble.transform.SetParent(sheet, false);
            scribble.transform.localPosition = new Vector3(0f, -0.05f, -1f);
            scribble.transform.localScale = new Vector3(1f / 0.42f, 1f / 0.46f, 1f);
            DrawShape(scribble.transform, i % 2 == 0 ? Shape.Star : Shape.Flower, 0.28f, i % 2 == 0 ? Lilac : Green, 0.018f);
        }
    }

    // ---- Things on the floor and from the ceiling ---------------------------------------------

    private static void Blocks(Transform parent, string name, Vector3 at, float yaw)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Material teal = Solid("Decor Block Teal", new Color(0.4f, 0.66f, 0.66f));
        Material coral = Solid("Decor Block Coral", new Color(0.88f, 0.56f, 0.48f));
        Material sunny = Solid("Decor Block Yellow", new Color(0.94f, 0.8f, 0.46f));
        const float S = 0.46f;
        Piece(holder.transform, "Block", new Vector3(-0.26f, S * 0.5f, 0f), Vector3.one * S, teal, 0f, 8f);
        Piece(holder.transform, "Block", new Vector3(0.26f, S * 0.5f, 0.04f), Vector3.one * S, coral, 0f, -6f);
        Piece(holder.transform, "Block", new Vector3(0.02f, S * 1.5f, 0.02f), Vector3.one * S, sunny, 0f, 18f);
    }

    private static void Pencils(Transform parent, Vector3 at)
    {
        Color[] colors = { new Color(0.42f, 0.55f, 0.82f), new Color(0.86f, 0.5f, 0.44f), new Color(0.5f, 0.7f, 0.5f) };
        for (int i = 0; i < colors.Length; i++)
            Prop(parent, "Kid Room/Pen", "Pencil", at + new Vector3(i * 0.16f, 0f, i * 0.07f), 20f + i * 25f, 4f,
                _ => Solid("Decor Pencil " + i, colors[i]), lying: 90f);
    }

    private static void PaperScraps(Transform parent, Vector3 at, int count, float spread)
    {
        UnityEngine.Random.State saved = UnityEngine.Random.state;
        UnityEngine.Random.InitState(Mathf.RoundToInt(at.x * 31f + at.z * 17f));
        for (int i = 0; i < count; i++)
        {
            Vector3 p = at + new Vector3(UnityEngine.Random.Range(-spread, spread), 0.004f + i * 0.001f, UnityEngine.Random.Range(-spread, spread) * 0.6f);
            Transform scrap = Piece(parent, "Paper Scrap", p, new Vector3(UnityEngine.Random.Range(0.16f, 0.3f), 0.003f, UnityEngine.Random.Range(0.12f, 0.24f)),
                i % 3 == 0 ? Solid("Decor Note 2", new Color(0.72f, 0.84f, 0.95f)) : paper);
            scrap.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        }
        UnityEngine.Random.state = saved;
    }

    // Paper shapes on threads from a little cross bar, turning slowly.
    private static void Mobile(Transform parent, string name, Vector3 ceiling, Shape[] shapes, Color[] colors)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        holder.transform.position = ceiling;
        Material wood = Solid("Decor Mobile Wood", new Color(0.62f, 0.46f, 0.32f));
        Material thread = Solid("Decor Thread", new Color(0.86f, 0.84f, 0.8f));
        Piece(holder.transform, "Thread", new Vector3(0f, -0.25f, 0f), new Vector3(0.008f, 0.5f, 0.008f), thread);
        GameObject swing = new GameObject("Swing");
        swing.transform.SetParent(holder.transform, false);
        swing.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        swing.AddComponent<GentleSway>();
        Piece(swing.transform, "Bar", Vector3.zero, new Vector3(1.1f, 0.025f, 0.025f), wood);
        Piece(swing.transform, "Bar", Vector3.zero, new Vector3(0.025f, 0.025f, 1.1f), wood);
        Vector3[] ends = { new Vector3(0.52f, 0f, 0f), new Vector3(-0.52f, 0f, 0f), new Vector3(0f, 0f, 0.52f), new Vector3(0f, 0f, -0.52f) };
        for (int i = 0; i < shapes.Length && i < ends.Length; i++)
        {
            float drop = 0.35f + 0.18f * (i % 3);
            Piece(swing.transform, "Thread", ends[i] + Vector3.down * drop * 0.5f, new Vector3(0.006f, drop, 0.006f), thread);
            GameObject charm = new GameObject("Paper " + shapes[i]);
            charm.transform.SetParent(swing.transform, false);
            charm.transform.localPosition = ends[i] + Vector3.down * (drop + 0.16f);
            charm.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
            charm.AddComponent<GentleSway>();
            DrawShape(charm.transform, shapes[i], 0.34f, colors[i % colors.Length], 0.035f);
        }
    }

    // Dark strips just under the red rims of the holes in the upper floor, on the cut edge of
    // the floor, so the step down reads from above and below.
    private static void HoleTrims(Transform parent, Transform edges)
    {
        var holes = new Dictionary<string, List<Renderer>>();
        foreach (Renderer rim in edges.GetComponentsInChildren<Renderer>())
        {
            string key = rim.name.Split(' ')[0] + " " + rim.name.Split(' ')[1];
            if (!holes.TryGetValue(key, out List<Renderer> list)) holes[key] = list = new List<Renderer>();
            list.Add(rim);
        }
        foreach (KeyValuePair<string, List<Renderer>> hole in holes)
        {
            Bounds all = hole.Value[0].bounds;
            foreach (Renderer rim in hole.Value) all.Encapsulate(rim.bounds);
            foreach (Renderer rim in hole.Value)
            {
                Bounds b = rim.bounds;
                bool alongX = b.size.x > b.size.z;
                // Towards the hole's middle, at the inner edge of the rim.
                Vector3 inward = alongX ? new Vector3(0f, 0f, Mathf.Sign(all.center.z - b.center.z)) : new Vector3(Mathf.Sign(all.center.x - b.center.x), 0f, 0f);
                Vector3 at = new Vector3(b.center.x, FloorTwo - 0.11f, b.center.z) + inward * ((alongX ? b.extents.z : b.extents.x) + 0.012f);
                Vector3 size = alongX ? new Vector3(b.size.x, 0.22f, 0.02f) : new Vector3(0.02f, 0.22f, b.size.z);
                Piece(parent, hole.Key + " Trim", at, size, edgeTrim);
            }
        }
    }

    private static Transform Piece(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, float roll = 0f, float yaw = 0f)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localRotation = Quaternion.Euler(0f, yaw, roll);
        cube.transform.localScale = size;
        cube.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        return cube.transform;
    }

    // A prefab from the home set, scaled to the house, standing on the floor at `at`, painted (the
    // set's own materials are not URP's), without colliders.
    private static void Prop(Transform root, string prefabPath, string name, Vector3 at, float yaw, float scale,
        Func<int, Material> paint, float lying = 0f)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prefabPath + ".prefab");
        if (prefab == null)
        {
            Debug.LogWarning($"Environment decor: {prefabPath} not found.");
            return;
        }
        GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        PrefabUtility.UnpackPrefabInstance(item, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        item.name = name;
        item.transform.localScale = Vector3.one * scale;
        item.transform.rotation = Quaternion.Euler(0f, yaw, lying);
        Renderer[] renderers = item.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] materials = renderers[i].sharedMaterials;
            for (int m = 0; m < materials.Length; m++) materials[m] = paint(i);
            renderers[i].sharedMaterials = materials;
        }
        foreach (Collider collider in item.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (MonoBehaviour behaviour in item.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(behaviour);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        item.transform.position += new Vector3(at.x - bounds.center.x, at.y - bounds.min.y, at.z - bounds.center.z);
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing;
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    // ---- Materials ---------------------------------------------------------------------------

    private static void LoadMaterials()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art", "Decor");
        string crayonPath = Folder + "/Decor Crayon.mat";
        crayon = AssetDatabase.LoadAssetAtPath<Material>(crayonPath);
        if (crayon == null)
        {
            Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CrayonLine.mat");
            crayon = new Material(template) { name = "Decor Crayon" };
            AssetDatabase.CreateAsset(crayon, crayonPath);
        }
        // White, so each doodle's own colour shows; a touch softer than Haru's lines.
        crayon.SetColor("_BaseColor", Color.white);
        if (crayon.HasProperty("_MinOpacity")) crayon.SetFloat("_MinOpacity", 0.55f);
        EditorUtility.SetDirty(crayon);
        paper = Solid("Decor Paper", new Color(0.97f, 0.95f, 0.89f));
        tape = Solid("Decor Tape", new Color(0.95f, 0.9f, 0.72f));
        cork = Solid("Decor Cork", new Color(0.76f, 0.6f, 0.42f));
        corkFrame = Solid("Decor Cork Frame", new Color(0.56f, 0.4f, 0.27f));
        edgeTrim = Solid("Decor Floor Edge", new Color(0.36f, 0.25f, 0.19f));
    }

    private static Material Solid(string name, Color color)
    {
        string path = $"{Folder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
#endif
