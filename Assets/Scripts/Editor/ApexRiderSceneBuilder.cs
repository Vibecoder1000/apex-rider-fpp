#if UNITY_EDITOR
using System.IO;
using ApexRider.Core;
using ApexRider.Core.Simulation;
using ApexRider.Player;
using ApexRider.Traffic;
using ApexRider.UI;
using ApexRider.VFX;
using ApexRider.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ApexRider.Editor
{
    /// <summary>
    /// One-click Unity Editor builder for Apex Rider FPP.
    /// Generates FastNoiseLite PBR textures, BikeStats assets, procedural 3D FPP cockpit,
    /// diegetic LCD dashboard, pooled road/traffic/VFX, and full HUD in one menu click.
    /// </summary>
    public static class ApexRiderSceneBuilder
    {
        private const string EffekseerDefine = "EFFEKSEER_ENABLED";

        [MenuItem("Tools/Apex Rider/Build Vertical Slice Scene")]
        public static void BuildVerticalSliceScene()
        {
            EnsureFolders();

            // 1. Bake FastNoiseLite PBR textures to disk so Unity imports them cleanly
            GenerateFastNoiseTexturesInternal(out Texture2D asphaltAlbedo, out Texture2D asphaltNormal, out Texture2D terrainAlbedo, out Texture2D terrainNormal);

            // 2. Create BikeStats ScriptableObject presets (Metro 250 starter + 3 upgrades)
            BikeStats starterStats = CreateOrLoadBikePreset("Assets/Data/BikeStats_Metro250.asset", "metro_250", "Metro 250", 0, 195f, 10.5f, 65f);
            CreateOrLoadBikePreset("Assets/Data/BikeStats_Vortex600.asset", "vortex_600", "Vortex 600", 3500, 245f, 11.2f, 75f);
            CreateOrLoadBikePreset("Assets/Data/BikeStats_ApexRR1000.asset", "apex_rr_1000", "Apex RR 1000", 12000, 305f, 11.6f, 88f);
            CreateOrLoadBikePreset("Assets/Data/BikeStats_HyperX.asset", "hyper_x", "Hyper-X Proto", 35000, 360f, 12.8f, 105f);

            // 3. Build shared URP-compatible materials
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard");
            Shader terrainShader = Shader.Find("ApexRider/BiomeTerrainVertexColor") ?? litShader;

            Material roadMat = CreateOrUpdateMaterial("Assets/Materials/Mat_FastNoise_Asphalt.mat", litShader, asphaltAlbedo, asphaltNormal, Color.white, 0.22f);
            Material terrainMat = CreateOrUpdateMaterial("Assets/Materials/Mat_FastNoise_Terrain.mat", terrainShader, terrainAlbedo, terrainNormal, Color.white, 0.10f);
            Material railMat = CreateOrUpdateMaterial("Assets/Materials/Mat_Guardrail.mat", litShader, null, null, new Color(0.70f, 0.72f, 0.76f), 0.45f);
            Material bikeMat = CreateOrUpdateMaterial("Assets/Materials/Mat_BikeBody.mat", litShader, null, null, new Color(0.11f, 0.12f, 0.15f), 0.65f);
            Material bikeAccentMat = CreateOrUpdateMaterial("Assets/Materials/Mat_BikeAccent.mat", litShader, null, null, new Color(0.95f, 0.26f, 0.16f), 0.72f);
            Material glassMat = CreateOrUpdateMaterial("Assets/Materials/Mat_Windshield.mat", litShader, null, null, new Color(0.08f, 0.16f, 0.22f, 0.45f), 0.90f);

            // 4. Create clean new scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            EnsureTrafficTag();

            // Sun & Environment
            var sunGo = new GameObject("Directional Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(32f, -34f, 0f);

            // Root Systems
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            gm.activeBikeStats = starterStats;

            var biomeMgr = gmGo.AddComponent<BiomeManager>();
            biomeMgr.directionalSun = sun;

            var hdrRig = gmGo.AddComponent<HdrLightingRig>();
            gm.hdrLightingRig = hdrRig;

            var roadGo = new GameObject("RoadChunkPool");
            var roadPool = roadGo.AddComponent<RoadChunkPool>();
            roadPool.roadMaterial = roadMat;
            roadPool.terrainMaterial = terrainMat;
            roadPool.guardrailMaterial = railMat;

            var trafficGo = new GameObject("TrafficSpawner");
            var trafficSpawner = trafficGo.AddComponent<TrafficSpawner>();

            var vfxGo = new GameObject("EffekseerVfxBridge");
            var vfxBridge = vfxGo.AddComponent<EffekseerVfxBridge>();

            // FPP Player Bike + Cockpit + Diegetic LCD Dash
            GameObject bikeGo = BuildFppBike(bikeMat, bikeAccentMat, glassMat, out BikeController bikeCtrl, out BikeCameraFPP bikeCam, out BikeAudio bikeAudio, out DiegeticDashUI dashUI);
            vfxGo.transform.SetParent(bikeGo.transform, false);
            biomeMgr.mainCamera = bikeCam.GetComponent<Camera>();
            hdrRig.targetCamera = bikeCam.GetComponent<Camera>();

            var nearMiss = bikeGo.AddComponent<NearMissDetector>();
            nearMiss.bike = bikeCtrl;
            nearMiss.spawner = trafficSpawner;

            // Screen HUD Canvas
            HUDController hud = BuildHudCanvas(gm);

            // Wire GameManager references
            gm.bikeController = bikeCtrl;
            gm.bikeCamera = bikeCam;
            gm.bikeAudio = bikeAudio;
            gm.roadChunkPool = roadPool;
            gm.biomeManager = biomeMgr;
            gm.trafficSpawner = trafficSpawner;
            gm.nearMissDetector = nearMiss;
            gm.vfxBridge = vfxBridge;
            gm.hudController = hud;
            gm.diegeticDash = dashUI;

            // Save Scene
            const string scenePath = "Assets/Scenes/ApexRider_Main.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Apex Rider FPP Ready!",
                $"Built vertical slice scene at:\n{scenePath}\n\n" +
                "Controls in Play Mode:\n" +
                "• A/D or Arrows: Lean / Steer\n" +
                "• W / Up: Throttle   • S / Down: Brake\n" +
                "• Shift / Space: Nitro Boost\n" +
                "• E / Q: Wheelie\n" +
                "• M: Toggle One-Way / Two-Way\n" +
                "• R: Instant Restart after crash",
                "Press Play!");
        }

        [MenuItem("Tools/Apex Rider/Generate FastNoiseLite Textures")]
        public static void GenerateFastNoiseTexturesMenu()
        {
            EnsureFolders();
            GenerateFastNoiseTexturesInternal(out _, out _, out _, out _);
            AssetDatabase.Refresh();
            Debug.Log("[ApexRider] Baked FastNoiseLite PNG albedo & normal maps to Assets/Textures/Procedural/");
        }

        [MenuItem("Tools/Apex Rider/VFX/Toggle EFFEKSEER_ENABLED Define")]
        public static void ToggleEffekseerDefine()
        {
            BuildTargetGroup group = EditorUserBuildSettings.selectedBuildTargetGroup;
            NamedBuildTarget named = NamedBuildTarget.FromBuildTargetGroup(group);
            string current = PlayerSettings.GetScriptingDefineSymbols(named);

            bool enabled;
            if (current.Contains(EffekseerDefine))
            {
                string updated = current.Replace(";" + EffekseerDefine, "").Replace(EffekseerDefine + ";", "").Replace(EffekseerDefine, "");
                PlayerSettings.SetScriptingDefineSymbols(named, updated);
                enabled = false;
            }
            else
            {
                string updated = string.IsNullOrWhiteSpace(current) ? EffekseerDefine : current + ";" + EffekseerDefine;
                PlayerSettings.SetScriptingDefineSymbols(named, updated);
                enabled = true;
            }

            Debug.Log($"[ApexRider] {EffekseerDefine} is now {(enabled ? "ENABLED" : "DISABLED")} for {group}.");
        }

        private static void GenerateFastNoiseTexturesInternal(
            out Texture2D asphaltAlbedo,
            out Texture2D asphaltNormal,
            out Texture2D terrainAlbedo,
            out Texture2D terrainNormal)
        {
            var noise = new HighwayNoiseField(2026);
            ProceduralTextureFactory.GenerateAsphaltTextures(noise, twoWayMode: true, laneCount: 4, size: 512, out var aAlb, out var aNorm);
            ProceduralTextureFactory.GenerateTerrainDetailTextures(noise, size: 256, out var tAlb, out var tNorm);

            string aAlbPath = SavePng(aAlb, "Assets/Textures/Procedural/FastNoise_Asphalt_Albedo.png", isNormal: false);
            string aNormPath = SavePng(aNorm, "Assets/Textures/Procedural/FastNoise_Asphalt_Normal.png", isNormal: true);
            string tAlbPath = SavePng(tAlb, "Assets/Textures/Procedural/FastNoise_Terrain_Albedo.png", isNormal: false);
            string tNormPath = SavePng(tNorm, "Assets/Textures/Procedural/FastNoise_Terrain_Normal.png", isNormal: true);

            Object.DestroyImmediate(aAlb);
            Object.DestroyImmediate(aNorm);
            Object.DestroyImmediate(tAlb);
            Object.DestroyImmediate(tNorm);

            asphaltAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(aAlbPath);
            asphaltNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(aNormPath);
            terrainAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(tAlbPath);
            terrainNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(tNormPath);
        }

        private static string SavePng(Texture2D tex, string path, bool isNormal)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return path;
        }

        private static BikeStats CreateOrLoadBikePreset(string path, string id, string name, int cost, float topSpeed, float latSpeed, float nitroBonus)
        {
            var existing = AssetDatabase.LoadAssetAtPath<BikeStats>(path);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<BikeStats>();
            asset.bikeId = id;
            asset.displayName = name;
            asset.unlockCostCredits = cost;
            asset.topSpeedKmh = topSpeed;
            asset.lateralSpeed = latSpeed;
            asset.nitroBonusSpeedKmh = nitroBonus;
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material CreateOrUpdateMaterial(string path, Shader shader, Texture2D albedo, Texture2D normal, Color color, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildFppBike(
            Material bodyMat,
            Material accentMat,
            Material glassMat,
            out BikeController bikeCtrl,
            out BikeCameraFPP bikeCam,
            out BikeAudio bikeAudio,
            out DiegeticDashUI dashUI)
        {
            var bikeGo = new GameObject("PlayerBike");
            var col = bikeGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.84f, 1.35f, 1.9f);
            col.center = new Vector3(0f, 0.72f, 0f);

            var rb = bikeGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            bikeCtrl = bikeGo.AddComponent<BikeController>();
            bikeAudio = bikeGo.AddComponent<BikeAudio>();

            var pivotGo = new GameObject("CockpitPivot");
            pivotGo.transform.SetParent(bikeGo.transform, false);
            bikeCtrl.cockpitPivot = pivotGo.transform;

            // FPP Camera (helmet eye height)
            var camGo = new GameObject("FPP_Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(pivotGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.38f, -0.18f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 900f;
            camGo.AddComponent<AudioListener>();
            bikeCam = camGo.AddComponent<BikeCameraFPP>();

            // Stylized procedural sportbike cockpit
            AddPart("FuelTank", pivotGo.transform, PrimitiveType.Cube, new Vector3(0f, 0.88f, 0.25f), new Vector3(0.42f, 0.24f, 0.65f), Vector3.zero, accentMat);
            AddPart("FrontCowl", pivotGo.transform, PrimitiveType.Cube, new Vector3(0f, 1.02f, 0.68f), new Vector3(0.56f, 0.26f, 0.42f), new Vector3(14f, 0f, 0f), bodyMat);
            AddPart("Windshield", pivotGo.transform, PrimitiveType.Cube, new Vector3(0f, 1.21f, 0.72f), new Vector3(0.44f, 0.26f, 0.04f), new Vector3(-34f, 0f, 0f), glassMat);
            AddPart("HandlebarLeft", pivotGo.transform, PrimitiveType.Cylinder, new Vector3(-0.34f, 1.06f, 0.48f), new Vector3(0.036f, 0.18f, 0.036f), new Vector3(0f, 0f, 82f), bodyMat);
            AddPart("HandlebarRight", pivotGo.transform, PrimitiveType.Cylinder, new Vector3(0.34f, 1.06f, 0.48f), new Vector3(0.036f, 0.18f, 0.036f), new Vector3(0f, 0f, -82f), bodyMat);
            AddPart("MirrorLeft", pivotGo.transform, PrimitiveType.Cube, new Vector3(-0.44f, 1.20f, 0.66f), new Vector3(0.16f, 0.08f, 0.04f), new Vector3(0f, -15f, 0f), bodyMat);
            AddPart("MirrorRight", pivotGo.transform, PrimitiveType.Cube, new Vector3(0.44f, 1.20f, 0.66f), new Vector3(0.16f, 0.08f, 0.04f), new Vector3(0f, 15f, 0f), bodyMat);

            // Diegetic World-Space LCD Cluster mounted on the triple-tree
            var dashGo = new GameObject("DiegeticDashCanvas");
            dashGo.transform.SetParent(pivotGo.transform, false);
            dashGo.transform.localPosition = new Vector3(0f, 1.09f, 0.54f);
            dashGo.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            dashGo.transform.localScale = Vector3.one * 0.0016f;

            var dashCanvas = dashGo.AddComponent<Canvas>();
            dashCanvas.renderMode = RenderMode.WorldSpace;
            var dashRt = dashGo.GetComponent<RectTransform>();
            dashRt.sizeDelta = new Vector2(180f, 90f);

            var bg = dashGo.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.06f, 0.09f, 0.94f);

            dashUI = dashGo.AddComponent<DiegeticDashUI>();
            dashUI.speedReadout = CreateUIText(dashGo.transform, "SpeedLCD", "000", 42, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0f, 6f), new Vector2(140f, 52f), new Color(0.32f, 0.96f, 1f));
            dashUI.gearReadout = CreateUIText(dashGo.transform, "GearLCD", "G1", 20, FontStyle.Bold, TextAnchor.UpperRight, new Vector2(-12f, -6f), new Vector2(60f, 28f), new Color(1f, 0.85f, 0.25f));

            var rpmGo = new GameObject("RpmFill");
            rpmGo.transform.SetParent(dashGo.transform, false);
            var rpmImg = rpmGo.AddComponent<Image>();
            rpmImg.type = Image.Type.Filled;
            rpmImg.fillMethod = Image.FillMethod.Horizontal;
            rpmImg.color = new Color(0.2f, 0.95f, 0.5f);
            var rpmRt = rpmGo.GetComponent<RectTransform>();
            rpmRt.anchorMin = new Vector2(0.08f, 0.12f);
            rpmRt.anchorMax = new Vector2(0.92f, 0.24f);
            rpmRt.offsetMin = Vector2.zero;
            rpmRt.offsetMax = Vector2.zero;
            dashUI.rpmBarFill = rpmImg;

            var nitroDotGo = new GameObject("NitroDot");
            nitroDotGo.transform.SetParent(dashGo.transform, false);
            var nitroDot = nitroDotGo.AddComponent<Image>();
            nitroDot.color = new Color(0.18f, 0.88f, 1f);
            var ndRt = nitroDotGo.GetComponent<RectTransform>();
            ndRt.anchorMin = new Vector2(0.08f, 0.72f);
            ndRt.anchorMax = new Vector2(0.22f, 0.90f);
            ndRt.offsetMin = Vector2.zero;
            ndRt.offsetMax = Vector2.zero;
            dashUI.nitroDot = nitroDot;

            return bikeGo;
        }

        private static HUDController BuildHudCanvas(GameManager gm)
        {
            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var hud = canvasGo.AddComponent<HUDController>();

            hud.scoreText = CreateAnchoredText(canvasGo.transform, "ScoreText", "0", 48, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(380f, 64f), Color.white);
            hud.comboText = CreateAnchoredText(canvasGo.transform, "ComboText", "", 28, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36f, -82f), new Vector2(380f, 44f), new Color(1f, 0.82f, 0.2f));
            hud.distanceText = CreateAnchoredText(canvasGo.transform, "DistanceText", "0 m", 34, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-36f, -26f), new Vector2(280f, 50f), Color.white);
            hud.biomeText = CreateAnchoredText(canvasGo.transform, "BiomeText", "SUNLIT COAST", 20, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-36f, -72f), new Vector2(320f, 34f), new Color(0.84f, 0.92f, 1f));
            hud.modeText = CreateAnchoredText(canvasGo.transform, "ModeText", "TWO-WAY • 2X ONCOMING", 18, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(460f, 34f), new Color(0.95f, 0.85f, 0.55f));
            hud.speedText = CreateAnchoredText(canvasGo.transform, "SpeedText", "90 km/h", 36, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(300f, 48f), Color.white);

            // Nitro Bar
            var barBgGo = new GameObject("NitroBarBg");
            barBgGo.transform.SetParent(canvasGo.transform, false);
            var bgImg = barBgGo.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.08f, 0.12f, 0.72f);
            var bgRt = barBgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.5f, 0f);
            bgRt.anchorMax = new Vector2(0.5f, 0f);
            bgRt.anchoredPosition = new Vector2(0f, 36f);
            bgRt.sizeDelta = new Vector2(360f, 18f);

            var fillGo = new GameObject("NitroFill");
            fillGo.transform.SetParent(barBgGo.transform, false);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.color = new Color(0.18f, 0.86f, 1f);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            hud.nitroFillBar = fillImg;

            // Oncoming Warning Indicator
            var warnText = CreateAnchoredText(canvasGo.transform, "OncomingWarning", "▲ ONCOMING TRAFFIC ▲", 30, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(460f, 46f), new Color(1f, 0.22f, 0.16f));
            warnText.gameObject.SetActive(false);
            hud.oncomingWarningObject = warnText.gameObject;

            // Near-Miss Popup
            var popup = CreateAnchoredText(canvasGo.transform, "NearMissPopup", "", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(540f, 56f), new Color(1f, 0.88f, 0.25f));
            popup.gameObject.SetActive(false);
            hud.nearMissPopupText = popup;

            // Pause Overlay
            var pauseGo = BuildOverlayPanel(canvasGo.transform, "PauseOverlay", new Color(0f, 0f, 0f, 0.58f));
            CreateAnchoredText(pauseGo.transform, "PauseTitle", "PAUSED\n\nPRESS [ESC] TO RESUME", 42, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 220f), Color.white);
            pauseGo.SetActive(false);
            hud.pauseOverlay = pauseGo;

            // Crash Overlay
            var crashGo = BuildOverlayPanel(canvasGo.transform, "CrashOverlay", new Color(0.12f, 0.02f, 0.02f, 0.72f));
            hud.crashSummaryText = CreateAnchoredText(crashGo.transform, "CrashSummary", "", 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 420f), Color.white);
            crashGo.SetActive(false);
            hud.crashOverlay = crashGo;

            return hud;
        }

        private static GameObject BuildOverlayPanel(Transform parent, string name, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return go;
        }

        private static void AddPart(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Text CreateUIText(Transform parent, string name, string content, int fontSize, FontStyle style, TextAnchor align, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = align;
            text.color = col;
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return text;
        }

        private static Text CreateAnchoredText(Transform parent, string name, string content, int fontSize, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.color = col;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return text;
        }

        private static void EnsureFolders()
        {
            string[] dirs = { "Assets/Data", "Assets/Materials", "Assets/Scenes", "Assets/Textures/Procedural" };
            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static void EnsureTrafficTag()
        {
            SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == "Traffic") return;
            }
            tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
            tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = "Traffic";
            tagManager.ApplyModifiedProperties();
        }
    }
}
#endif
