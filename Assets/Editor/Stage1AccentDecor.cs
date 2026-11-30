#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// A few small things in teal, red and yellow so the beige/brown/blue house has a point of
// colour: a rug, toys, books, a crayon box and two posters. Few and small on purpose, so Dudu
// and the stars still stand out.
//
// All of it keeps clear of Dudu's route: every wall of the house is one, so nothing hangs on
// a wall. The things stand in the middle of rooms or against the partitions (which Dudu's page
// never shows), at least 2.4 m from any route wall, away from the holes, the stairs and the
// pushable crates. Haru's room only (RoomOnlyDecor), no colliders: nothing to trip over.
public static class Stage1AccentDecor
{
    private const string LevelName = "Stage 1 Level";
    private const string GroupName = "Accent Decor";
    private const string Folder = "Assets/Art/Stage1";
    private const string Props = "Assets/VNB - Home Set/Prefabs/";
    private const float FloorTwo = 6.2f;

    private static readonly Color TealColor = new Color(0.16f, 0.58f, 0.56f);
    private static readonly Color RedColor = new Color(0.83f, 0.3f, 0.26f);
    private static readonly Color YellowColor = new Color(0.96f, 0.77f, 0.29f);
    private static readonly Color CreamColor = new Color(0.95f, 0.9f, 0.8f);

    [MenuItem("Tools/Draw And Go/1스테이지 포인트 소품 다시 놓기")]
    private static void RebuildInOpenScene()
    {
        GameObject level = GameObject.Find(LevelName);
        if (level == null)
        {
            Debug.LogWarning("Open Player3DScene first: no Stage 1 Level in the open scene.");
            return;
        }
        Build(level.transform);
        EditorSceneManager.MarkSceneDirty(level.scene);
    }

    public static void Build(Transform level)
    {
        Transform old = level.Find(GroupName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject group = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(group, "Accent decor");
        group.transform.SetParent(level, false);
        group.AddComponent<RoomOnlyDecor>();
        Transform root = group.transform;

        Material teal = Solid("Accent Teal", TealColor);
        Material red = Solid("Accent Red", RedColor);
        Material yellow = Solid("Accent Yellow", YellowColor);
        Material cream = Solid("Accent Cream", CreamColor);

        // 1F, the big east room: a teal rug in its middle with a red toy car on it.
        Rug(root, "1F Rug", new Vector3(26f, 0f, 17.5f), 12f, new Vector2(3.2f, 2.2f), teal, cream);
        Prop(root, "Kid Room/Toy Car 1", "1F Toy Car", new Vector3(25.5f, 0.022f, 17.3f), 35f, 3f, _ => red);

        // A yellow crayon box against partition 2, two crayons beside it.
        Bounds partition2 = PartitionBounds(level, "1F/Partitions/Partition 2");
        float boxZ = partition2.min.z - 0.25f;
        Prop(root, "Decoration/Small Box", "1F Crayon Box", new Vector3(28.2f, 0f, boxZ), 0f, 2.5f, i => i == 0 ? yellow : red);
        Prop(root, "Kid Room/Crayon", "1F Crayon Red", new Vector3(27.45f, 0f, boxZ - 0.15f), 0f, 3.5f, _ => red, lying: 70f);
        Prop(root, "Kid Room/Crayon", "1F Crayon Teal", new Vector3(27.6f, 0f, boxZ - 0.4f), 0f, 3.5f, _ => teal, lying: 100f);

        // A poster on partition 4's east face.
        Bounds partition4 = PartitionBounds(level, "1F/Partitions/Partition 4");
        Poster(root, "1F Poster", new Vector3(partition4.max.x + 0.012f, 1.9f, 2.3f), Vector3.right, yellow, teal, red);

        // Round rugs in the middle of the room Haru starts in and of the big 2F room.
        RoundRug(root, "1F Round Rug", new Vector3(4.4f, 0f, 12f), 1.5f, red, cream);
        RoundRug(root, "2F Round Rug", new Vector3(24.3f, FloorTwo, 13.8f), 1.4f, yellow, cream);

        // An open picture book near where Haru starts.
        Material tealBook = BookMaterial("Accent Book Teal", TealColor);
        Material redBook = BookMaterial("Accent Book Red", RedColor);
        Prop(root, "Decoration/Book (Open)", "1F Open Book", new Vector3(4.6f, 0f, 9.2f), 20f, 2.2f, _ => tealBook);

        // 2F, the big room: a poster on partition 1, a teal toy plane, a stack of books.
        Bounds partition1 = PartitionBounds(level, "2F/Partitions/Partition 1");
        Poster(root, "2F Poster", new Vector3(29f, FloorTwo + 1.9f, partition1.min.z - 0.012f), Vector3.back, teal, yellow, cream);
        Prop(root, "Kid Room/Toy Plane", "2F Toy Plane", new Vector3(24.5f, FloorTwo, 11.6f), -30f, 3f, _ => teal);
        Prop(root, "Decoration/Book (Open)", "2F Open Book", new Vector3(24f, FloorTwo, 16.8f), -15f, 2.2f, _ => redBook);
    }

    // The open book's pages and cover sit at two spots of the set's palette texture (u near 0.05
    // and near 0.36): a little texture with cream pages and a coloured cover paints it.
    private static Material BookMaterial(string name, Color cover)
    {
        string texturePath = $"{Folder}/{name}.asset";
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            texture = new Texture2D(8, 1, TextureFormat.RGBA32, false) { name = name };
            AssetDatabase.CreateAsset(texture, texturePath);
        }
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[8];
        for (int x = 0; x < 8; x++) pixels[x] = (x + 0.5f) / 8f < 0.2f ? CreamColor : cover;
        texture.SetPixels(pixels);
        texture.Apply();
        EditorUtility.SetDirty(texture);

        Material material = Solid(name, Color.white);
        material.SetTexture("_BaseMap", texture);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Bounds PartitionBounds(Transform level, string path)
    {
        Transform partition = level.Find(path);
        Renderer renderer = partition != null ? partition.GetComponentInChildren<Renderer>() : null;
        if (renderer == null) throw new InvalidOperationException($"{LevelName}/{path} is missing.");
        return renderer.bounds;
    }

    // A prefab from the home set, scaled up to the house, standing on the floor at `at`, its
    // parts painted (the set's own materials are not URP's). `lying` lays it on its side.
    private static void Prop(Transform root, string prefabPath, string name, Vector3 at, float yaw, float scale,
        Func<int, Material> paint, float lying = 0f)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prefabPath + ".prefab");
        if (prefab == null)
        {
            Debug.LogWarning($"Accent decor: {prefabPath} not found.");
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

        // Its footprint centred on `at`, its bottom on the floor.
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        item.transform.position += new Vector3(at.x - bounds.center.x, at.y - bounds.min.y, at.z - bounds.center.z);
    }

    // A flat rug with a border and two stripes.
    private static void Rug(Transform root, string name, Vector3 at, float yaw, Vector2 size, Material edge, Material middle)
    {
        Transform rug = new GameObject(name).transform;
        rug.SetParent(root, false);
        rug.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Piece(rug, "Border", new Vector3(0f, 0.008f, 0f), new Vector3(size.x, 0.016f, size.y), edge);
        Piece(rug, "Middle", new Vector3(0f, 0.012f, 0f), new Vector3(size.x - 0.5f, 0.016f, size.y - 0.5f), middle);
        Piece(rug, "Stripe 1", new Vector3(0f, 0.014f, -0.35f), new Vector3(size.x - 0.5f, 0.016f, 0.12f), edge);
        Piece(rug, "Stripe 2", new Vector3(0f, 0.014f, 0.35f), new Vector3(size.x - 0.5f, 0.016f, 0.12f), edge);
    }

    // A round rug: a coloured rim, a cream field, a coloured ring and a cream middle.
    private static void RoundRug(Transform root, string name, Vector3 at, float radius, Material colour, Material field)
    {
        Transform rug = new GameObject(name).transform;
        rug.SetParent(root, false);
        rug.position = at;
        Disc(rug, "Rim", radius, 0.006f, colour);
        Disc(rug, "Field", radius - 0.22f, 0.009f, field);
        Disc(rug, "Ring", radius * 0.45f, 0.012f, colour);
        Disc(rug, "Middle", radius * 0.45f - 0.12f, 0.015f, field);
    }

    // A flat disc whose top is `top` above the floor.
    private static void Disc(Transform parent, string name, float radius, float top, Material material)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.SetParent(parent, false);
        const float Thickness = 0.006f;
        disc.transform.localPosition = new Vector3(0f, top - Thickness * 0.5f, 0f);
        // The cylinder is 1 across and 2 tall.
        disc.transform.localScale = new Vector3(radius * 2f, Thickness * 0.5f, radius * 2f);
        disc.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(disc.GetComponent<Collider>());
    }

    // A child's poster flat on a partition: a sheet, a band across it and a dot.
    private static void Poster(Transform root, string name, Vector3 at, Vector3 outward, Material sheet, Material band, Material dot)
    {
        Transform poster = new GameObject(name).transform;
        poster.SetParent(root, false);
        poster.SetPositionAndRotation(at, Quaternion.LookRotation(outward, Vector3.up));
        Piece(poster, "Sheet", new Vector3(0f, 0f, 0.005f), new Vector3(1f, 1.4f, 0.01f), sheet);
        Piece(poster, "Band", new Vector3(0f, -0.3f, 0.011f), new Vector3(0.78f, 0.26f, 0.004f), band);
        Piece(poster, "Dot", new Vector3(0.18f, 0.28f, 0.011f), new Vector3(0.3f, 0.3f, 0.004f), dot);
    }

    private static void Piece(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localScale = size;
        cube.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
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
        material.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
#endif
