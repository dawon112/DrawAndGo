using UnityEngine;
using UnityEngine.UI;

public static class CoopDisplaySettings
{
    private const string ModeKey = "DrawAndGo.DisplayMode";
    private const string ResolutionKey = "DrawAndGo.Resolution";
    private const string BrightnessKey = "DrawAndGo.Brightness";

    private static readonly Vector2Int[] Resolutions =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080)
    };

    private static Image brightnessOverlay;

    public static int ModeIndex => PlayerPrefs.GetInt(ModeKey, Screen.fullScreen ? 0 : 1);

    public static int ResolutionIndex
    {
        get
        {
            int saved = PlayerPrefs.GetInt(ResolutionKey, -1);
            if (saved >= 0 && saved < Resolutions.Length) return saved;

            for (int i = 0; i < Resolutions.Length; i++)
                if (Screen.width == Resolutions[i].x && Screen.height == Resolutions[i].y) return i;

            return 2;
        }
    }

    public static float Brightness
    {
        get => PlayerPrefs.GetFloat(BrightnessKey, 0.5f);
        set
        {
            float brightness = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(BrightnessKey, brightness);
            UpdateOverlay(brightness);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        // A full screen that is not 16:9 (the exhibition's 3440x1440) starts out at the
        // display's own shape, which the game and its UI are not laid out for.
        if (!Application.isEditor && (PlayerPrefs.HasKey(ModeKey) || PlayerPrefs.HasKey(ResolutionKey) ||
            (Screen.fullScreenMode != FullScreenMode.Windowed && !DisplayIsSixteenByNine())))
            ApplyResolution();

        CreateOverlay();
        UpdateOverlay(Brightness);
    }

    public static void SetMode(int index)
    {
        PlayerPrefs.SetInt(ModeKey, Mathf.Clamp(index, 0, 1));
        ApplyResolution();
        PlayerPrefs.Save();
    }

    public static void SetResolution(int index)
    {
        PlayerPrefs.SetInt(ResolutionKey, Mathf.Clamp(index, 0, Resolutions.Length - 1));
        ApplyResolution();
        PlayerPrefs.Save();
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    private static void ApplyResolution()
    {
        if (Application.isEditor) return;

        FullScreenMode mode = ModeIndex == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        Vector2Int size;
        if (mode == FullScreenMode.Windowed)
            size = Resolutions[ResolutionIndex];
        else
        {
            // Full screen is always 16:9: the largest that fits the display, or the size picked
            // in the settings if that is smaller. On a wider (or taller) display Unity scales it
            // up to the screen with black bars at the sides, instead of the game stretching.
            Vector2Int fit = LargestSixteenByNine();
            size = PlayerPrefs.HasKey(ResolutionKey) && Resolutions[ResolutionIndex].x < fit.x
                ? Resolutions[ResolutionIndex]
                : fit;
        }
        Screen.SetResolution(size.x, size.y, mode);
    }

    private static Vector2Int DisplaySize()
    {
        int width = Display.main.systemWidth, height = Display.main.systemHeight;
        if (width <= 0 || height <= 0)
        {
            width = Screen.currentResolution.width;
            height = Screen.currentResolution.height;
        }
        return new Vector2Int(width, height);
    }

    private static bool DisplayIsSixteenByNine()
    {
        Vector2Int display = DisplaySize();
        return display.y > 0 && Mathf.Abs((float)display.x / display.y - 16f / 9f) < 0.02f;
    }

    private static Vector2Int LargestSixteenByNine()
    {
        Vector2Int display = DisplaySize();
        int width = Mathf.Min(display.x, Mathf.FloorToInt(display.y * 16f / 9f));
        // Even sizes scale more cleanly.
        width -= width % 16;
        return new Vector2Int(width, width / 16 * 9);
    }

    private static void CreateOverlay()
    {
        if (brightnessOverlay != null) return;

        GameObject root = new GameObject("BrightnessOverlay", typeof(Canvas));
        Object.DontDestroyOnLoad(root);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10000;

        GameObject imageObject = new GameObject("Tint", typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(root.transform, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        brightnessOverlay = imageObject.GetComponent<Image>();
        brightnessOverlay.raycastTarget = false;
    }

    private static void UpdateOverlay(float brightness)
    {
        if (brightnessOverlay == null) return;

        if (brightness < 0.5f)
            brightnessOverlay.color = new Color(0f, 0f, 0f, (0.5f - brightness) * 1.4f);
        else
            brightnessOverlay.color = new Color(1f, 1f, 1f, (brightness - 0.5f) * 0.5f);
    }
}
