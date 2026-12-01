using UnityEngine;

// A star barrier as players see it: a strip of warm yellow paper from the floor to the top of
// the wall, edged in orange-yellow crayon, with star doodles all the way up (CrayonBarrierLook).
// Dudu walking into it makes it bounce and its stars flash; once the stars it waits for are
// taken, its stars burst away and it fades. Shown in both views.
public sealed class StarBarrierFx : MonoBehaviour
{
    private static readonly CrayonBarrierLook.Style Look = new CrayonBarrierLook.Style
    {
        line = new Color(0.95f, 0.62f, 0.1f, 1f),
        paper = new Color(1f, 0.84f, 0.32f, 0.48f),
        doodle = new Color(1f, 0.78f, 0.12f, 1f),
        flash = new Color(1f, 1f, 0.82f, 1f),
        doodleShape = FxShape.Star,
        bigger = 0f
    };

    private CrayonBarrierLook look;

    public static StarBarrierFx Build(Transform parent, DuduSurface surface, float x)
    {
        StarBarrierFx fx = new GameObject("Star Barrier Look").AddComponent<StarBarrierFx>();
        fx.transform.SetParent(parent, false);
        fx.look = CrayonBarrierLook.Build(fx.transform, surface, x, Look);
        return fx;
    }

    public void Bump() => look.Bump();

    // The stars it waited for are taken: its own stars fly off, it fades.
    public void Unlock(bool quietly)
    {
        if (!look.Closed) return;
        look.SetClosed(false, quietly);
        if (quietly) return;
        FxSound.Play(FxClip.ReleasePuff, look.Center, 0.7f);
        FxSound.Play(FxClip.Chime, look.Center, 0.45f, 0f);
    }
}
