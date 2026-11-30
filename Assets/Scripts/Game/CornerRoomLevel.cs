using UnityEngine;

// Owns the stage's coins, door and finish state.
public sealed class CornerRoomLevel : MonoBehaviour
{
    private const float CoinVisualScale = 0.07f;
    private static readonly Vector3 CoinPickupWorldSize = new Vector3(0.7f, 0.9f, 0.3f);

    public DuduSurface[] surfaces;
    public GameObject[] coins;
    [Tooltip("Coins needed to open the door. 0 means every coin in the list.")]
    [Min(0)] public int requiredCoins;
    public GameObject door;
    public DuduSurfaceMovement player;
    public Player3DMovement player3D;
    public ThreeDimensionalGoal goal3D;
    public TextMesh goalLabel;
    [Tooltip("Optional: the opening camera tour, its waypoints as children in order (IntroWaypoint for stops).")]
    public Transform introPath;
    public bool IsOpen { get; private set; }
    public bool IsDoorVisuallyOpen { get; private set; }
    public bool IsClear { get; private set; }
    public int CollectedCount { get; private set; }
    public int RequiredCoins => requiredCoins > 0 && coins != null
        ? Mathf.Min(requiredCoins, coins.Length) : coins != null ? coins.Length : 0;

    private void Awake()
    {
        ApplyRequestedLayout();
        EnsureDoorBottomFiller();
        EnsureWoodDoorVisual();
        foreach (TextMesh text in GetComponentsInChildren<TextMesh>(true)) GameFont.Apply(text);
        RemoveGuideLabels();
    }

    private void EnsureDoorBottomFiller()
    {
        if (door == null || surfaces == null || surfaces.Length < 5 || surfaces[4] == null)
            return;
        // Only the old five-wall room keeps its door on wall 5; newer stages place their own.
        if (transform.Find("3D Doorway Wall - Permanent Opening") == null)
            return;

        DuduSurface surface = surfaces[4];
        door.transform.SetPositionAndRotation(
            surface.SurfaceToWorld(new Vector2(7.5f, -0.3f)),
            surface.transform.rotation);
        door.transform.localScale = new Vector3(1.8f, 4f, 0.5f);

        Transform filler = transform.Find(
            "3D Doorway Wall - Permanent Opening/Doorway Wall Bottom Filler");
        if (filler == null)
            filler = transform.Find("Doorway Wall Bottom Filler");
        if (filler == null)
        {
            filler = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            filler.name = "Doorway Wall Bottom Filler";
            filler.SetParent(transform);
        }

        filler.gameObject.layer = surface.gameObject.layer;
        filler.SetPositionAndRotation(
            surface.SurfaceToWorld(new Vector2(7.5f, -2.65f)),
            surface.transform.rotation);
        filler.localScale = new Vector3(1.8f, 0.7f, 0.12f);

        Renderer fillerRenderer = filler.GetComponent<Renderer>();
        Renderer surfaceRenderer = surface.GetComponent<Renderer>();
        if (fillerRenderer != null && surfaceRenderer != null)
            fillerRenderer.sharedMaterial = surfaceRenderer.sharedMaterial;
        Collider fillerCollider = filler.GetComponent<Collider>();
        if (fillerCollider != null)
            fillerCollider.enabled = false;
    }

    private void EnsureWoodDoorVisual()
    {
        if (door == null || door.transform.Find("Free Wood Door - Door 1 Brown") != null)
            return;
        GameObject prefab = Resources.Load<GameObject>("FreeWoodDoor");
        Renderer targetRenderer = door.GetComponent<Renderer>();
        if (prefab == null || targetRenderer == null)
            return;

        Bounds targetBounds = targetRenderer.bounds;
        GameObject visual = Instantiate(prefab, door.transform);
        visual.name = "Free Wood Door - Door 1 Brown";
        visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        Vector3 parentScale = door.transform.lossyScale;
        visual.transform.localScale = new Vector3(
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
            1f / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));

        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds visualBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) visualBounds.Encapsulate(renderers[i].bounds);
            Vector3 fit = new Vector3(
                targetBounds.size.x / Mathf.Max(0.001f, visualBounds.size.x),
                targetBounds.size.y / Mathf.Max(0.001f, visualBounds.size.y),
                targetBounds.size.z / Mathf.Max(0.001f, visualBounds.size.z));
            visual.transform.localScale = Vector3.Scale(visual.transform.localScale, fit);
            visualBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) visualBounds.Encapsulate(renderers[i].bounds);
            visual.transform.position += targetBounds.center - visualBounds.center;
        }
        foreach (Collider visualCollider in visual.GetComponentsInChildren<Collider>(true))
            visualCollider.enabled = false;
        foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        UpgradeWoodMaterials(renderers);
        targetRenderer.enabled = false;
    }

    private static void UpgradeWoodMaterials(Renderer[] renderers)
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) return;
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.materials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || source.shader == litShader) continue;
                Material wood = new Material(litShader) { name = source.name + " URP Wood" };
                if (source.HasProperty("_MainTex")) wood.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
                if (source.HasProperty("_Color"))
                {
                    Color tint = source.GetColor("_Color");
                    tint.a = 1f;
                    wood.SetColor("_BaseColor", tint);
                }
                if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null)
                {
                    wood.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                    wood.EnableKeyword("_NORMALMAP");
                }
                if (source.HasProperty("_OcclusionMap"))
                    wood.SetTexture("_OcclusionMap", source.GetTexture("_OcclusionMap"));
                if (source.HasProperty("_Glossiness"))
                    wood.SetFloat("_Smoothness", source.GetFloat("_Glossiness") * 0.55f);
                materials[i] = wood;
            }
            renderer.materials = materials;
        }
    }

    private void RemoveGuideLabels()
    {
        foreach (TextMesh label in GetComponentsInChildren<TextMesh>(true))
        {
            string text = label.text.TrimStart();
            if (text.StartsWith("START") || text.StartsWith("SECTION"))
            {
                label.gameObject.SetActive(false);
                Destroy(label.gameObject);
            }
        }
    }

    private void Start()
    {
        // Paper and doorway wall pieces stay solid for Haru, while Dudu moves on their plane.
        Collider playerCollider = player.GetComponent<Collider>();
        foreach (DrawingSurface drawingSurface in FindObjectsByType<DrawingSurface>())
        {
            Collider paperCollider = drawingSurface.GetComponent<Collider>();
            if (paperCollider != null)
                Physics.IgnoreCollision(playerCollider, paperCollider);
        }
    }

    private void ApplyRequestedLayout()
    {
        if (coins != null)
            foreach (GameObject coin in coins)
                if (coin != null)
                    ApplyCoinScaleAndPickupSize(coin);

        if (surfaces == null || surfaces.Length < 4 || surfaces[3] == null)
            return;
        Transform original = transform.Find("Ground - Section 4");
        if (original == null || transform.Find("Ground - Section 4 Left") != null)
            return;

        const float gapWidth = 8f;
        DuduSurface surface = surfaces[3];
        float sectionWidth = (surface.Width - gapWidth) * 0.5f;
        float centerOffset = (gapWidth + sectionWidth) * 0.5f;
        CreateSegment("Ground - Section 4 Left", -centerOffset);
        CreateSegment("Ground - Section 4 Right", centerOffset);
        original.gameObject.SetActive(false);
        Destroy(original.gameObject);

        void CreateSegment(string name, float x)
        {
            GameObject segment = Instantiate(original.gameObject, transform);
            segment.name = name;
            segment.transform.SetPositionAndRotation(
                surface.SurfaceToWorld(new Vector2(x, -2.4f)), surface.transform.rotation);
            segment.transform.localScale = new Vector3(sectionWidth, 0.14f, 0.16f);
        }
    }

    private static void ApplyCoinScaleAndPickupSize(GameObject coin)
    {
        coin.transform.localScale = Vector3.one * CoinVisualScale;

        // Keep the pickup volume independent from the visual scale. Otherwise shrinking the
        // coin also makes its trigger too thin to reach the player on the drawing surface.
        BoxCollider trigger = coin.GetComponent<BoxCollider>();
        if (trigger == null)
            return;

        Vector3 scale = coin.transform.lossyScale;
        trigger.size = new Vector3(
            CoinPickupWorldSize.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
            CoinPickupWorldSize.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
            CoinPickupWorldSize.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
    }

    private void Update()
    {
        if (coins == null || coins.Length == 0)
            return;
        int required = RequiredCoins;
        CollectedCount = 0;
        foreach (GameObject coin in coins)
            if (coin == null || !coin.activeSelf) CollectedCount++;
        if (!IsOpen && goalLabel != null)
            goalLabel.text = $"COINS {CollectedCount} / {required}";
        if (!IsOpen && CollectedCount >= required)
        {
            IsOpen = true;
            if (goalLabel != null)
                goalLabel.text = "ALL COINS!\nRETURN TO 3D";
            GameViewManager viewManager = FindAnyObjectByType<GameViewManager>();
            if (viewManager != null) viewManager.PlayAllCoinsCollectedSequence();
            Debug.Log($"{CollectedCount}/{required} coins collected: door unlocked.", this);
        }
    }

    public void OpenDoorForCinematic()
    {
        if (IsDoorVisuallyOpen) return;
        IsDoorVisuallyOpen = true;
        // Like the tutorial's exit: the wooden leaf goes and its frame stays, with the outside
        // showing through. A door without the wooden model just goes.
        Transform leaf = door != null ? door.transform.Find("Free Wood Door - Door 1 Brown/Door") : null;
        if (leaf != null)
        {
            foreach (Collider doorCollider in door.GetComponents<Collider>()) doorCollider.enabled = false;
            leaf.gameObject.SetActive(false);
        }
        else if (door != null) door.SetActive(false);
        Debug.Log("Door opened during the stage clear cinematic.", this);
    }

    public void ApplyRemoteClear()
    {
        if (GameSession.Current == null || GameSession.Current.IsHost) return;
        IsClear = true;
        FindAnyObjectByType<GameViewManager>()?.HideExitInstruction();
    }

    // The wall the door is set into: the one whose face is nearest the door.
    public DuduSurface DoorWall
    {
        get
        {
            if (surfaces == null || surfaces.Length == 0) return null;
            if (door == null) return surfaces[surfaces.Length - 1];
            DuduSurface best = null;
            float bestDistance = float.PositiveInfinity;
            foreach (DuduSurface surface in surfaces)
            {
                if (surface == null) continue;
                Vector2 local = surface.WorldToSurface(door.transform.position);
                float depth = Mathf.Abs(Vector3.Dot(door.transform.position - surface.transform.position, surface.Normal.normalized));
                float outside = Mathf.Max(0f, Mathf.Abs(local.x) - surface.Width * 0.5f) +
                    Mathf.Max(0f, Mathf.Abs(local.y) - surface.Height * 0.5f);
                float distance = depth + outside;
                if (distance < bestDistance) { bestDistance = distance; best = surface; }
            }
            return best;
        }
    }

    public void TryCompleteThreeDimensionalGoal(Player3DMovement candidate)
    {
        if (GameSession.Current != null && !GameSession.Current.IsHost) return;
        // A stage with no coins placed yet opens its door when Haru reaches it.
        if (!IsOpen && (coins == null || coins.Length == 0) && candidate != null && candidate == player3D)
        {
            IsOpen = true;
            GameViewManager viewManager = FindAnyObjectByType<GameViewManager>();
            if (viewManager != null) viewManager.PlayAllCoinsCollectedSequence();
            return;
        }
        if (!IsClear && IsOpen && candidate != null && candidate == player3D)
        {
            IsClear = true;
            GameViewManager viewManager = FindAnyObjectByType<GameViewManager>();
            if (viewManager != null) viewManager.HideExitInstruction();
            Debug.Log("Clear: the 3D player passed through the opened wall.", this);
        }
    }
}

