#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

// 홍보영상(PromoVideo 폴더)에 쓸 하루 3D 모델 애니메이션을 투명 배경 PNG 프레임으로 뽑는다.
// 열려 있는 씬은 건드리지 않고, 보이지 않는 미리보기 씬에서 그린다.
// 결과: PromoVideo/assets/haru3d/<idle|dance>/0001.png … 와 manifest.json
public static class PromoHaruCapture
{
    private const string PrefabPath = "Assets/Art/Characters/Haru/HaruWithCrayon.prefab";
    private const int Size = 800;          // 저장 크기 (정사각형)
    private const int Supersample = 2;     // 2배로 그린 뒤 줄여서 가장자리를 부드럽게
    private const int Fps = 30;
    private const float Yaw = 30f;         // 카메라가 정면에서 돌아간 각도 (3/4 시점, +면 하루가 화면 오른쪽을 본다)
    private const float Pitch = 6f;
    private const float Fov = 18f;

    private struct Job
    {
        public string Name, ClipPath;
        public float Seconds;
        public bool HoldArm;               // 게임처럼 크레파스 쥔 팔 포즈 유지
    }

    private static readonly Job[] Jobs =
    {
        new Job { Name = "idle", ClipPath = "Assets/Animations/Haru/Haru_ani_Idle.fbx", Seconds = 6f, HoldArm = true },
        new Job { Name = "dance", ClipPath = "Assets/Animations/Haru/Haru_ani_dance.fbx", Seconds = 5f, HoldArm = false },
    };

    [MenuItem("Tools/Draw And Go/홍보영상: 하루 3D 프레임 뽑기")]
    public static void Capture()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("PromoHaruCapture: 프리팹을 찾을 수 없습니다: " + PrefabPath); return; }

        string outRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "PromoVideo", "assets", "haru3d"));
        bool asyncShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;   // 첫 프레임이 하늘색 임시 셰이더로 찍히지 않게
        Scene scene = EditorSceneManager.NewPreviewScene();
        GameObject haru = null, camGo = null;
        GameObject[] lights = null;
        PlayableGraph graph = default;
        RenderTexture big = null, small = null;
        try
        {
            haru = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(haru, scene);
            haru.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var mb in haru.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            foreach (var t in haru.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Eraser Grip") t.gameObject.SetActive(false);
                if (t.name == "Crayon Grip") t.gameObject.SetActive(true);
            }
            // 에디터에서 Camera.Render 를 직접 부르면 스킨 메시가 갱신되지 않아서,
            // 매 프레임 BakeMesh 로 구운 메시를 대신 그린다.
            var skins = haru.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var baked = new Mesh[skins.Length];
            var bakedGos = new GameObject[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                baked[i] = new Mesh { name = "PromoBaked" };
                bakedGos[i] = new GameObject("Baked " + skins[i].name, typeof(MeshFilter), typeof(MeshRenderer));
                SceneManager.MoveGameObjectToScene(bakedGos[i], scene);
                bakedGos[i].GetComponent<MeshFilter>().sharedMesh = baked[i];
                bakedGos[i].GetComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials.Select(LitCopy).ToArray();
                skins[i].enabled = false;
            }
            bakeAll = () =>
            {
                for (int i = 0; i < skins.Length; i++)
                {
                    skins[i].BakeMesh(baked[i], true);
                    bakedGos[i].transform.SetPositionAndRotation(skins[i].transform.position, skins[i].transform.rotation);
                }
            };
            cleanup = () =>
            {
                foreach (var g in bakedGos) if (g != null) Object.DestroyImmediate(g);
                foreach (var m in baked) if (m != null) Object.DestroyImmediate(m);
                foreach (var m in tempMats) if (m != null) Object.DestroyImmediate(m);
                tempMats.Clear();
            };

            Animator animator = haru.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;

            Transform armRoot = haru.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "R_Clavicle");
            Transform[] armBones = armRoot != null ? armRoot.GetComponentsInChildren<Transform>(true) : new Transform[0];
            Quaternion[] heldRot = armBones.Select(b => b.localRotation).ToArray();

            graph = PlayableGraph.Create("PromoHaruCapture");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "out", animator);

            // 1) 모든 프레임의 뼈 위치로 화면 틀을 정한다 (두 동작이 같은 크기로 보이게 하나의 틀을 쓴다)
            var clips = Jobs.Select(j => LoadClip(j.ClipPath)).ToArray();
            Bounds bounds = new Bounds(haru.transform.position + Vector3.up * 0.5f, Vector3.zero);
            for (int j = 0; j < Jobs.Length; j++)
            {
                var cp = AnimationClipPlayable.Create(graph, clips[j]);
                output.SetSourcePlayable(cp);
                for (float t = 0; t < Jobs[j].Seconds; t += 0.2f)
                {
                    Pose(cp, graph, t, Jobs[j].HoldArm, armBones, heldRot);
                    foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>()))
                        if (r.enabled) bounds.Encapsulate(r.bounds);
                }
                cp.Destroy();
            }

            camGo = new GameObject("PromoCam", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            Camera cam = camGo.GetComponent<Camera>();
            cam.scene = scene;
            cam.cameraType = CameraType.Game;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = Fov;
            cam.allowHDR = false;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            Quaternion look = Quaternion.Euler(Pitch, 180f + Yaw, 0f);   // 하루 앞(+Z)에서 하루를 바라본다
            float half = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 1.06f;
            float dist = half / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) + bounds.extents.z;
            cam.transform.SetPositionAndRotation(bounds.center - look * Vector3.forward * dist, look);

            lights = new[]
            {
                MakeLight(scene, "Key", new Color(1f, 0.95f, 0.88f), 2.6f, Quaternion.Euler(35f, 215f, 0f)),
                MakeLight(scene, "Fill", new Color(0.9f, 0.93f, 1f), 0.9f, Quaternion.Euler(10f, 130f, 0f)),
                MakeLight(scene, "Front", new Color(1f, 0.97f, 0.92f), 0.8f, look),
                MakeLight(scene, "Top", new Color(1f, 0.96f, 0.9f), 0.6f, Quaternion.Euler(80f, 180f, 0f)),
                MakeLight(scene, "Rim", new Color(1f, 0.92f, 0.8f), 1.3f, Quaternion.Euler(20f, 345f, 0f)),
            };

            big = new RenderTexture(Size * Supersample, Size * Supersample, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            small = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = big;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            cam.Render(); cam.Render();   // 셰이더 준비용 — 첫 장이 비어 나오는 것을 막는다

            // 2) 동작별로 프레임을 그린다
            var manifest = new System.Text.StringBuilder("{\n  \"size\": " + Size + ", \"fps\": " + Fps + ",\n  \"clips\": {");
            for (int j = 0; j < Jobs.Length; j++)
            {
                string dir = Path.Combine(outRoot, Jobs[j].Name);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var cp = AnimationClipPlayable.Create(graph, clips[j]);
                output.SetSourcePlayable(cp);
                int frames = Mathf.RoundToInt(Jobs[j].Seconds * Fps);
                for (int f = 0; f < frames; f++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("하루 3D 프레임", $"{Jobs[j].Name} {f + 1}/{frames}", (float)f / frames))
                        throw new System.OperationCanceledException();
                    Pose(cp, graph, f / (float)Fps, Jobs[j].HoldArm, armBones, heldRot);
                    cam.Render();
                    Graphics.Blit(big, small);
                    var prev = RenderTexture.active;
                    RenderTexture.active = small;
                    tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    RenderTexture.active = prev;
                    Unpremultiply(tex);
                    File.WriteAllBytes(Path.Combine(dir, (f + 1).ToString("0000") + ".png"), tex.EncodeToPNG());
                }
                cp.Destroy();
                manifest.Append((j > 0 ? "," : "") + $"\n    \"{Jobs[j].Name}\": {frames}");
            }
            manifest.Append("\n  }\n}\n");
            File.WriteAllText(Path.Combine(outRoot, "manifest.json"), manifest.ToString());
            Object.DestroyImmediate(tex);
            Debug.Log("PromoHaruCapture: 완료 → " + outRoot);
        }
        catch (System.OperationCanceledException)
        {
            Debug.LogWarning("PromoHaruCapture: 취소했습니다.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            cleanup?.Invoke();
            bakeAll = null; cleanup = null;
            if (camGo != null) camGo.GetComponent<Camera>().targetTexture = null;
            RenderTexture.active = null;
            if (graph.IsValid()) graph.Destroy();
            if (big != null) { big.Release(); Object.DestroyImmediate(big); }
            if (small != null) { small.Release(); Object.DestroyImmediate(small); }
            if (lights != null) foreach (var l in lights) Object.DestroyImmediate(l);
            if (camGo != null) Object.DestroyImmediate(camGo);
            if (haru != null) Object.DestroyImmediate(haru);
            EditorSceneManager.ClosePreviewScene(scene);
            ShaderUtil.allowAsyncCompilation = asyncShaders;
        }
    }

    private static AnimationClip LoadClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .First(c => !c.name.StartsWith("__preview__"));
    }

    private static System.Action bakeAll, cleanup;
    private static readonly System.Collections.Generic.List<Material> tempMats = new System.Collections.Generic.List<Material>();
    private const float Ambient = 0.32f;   // 그림자 쪽도 너무 어둡지 않게 텍스처 색을 이만큼 스스로 밝힌다

    // 게임의 하루 재질은 Unlit 이라 조명을 받지 않는다. 캡처할 때만 같은 텍스처의 Lit 재질로 바꿔 조명을 받게 한다.
    // (임시 재질이라 프로젝트의 재질은 바뀌지 않는다)
    private static Material LitCopy(Material src)
    {
        if (src == null || !src.shader.name.Contains("Unlit")) return src;
        var lit = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PromoLit " + src.name };
        Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
        lit.SetTexture("_BaseMap", tex);
        lit.SetColor("_BaseColor", col);
        lit.SetFloat("_Smoothness", 0.18f);
        lit.SetFloat("_Metallic", 0f);
        lit.EnableKeyword("_EMISSION");
        lit.SetTexture("_EmissionMap", tex);
        lit.SetColor("_EmissionColor", col * Ambient);
        tempMats.Add(lit);
        return lit;
    }

    private static void Pose(AnimationClipPlayable cp, PlayableGraph graph, float t, bool holdArm, Transform[] armBones, Quaternion[] heldRot)
    {
        cp.SetTime(t);
        graph.Evaluate();
        if (holdArm)
            for (int i = 0; i < armBones.Length; i++) armBones[i].localRotation = heldRot[i];
        bakeAll?.Invoke();
    }

    private static GameObject MakeLight(Scene scene, string name, Color color, float intensity, Quaternion rot)
    {
        var go = new GameObject("Promo" + name, typeof(Light));
        SceneManager.MoveGameObjectToScene(go, scene);
        var l = go.GetComponent<Light>();
        l.type = LightType.Directional;
        l.color = color;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        go.transform.rotation = rot;
        return go;
    }

    // 투명 배경 위에 그린 가장자리는 검은색이 섞여 있어서, 알파로 나눠 원래 색을 되살린다
    private static void Unpremultiply(Texture2D tex)
    {
        Color32[] px = tex.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            byte a = px[i].a;
            if (a == 0 || a == 255) continue;
            float k = 255f / a;
            px[i].r = (byte)Mathf.Min(255, px[i].r * k);
            px[i].g = (byte)Mathf.Min(255, px[i].g * k);
            px[i].b = (byte)Mathf.Min(255, px[i].b * k);
        }
        tex.SetPixels32(px);
        tex.Apply();
    }
}
#endif
