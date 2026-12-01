using UnityEngine;

// What a tutorial zone gate looks like. The gate itself is an invisible wall that holds Dudu
// in the step he is on; at the exhibition players took it for a bug. While it is shut it is a
// strip of pale blue paper from the floor to the top of the wall, edged in blue crayon, with
// small padlocks drifting down it and a big one in its middle (CrayonBarrierLook): walking into it
// wiggles the padlock, and when the step is done the padlocks pop off and it fades away.
// Both views show it (Haru's room and Dudu's page).
public sealed class TutorialGateFx : MonoBehaviour
{
    private static readonly CrayonBarrierLook.Style Look = new CrayonBarrierLook.Style
    {
        line = new Color(0.3f, 0.46f, 0.72f, 1f),
        paper = new Color(0.6f, 0.75f, 0.96f, 0.45f),
        doodle = new Color(0.32f, 0.45f, 0.66f, 1f),
        flash = new Color(0.75f, 0.86f, 1f, 1f),
        doodleShape = FxShape.Lock,
        bigger = 0.5f
    };

    private CrayonBarrierLook look;
    private float nextBump;

    public static TutorialGateFx Build(Transform parent, DuduSurface surface, float x, float groundY)
    {
        TutorialGateFx fx = new GameObject("Gate Fence").AddComponent<TutorialGateFx>();
        fx.transform.SetParent(parent, false);
        // The big padlock in the middle of the strip (half the wall's height up from the floor).
        float bigLock = surface.Height * 0.5f;
        fx.look = CrayonBarrierLook.Build(fx.transform, surface, x, Look, bigLock);
        return fx;
    }

    // Shut (holding Dudu in) or open. Opening pops the padlocks.
    public void SetClosed(bool value)
    {
        if (value == look.Closed) return;
        look.SetClosed(value);
        if (!value) FxSound.Play(FxClip.Chime, look.Center, 0.55f);
    }

    // Dudu is walking into the shut gate: it wiggles (not every frame he pushes).
    public void Bump()
    {
        if (!look.Closed || Time.time < nextBump) return;
        nextBump = Time.time + 0.9f;
        look.Bump();
        FxSound.Play(FxClip.Clack, look.Center, 0.45f);
    }
}
