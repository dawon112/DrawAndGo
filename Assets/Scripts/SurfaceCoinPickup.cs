using UnityEngine;

// Same disable-on-contact contract as CoinPickup2D, for the surface player's 3D collider.
[RequireComponent(typeof(Collider))]
public sealed class SurfaceCoinPickup : MonoBehaviour
{
    // The pickup reaches past the star's picture (0.95 m across), so touching its edge takes it.
    // Shallow across the wall: a Dudu on the far side of a thin wall must not take it.
    public static readonly Vector3 PickupWorldSize = new Vector3(1.45f, 1.45f, 0.6f);

    private void Awake()
    {
        gameObject.AddComponent<StarShineFx>();
        gameObject.AddComponent<StarGuide>();
        if (TryGetComponent(out BoxCollider box))
        {
            box.isTrigger = true;
            box.center = Vector3.zero;
            Vector3 scale = transform.lossyScale;
            box.size = new Vector3(
                PickupWorldSize.x / Mathf.Max(0.0001f, Mathf.Abs(scale.x)),
                PickupWorldSize.y / Mathf.Max(0.0001f, Mathf.Abs(scale.y)),
                PickupWorldSize.z / Mathf.Max(0.0001f, Mathf.Abs(scale.z)));
        }
    }

    private void OnTriggerEnter(Collider other) => TryCollect(other);

    // A star that slides into a Dudu already inside its box is taken too.
    private void OnTriggerStay(Collider other) => TryCollect(other);

    private void TryCollect(Collider other)
    {
        if (GameSession.Current != null && GameSession.Current.IsHost) return;
        if (other.GetComponentInParent<DuduSurfaceMovement>() != null)
            gameObject.SetActive(false);
    }
}
