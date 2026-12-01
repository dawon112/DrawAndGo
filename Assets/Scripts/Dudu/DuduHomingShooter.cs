using UnityEngine;

[DisallowMultipleComponent]
public sealed class DuduHomingShooter : MonoBehaviour
{
    // In front of the wall's face (walls are 0.1 thick) and just behind Dudu's sprite.
    // At 0.02 the bolt sat inside the wall and could vanish from view.
    private const float LightningVisualOffset = 0.12f;
    // How long the cloud visibly charges before a bolt leaves it.
    private const float ChargeDuration = 0.45f;
    // With Dudu out of reach, the cloud looks again this often instead of waiting a whole
    // fire interval, so he is shot soon after he steps into range.
    private const float RecheckInterval = 0.1f;
    // Once charging, Dudu may slip this far past the range and still be shot: a bolt the
    // cloud has visibly charged is not called off for a step.
    private const float ChargeGrace = 0.5f;

    [Header("References")]
    [SerializeField] private DuduSurface surface;
    [SerializeField] private DuduSurfaceMovement target;

    [Header("Enemy Placement")]
    [Tooltip("Enemy position on the Dudu surface.")]
    [SerializeField] private Vector2 surfacePosition = new Vector2(-1f, 1.5f);

    [Header("Firing")]
    [Tooltip("Seconds between projectile shots.")]
    [SerializeField, Min(0.1f)] private float fireInterval = 2.5f;
    [Tooltip("Delay before the first shot after entering 2D mode.")]
    [SerializeField, Min(0f)] private float firstShotDelay = 1f;
    [Tooltip("Maximum surface-space distance at which new projectiles can be fired.")]
    [SerializeField, Min(0f)] private float attackRange = 9f;

    [Header("Audio")]
    [SerializeField] private AudioClip fireSound;
    [SerializeField, Range(0f, 1f)] private float fireSoundVolume = 0.85f;

    [Header("Homing Projectile")]
    [SerializeField] private GameObject projectilePrefab;
    [Tooltip("Projectile movement speed.")]
    [SerializeField, Min(0f)] private float projectileSpeed = 1.6f;
    [Tooltip("Maximum homing turn speed in degrees per second.")]
    [SerializeField, Min(0f)] private float projectileTurnSpeed = 180f;
    [Tooltip("Seconds before a projectile is automatically removed.")]
    [SerializeField, Min(0.1f)] private float projectileLifetime = 8f;
    [Tooltip("Temporary projectile visual size.")]
    [SerializeField] private Vector3 projectileScale = Vector3.one * 0.12f;
    [SerializeField] private Material projectileMaterial;
    [SerializeField] private Transform lightningSpawnPoint;

    private bool targetWasActive;
    private float nextShotTime;
    private AudioSource audioSource;
    private DuduHomingProjectile activeProjectile;
    private BoxCollider targetBody;
    public Transform ActiveProjectile => activeProjectile != null ? activeProjectile.transform : null;
    private float chargeEndsAt = -1f;
    private float nextRecheck;

    public DuduSurface Surface => surface;
    // 0 while idle, rising to 1 as the next bolt is about to leave.
    public float ChargeProgress { get; private set; }
    public void ApplyRemoteCharge(float charge) => ChargeProgress = charge;
    public Vector3 EmitterPoint
    {
        get
        {
            EnsureLightningSpawnPoint();
            return lightningSpawnPoint != null ? lightningSpawnPoint.position : transform.position;
        }
    }
    private const int CloudSortingOrder = -1;
    private static AudioClip defaultFireSound;
    private static Sprite projectileSprite;

    private void Awake()
    {
        // Online sync matches hazards by hierarchy path, so "StormCloud 2" keeps its own name.
        if (!gameObject.name.StartsWith("StormCloud")) gameObject.name = "StormCloud";
        gameObject.AddComponent<StormCloudFx>();
        // The cloud hangs a little in front of the wall, so with the same order a line drawn
        // over it was drawn first and hidden under it. Lines go over the cloud.
        foreach (SpriteRenderer art in GetComponentsInChildren<SpriteRenderer>(true))
            art.sortingOrder = Mathf.Min(art.sortingOrder, CloudSortingOrder);
        EnsureLightningSpawnPoint();
    }

    public void Configure(
        DuduSurface targetSurface,
        DuduSurfaceMovement targetDudu,
        Vector2 position,
        Material bulletMaterial)
    {
        surface = targetSurface;
        target = targetDudu;
        surfacePosition = position;
        projectileMaterial = bulletMaterial;
        ApplySurfaceTransform();
    }

    private void Update()
    {
        if (GameSession.Current != null && GameSession.Current.IsHost) return;
        // Temporary 3D testing gate: reuse the view manager's existing input state.
        bool targetIsActive = surface != null && target != null && target.InputEnabled;
        if (!targetIsActive)
        {
            targetWasActive = false;
            chargeEndsAt = -1f;
            ChargeProgress = 0f;
            return;
        }

        if (!targetWasActive)
        {
            targetWasActive = true;
            nextShotTime = Time.time + firstShotDelay;
        }

        if (activeProjectile != null)
        {
            chargeEndsAt = -1f;
            ChargeProgress = 0f;
            return;
        }

        // Every bolt is announced: the cloud charges first, then it fires.
        if (chargeEndsAt < 0f)
        {
            ChargeProgress = 0f;
            if (Time.time < nextShotTime - ChargeDuration || Time.time < nextRecheck) return;
            if (CanRecognizeTarget(0f)) chargeEndsAt = Mathf.Max(nextShotTime, Time.time + ChargeDuration);
            else nextRecheck = Time.time + RecheckInterval;
            return;
        }

        ChargeProgress = Mathf.Clamp01(1f - (chargeEndsAt - Time.time) / ChargeDuration);
        if (Time.time < chargeEndsAt)
            return;

        chargeEndsAt = -1f;
        ChargeProgress = 0f;
        if (CanRecognizeTarget(ChargeGrace))
        {
            nextShotTime = Time.time + fireInterval;
            FireProjectile();
        }
        // Dudu got away (or behind a line) just as it was ready: it charges again as soon as
        // it sees him, not a whole interval later.
        else nextRecheck = Time.time + RecheckInterval;
    }

    public void ApplyRemoteProjectile(bool active, Vector3 position, Quaternion rotation)
    {
        if (!active)
        {
            if (activeProjectile != null)
            {
                if (activeProjectile.TryGetComponent(out BoltFx fx)) fx.Burst();
                activeProjectile.gameObject.SetActive(false);
                Destroy(activeProjectile.gameObject);
            }
            activeProjectile = null;
            return;
        }
        if (activeProjectile == null)
        {
            FireProjectile();
            if (activeProjectile == null) return;
            activeProjectile.enabled = false;
            foreach (var collider in activeProjectile.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
        activeProjectile.transform.SetPositionAndRotation(position, rotation);
    }

    private bool CanRecognizeTarget(float extraRange)
    {
        // Dudu on a neighbouring wall counts too: the bolt can follow him around the corner.
        if (surface == null || target == null ||
            !DuduHomingProjectile.TryMapToSurface(surface, target.CurrentSurface, target.transform.position, out Vector2 targetPosition))
            return false;

        EnsureLightningSpawnPoint();
        Vector2 emitterPosition = surface.WorldToSurface(lightningSpawnPoint.position);
        // Any part of Dudu inside the range counts, not only his middle: the nearest point of
        // his body to the cloud.
        Vector2 nearest = NearestBodyPoint(emitterPosition, targetPosition);
        return Vector2.Distance(emitterPosition, nearest) <= attackRange + extraRange &&
            HasClearLineOfSight(emitterPosition, targetPosition);
    }

    private Vector2 NearestBodyPoint(Vector2 from, Vector2 targetPosition)
    {
        if (targetBody == null && target != null) targetBody = target.GetComponent<BoxCollider>();
        if (targetBody == null) return targetPosition;
        Vector3 scale = targetBody.transform.lossyScale;
        // Width along the wall is the body's local z (Dudu's side faces the wall), height its y.
        Vector2 half = new Vector2(
            Mathf.Max(Mathf.Abs(targetBody.size.x * scale.x), Mathf.Abs(targetBody.size.z * scale.z)),
            Mathf.Abs(targetBody.size.y * scale.y)) * 0.5f;
        if (target.CurrentSurface != null)
        {
            Vector2 center = target.CurrentSurface.WorldToSurface(targetBody.bounds.center);
            Vector2 pivot = target.CurrentSurface.WorldToSurface(target.transform.position);
            targetPosition += center - pivot;
        }
        return new Vector2(
            Mathf.Clamp(from.x, targetPosition.x - half.x, targetPosition.x + half.x),
            Mathf.Clamp(from.y, targetPosition.y - half.y, targetPosition.y + half.y));
    }

    private bool HasClearLineOfSight(Vector2 emitterPosition, Vector2 targetPosition)
    {
        Vector3 start = SurfaceToWorld(emitterPosition);
        Vector3 end = SurfaceToWorld(targetPosition);
        Vector3 direction = end - start;
        float distance = direction.magnitude;
        if (distance <= Mathf.Epsilon)
            return true;

        // Drawn strokes use child BoxColliders. A thin sphere cast makes the
        // visibility test agree with the line that the player sees on the wall.
        Physics.SyncTransforms();
        foreach (RaycastHit hit in Physics.SphereCastAll(
            start,
            0.02f,
            direction / distance,
            distance,
            Physics.AllLayers,
            QueryTriggerInteraction.Collide))
        {
            DrawingStroke stroke = hit.collider.GetComponentInParent<DrawingStroke>();
            // The line Dudu stands on does not hide him: walking on a line above the cloud,
            // the sight line to him crosses it, and he was never seen (1F Wall 10).
            if (stroke != null && !target.IsStandingOn(stroke))
                return false;
        }

        return true;
    }

    private void FireProjectile()
    {
        if (surface == null || target == null)
            return;

        EnsureLightningSpawnPoint();
        Vector2 emitterPosition = surface.WorldToSurface(lightningSpawnPoint.position);
        if (!DuduHomingProjectile.TryMapToSurface(surface, target.CurrentSurface, target.transform.position, out Vector2 targetPosition))
            targetPosition = surface.WorldToSurface(target.transform.position);
        Vector2 fireDirection = (targetPosition - emitterPosition).normalized;
        Vector2 spawnPosition = emitterPosition + fireDirection * 0.05f;

        GameObject projectile = projectilePrefab != null
            ? Instantiate(projectilePrefab)
            : new GameObject("Homing Projectile");
        projectile.name = "Lightning";
        projectile.AddComponent<BoltFx>();
        projectile.transform.SetPositionAndRotation(
            SurfaceToWorld(spawnPosition),
            surface.transform.rotation);
        projectile.transform.localScale = projectileScale;

        SpriteRenderer projectileRenderer = projectile.GetComponent<SpriteRenderer>();
        if (projectileRenderer == null) projectileRenderer = projectile.AddComponent<SpriteRenderer>();
        if (projectileRenderer.sprite == null) projectileRenderer.sprite = GetProjectileSprite();
        projectileRenderer.sortingOrder = 25;
        DuduCameraController.RegisterRuntimeRenderer(projectileRenderer);

        SphereCollider projectileCollider = projectile.GetComponent<SphereCollider>();
        if (projectileCollider == null) projectileCollider = projectile.AddComponent<SphereCollider>();
        projectileCollider.isTrigger = true;
        if (projectile.GetComponent<Rigidbody>() == null) projectile.AddComponent<Rigidbody>();
        DuduHomingProjectile homingProjectile = projectile.GetComponent<DuduHomingProjectile>();
        if (homingProjectile == null) homingProjectile = projectile.AddComponent<DuduHomingProjectile>();
        activeProjectile = homingProjectile;
        homingProjectile.Configure(
            surface,
            target,
            projectileSpeed,
            projectileTurnSpeed,
            projectileLifetime,
            spawnPosition,
            LightningVisualOffset);
        homingProjectile.SetMaxHorizontalReach(projectileMaxHorizontalReach);
        // A bolt leaving the cloud's attack range disappears instead of chasing Dudu on.
        // A little past it, so a bolt fired at Dudu on the edge of the range still reaches him.
        homingProjectile.SetMaxRange(attackRange + 1f);
        PlayFireSound();
    }

    private Vector2 GetEmitterSurfacePosition()
    {
        SpriteRenderer cloudRenderer = GetComponentInChildren<SpriteRenderer>();
        Vector3 emitterWorldPosition = cloudRenderer != null
            ? cloudRenderer.bounds.center
            : transform.position;
        return surface.WorldToSurface(emitterWorldPosition);
    }

    private void EnsureLightningSpawnPoint()
    {
        if (lightningSpawnPoint != null || surface == null)
            return;

        Transform existing = transform.Find("LightningSpawnPoint");
        if (existing != null)
        {
            lightningSpawnPoint = existing;
            return;
        }

        GameObject spawnObject = new GameObject("LightningSpawnPoint");
        lightningSpawnPoint = spawnObject.transform;
        lightningSpawnPoint.SetParent(transform, true);

        Vector2 emitter = GetEmitterSurfacePosition();
        SpriteRenderer cloudRenderer = GetComponentInChildren<SpriteRenderer>();
        // Bullets start from inside the cloud, not its lower edge, so they come from further away.
        float downwardOffset = cloudRenderer != null
            ? cloudRenderer.bounds.extents.y * 0.2f
            : 0.1f;
        lightningSpawnPoint.SetPositionAndRotation(
            SurfaceToWorld(emitter - Vector2.up * downwardOffset),
            surface.transform.rotation);
    }

    private Vector3 SurfaceToWorld(Vector2 position)
    {
        return surface.transform.position +
            surface.Right.normalized * position.x +
            surface.Up.normalized * position.y +
            surface.Normal.normalized * LightningVisualOffset;
    }

    private static Sprite GetProjectileSprite()
    {
        if (projectileSprite != null) return projectileSprite;
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Generated Homing Projectile Circle";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float alpha = dx * dx + dy * dy <= 0.9f * 0.9f ? 1f : 0f;
            pixels[y * size + x] = new Color(0f, 0f, 0f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        projectileSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        projectileSprite.name = "Generated Homing Projectile Circle";
        return projectileSprite;
    }

    private void PlayFireSound()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.priority = 64;
            audioSource.volume = 1f;
        }
        audioSource.PlayOneShot(fireSound != null ? fireSound : GetDefaultFireSound(),
            fireSoundVolume * CoopAudioSettings.SfxVolume);
    }

    private static AudioClip GetDefaultFireSound()
    {
        if (defaultFireSound != null) return defaultFireSound;
        const int sampleRate = 44100;
        const float duration = 0.18f;
        float[] samples = new float[Mathf.CeilToInt(sampleRate * duration)];
        float phase = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)sampleRate;
            float frequency = Mathf.Lerp(1100f, 240f, t / duration);
            phase += 2f * Mathf.PI * frequency / sampleRate;
            float metallic = Mathf.Sin(phase) * 0.78f + Mathf.Sign(Mathf.Sin(phase * 0.31f)) * 0.22f;
            samples[i] = Mathf.Clamp(metallic * Mathf.Exp(-14f * t), -1f, 1f);
        }
        defaultFireSound = AudioClip.Create("Generated Mechanical Fire", samples.Length, 1, sampleRate, false);
        defaultFireSound.SetData(samples, 0);
        return defaultFireSound;
    }

    public void SetProjectilePrefab(GameObject prefab) => projectilePrefab = prefab;

    public void SetAttackRange(float range) => attackRange = Mathf.Max(0f, range);

    // How far sideways a bolt may travel from where it was fired (0 = no limit).
    public void SetProjectileReach(float reach) => projectileMaxHorizontalReach = Mathf.Max(0f, reach);
    [Tooltip("How far sideways a bolt may travel from where it was fired (0 = no limit).")]
    [SerializeField, Min(0f)] private float projectileMaxHorizontalReach;

    private void ApplySurfaceTransform()
    {
        if (surface == null)
            return;

        // Like the bolts, in front of the wall's face so Haru sees the cloud in 3D;
        // just behind the bolts so they are drawn over it.
        transform.SetPositionAndRotation(
            SurfaceToWorld(surfacePosition) - surface.Normal.normalized * 0.02f,
            surface.transform.rotation);
    }

    private void OnValidate()
    {
        fireInterval = Mathf.Max(0.1f, fireInterval);
        firstShotDelay = Mathf.Max(0f, firstShotDelay);
        attackRange = Mathf.Max(0f, attackRange);
        projectileSpeed = Mathf.Max(0f, projectileSpeed);
        projectileTurnSpeed = Mathf.Max(0f, projectileTurnSpeed);
        projectileLifetime = Mathf.Max(0.1f, projectileLifetime);

        if (!Application.isPlaying)
            ApplySurfaceTransform();
    }

    private void OnDrawGizmosSelected()
    {
        if (surface == null || attackRange <= 0f) return;
        Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.8f);
        const int segments = 32;
        // Around the point the bolts leave from, which is what the range is measured from.
        Vector2 middle = lightningSpawnPoint != null ? surface.WorldToSurface(lightningSpawnPoint.position) : surfacePosition;
        Vector3 previous = surface.SurfaceToWorld(middle + Vector2.right * attackRange);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 point = middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * attackRange;
            Vector3 current = surface.SurfaceToWorld(point);
            Gizmos.DrawLine(previous, current);
            previous = current;
        }
    }
}
