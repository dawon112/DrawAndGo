using UnityEngine;

// A slow, small sway for hanging decor (the paper mobiles): it turns a little about its string
// and tips a few degrees, each one out of step with the others. Purely a look.
public sealed class GentleSway : MonoBehaviour
{
    [Tooltip("Most it turns about the vertical, either way (degrees).")]
    [SerializeField, Range(0f, 45f)] private float turn = 14f;
    [Tooltip("Most it tips, either way (degrees).")]
    [SerializeField, Range(0f, 15f)] private float tip = 3f;
    [Tooltip("Seconds for one slow swing.")]
    [SerializeField, Min(1f)] private float period = 6f;

    private Quaternion rest;
    private float phase;

    private void Awake()
    {
        rest = transform.localRotation;
        phase = Random.value * 100f;
    }

    private void Update()
    {
        float t = (Time.time + phase) * Mathf.PI * 2f / period;
        transform.localRotation = rest * Quaternion.Euler(
            Mathf.Sin(t * 0.7f) * tip, Mathf.Sin(t) * turn, Mathf.Sin(t * 1.3f + 1f) * tip);
    }
}
