using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BridgeStunt.Editor
{
    /// <summary>
    /// v2.0 builder: generates procedural PBR materials/textures/sprites for all 5 worlds,
    /// constructs the truck with visual suspension struts + SpotLight headlights + 4-tire physics,
    /// wires LevelBuilder (50 deterministic levels), WeatherSystem (4 dynamic modes),
    /// Level Select (1-50) & Tire Picker (4 tires) UI, and exports a cache-busted WebGL build to ../docs.
    /// </summary>
    public static class WebGLBuilder
    {
        private const string GenDir = "Assets/Generated";
        private const string TexDir = GenDir + "/Textures";
        private const string MatDir = GenDir + "/Materials";
        private const string ScenePath = "Assets/Scenes/BridgeStunt.unity";
        private const string BuildVersion = "5.1.0";

        private class AssetRefs
        {
            public Material woodBridge;
            public Material metalDeck;
            public Material industrialDeck;
            public Material iceDeck;
            public Material glassBridge;
            public Material neonDeck;
            public Material hazardTrim;
            public Material neonEdge;
            public Material finishChecker;
            public Material barrel;
            public Material explosiveBarrel;
            public Material tire;
            public Material truckBody;
            public Material truckDark;
            public Material truckGlass;
            public Material chrome;
            public Material headlight;
            public Material taillight;
            public Material star;
            public Material cable;
            public Material checkpointAmber;
            public Material boostPad;
            public Material fireRing;
            public Material cloud;
            public Material rock;
            public Material skybox;
            public Material particleAlpha;
            public Material particleAdditive;
            public PhysicsMaterial gripPhys;
            public PhysicsMaterial icePhys;
            public PhysicsMaterial barrelPhys;
            public PhysicsMaterial truckPhys;
            public Mesh starMesh;
            public Sprite roundedRectSprite;
            public Sprite circleSprite;
            public Sprite arrowLeftSprite;
            public Sprite arrowRightSprite;
            public Sprite arrowUpSprite;
            public Sprite arrowDownSprite;
            public Sprite starIconSprite;
            public Font uiFont;

            // Blender Sculpted Truck & Tire Variants
            public Mesh truckChassisMesh;
            public Material[] truckChassisMats;
            public Mesh truckHeadlightsMesh;
            public Material truckHeadlightsMat;
            public Mesh truckTaillightsMesh;
            public Material truckTaillightsMat;
            public Mesh wheelRimMesh;
            public Material[] wheelRimMats;
            public Mesh tireSlickMesh, tireOffRoadMesh, tireSnowMesh, tireStuntMesh;
            public Material tireSlickMat, tireOffRoadMat, tireSnowMat, tireStuntMat;
            public Material chromeStudMat;
            public Material redPaintMat;
            public Material bluePaintMat;

            // Blender Sculpted Environment Kit
            public Mesh envBridgePlankMesh;
            public Material[] envBridgePlankMats;
            public Mesh envBridgeTowerMesh;
            public Material[] envBridgeTowerMats;
            public Mesh envArchGateMesh;
            public Material[] envArchGateMats;
            public Mesh envFuelBarrelMesh;
            public Material[] envFuelBarrelMats;
            public Mesh envExplosiveBarrelMesh;
            public Material[] envExplosiveBarrelMats;
            public Mesh envPendulumHammerMesh;
            public Material[] envPendulumHammerMats;
            public Mesh envBeaconPostMesh;
            public Material[] envBeaconPostMats;
            public Mesh envStarMesh;
            public Material[] envStarMats;

            // v5.0 Advanced Stunt Pack
            public Mesh advLaserGateMesh;
            public Material[] advLaserGateMats;
            public Mesh advLaserBeamsMesh;
            public Material advLaserBeamsMat;
            public Mesh advWindTurbineMesh;
            public Material[] advWindTurbineMats;
            public Mesh advTurbineBladesMesh;
            public Material[] advTurbineBladesMats;
            public Mesh advHydraulicBridgeMesh;
            public Material[] advHydraulicBridgeMats;
            public Mesh advNeonRampMesh;
            public Material[] advNeonRampMats;
        }

        [MenuItem("BridgeStunt/Build Scene Only")]
        public static void BuildSceneOnly()
        {
            EnsureDirs();
            ConfigureProject();
            var assets = GenerateAssets();
            BuildScene(assets);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WebGLBuilder] v5.0 Pro Physics + 60FPS Mobile + Advanced Blender Pack saved to " + ScenePath);
        }

        [MenuItem("BridgeStunt/Build All & Export WebGL")]
        public static void BuildAll()
        {
            try
            {
                BuildSceneOnly();
                ExportWebGL();
            }
            catch (Exception ex)
            {
                Debug.LogError("[WebGLBuilder] BuildAll failed: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void EnsureDirs()
        {
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static void ConfigureProject()
        {
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.08f;
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Physics.defaultSolverIterations = 10;
            Physics.defaultSolverVelocityIterations = 4;

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowDistance = 75f;
            QualitySettings.shadowCascades = 1;
            QualitySettings.pixelLightCount = 3;
            QualitySettings.antiAliasing = 2;
            QualitySettings.vSyncCount = 0;

            PlayerSettings.companyName = "UnityFreeCloud";
            PlayerSettings.productName = "SkyBridge Stunt 3D";
            PlayerSettings.bundleVersion = BuildVersion;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        private static AssetRefs GenerateAssets()
        {
            var r = new AssetRefs();
            r.uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (r.uiFont == null) r.uiFont = Font.CreateDynamicFontFromOSFont("Arial", 24);

            var woodTex = SaveTexture("WoodPlank_Albedo.png", MakeWoodTexture(256, 256), false, false, 4f);
            var woodNorm = SaveTexture("WoodPlank_Normal.png", MakeWoodNormal(256, 256), true, false, 4f);
            var metalTex = SaveTexture("MetalDeck_Albedo.png", MakeMetalDeckTexture(256, 256), false, false, 4f);
            var metalNorm = SaveTexture("MetalDeck_Normal.png", MakeMetalDeckNormal(256, 256), true, false, 4f);
            var hazardTex = SaveTexture("HazardTrim_Albedo.png", MakeHazardTexture(256, 64), false, false, 4f);
            var finishTex = SaveTexture("FinishChecker_Albedo.png", MakeCheckerTexture(256, 256, 8), false, false, 4f);
            var barrelTex = SaveTexture("Barrel_Albedo.png", MakeBarrelTexture(128, 256, new Color(0.84f, 0.15f, 0.12f), new Color(0.98f, 0.76f, 0.12f)), false, false, 2f);
            var expBarrelTex = SaveTexture("ExplosiveBarrel_Albedo.png", MakeBarrelTexture(128, 256, new Color(0.95f, 0.22f, 0.04f), new Color(1.0f, 0.92f, 0.12f)), false, false, 2f);
            var tireTex = SaveTexture("Tire_Albedo.png", MakeTireTexture(128, 128), false, false, 2f);
            var dotTex = SaveTexture("SoftDot.png", MakeSoftDotTexture(64), false, true, 0f);
            SaveTexture("RoundedRect.png", MakeRoundedRectTexture(128, 128, 24), false, true, 0f);
            SaveTexture("Circle.png", MakeCircleTexture(128), false, true, 0f);
            SaveTexture("ArrowLeft.png", MakeArrowTexture(128, -1, 0), false, true, 0f);
            SaveTexture("ArrowRight.png", MakeArrowTexture(128, 1, 0), false, true, 0f);
            SaveTexture("ArrowUp.png", MakeArrowTexture(128, 0, 1), false, true, 0f);
            SaveTexture("ArrowDown.png", MakeArrowTexture(128, 0, -1), false, true, 0f);
            SaveTexture("StarIcon.png", MakeStarIconTexture(96), false, true, 0f);

            r.roundedRectSprite = LoadSprite("Assets/Generated/Textures/RoundedRect.png", new Vector4(26, 26, 26, 26));
            r.circleSprite = LoadSprite("Assets/Generated/Textures/Circle.png", Vector4.zero);
            r.arrowLeftSprite = LoadSprite("Assets/Generated/Textures/ArrowLeft.png", Vector4.zero);
            r.arrowRightSprite = LoadSprite("Assets/Generated/Textures/ArrowRight.png", Vector4.zero);
            r.arrowUpSprite = LoadSprite("Assets/Generated/Textures/ArrowUp.png", Vector4.zero);
            r.arrowDownSprite = LoadSprite("Assets/Generated/Textures/ArrowDown.png", Vector4.zero);
            r.starIconSprite = LoadSprite("Assets/Generated/Textures/StarIcon.png", Vector4.zero);

            Shader std = Shader.Find("Standard");
            Shader sky = Shader.Find("Skybox/Procedural");
            Shader part = Shader.Find("Particles/Standard Unlit");
            if (part == null) part = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

            r.woodBridge = SaveMat("WoodBridgeMat.mat", std, m =>
            {
                m.mainTexture = woodTex;
                m.SetTexture("_BumpMap", woodNorm);
                m.SetFloat("_BumpScale", 0.7f);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Metallic", 0.04f);
                m.SetFloat("_Glossiness", 0.28f);
                m.mainTextureScale = new Vector2(1.5f, 1.0f);
            });

            r.metalDeck = SaveMat("MetalDeckMat.mat", std, m =>
            {
                m.mainTexture = metalTex;
                m.SetTexture("_BumpMap", metalNorm);
                m.SetFloat("_BumpScale", 0.55f);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Metallic", 0.58f);
                m.SetFloat("_Glossiness", 0.48f);
                m.mainTextureScale = new Vector2(3f, 3f);
            });

            r.industrialDeck = SaveMat("IndustrialDeckMat.mat", std, m =>
            {
                m.mainTexture = metalTex;
                m.color = new Color(0.76f, 0.72f, 0.66f);
                m.SetTexture("_BumpMap", metalNorm);
                m.SetFloat("_BumpScale", 0.75f);
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Metallic", 0.72f);
                m.SetFloat("_Glossiness", 0.42f);
                m.mainTextureScale = new Vector2(3f, 3f);
            });

            r.iceDeck = SaveMat("IceDeckMat.mat", std, m =>
            {
                m.color = new Color(0.66f, 0.90f, 1.0f);
                m.SetFloat("_Metallic", 0.18f);
                m.SetFloat("_Glossiness", 0.94f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.08f, 0.22f, 0.34f));
            });

            r.glassBridge = SaveMat("GlassBridgeMat.mat", std, m =>
            {
                m.color = new Color(0.45f, 0.85f, 0.98f, 0.66f);
                m.SetFloat("_Mode", 2f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
                m.SetFloat("_Metallic", 0.30f);
                m.SetFloat("_Glossiness", 0.96f);
            });

            r.neonDeck = SaveMat("NeonDeckMat.mat", std, m =>
            {
                m.mainTexture = metalTex;
                m.color = new Color(0.28f, 0.32f, 0.48f);
                m.SetFloat("_Metallic", 0.68f);
                m.SetFloat("_Glossiness", 0.68f);
                m.mainTextureScale = new Vector2(3f, 3f);
            });

            r.hazardTrim = SaveMat("HazardTrimMat.mat", std, m =>
            {
                m.mainTexture = hazardTex;
                m.SetFloat("_Metallic", 0.25f);
                m.SetFloat("_Glossiness", 0.4f);
                m.mainTextureScale = new Vector2(4f, 1f);
            });

            r.neonEdge = SaveMat("NeonEdgeMat.mat", std, m =>
            {
                m.color = new Color(0.14f, 0.92f, 1.0f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.10f, 0.90f, 1.0f) * 2.0f);
            });

            r.finishChecker = SaveMat("FinishCheckerMat.mat", std, m =>
            {
                m.mainTexture = finishTex;
                m.SetFloat("_Metallic", 0.1f);
                m.SetFloat("_Glossiness", 0.55f);
                m.mainTextureScale = new Vector2(3f, 2f);
            });

            r.barrel = SaveMat("BarrelMat.mat", std, m =>
            {
                m.mainTexture = barrelTex;
                m.SetFloat("_Metallic", 0.42f);
                m.SetFloat("_Glossiness", 0.52f);
            });

            r.explosiveBarrel = SaveMat("ExplosiveBarrelMat.mat", std, m =>
            {
                m.mainTexture = expBarrelTex;
                m.SetFloat("_Metallic", 0.48f);
                m.SetFloat("_Glossiness", 0.60f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.95f, 0.22f, 0.04f) * 0.55f);
            });

            r.tire = SaveMat("TireMat.mat", std, m =>
            {
                m.mainTexture = tireTex;
                m.SetFloat("_Metallic", 0.05f);
                m.SetFloat("_Glossiness", 0.18f);
            });

            r.truckBody = SaveMat("TruckBodyMat.mat", std, m =>
            {
                m.color = new Color(0.92f, 0.24f, 0.10f);
                m.SetFloat("_Metallic", 0.62f);
                m.SetFloat("_Glossiness", 0.78f);
            });

            r.truckDark = SaveMat("TruckDarkMat.mat", std, m =>
            {
                m.color = new Color(0.14f, 0.16f, 0.19f);
                m.SetFloat("_Metallic", 0.45f);
                m.SetFloat("_Glossiness", 0.38f);
            });

            r.truckGlass = SaveMat("TruckGlassMat.mat", std, m =>
            {
                m.color = new Color(0.14f, 0.26f, 0.38f);
                m.SetFloat("_Metallic", 0.85f);
                m.SetFloat("_Glossiness", 0.92f);
            });

            r.chrome = SaveMat("ChromeMat.mat", std, m =>
            {
                m.color = new Color(0.84f, 0.87f, 0.90f);
                m.SetFloat("_Metallic", 0.92f);
                m.SetFloat("_Glossiness", 0.88f);
            });

            r.headlight = SaveMat("HeadlightMat.mat", std, m =>
            {
                m.color = new Color(1f, 0.96f, 0.8f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.68f) * 2.4f);
            });

            r.taillight = SaveMat("TaillightMat.mat", std, m =>
            {
                m.color = new Color(0.85f, 0.1f, 0.08f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.75f, 0.06f, 0.05f));
            });

            r.star = SaveMat("StarMat.mat", std, m =>
            {
                m.color = new Color(1.0f, 0.84f, 0.14f);
                m.SetFloat("_Metallic", 0.82f);
                m.SetFloat("_Glossiness", 0.85f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.08f) * 1.45f);
            });

            r.cable = SaveMat("CableMat.mat", std, m =>
            {
                m.color = new Color(0.30f, 0.33f, 0.37f);
                m.SetFloat("_Metallic", 0.80f);
                m.SetFloat("_Glossiness", 0.62f);
            });

            r.checkpointAmber = SaveMat("CheckpointAmberMat.mat", std, m =>
            {
                m.color = new Color(1.0f, 0.62f, 0.08f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.0f, 0.56f, 0.06f) * 1.9f);
            });

            r.boostPad = SaveMat("BoostPadMat.mat", std, m =>
            {
                m.color = new Color(0.10f, 0.86f, 1.0f);
                m.SetFloat("_Metallic", 0.35f);
                m.SetFloat("_Glossiness", 0.75f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.08f, 0.82f, 1.0f) * 2.1f);
            });

            r.fireRing = SaveMat("FireRingMat.mat", std, m =>
            {
                m.color = new Color(1.0f, 0.42f, 0.05f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.0f, 0.48f, 0.04f) * 2.8f);
            });

            r.cloud = SaveMat("CloudMat.mat", std, m =>
            {
                m.color = new Color(0.97f, 0.98f, 1.0f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.08f);
            });

            r.rock = SaveMat("RockMat.mat", std, m =>
            {
                m.color = new Color(0.56f, 0.64f, 0.74f);
                m.SetFloat("_Metallic", 0.05f);
                m.SetFloat("_Glossiness", 0.16f);
            });

            r.skybox = SaveMat("SkyProcedural.mat", sky, m =>
            {
                m.SetFloat("_SunDisk", 2f);
                m.SetFloat("_SunSize", 0.032f);
                m.SetFloat("_AtmosphereThickness", 0.58f);
                m.SetColor("_SkyTint", new Color(0.30f, 0.62f, 0.98f));
                m.SetColor("_GroundColor", new Color(0.84f, 0.91f, 0.98f));
                m.SetFloat("_Exposure", 1.12f);
            });

            r.particleAlpha = SaveMat("ParticleAlphaMat.mat", part, m =>
            {
                m.mainTexture = dotTex;
                m.SetColor("_Color", Color.white);
                m.SetFloat("_Mode", 2f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
            });

            r.particleAdditive = SaveMat("ParticleAdditiveMat.mat", part, m =>
            {
                m.mainTexture = dotTex;
                m.SetColor("_Color", Color.white);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = 3001;
            });

            r.gripPhys = SavePhysMat("DeckGrip.physicMaterial", 0.90f, 0.95f, 0.0f);
            r.icePhys = SavePhysMat("IceSlip.physicMaterial", 0.12f, 0.14f, 0.02f);
            r.barrelPhys = SavePhysMat("Barrel.physicMaterial", 0.55f, 0.60f, 0.28f);
            r.truckPhys = SavePhysMat("TruckBody.physicMaterial", 0.30f, 0.35f, 0.05f);
            r.starMesh = SaveStarMesh(GenDir + "/StarMesh.asset");

            LoadBlenderPbrAssets(r, std);

            AssetDatabase.SaveAssets();
            return r;
        }

        private static void BuildScene(AssetRefs assets)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = assets.skybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.74f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.85f, 0.92f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.43f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.87f, 0.97f);
            RenderSettings.fogDensity = 0.0024f;

            var sunGo = new GameObject("Directional Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.28f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.04f;
            sunGo.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
            RenderSettings.sun = sun;

            var levelRootGo = new GameObject("LevelRoot");
            var truck = CreateOffRoadTruck(new Vector3(0f, 1.05f, 0f), assets);

            // Chase / Hood / Cinematic Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 420f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var followCam = camGo.AddComponent<FollowCameraController>();
            followCam.target = truck.transform;
            followCam.truck = truck;
            followCam.ResetCamera();

            // Shared Assets Palette + 50-Level Builder + Weather + Audio + GameManager
            var sysGo = new GameObject("GameSystems");
            var shared = sysGo.AddComponent<LevelSharedAssets>();
            shared.woodBridge = assets.woodBridge;
            shared.metalDeck = assets.metalDeck;
            shared.industrialDeck = assets.industrialDeck;
            shared.iceDeck = assets.iceDeck;
            shared.glassBridge = assets.glassBridge;
            shared.neonDeck = assets.neonDeck;
            shared.hazardTrim = assets.hazardTrim;
            shared.neonEdge = assets.neonEdge;
            shared.finishChecker = assets.finishChecker;
            shared.barrel = assets.barrel;
            shared.explosiveBarrel = assets.explosiveBarrel;
            shared.truckDark = assets.truckDark;
            shared.chrome = assets.chrome;
            shared.star = assets.star;
            shared.cable = assets.cable;
            shared.checkpointAmber = assets.checkpointAmber;
            shared.boostPad = assets.boostPad;
            shared.fireRing = assets.fireRing;
            shared.cloud = assets.cloud;
            shared.rock = assets.rock;
            shared.skybox = assets.skybox;
            shared.particleAlpha = assets.particleAlpha;
            shared.particleAdditive = assets.particleAdditive;
            shared.gripPhys = assets.gripPhys;
            shared.icePhys = assets.icePhys;
            shared.barrelPhys = assets.barrelPhys;
            shared.starMesh = assets.starMesh;
            shared.envBridgePlankMesh = assets.envBridgePlankMesh;
            shared.envBridgePlankMats = assets.envBridgePlankMats;
            shared.envBridgeTowerMesh = assets.envBridgeTowerMesh;
            shared.envBridgeTowerMats = assets.envBridgeTowerMats;
            shared.envArchGateMesh = assets.envArchGateMesh;
            shared.envArchGateMats = assets.envArchGateMats;
            shared.envFuelBarrelMesh = assets.envFuelBarrelMesh;
            shared.envFuelBarrelMats = assets.envFuelBarrelMats;
            shared.envExplosiveBarrelMesh = assets.envExplosiveBarrelMesh;
            shared.envExplosiveBarrelMats = assets.envExplosiveBarrelMats;
            shared.envPendulumHammerMesh = assets.envPendulumHammerMesh;
            shared.envPendulumHammerMats = assets.envPendulumHammerMats;
            shared.envBeaconPostMesh = assets.envBeaconPostMesh;
            shared.envBeaconPostMats = assets.envBeaconPostMats;
            shared.envStarMesh = assets.envStarMesh;
            shared.envStarMats = assets.envStarMats;
            shared.advLaserGateMesh = assets.advLaserGateMesh;
            shared.advLaserGateMats = assets.advLaserGateMats;
            shared.advLaserBeamsMesh = assets.advLaserBeamsMesh;
            shared.advLaserBeamsMat = assets.advLaserBeamsMat;
            shared.advWindTurbineMesh = assets.advWindTurbineMesh;
            shared.advWindTurbineMats = assets.advWindTurbineMats;
            shared.advTurbineBladesMesh = assets.advTurbineBladesMesh;
            shared.advTurbineBladesMats = assets.advTurbineBladesMats;
            shared.advHydraulicBridgeMesh = assets.advHydraulicBridgeMesh;
            shared.advHydraulicBridgeMats = assets.advHydraulicBridgeMats;
            shared.advNeonRampMesh = assets.advNeonRampMesh;
            shared.advNeonRampMats = assets.advNeonRampMats;

            var builder = sysGo.AddComponent<LevelBuilder>();
            builder.assets = shared;
            builder.levelRoot = levelRootGo.transform;

            var pool = sysGo.AddComponent<ParticlePool>();
            pool.additiveMat = assets.particleAdditive;
            pool.alphaMat = assets.particleAlpha;

            var audioSys = sysGo.AddComponent<ProceduralAudio>();
            audioSys.truck = truck;

            var weather = sysGo.AddComponent<WeatherSystem>();
            weather.sunLight = sun;
            weather.skyboxMat = assets.skybox;
            weather.truck = truck;
            weather.audioSystem = audioSys;
            weather.assets = shared;
            weather.rainParticles = CreateRainParticles(sysGo.transform, assets.particleAlpha);
            weather.snowParticles = CreateSnowParticles(sysGo.transform, assets.particleAlpha);

            var gm = sysGo.AddComponent<GameManager>();
            gm.truck = truck;
            gm.cameraController = followCam;
            gm.audioSystem = audioSys;
            gm.levelBuilder = builder;
            gm.weatherSystem = weather;

            // Real-time WebRTC P2P Multiplayer (PeerJS DataChannels)
            var netGo = new GameObject("NetworkSessionManager");
            var netMgr = netGo.AddComponent<NetworkSessionManager>();
            var remoteTruck = CreateRemoteTruck(new Vector3(2.2f, 1.05f, 0f), assets);
            var mpSync = sysGo.AddComponent<MultiplayerSyncController>();
            mpSync.net = netMgr;
            mpSync.gameManager = gm;
            mpSync.localTruck = truck;
            mpSync.remoteTruck = remoteTruck;
            mpSync.levelBuilder = builder;
            mpSync.weatherSystem = weather;
            mpSync.redPaintMat = assets.redPaintMat;
            mpSync.bluePaintMat = assets.bluePaintMat;
            gm.multiplayerSync = mpSync;

            var hud = BuildHudV2(assets, truck, gm, followCam, audioSys, weather);
            gm.hud = hud;
            var stunts = sysGo.AddComponent<StuntTracker>();
            stunts.truck = truck;
            stunts.gameManager = gm;
            stunts.hud = hud;
            gm.stuntTracker = stunts;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static OffRoadTruckController CreateOffRoadTruck(Vector3 spawnPos, AssetRefs assets)
        {
            var root = new GameObject("OffRoadTruck");
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1450f;
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.45f;

            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.56f, 0f);
            bodyCol.size = new Vector3(1.88f, 0.72f, 4.05f);
            bodyCol.sharedMaterial = assets.truckPhys;

            var visuals = new GameObject("Visuals").transform;
            visuals.SetParent(root.transform, false);

            // Mount sculpted Blender OffRoad_4x4.fbx rotated 180 deg Y so bull bar, grille & LEDs face +Z
            var fbxRoot = new GameObject("OffRoad_4x4_Model").transform;
            fbxRoot.SetParent(visuals, false);
            fbxRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var chassisGo = new GameObject("Chassis_Body");
            chassisGo.transform.SetParent(fbxRoot, false);
            chassisGo.AddComponent<MeshFilter>().sharedMesh = assets.truckChassisMesh;
            var chassisRend = chassisGo.AddComponent<MeshRenderer>();
            chassisRend.sharedMaterials = assets.truckChassisMats;

            var hlGo = new GameObject("Headlights_Front");
            hlGo.transform.SetParent(fbxRoot, false);
            hlGo.AddComponent<MeshFilter>().sharedMesh = assets.truckHeadlightsMesh;
            var hlRend = hlGo.AddComponent<MeshRenderer>();
            hlRend.sharedMaterial = assets.truckHeadlightsMat;

            var tlGo = new GameObject("Taillights_Rear");
            tlGo.transform.SetParent(fbxRoot, false);
            tlGo.AddComponent<MeshFilter>().sharedMesh = assets.truckTaillightsMesh;
            var tlRend = tlGo.AddComponent<MeshRenderer>();
            tlRend.sharedMaterial = assets.truckTaillightsMat;

            var spotL = CreateSpotLight(visuals, "SpotL", new Vector3(-0.66f, 0.62f, 2.15f));
            var spotR = CreateSpotLight(visuals, "SpotR", new Vector3(0.66f, 0.62f, 2.15f));
            var flameL = CreateNitroFlame(visuals, new Vector3(-0.46f, 0.28f, -2.30f), assets.particleAdditive);
            var flameR = CreateNitroFlame(visuals, new Vector3(0.46f, 0.28f, -2.30f), assets.particleAdditive);
            var dustL = CreateDustTrail(visuals, new Vector3(-0.98f, -0.25f, -1.45f), assets.particleAlpha);
            var dustR = CreateDustTrail(visuals, new Vector3(0.98f, -0.25f, -1.45f), assets.particleAlpha);

            // 4-wheel dynamic skid marks (TrailRenderer)
            var skidList = new List<TrailRenderer>();
            Vector3[] sPos = {
                new Vector3(-1.02f, -0.34f, 1.25f),
                new Vector3(1.02f, -0.34f, 1.25f),
                new Vector3(-1.02f, -0.34f, -1.25f),
                new Vector3(1.02f, -0.34f, -1.25f),
            };
            for (int si = 0; si < 4; si++)
            {
                var stGo = new GameObject("Skid_" + si);
                stGo.transform.SetParent(root.transform, false);
                stGo.transform.localPosition = sPos[si];
                var tr = stGo.AddComponent<TrailRenderer>();
                tr.time = 1.6f;
                tr.minVertexDistance = 0.25f;
                tr.startWidth = 0.34f;
                tr.endWidth = 0.28f;
                tr.emitting = false;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                if (assets.particleAlpha != null) tr.sharedMaterial = assets.particleAlpha;
                skidList.Add(tr);
            }

            var wcRoot = new GameObject("WheelColliders").transform;
            wcRoot.SetParent(root.transform, false);
            var wmRoot = new GameObject("WheelMeshes").transform;
            wmRoot.SetParent(root.transform, false);
            var strutsRoot = new GameObject("SuspensionStruts").transform;
            strutsRoot.SetParent(root.transform, false);

            var controller = root.AddComponent<OffRoadTruckController>();
            Vector3[] wPos =
            {
                new Vector3(-1.02f, 0.08f, 1.32f),
                new Vector3(1.02f, 0.08f, 1.32f),
                new Vector3(-1.02f, 0.08f, -1.32f),
                new Vector3(1.02f, 0.08f, -1.32f),
            };
            string[] wNames = { "FL", "FR", "RL", "RR" };
            var tireRends = new List<Renderer>();
            var tireMfs = new List<MeshFilter>();
            var rimRends = new List<Renderer>();
            var struts = new List<SuspensionStrutVisual>();
            var wcs = new WheelCollider[4];
            var wms = new Transform[4];

            for (int i = 0; i < 4; i++)
            {
                wcs[i] = CreateWheelCollider(wcRoot, "WC_" + wNames[i], wPos[i]);
                wms[i] = CreateWheelVisual(wmRoot, "Wheel_" + wNames[i], assets, tireRends, tireMfs, rimRends);

                var mount = new GameObject("Mount_" + wNames[i]).transform;
                mount.SetParent(root.transform, false);
                mount.localPosition = new Vector3(wPos[i].x * 0.56f, 0.34f, wPos[i].z);
                var strutGo = AddPart(strutsRoot, "Strut_" + wNames[i], PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.08f, 0.3f, 0.08f), assets.chrome);
                struts.Add(new SuspensionStrutVisual
                {
                    chassisMount = mount,
                    wheelCollider = wcs[i],
                    strutMesh = strutGo.transform,
                    baseRadius = 0.075f,
                });
            }

            controller.frontLeftCollider = wcs[0];
            controller.frontRightCollider = wcs[1];
            controller.rearLeftCollider = wcs[2];
            controller.rearRightCollider = wcs[3];
            controller.frontLeftMesh = wms[0];
            controller.frontRightMesh = wms[1];
            controller.rearLeftMesh = wms[2];
            controller.rearRightMesh = wms[3];
            controller.suspensionStruts = struts.ToArray();
            controller.tireRenderers = tireRends.ToArray();
            controller.tireMeshFilters = tireMfs.ToArray();
            controller.rimRenderers = rimRends.ToArray();
            controller.slickTireMesh = assets.tireSlickMesh;
            controller.offRoadTireMesh = assets.tireOffRoadMesh;
            controller.snowTireMesh = assets.tireSnowMesh;
            controller.stuntTireMesh = assets.tireStuntMesh;
            controller.slickTireMat = assets.tireSlickMat;
            controller.offRoadTireMat = assets.tireOffRoadMat;
            controller.snowTireMat = assets.tireSnowMat;
            controller.stuntTireMat = assets.tireStuntMat;
            controller.chassisBodyRenderer = chassisRend;
            controller.brakeLightRenderers = new[] { tlRend };
            controller.headlightRenderers = new[] { hlRend };
            controller.headlightSpots = new[] { spotL, spotR };
            controller.nitroFlames = new[] { flameL, flameR };
            controller.dustTrails = new[] { dustL, dustR };
            controller.skidTrails = skidList.ToArray();

            return controller;
        }

        private static Light CreateSpotLight(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.0f, 0.96f, 0.84f);
            l.intensity = 4.6f;
            l.range = 55f;
            l.spotAngle = 62f;
            l.enabled = false;
            return l;
        }

        private static WheelCollider CreateWheelCollider(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var wc = go.AddComponent<WheelCollider>();
            wc.mass = 28f;
            wc.radius = 0.48f;
            wc.wheelDampingRate = 0.25f;
            wc.suspensionDistance = 0.36f;
            wc.forceAppPointDistance = 0.14f;
            wc.suspensionSpring = new JointSpring { spring = 39500f, damper = 4750f, targetPosition = 0.5f };
            wc.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.38f, extremumValue = 1.48f, asymptoteSlip = 0.80f, asymptoteValue = 1.02f, stiffness = 1.85f };
            wc.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.24f, extremumValue = 1.40f, asymptoteSlip = 0.60f, asymptoteValue = 0.92f, stiffness = 1.75f };
            return wc;
        }


        private static RemoteTruckController CreateRemoteTruck(Vector3 spawnPos, AssetRefs assets)
        {
            var root = new GameObject("RemoteOffRoadTruck");
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.56f, 0f);
            bodyCol.size = new Vector3(1.88f, 0.72f, 4.05f);
            bodyCol.sharedMaterial = assets.truckPhys;

            var visuals = new GameObject("Visuals").transform;
            visuals.SetParent(root.transform, false);

            var fbxRoot = new GameObject("OffRoad_4x4_Model").transform;
            fbxRoot.SetParent(visuals, false);
            fbxRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var chassisGo = new GameObject("Chassis_Body");
            chassisGo.transform.SetParent(fbxRoot, false);
            chassisGo.AddComponent<MeshFilter>().sharedMesh = assets.truckChassisMesh;
            var chassisRend = chassisGo.AddComponent<MeshRenderer>();
            var blueMats = (Material[])assets.truckChassisMats.Clone();
            if (blueMats.Length > 1 && assets.bluePaintMat != null) blueMats[1] = assets.bluePaintMat;
            chassisRend.sharedMaterials = blueMats;

            var hlGo = new GameObject("Headlights_Front");
            hlGo.transform.SetParent(fbxRoot, false);
            hlGo.AddComponent<MeshFilter>().sharedMesh = assets.truckHeadlightsMesh;
            var hlRend = hlGo.AddComponent<MeshRenderer>();
            hlRend.sharedMaterial = assets.truckHeadlightsMat;

            var tlGo = new GameObject("Taillights_Rear");
            tlGo.transform.SetParent(fbxRoot, false);
            tlGo.AddComponent<MeshFilter>().sharedMesh = assets.truckTaillightsMesh;
            var tlRend = tlGo.AddComponent<MeshRenderer>();
            tlRend.sharedMaterial = assets.truckTaillightsMat;

            var spotL = CreateSpotLight(visuals, "SpotL", new Vector3(-0.66f, 0.62f, 2.15f));
            var spotR = CreateSpotLight(visuals, "SpotR", new Vector3(0.66f, 0.62f, 2.15f));
            spotL.enabled = false;
            spotR.enabled = false;
            var flameL = CreateNitroFlame(visuals, new Vector3(-0.46f, 0.28f, -2.30f), assets.particleAdditive);
            var flameR = CreateNitroFlame(visuals, new Vector3(0.46f, 0.28f, -2.30f), assets.particleAdditive);

            var wmRoot = new GameObject("WheelMeshes").transform;
            wmRoot.SetParent(root.transform, false);
            Vector3[] wPos =
            {
                new Vector3(-1.02f, -0.18f, 1.32f),
                new Vector3(1.02f, -0.18f, 1.32f),
                new Vector3(-1.02f, -0.18f, -1.32f),
                new Vector3(1.02f, -0.18f, -1.32f),
            };
            string[] wNames = { "FL", "FR", "RL", "RR" };
            var tireRends = new List<Renderer>();
            var tireMfs = new List<MeshFilter>();
            var rimRends = new List<Renderer>();
            var pivots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var piv = CreateWheelVisual(wmRoot, "RWheel_" + wNames[i], assets, tireRends, tireMfs, rimRends);
                piv.localPosition = wPos[i];
                pivots[i] = piv;
            }

            // World-space floating nameplate billboard
            var npRoot = new GameObject("Nameplate").transform;
            npRoot.SetParent(root.transform, false);
            npRoot.localPosition = new Vector3(0f, 2.38f, 0f);
            var tm = npRoot.gameObject.AddComponent<TextMesh>();
            tm.text = "PLAYER 2";
            tm.font = assets.uiFont;
            tm.fontSize = 48;
            tm.characterSize = 0.14f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.32f, 0.85f, 1.0f);
            var mr = npRoot.GetComponent<MeshRenderer>();
            if (assets.uiFont != null && assets.uiFont.material != null) mr.sharedMaterial = assets.uiFont.material;

            var rc = root.AddComponent<RemoteTruckController>();
            rc.chassisBodyRenderer = chassisRend;
            rc.brakeLightRenderers = new[] { tlRend };
            rc.headlightRenderers = new[] { hlRend };
            rc.headlightSpots = new[] { spotL, spotR };
            rc.nitroFlames = new[] { flameL, flameR };
            rc.wheelPivots = pivots;
            rc.tireRenderers = tireRends.ToArray();
            rc.tireMeshFilters = tireMfs.ToArray();
            rc.rimRenderers = rimRends.ToArray();
            rc.slickTireMesh = assets.tireSlickMesh;
            rc.offRoadTireMesh = assets.tireOffRoadMesh;
            rc.snowTireMesh = assets.tireSnowMesh;
            rc.stuntTireMesh = assets.tireStuntMesh;
            rc.slickTireMat = assets.tireSlickMat;
            rc.offRoadTireMat = assets.tireOffRoadMat;
            rc.snowTireMat = assets.tireSnowMat;
            rc.stuntTireMat = assets.tireStuntMat;
            rc.nameplateText = tm;
            rc.nameplateRoot = npRoot;

            root.SetActive(false);
            return rc;
        }

        private static Transform CreateWheelVisual(Transform parent, string name, AssetRefs assets, List<Renderer> tireRends, List<MeshFilter> tireMfs, List<Renderer> rimRends)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);

            var tire = new GameObject(name + "_Tire");
            tire.transform.SetParent(pivot, false);
            var tmf = tire.AddComponent<MeshFilter>();
            tmf.sharedMesh = assets.tireStuntMesh;
            var tr = tire.AddComponent<MeshRenderer>();
            tr.sharedMaterials = new[] { assets.tireStuntMat, assets.chromeStudMat };
            tireRends.Add(tr);
            tireMfs.Add(tmf);

            var rim = new GameObject(name + "_Rim");
            rim.transform.SetParent(pivot, false);
            rim.AddComponent<MeshFilter>().sharedMesh = assets.wheelRimMesh;
            var rr = rim.AddComponent<MeshRenderer>();
            rr.sharedMaterials = assets.wheelRimMats;
            rimRends.Add(rr);

            return pivot;
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static ParticleSystem CreateRainParticles(Transform parent, Material mat)
        {
            var go = new GameObject("RainFX");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(86f, 0f, 12f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 0.85f;
            main.startSpeed = 30f;
            main.startSize = 0.14f;
            main.maxParticles = 450;
            main.startColor = new Color(0.75f, 0.86f, 1.0f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 260f;
            em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(36f, 36f, 1f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 6.5f;
            return ps;
        }

        private static ParticleSystem CreateSnowParticles(Transform parent, Material mat)
        {
            var go = new GameObject("SnowFX");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 3.6f;
            main.startSpeed = 5.5f;
            main.startSize = 0.34f;
            main.maxParticles = 380;
            main.startColor = new Color(0.96f, 0.98f, 1.0f, 0.82f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 110f;
            em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(44f, 44f, 1f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateNitroFlame(Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject("NitroFlame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.22f;
            main.startSpeed = 9f;
            main.startSize = 0.34f;
            main.startColor = new Color(0.18f, 0.90f, 1.0f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 55f;
            em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.08f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateDustTrail(Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject("DustTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.55f;
            main.startSpeed = 1.6f;
            main.startSize = 0.55f;
            main.startColor = new Color(0.92f, 0.88f, 0.80f, 0.42f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 18f;
            em.enabled = false;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static HudController BuildHudV2(AssetRefs assets, OffRoadTruckController truck, GameManager gm, FollowCameraController followCam, ProceduralAudio audioSys, WeatherSystem weather)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeGo = new GameObject("SafeArea");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaFitter>();

            var hud = canvasGo.AddComponent<HudController>();
            hud.truck = truck;
            hud.gameManager = gm;
            hud.cameraController = followCam;
            hud.audioSystem = audioSys;
            hud.weatherSystem = weather;
            hud.canvasScaler = scaler;

            // --- TOP-LEFT: Speedometer & Nitro + Wind Alert ---
            var speedPanel = CreateUiPanel(safeRt, "SpeedPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(204f, 90f), new Color(0.06f, 0.12f, 0.22f, 0.78f), assets.roundedRectSprite);
            var spdTxt = CreateUiText(speedPanel, "SpeedVal", "0", 36, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, assets.uiFont);
            SetRect(spdTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -8f), new Vector2(106f, 42f));
            var unitTxt = CreateUiText(speedPanel, "Unit", "KM/H", 12, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 1f), assets.uiFont);
            SetRect(unitTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -45f), new Vector2(68f, 16f));
            var gearTxt = CreateUiText(speedPanel, "Gear", "N", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.22f), assets.uiFont);
            SetRect(gearTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -16f), new Vector2(52f, 34f));
            hud.speedFillBar = CreateBar(speedPanel, "SpeedBar", new Vector2(22f, -64f), new Vector2(160f, 7f), new Color(0.20f, 0.90f, 1.0f), assets.roundedRectSprite);
            hud.nitroFillBar = CreateBar(speedPanel, "NitroBar", new Vector2(22f, -76f), new Vector2(160f, 7f), new Color(0.96f, 0.66f, 0.14f), assets.roundedRectSprite);
            var assistTxt = CreateUiText(speedPanel, "Assist", "", 11, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.28f, 0.96f, 0.85f), assets.uiFont);
            SetRect(assistTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -45f), new Vector2(78f, 16f));
            hud.assistText = assistTxt;
            hud.speedValueText = spdTxt;
            hud.gearText = gearTxt;

            var windTxt = CreateUiText(safeRt, "WindAlert", "", 17, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.55f, 0.92f, 1.0f), assets.uiFont);
            SetRect(windTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -110f), new Vector2(200f, 26f));
            windTxt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.65f);
            hud.windText = windTxt;

            // --- TOP-CENTER: Stats + Meta Controls (LV / TIRE / WX) ---
            var statsPanel = CreateUiPanel(safeRt, "TopStats", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(368f, 102f), new Color(0.06f, 0.12f, 0.22f, 0.78f), assets.roundedRectSprite);
            hud.topStatsGroup = statsPanel;
            var starIconGo = new GameObject("StarIcon");
            starIconGo.transform.SetParent(statsPanel, false);
            var starIconImg = starIconGo.AddComponent<Image>();
            starIconImg.sprite = assets.starIconSprite;
            starIconImg.color = new Color(1f, 0.86f, 0.18f, 1f);
            starIconImg.raycastTarget = false;
            SetRect(starIconImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(22f, 22f));

            var starsTxt = CreateUiText(statsPanel, "Stars", "0/10", 19, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.22f), assets.uiFont);
            SetRect(starsTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -8f), new Vector2(80f, 28f));
            var timerTxt = CreateUiText(statsPanel, "Timer", "00:00", 21, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            SetRect(timerTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(100f, 28f));
            var barrelTxt = CreateUiText(statsPanel, "Barrels", "BR 0", 15, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.56f, 0.42f), assets.uiFont);
            SetRect(barrelTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -8f), new Vector2(88f, 28f));
            hud.progressFillBar = CreateBar(statsPanel, "ProgressBar", new Vector2(22f, -42f), new Vector2(324f, 7f), new Color(0.28f, 0.95f, 0.52f), assets.roundedRectSprite);
            hud.starsText = starsTxt;
            hud.timerText = timerTxt;
            hud.barrelsText = barrelTxt;

            var lvBtn = CreateMetaButton(statsPanel, "LevelBtn", "LV 1/50", new Vector2(-114f, -56f), new Vector2(104f, 34f), new Color(0.18f, 0.44f, 0.86f, 0.92f), assets);
            var tireBtn = CreateMetaButton(statsPanel, "TireBtn", "STUNT", new Vector2(0f, -56f), new Vector2(104f, 34f), new Color(0.86f, 0.46f, 0.12f, 0.92f), assets);
            var wxBtn = CreateMetaButton(statsPanel, "WeatherBtn", "SUN", new Vector2(114f, -56f), new Vector2(104f, 34f), new Color(0.16f, 0.62f, 0.68f, 0.92f), assets);
            hud.levelSelectBtn = lvBtn;
            hud.levelBtnLabel = lvBtn.GetComponentInChildren<Text>();
            hud.tireSelectBtn = tireBtn;
            hud.tireBtnLabel = tireBtn.GetComponentInChildren<Text>();
            hud.weatherBtn = wxBtn;
            hud.weatherBtnLabel = wxBtn.GetComponentInChildren<Text>();

            // --- TOP-RIGHT: Retry / CP / Cam / Mute ---
            var actions = CreateUiPanel(safeRt, "TopActions", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -14f), new Vector2(240f, 48f), new Color(0f, 0f, 0f, 0f), null);
            hud.retryBtn = CreateActionButton(actions, "RetryBtn", "RETRY", new Vector2(-4f, -2f), new Vector2(68f, 42f), new Color(0.86f, 0.24f, 0.20f, 0.90f), assets);
            hud.checkpointBtn = CreateActionButton(actions, "CpBtn", "CP", new Vector2(-78f, -2f), new Vector2(44f, 42f), new Color(0.12f, 0.58f, 0.42f, 0.90f), assets);
            var camBtn = CreateActionButton(actions, "CamBtn", "CAM", new Vector2(-128f, -2f), new Vector2(54f, 42f), new Color(0.16f, 0.34f, 0.56f, 0.90f), assets);
            var muteBtn = CreateActionButton(actions, "MuteBtn", "SFX", new Vector2(-188f, -2f), new Vector2(48f, 42f), new Color(0.18f, 0.24f, 0.34f, 0.90f), assets);
            hud.camBtn = camBtn;
            hud.camLabel = camBtn.GetComponentInChildren<Text>();
            hud.muteBtn = muteBtn;
            hud.muteLabel = muteBtn.GetComponentInChildren<Text>();

            var toastTxt = CreateUiText(safeRt, "Toast", "", 26, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.32f), assets.uiFont);
            SetRect(toastTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(440f, 40f));
            toastTxt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.65f);
            hud.toastText = toastTxt;

            // --- BOTTOM-LEFT: Multi-Touch Steering ---
            var leftGroup = CreateUiPanel(safeRt, "LeftControls", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 26f), new Vector2(228f, 108f), new Color(0f, 0f, 0f, 0f), null);
            hud.leftControlsGroup = leftGroup;
            hud.leftBtn = CreateHoldButton(leftGroup, "SteerLeft", "", 22, new Vector2(0f, 0f), new Vector2(104f, 104f), new Color(1f, 1f, 1f, 0.28f), new Color(0.25f, 0.82f, 1f, 0.84f), assets.circleSprite, assets.uiFont);
            AddIconOverlay(hud.leftBtn.transform, assets.arrowLeftSprite, Vector2.zero, new Vector2(54f, 54f));
            hud.rightBtn = CreateHoldButton(leftGroup, "SteerRight", "", 22, new Vector2(122f, 0f), new Vector2(104f, 104f), new Color(1f, 1f, 1f, 0.28f), new Color(0.25f, 0.82f, 1f, 0.84f), assets.circleSprite, assets.uiFont);
            AddIconOverlay(hud.rightBtn.transform, assets.arrowRightSprite, Vector2.zero, new Vector2(54f, 54f));

            // --- BOTTOM-RIGHT: Multi-Touch Pedals ---
            var rightGroup = CreateUiPanel(safeRt, "RightControls", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 26f), new Vector2(246f, 206f), new Color(0f, 0f, 0f, 0f), null);
            hud.rightControlsGroup = rightGroup;
            hud.brakeBtn = CreateHoldButton(rightGroup, "BrakeBtn", "BRAKE", 18, new Vector2(0f, 0f), new Vector2(108f, 104f), new Color(0.85f, 0.18f, 0.16f, 0.48f), new Color(1f, 0.22f, 0.18f, 0.92f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            hud.brakeBtn.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(0f, 14f);
            AddIconOverlay(hud.brakeBtn.transform, assets.arrowDownSprite, new Vector2(0f, -22f), new Vector2(28f, 26f));
            hud.gasBtn = CreateHoldButton(rightGroup, "GasBtn", "GAS", 22, new Vector2(124f, 0f), new Vector2(122f, 128f), new Color(0.14f, 0.72f, 0.34f, 0.50f), new Color(0.20f, 0.95f, 0.44f, 0.94f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            hud.gasBtn.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(0f, -18f);
            AddIconOverlay(hud.gasBtn.transform, assets.arrowUpSprite, new Vector2(0f, 26f), new Vector2(34f, 30f));
            hud.nitroBtn = CreateHoldButton(rightGroup, "NitroBtn", "NITRO", 20, new Vector2(124f, 138f), new Vector2(122f, 66f), new Color(0.95f, 0.56f, 0.08f, 0.54f), new Color(0.14f, 0.92f, 1.0f, 0.95f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            hud.handbrakeBtn = CreateHoldButton(rightGroup, "DriftBtn", "DRIFT", 17, new Vector2(0f, 114f), new Vector2(108f, 62f), new Color(0.18f, 0.36f, 0.68f, 0.54f), new Color(0.22f, 0.88f, 1.0f, 0.95f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            var flipBtn = CreateActionButton(safeRt, "FlipBtn", "FLIP", new Vector2(-22f, -72f), new Vector2(92f, 40f), new Color(0.96f, 0.62f, 0.12f, 0.95f), assets);
            SetRect(flipBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -72f), new Vector2(92f, 40f));
            flipBtn.gameObject.SetActive(false);
            hud.flipBtn = flipBtn;

            // --- LEVEL SELECT MODAL (50 LEVELS) ---
            BuildLevelSelectModal(safeRt, assets, hud);

            // --- TIRE PICKER MODAL (4 PHYSICAL TIRES) ---
            BuildTireModal(safeRt, assets, hud);

            // --- VICTORY OVERLAY ---
            var vic = CreateUiPanel(safeRt, "VictoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 310f), new Color(0.05f, 0.12f, 0.22f, 0.94f), assets.roundedRectSprite);
            var vicTitle = CreateUiText(vic, "Title", "LEVEL 1 CLEAR!", 36, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.22f), assets.uiFont);
            SetRect(vicTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(400f, 52f));
            var vicStats = CreateUiText(vic, "Stats", "TIME 00:00\nSTARS 0/10\nBARRELS 0", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            SetRect(vicStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(400f, 120f));
            var nextBtn = CreateMetaButton(vic, "NextBtn", "NEXT LEVEL", new Vector2(105f, -238f), new Vector2(175f, 48f), new Color(0.16f, 0.72f, 0.36f, 0.95f), assets);
            var lvListBtn = CreateMetaButton(vic, "LevelsBtn", "LEVELS", new Vector2(-42f, -238f), new Vector2(106f, 48f), new Color(0.18f, 0.44f, 0.86f, 0.95f), assets);
            var repBtn = CreateMetaButton(vic, "ReplayBtn", "REPLAY", new Vector2(-150f, -238f), new Vector2(94f, 48f), new Color(0.75f, 0.24f, 0.22f, 0.95f), assets);
            hud.victoryPanel = vic.gameObject;
            hud.victoryTitleText = vicTitle;
            hud.victoryStatsText = vicStats;
            hud.victoryNextBtn = nextBtn;
            hud.victoryLevelsBtn = lvListBtn;
            hud.victoryRetryBtn = repBtn;
            vic.gameObject.SetActive(false);

            return hud;
        }

        private static void BuildLevelSelectModal(RectTransform safeRt, AssetRefs assets, HudController hud)
        {
            var modal = CreateUiPanel(safeRt, "LevelSelectModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 420f), new Color(0.05f, 0.11f, 0.22f, 0.95f), assets.roundedRectSprite);
            modal.GetComponent<Image>().raycastTarget = true;
            var title = CreateUiText(modal, "Title", "SELECT LEVEL (1 - 50)", 26, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.22f), assets.uiFont);
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -14f), new Vector2(360f, 40f));
            var cStars = CreateUiText(modal, "CampaignStars", "CAMPAIGN STARS: 0/150", 16, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.65f, 0.92f, 1f), assets.uiFont);
            SetRect(cStars.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, -16f), new Vector2(240f, 36f));
            var closeBtn = CreateActionButton(modal, "CloseLevels", "X", new Vector2(-20f, -14f), new Vector2(54f, 38f), new Color(0.84f, 0.22f, 0.20f, 0.94f), assets);

            hud.levelModal = modal.gameObject;
            hud.closeLevelModalBtn = closeBtn;
            hud.campaignStarsText = cStars;

            string[] wNames = { "W1 SKY", "W2 IND", "W3 RAIN", "W4 ICE", "W5 NEON" };
            var tabs = new Button[5];
            for (int w = 0; w < 5; w++)
            {
                tabs[w] = CreateMetaButton(modal, $"WorldTab_{w}", wNames[w], new Vector2(-248f + w * 124f, -66f), new Vector2(114f, 38f), new Color(0.14f, 0.24f, 0.38f, 0.92f), assets);
            }
            hud.worldTabButtons = tabs;

            var cardBtns = new Button[10];
            var cardLabels = new Text[10];
            var cardSubs = new Text[10];
            var cardBgs = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                int col = i % 5;
                int row = i / 5;
                float x = -248f + col * 124f;
                float y = -132f - row * 124f;
                var go = new GameObject($"LvlCard_{i}");
                go.transform.SetParent(modal, false);
                var rt = go.AddComponent<RectTransform>();
                SetRect(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(112f, 108f));
                var bg = go.AddComponent<Image>();
                bg.sprite = assets.roundedRectSprite;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.12f, 0.20f, 0.32f, 0.94f);
                var btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;
                var numTxt = CreateUiText(rt, "Num", (i + 1).ToString(), 32, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
                SetRect(numTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(100f, 44f));
                var subTxt = CreateUiText(rt, "Sub", "---", 15, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.22f), assets.uiFont);
                SetRect(subTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(100f, 40f));
                cardBtns[i] = btn;
                cardLabels[i] = numTxt;
                cardSubs[i] = subTxt;
                cardBgs[i] = bg;
            }
            hud.levelCardButtons = cardBtns;
            hud.levelCardLabels = cardLabels;
            hud.levelCardSubLabels = cardSubs;
            hud.levelCardBgs = cardBgs;
            modal.gameObject.SetActive(false);
        }

        private static void BuildTireModal(RectTransform safeRt, AssetRefs assets, HudController hud)
        {
            var modal = CreateUiPanel(safeRt, "TireModal", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 320f), new Color(0.05f, 0.11f, 0.22f, 0.95f), assets.roundedRectSprite);
            modal.GetComponent<Image>().raycastTarget = true;
            var title = CreateUiText(modal, "Title", "SELECT TIRES (PHYSICS)", 25, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.22f), assets.uiFont);
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -14f), new Vector2(440f, 40f));
            var closeBtn = CreateActionButton(modal, "CloseTires", "X", new Vector2(-20f, -14f), new Vector2(54f, 38f), new Color(0.84f, 0.22f, 0.20f, 0.94f), assets);

            string[] titles = { "SLICK\nRACING", "OFF-ROAD\nMUD", "STUDDED\nSNOW", "ALL-TERRAIN\nSTUNT" };
            string[] descs =
            {
                "MAX DRY GRIP\n+SPEED\nSLIPS IN RAIN/ICE",
                "BEST RAIN & WOOD\nNO 30% PENALTY\nSOFT SUSPENSION",
                "BITES ICE/SNOW\nANTI-SLIDE STUDS\nBALANCED RAMP",
                "ALL-WEATHER\nBRIDGE BALANCE\nHIGH STABILITY",
            };
            Color[] accents =
            {
                new Color(0.95f, 0.28f, 0.18f),
                new Color(0.98f, 0.74f, 0.18f),
                new Color(0.32f, 0.90f, 1.0f),
                new Color(0.82f, 0.86f, 0.92f),
            };

            var btns = new Button[4];
            var bgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                float x = -216f + i * 144f;
                var go = new GameObject($"TireBtn_{i}");
                go.transform.SetParent(modal, false);
                var rt = go.AddComponent<RectTransform>();
                SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -18f), new Vector2(132f, 210f));
                var bg = go.AddComponent<Image>();
                bg.sprite = assets.roundedRectSprite;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.12f, 0.20f, 0.32f, 0.94f);
                var btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;

                var bar = CreateUiPanel(rt, "Accent", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(96f, 10f), accents[i], assets.roundedRectSprite);
                var tTxt = CreateUiText(rt, "Name", titles[i], 18, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
                SetRect(tTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(124f, 62f));
                var dTxt = CreateUiText(rt, "Desc", descs[i], 12, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.78f, 0.88f, 0.98f), assets.uiFont);
                SetRect(dTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(120f, 84f));
                btns[i] = btn;
                bgs[i] = bg;
            }
            hud.tireModal = modal.gameObject;
            hud.closeTireModalBtn = closeBtn;
            hud.tireButtons = btns;
            hud.tireButtonBgs = bgs;
            modal.gameObject.SetActive(false);
        }

        private static RectTransform CreateUiPanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetRect(rt, aMin, aMax, pivot, pos, size);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return rt;
        }

        private static Text CreateUiText(Transform parent, string name, string text, int size, FontStyle style, TextAnchor align, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private static Image CreateBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillCol, Sprite sprite)
        {
            var bg = CreateUiPanel(parent, name + "_BG", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, new Color(1f, 1f, 1f, 0.18f), sprite);
            var fillGo = new GameObject(name);
            fillGo.transform.SetParent(bg, false);
            var rt = fillGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = fillGo.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            img.color = fillCol;
            img.raycastTarget = false;
            return img;
        }

        private static Button CreateActionButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color col, AssetRefs assets)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetRect(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = assets.roundedRectSprite;
            img.type = Image.Type.Sliced;
            img.color = col;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var txt = CreateUiText(rt, "Label", label, 13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private static Button CreateMetaButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color col, AssetRefs assets)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = assets.roundedRectSprite;
            img.type = Image.Type.Sliced;
            img.color = col;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var txt = CreateUiText(rt, "Label", label, 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private static TouchButton CreateHoldButton(Transform parent, string name, string label, int fontSize, Vector2 pos, Vector2 size, Color normalCol, Color pressedCol, Sprite sprite, Font font, Vector2? anchor = null)
        {
            Vector2 a = anchor ?? Vector2.zero;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetRect(rt, a, a, a, pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.color = normalCol;
            img.raycastTarget = true;
            var tb = go.AddComponent<TouchButton>();
            tb.targetGraphic = img;
            tb.normalColor = normalCol;
            tb.pressedColor = pressedCol;
            var txt = CreateUiText(rt, "Label", label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, font);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            txt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.55f);
            return tb;
        }

        private static void AddIconOverlay(Transform parent, Sprite sprite, Vector2 offset, Vector2 size)
        {
            var go = new GameObject("Icon");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.raycastTarget = false;
            SetRect(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, size);
        }

        private static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void ExportWebGL()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            string docsPath = Path.Combine(repoRoot, "docs");
            if (Directory.Exists(docsPath)) Directory.Delete(docsPath, true);
            Directory.CreateDirectory(docsPath);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.WebGL, ScriptingImplementation.IL2CPP);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.template = "PROJECT:SkyBridge";
            PlayerSettings.WebGL.dataCaching = false; // Guarantees fresh v2.0 asset load on GitHub Pages

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = docsPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildSummary summary = report.summary;
            Debug.Log($"[WebGLBuilder] Build result={summary.result}, totalSize={summary.totalSize / (1024f * 1024f):F2} MB, time={summary.totalTime}");
            if (summary.result != BuildResult.Succeeded)
                throw new Exception($"WebGL build failed: {summary.result} (errors: {summary.totalErrors})");

            // Inject unique cache-busting token into index.html
            string indexPath = Path.Combine(docsPath, "index.html");
            string stamp = $"{BuildVersion}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            if (File.Exists(indexPath))
            {
                string html = File.ReadAllText(indexPath).Replace("__CACHE_VER__", stamp);
                File.WriteAllText(indexPath, html);
                Debug.Log("[WebGLBuilder] Injected cache-busting token: " + stamp);
            }

            File.WriteAllText(Path.Combine(docsPath, ".nojekyll"), string.Empty);

            const long maxBytes = 95L * 1024L * 1024L;
            string buildDir = Path.Combine(docsPath, "Build");
            if (Directory.Exists(buildDir))
            {
                foreach (var file in Directory.GetFiles(buildDir))
                {
                    var fi = new FileInfo(file);
                    Debug.Log($"[WebGLBuilder] Artifact: {fi.Name} = {fi.Length / (1024f * 1024f):F2} MB");
                    if (fi.Length >= maxBytes) throw new Exception($"Artifact {fi.Name} exceeds 95 MB limit!");
                }
            }
        }


        private static void LoadBlenderPbrAssets(AssetRefs r, Shader std)
        {
            const string bDir = "Assets/Art/BlenderModels";
            const string bTex = bDir + "/Textures";
            const string bMat = bDir + "/Materials";
            Directory.CreateDirectory(bMat);

            Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{bTex}/{name}");
            Material BMat(string matName, Action<Material> cfg)
            {
                string p = $"{bMat}/{matName}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(std); cfg(m); AssetDatabase.CreateAsset(m, p); }
                else { m.shader = std; cfg(m); EditorUtility.SetDirty(m); }
                return m;
            }
            Mesh FindMesh(GameObject root, string nodeName)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == nodeName)
                    {
                        var mf = t.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
                    }
                throw new Exception($"Missing mesh '{nodeName}' in {root.name}");
            }

            var truckFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{bDir}/OffRoad_4x4.fbx");
            var envFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{bDir}/Bridge_Environment_Pack.fbx");
            if (truckFbx == null || envFbx == null)
                throw new Exception("Blender FBX assets missing under Assets/Art/BlenderModels/!");

            var matSteelDark = BMat("BMat_SteelDark", m => { m.mainTexture = Tex("BrushedSteel_Albedo.png"); m.color = Color.white; m.SetFloat("_Metallic", 0.65f); m.SetFloat("_Glossiness", 0.52f); });
            var matCarPaint  = BMat("BMat_CarPaint",  m => { m.mainTexture = Tex("CarPaint_Albedo.png"); m.color = Color.white; m.SetFloat("_Metallic", 0.68f); m.SetFloat("_Glossiness", 0.80f); });
            var matCarBlue   = BMat("BMat_CarPaint_Blue", m => { m.mainTexture = Tex("CarPaint_Blue_Albedo.png"); m.color = Color.white; m.SetFloat("_Metallic", 0.72f); m.SetFloat("_Glossiness", 0.84f); });
            r.redPaintMat = matCarPaint;
            r.bluePaintMat = matCarBlue;
            var matGrille    = BMat("BMat_Grille",    m => { m.mainTexture = Tex("Chrome_Albedo.png"); m.color = new Color(0.62f, 0.66f, 0.70f); m.SetFloat("_Metallic", 0.88f); m.SetFloat("_Glossiness", 0.70f); });
            var matGlass     = BMat("BMat_Glass",     m => { m.color = new Color(0.08f, 0.16f, 0.26f); m.SetFloat("_Metallic", 0.86f); m.SetFloat("_Glossiness", 0.94f); });
            var matInterior  = BMat("BMat_Interior",  m => { m.color = new Color(0.14f, 0.14f, 0.16f); m.SetFloat("_Metallic", 0.06f); m.SetFloat("_Glossiness", 0.28f); });
            var matChrome    = BMat("BMat_Chrome",    m => { m.mainTexture = Tex("Chrome_Albedo.png"); m.color = Color.white; m.SetFloat("_Metallic", 0.94f); m.SetFloat("_Glossiness", 0.86f); });
            var matHead      = BMat("BMat_HeadLED",   m => { m.color = new Color(1f, 0.96f, 0.82f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.94f, 0.72f) * 2.2f); });
            var matTail      = BMat("BMat_TailLED",   m => { m.color = new Color(0.92f, 0.08f, 0.06f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.85f, 0.08f, 0.05f)); });

            r.chromeStudMat = matChrome;
            r.tireSlickMat   = BMat("BMat_Tire_Slick",   m => { m.mainTexture = Tex("Tire_Slick.png");   m.SetTexture("_BumpMap", Tex("Tire_Slick_N.png"));   m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", 0.05f); m.SetFloat("_Glossiness", 0.62f); });
            r.tireOffRoadMat = BMat("BMat_Tire_OffRoad", m => { m.mainTexture = Tex("Tire_OffRoad.png"); m.SetTexture("_BumpMap", Tex("Tire_OffRoad_N.png")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", 0.05f); m.SetFloat("_Glossiness", 0.24f); });
            r.tireSnowMat    = BMat("BMat_Tire_Snow",    m => { m.mainTexture = Tex("Tire_Snow.png");    m.SetTexture("_BumpMap", Tex("Tire_Snow_N.png"));    m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", 0.16f); m.SetFloat("_Glossiness", 0.42f); });
            r.tireStuntMat   = BMat("BMat_Tire_Stunt",   m => { m.mainTexture = Tex("Tire_Stunt.png");   m.SetTexture("_BumpMap", Tex("Tire_Stunt_N.png"));   m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", 0.08f); m.SetFloat("_Glossiness", 0.45f); });

            // Truck meshes (material slots match InspectAndExtractAll exact order)
            r.truckChassisMesh    = FindMesh(truckFbx, "Chassis_Body");
            r.truckChassisMats    = new[] { matSteelDark, matCarPaint, matGrille, matGlass, matInterior, matChrome };
            r.truckHeadlightsMesh = FindMesh(truckFbx, "Headlights_Front");
            r.truckHeadlightsMat  = matHead;
            r.truckTaillightsMesh = FindMesh(truckFbx, "Taillights_Rear");
            r.truckTaillightsMat  = matTail;
            r.wheelRimMesh        = FindMesh(truckFbx, "Wheel_FL_Rim");
            r.wheelRimMats        = new[] { matSteelDark, matChrome };
            r.tireSlickMesh       = FindMesh(truckFbx, "TireVariant_Slick");
            r.tireOffRoadMesh     = FindMesh(truckFbx, "TireVariant_OffRoad");
            r.tireSnowMesh        = FindMesh(truckFbx, "TireVariant_Snow");
            r.tireStuntMesh       = FindMesh(truckFbx, "TireVariant_Stunt");

            // Environment PBR materials
            var envWood   = BMat("EnvB_Wood",      m => { m.mainTexture = Tex("EnvWood_Albedo.png"); m.SetTexture("_BumpMap", Tex("EnvWood_Normal.png")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.85f); m.SetFloat("_Metallic", 0.04f); m.SetFloat("_Glossiness", 0.28f); });
            var envIron   = BMat("EnvB_Iron",      m => { m.mainTexture = Tex("EnvSteel_Albedo.png"); m.SetTexture("_BumpMap", Tex("EnvSteel_Normal.png")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.70f); m.SetFloat("_Metallic", 0.78f); m.SetFloat("_Glossiness", 0.54f); });
            var envStone  = BMat("EnvB_Stone",     m => { m.mainTexture = Tex("EnvStone_Albedo.png"); m.SetFloat("_Metallic", 0.04f); m.SetFloat("_Glossiness", 0.16f); });
            var envSpike  = BMat("EnvB_Spike",     m => { m.mainTexture = Tex("Chrome_Albedo.png"); m.color = new Color(0.82f, 0.85f, 0.88f); m.SetFloat("_Metallic", 0.92f); m.SetFloat("_Glossiness", 0.78f); });
            var envFuel   = BMat("EnvB_FuelDrum",  m => { m.mainTexture = Tex("EnvFuelDrum_Albedo.png"); m.SetFloat("_Metallic", 0.52f); m.SetFloat("_Glossiness", 0.56f); });
            var envExp    = BMat("EnvB_ExpDrum",   m => { m.mainTexture = Tex("EnvExpDrum_Albedo.png"); m.SetFloat("_Metallic", 0.55f); m.SetFloat("_Glossiness", 0.62f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.95f, 0.22f, 0.04f) * 0.45f); });
            var envCyan   = BMat("EnvB_LED_Cyan",  m => { m.color = new Color(0.12f, 0.90f, 1.0f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.10f, 0.90f, 1.0f) * 2.4f); });
            var envAmber  = BMat("EnvB_LED_Amber", m => { m.color = new Color(1.0f, 0.62f, 0.08f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1.0f, 0.56f, 0.06f) * 2.0f); });
            var envGold   = BMat("EnvB_GoldStar",  m => { m.color = new Color(1.0f, 0.84f, 0.14f); m.SetFloat("_Metallic", 0.88f); m.SetFloat("_Glossiness", 0.86f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.08f) * 1.5f); });

            // Environment meshes (material slots match InspectAndExtractAll exact order)
            r.envBridgePlankMesh     = FindMesh(envFbx, "Env_BridgePlank");
            r.envBridgePlankMats     = new[] { envWood, envIron, envSpike };
            r.envBridgeTowerMesh     = FindMesh(envFbx, "Env_BridgeTower");
            r.envBridgeTowerMats     = new[] { envStone, envIron, envSpike };
            r.envArchGateMesh        = FindMesh(envFbx, "Env_ArchGate");
            r.envArchGateMats        = new[] { envStone, envIron, envCyan };
            r.envFuelBarrelMesh      = FindMesh(envFbx, "Env_FuelBarrel");
            r.envFuelBarrelMats      = new[] { envFuel, envIron };
            r.envExplosiveBarrelMesh = FindMesh(envFbx, "Env_ExplosiveBarrel");
            r.envExplosiveBarrelMats = new[] { envExp, envIron };
            r.envPendulumHammerMesh  = FindMesh(envFbx, "Env_PendulumHammer");
            r.envPendulumHammerMats  = new[] { envExp, envIron, envSpike };
            r.envBeaconPostMesh      = FindMesh(envFbx, "Env_BeaconPost");
            r.envBeaconPostMats      = new[] { envStone, envIron, envAmber };
            r.envStarMesh            = FindMesh(envFbx, "Env_StarPickup");
            r.envStarMats            = new[] { envGold };

            // v5.0 Advanced Stunt Pack (Laser Gate, Wind Turbine, Hydraulic Bridge, Neon Ramp)
            var advFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{bDir}/Advanced_Stunt_Pack.fbx");
            if (advFbx != null)
            {
                var advSteel  = BMat("AdvB_Steel",  m => { m.color = new Color(0.20f, 0.24f, 0.30f); m.SetFloat("_Metallic", 0.82f); m.SetFloat("_Glossiness", 0.56f); });
                var advWhite  = BMat("AdvB_White",  m => { m.color = new Color(0.88f, 0.91f, 0.95f); m.SetFloat("_Metallic", 0.30f); m.SetFloat("_Glossiness", 0.65f); });
                var advHazard = BMat("AdvB_Hazard", m => { m.color = new Color(0.98f, 0.72f, 0.08f); m.SetFloat("_Metallic", 0.22f); m.SetFloat("_Glossiness", 0.50f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.98f, 0.66f, 0.05f) * 0.45f); });
                var advLaser  = BMat("AdvB_Laser",  m => { m.color = new Color(1.0f, 0.08f, 0.14f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1.0f, 0.08f, 0.16f) * 3.4f); });
                var advCyan   = BMat("AdvB_Cyan",   m => { m.color = new Color(0.10f, 0.90f, 1.0f); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.10f, 0.92f, 1.0f) * 2.8f); });

                r.advLaserGateMesh       = FindMesh(advFbx, "Adv_LaserGate");
                r.advLaserGateMats       = new[] { advSteel, advCyan, advHazard };
                r.advLaserBeamsMesh      = FindMesh(advFbx, "Adv_LaserBeams");
                r.advLaserBeamsMat       = advLaser;
                r.advWindTurbineMesh     = FindMesh(advFbx, "Adv_WindTurbine");
                r.advWindTurbineMats     = new[] { advWhite, advSteel, advHazard };
                r.advTurbineBladesMesh   = FindMesh(advFbx, "Adv_TurbineBlades");
                r.advTurbineBladesMats   = new[] { advWhite, advSteel, advLaser };
                r.advHydraulicBridgeMesh = FindMesh(advFbx, "Adv_HydraulicBridge");
                r.advHydraulicBridgeMats = new[] { advSteel, advHazard, advCyan };
                r.advNeonRampMesh        = FindMesh(advFbx, "Adv_NeonRamp");
                r.advNeonRampMats        = new[] { advSteel, advHazard, advCyan };
                Debug.Log("[WebGLBuilder] Loaded v5.0 Advanced_Stunt_Pack meshes cleanly!");
            }
            Debug.Log("[WebGLBuilder] Loaded all Blender PBR truck & environment meshes successfully!");
        }

        // --- Procedural Asset Helpers ---
        private static Texture2D SaveTexture(string fileName, Texture2D tex, bool isNormal, bool isSprite, float aniso)
        {
            string assetPath = TexDir + "/" + fileName;
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = isNormal ? TextureImporterType.NormalMap : (isSprite ? TextureImporterType.Sprite : TextureImporterType.Default);
                imp.wrapMode = isSprite ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.mipmapEnabled = !isSprite;
                imp.anisoLevel = Mathf.RoundToInt(aniso);
                imp.filterMode = FilterMode.Bilinear;
                if (isSprite && fileName.Contains("RoundedRect")) imp.spriteBorder = new Vector4(26, 26, 26, 26);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Sprite LoadSprite(string assetPath, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null && border != Vector4.zero) { imp.spriteBorder = border; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material SaveMat(string fileName, Shader shader, Action<Material> configure)
        {
            string path = MatDir + "/" + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); configure(mat); AssetDatabase.CreateAsset(mat, path); }
            else { mat.shader = shader; configure(mat); EditorUtility.SetDirty(mat); }
            return mat;
        }

        private static PhysicsMaterial SavePhysMat(string fileName, float dynF, float statF, float bounce)
        {
            string path = MatDir + "/" + fileName;
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null) { pm = new PhysicsMaterial(fileName); AssetDatabase.CreateAsset(pm, path); }
            pm.dynamicFriction = dynF;
            pm.staticFriction = statF;
            pm.bounciness = bounce;
            pm.frictionCombine = PhysicsMaterialCombine.Average;
            pm.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        private static Mesh SaveStarMesh(string assetPath)
        {
            int points = 5;
            float outerR = 0.78f, innerR = 0.34f, depth = 0.24f;
            var verts = new List<Vector3> { new Vector3(0f, 0f, depth), new Vector3(0f, 0f, -depth) };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();
            int ring = points * 2;
            for (int i = 0; i < ring; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / points;
                float rad = (i % 2 == 0) ? outerR : innerR;
                verts.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 0f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < ring; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % ring;
                tris.Add(0); tris.Add(b); tris.Add(a);
                tris.Add(1); tris.Add(a); tris.Add(b);
            }
            var mesh = new Mesh { name = "Star3DMesh" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Texture2D MakeWoodTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                int row = y / 64, ly = y % 64;
                bool seam = ly < 3 || ly > 61;
                for (int x = 0; x < w; x++)
                {
                    float g = Mathf.PerlinNoise(x * 0.045f + row * 7.3f, y * 0.28f) * 0.22f;
                    float tint = 0.85f + (row % 2) * 0.08f + g;
                    Color c = new Color(0.58f * tint, 0.36f * tint, 0.17f * tint, 1f);
                    if (seam) c *= 0.42f;
                    if ((x == 16 || x == w - 16) && (ly == 16 || ly == 48)) c = new Color(0.18f, 0.18f, 0.20f, 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeWoodNormal(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                int ly = y % 64;
                float ny = ly < 4 ? 0.2f : (ly > 60 ? 0.8f : 0.5f);
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, new Color(0.5f + (Mathf.PerlinNoise(x * 0.08f, y * 0.35f) - 0.5f) * 0.22f, ny, 1f, 1f));
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeMetalDeckTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.08f;
                    bool b = x < 4 || x > w - 5 || y < 4 || y > h - 5;
                    int gx = (x % 32) - 16, gy = (y % 32) - 16;
                    bool tr = (Mathf.Abs(gx) + Mathf.Abs(gy) < 6) && ((x / 32 + y / 32) % 2 == 0);
                    float v = (b ? 0.18f : (tr ? 0.34f : 0.25f)) + n;
                    tex.SetPixel(x, y, new Color(v * 0.92f, v * 0.98f, v * 1.08f, 1f));
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeMetalDeckNormal(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int gx = (x % 32) - 16, gy = (y % 32) - 16;
                    float bmp = (Mathf.Abs(gx) + Mathf.Abs(gy) < 6) ? 0.16f : 0f;
                    tex.SetPixel(x, y, new Color(0.5f + Mathf.Sign(gx) * bmp, 0.5f + Mathf.Sign(gy) * bmp, 1f, 1f));
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeHazardTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color yCol = new Color(0.98f, 0.78f, 0.10f, 1f), dCol = new Color(0.12f, 0.13f, 0.16f, 1f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, ((x + y) / 28) % 2 == 0 ? yCol : dCol);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCheckerTexture(int w, int h, int cells)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            int cw = w / cells, ch = h / cells;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, ((x / cw) + (y / ch)) % 2 == 0 ? new Color(0.96f, 0.96f, 0.96f) : new Color(0.10f, 0.12f, 0.15f));
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeBarrelTexture(int w, int h, Color bodyCol, Color bandCol)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color rim = new Color(0.18f, 0.18f, 0.20f, 1f);
            for (int y = 0; y < h; y++)
            {
                bool isRim = y < 14 || y > h - 14 || (y > h / 2 - 4 && y < h / 2 + 4);
                bool isBand = (y > 48 && y < 78) || (y > h - 78 && y < h - 48);
                Color c = isRim ? rim : (isBand ? bandCol : bodyCol);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeTireTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool groove = (y % 16 < 5) && ((x + (y / 16) * 10) % 24 < 18);
                    float v = groove ? 0.42f : 0.92f; // light neutral base so MaterialPropertyBlock tints cleanly
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeSoftDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRoundedRectTexture(int w, int h, int radius)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (w - 1) * 0.5f) - ((w - 1) * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (h - 1) * 0.5f) - ((h - 1) * 0.5f - radius));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.75f)));
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(c - Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) + 0.75f)));
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeArrowTexture(int size, int dirX, int dirY)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float rx = dirX != 0 ? u * dirX : v * dirY;
                    float ry = dirX != 0 ? Mathf.Abs(v) : Mathf.Abs(u);
                    bool inside = rx >= -0.58f && rx <= 0.68f && ry <= (0.68f - rx) * 0.58f;
                    tex.SetPixel(x, y, inside ? Color.white : clear);
                }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeStarIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size * 2f - 1f, py = (y + 0.5f) / size * 2f - 1f;
                    float ang = Mathf.Atan2(py, px) - Mathf.PI * 0.5f;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float sector = Mathf.PI / 5f;
                    float t = Mathf.Abs(Mathf.Repeat(ang + Mathf.PI * 2f, sector * 2f) - sector) / sector;
                    float alpha = Mathf.Clamp01((Mathf.Lerp(0.88f, 0.36f, t) - r) * 16f);
                    tex.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            tex.Apply();
            return tex;
        }
    }
}
