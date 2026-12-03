using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The game fills any screen shape (the exhibition's 3440x1440 too, with no black bars). The
// UI is laid out for 16:9: every canvas that scales with the screen uses Expand, so its
// reference layout always fits whole: on a wider screen it matches the height and the extra
// width goes to the sides (corner HUD moves out to the corners), on a narrower one it matches
// the width. On 16:9 nothing changes. Canvases in scenes, prefabs and the ones scripts make
// while playing are all covered, without editing each one.
public sealed class UiAspectFit : MonoBehaviour
{
    private const float CheckInterval = 0.25f;
    private readonly HashSet<CanvasScaler> done = new HashSet<CanvasScaler>();
    private float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject holder = new GameObject("UI Aspect Fit");
        holder.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(holder);
        holder.AddComponent<UiAspectFit>();
    }

    private void Start() => FitAll();

    private void LateUpdate()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckInterval;
        FitAll();
    }

    private void FitAll()
    {
        done.RemoveWhere(scaler => scaler == null);
        foreach (CanvasScaler scaler in FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include))
        {
            if (done.Contains(scaler)) continue;
            done.Add(scaler);
            if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
    }
}
