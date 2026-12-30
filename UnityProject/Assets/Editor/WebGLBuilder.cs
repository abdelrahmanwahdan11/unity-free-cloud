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
    /// Generates procedural PBR textures, materials, 3D star mesh, the complete
    /// Physics Off-Road & Bridge Stunt scene, and exports a GitHub Pages ready
    /// WebGL build directly into ../docs with .nojekyll.
    /// </summary>
    public static class WebGLBuilder
    {
        private const string GenDir = "Assets/Generated";
        private const string TexDir = GenDir + "/Textures";
        private const string MatDir = GenDir + "/Materials";
        private const string ScenePath = "Assets/Scenes/BridgeStunt.unity";
        private const string OutputDocsRel = "../docs";

        private class AssetBundleRefs
        {
            public Material woodBridge;
            public Material metalDeck;
            public Material hazardTrim;
            public Material finishChecker;
            public Material barrel;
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
            public Material cloud;
            public Material rock;
            public Material skybox;
            public Material particleAlpha;
            public Material particleAdditive;
            public PhysicsMaterial gripPhys;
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
        }

        [MenuItem("BridgeStunt/Build Scene Only")]
        public static void BuildSceneOnly()
        {
            EnsureDirectories();
            ConfigureProjectPhysicsAndQuality();
            var assets = GenerateAssets();
            BuildScene(assets);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WebGLBuilder] Scene generated successfully at " + ScenePath);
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

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static void ConfigureProjectPhysicsAndQuality()
        {
            Time.fixedDeltaTime = 0.02f;
            Time.maximumDeltaTime = 0.08f;
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;

            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowDistance = 95f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.pixelLightCount = 4;
            QualitySettings.antiAliasing = 2;
            QualitySettings.vSyncCount = 0;

            PlayerSettings.companyName = "UnityFreeCloud";
            PlayerSettings.productName = "SkyBridge Stunt 3D";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }

        private static AssetBundleRefs GenerateAssets()
        {
            var r = new AssetBundleRefs();

            // Fonts
            r.uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (r.uiFont == null) r.uiFont = Font.CreateDynamicFontFromOSFont("Arial", 24);

            // Textures
            var woodTex = SaveTexture("WoodPlank_Albedo.png", MakeWoodTexture(256, 256), false, false, 4f);
            var woodNorm = SaveTexture("WoodPlank_Normal.png", MakeWoodNormal(256, 256), true, false, 4f);
            var metalTex = SaveTexture("MetalDeck_Albedo.png", MakeMetalDeckTexture(256, 256), false, false, 4f);
            var metalNorm = SaveTexture("MetalDeck_Normal.png", MakeMetalDeckNormal(256, 256), true, false, 4f);
            var hazardTex = SaveTexture("HazardTrim_Albedo.png", MakeHazardTexture(256, 64), false, false, 4f);
            var finishTex = SaveTexture("FinishChecker_Albedo.png", MakeCheckerTexture(256, 256, 8), false, false, 4f);
            var barrelTex = SaveTexture("Barrel_Albedo.png", MakeBarrelTexture(128, 256), false, false, 2f);
            var tireTex = SaveTexture("Tire_Albedo.png", MakeTireTexture(128, 128), false, false, 2f);
            var dotTex = SaveTexture("SoftDot.png", MakeSoftDotTexture(64), false, true, 0f);
            var rectTex = SaveTexture("RoundedRect.png", MakeRoundedRectTexture(128, 128, 24), false, true, 0f);
            var circleTex = SaveTexture("Circle.png", MakeCircleTexture(128), false, true, 0f);

            r.roundedRectSprite = LoadOrCreateSprite("Assets/Generated/Textures/RoundedRect.png", new Vector4(26, 26, 26, 26));
            r.circleSprite = LoadOrCreateSprite("Assets/Generated/Textures/Circle.png", Vector4.zero);
            SaveTexture("ArrowLeft.png", MakeArrowTexture(128, -1, 0), false, true, 0f);
            SaveTexture("ArrowRight.png", MakeArrowTexture(128, 1, 0), false, true, 0f);
            SaveTexture("ArrowUp.png", MakeArrowTexture(128, 0, 1), false, true, 0f);
            SaveTexture("ArrowDown.png", MakeArrowTexture(128, 0, -1), false, true, 0f);
            SaveTexture("StarIcon.png", MakeStarIconTexture(96), false, true, 0f);
            r.arrowLeftSprite = LoadOrCreateSprite("Assets/Generated/Textures/ArrowLeft.png", Vector4.zero);
            r.arrowRightSprite = LoadOrCreateSprite("Assets/Generated/Textures/ArrowRight.png", Vector4.zero);
            r.arrowUpSprite = LoadOrCreateSprite("Assets/Generated/Textures/ArrowUp.png", Vector4.zero);
            r.arrowDownSprite = LoadOrCreateSprite("Assets/Generated/Textures/ArrowDown.png", Vector4.zero);
            r.starIconSprite = LoadOrCreateSprite("Assets/Generated/Textures/StarIcon.png", Vector4.zero);

            // Shaders
            Shader std = Shader.Find("Standard");
            Shader sky = Shader.Find("Skybox/Procedural");
            Shader part = Shader.Find("Particles/Standard Unlit");
            if (part == null) part = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

            // Materials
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

            r.hazardTrim = SaveMat("HazardTrimMat.mat", std, m =>
            {
                m.mainTexture = hazardTex;
                m.SetFloat("_Metallic", 0.25f);
                m.SetFloat("_Glossiness", 0.4f);
                m.mainTextureScale = new Vector2(4f, 1f);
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
                m.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.08f) * 1.35f);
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
                m.SetColor("_EmissionColor", new Color(1.0f, 0.56f, 0.06f) * 1.8f);
            });

            r.boostPad = SaveMat("BoostPadMat.mat", std, m =>
            {
                m.color = new Color(0.10f, 0.86f, 1.0f);
                m.SetFloat("_Metallic", 0.35f);
                m.SetFloat("_Glossiness", 0.75f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.08f, 0.82f, 1.0f) * 1.9f);
            });

            r.cloud = SaveMat("CloudMat.mat", std, m =>
            {
                m.color = new Color(0.97f, 0.98f, 1.0f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.08f);
            });

            r.rock = SaveMat("RockMat.mat", std, m =>
            {
                m.color = new Color(0.54f, 0.61f, 0.68f);
                m.SetFloat("_Metallic", 0.05f);
                m.SetFloat("_Glossiness", 0.16f);
            });

            r.skybox = SaveMat("SkyProcedural.mat", sky, m =>
            {
                m.SetFloat("_SunDisk", 2f); // High quality sun disk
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
                m.SetFloat("_Mode", 2f); // Fade
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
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

            // Physics Materials
            r.gripPhys = SavePhysMat("DeckGrip.physicMaterial", 0.90f, 0.95f, 0.0f);
            r.barrelPhys = SavePhysMat("Barrel.physicMaterial", 0.55f, 0.60f, 0.28f);
            r.truckPhys = SavePhysMat("TruckBody.physicMaterial", 0.30f, 0.35f, 0.05f);

            // 3D faceted 5-point Star mesh
            r.starMesh = SaveStarMesh(GenDir + "/StarMesh.asset");

            AssetDatabase.SaveAssets();
            return r;
        }

        private static void BuildScene(AssetBundleRefs assets)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Environment & Lighting
            RenderSettings.skybox = assets.skybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.74f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.85f, 0.92f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.43f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.74f, 0.85f, 0.96f);
            RenderSettings.fogDensity = 0.0028f;

            var sunGo = new GameObject("Directional Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.04f;
            sunGo.transform.rotation = Quaternion.Euler(44f, -34f, 0f);
            RenderSettings.sun = sun;

            var trackRoot = new GameObject("Track");
            var propsRoot = new GameObject("Props");
            var decorRoot = new GameObject("SkyDecor");

            // 1. Start Platform (z: -8..16, width 14, top y=0)
            CreateSolidDeck(trackRoot.transform, "StartPlatform", new Vector3(0f, -0.5f, 4f), new Vector3(14f, 1.0f, 24f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, true);
            CreateArchGate(trackRoot.transform, "StartArch", new Vector3(0f, 0f, 9f), 11.2f, 5.8f, assets.truckDark, assets.boostPad);
            PlaceBarrel(propsRoot.transform, new Vector3(4.8f, 0.525f, 11.5f), assets);
            PlaceBarrel(propsRoot.transform, new Vector3(4.8f, 0.525f, 12.6f), assets);
            PlaceBarrel(propsRoot.transform, new Vector3(-4.8f, 0.525f, 11.8f), assets);

            // Approach Ramp (z: 16..24, top y 0 -> 1.2)
            CreateSlopeDeck(trackRoot.transform, "ApproachRamp", new Vector3(0f, 0f, 16f), new Vector3(0f, 1.2f, 24f), 9.6f, 0.8f, assets.woodBridge, assets.hazardTrim, assets.gripPhys);
            CreateSolidDeck(trackRoot.transform, "Bridge1LandingStart", new Vector3(0f, 0.7f, 26f), new Vector3(10.0f, 1.0f, 4.0f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, false);

            // 2. Swinging Wooden Bridge 1 (16 HingeJoint planks, z: 28..60, top y=1.2)
            CreateSwingingBridge(trackRoot.transform, "SwingingBridge1", 28f, 1.2f, 16, 2.0f, 6.8f, 0.36f, 220f, 6800f, 920f, 12f, assets);

            // 3. Mid Island 1 (z: 60..88, top y=1.2) + Checkpoint 1 + 10-Barrel Pyramid Stunt Zone
            CreateSolidDeck(trackRoot.transform, "MidIsland1", new Vector3(0f, 0.7f, 74f), new Vector3(14f, 1.0f, 28f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, true);
            CreateCheckpointGate(trackRoot.transform, "Checkpoint1", 0, new Vector3(0f, 1.2f, 64f), 11.0f, assets);
            CreateBarrelPyramid(propsRoot.transform, new Vector3(0f, 1.2f, 75.5f), 3, assets);
            CreateBarrelPyramid(propsRoot.transform, new Vector3(-1.2f, 1.2f, 80.5f), 2, assets);
            CreateBarrelPyramid(propsRoot.transform, new Vector3(1.8f, 1.2f, 80.5f), 2, assets);

            // 4. Moving Sky Platform (gap z: 88..108, platform length 9m moves z: 92.8..103.2)
            CreateMovingPlatform(trackRoot.transform, "MovingSkyPlatform", new Vector3(0f, 0.9f, 92.8f), new Vector3(0f, 0.9f, 103.2f), new Vector3(8.4f, 0.6f, 9.2f), 6.4f, assets);

            // 5. Island 2 (z: 108..120, top y=1.2) + Checkpoint 2 + Giant Physics Seesaw (z: 120..140)
            CreateSolidDeck(trackRoot.transform, "Island2", new Vector3(0f, 0.7f, 114f), new Vector3(13.5f, 1.0f, 12f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, true);
            CreateCheckpointGate(trackRoot.transform, "Checkpoint2", 1, new Vector3(0f, 1.2f, 113f), 10.6f, assets);
            CreateSeesawPlank(trackRoot.transform, "BalanceSeesaw", new Vector3(0f, 0.975f, 130f), new Vector3(6.6f, 0.45f, 19.6f), assets);

            // 6. Island 3 (z: 140..170, top y=1.2) + Boost Pad + Barrel Bowling + Kicker Ramp (z: 168..176 -> y=2.1)
            CreateSolidDeck(trackRoot.transform, "Island3", new Vector3(0f, 0.7f, 155f), new Vector3(13.5f, 1.0f, 30f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, true);
            CreateBoostPad(trackRoot.transform, "BoostPad1", new Vector3(0f, 1.22f, 150f), new Vector3(4.2f, 0.08f, 6.2f), assets);
            CreateBarrelPyramid(propsRoot.transform, new Vector3(0f, 1.2f, 161f), 3, assets);
            CreateSlopeDeck(trackRoot.transform, "KickerRamp", new Vector3(0f, 1.2f, 168f), new Vector3(0f, 2.35f, 175.5f), 8.2f, 0.7f, assets.woodBridge, assets.hazardTrim, assets.gripPhys);

            // Catch deck after kicker (z: 175.5..182, top y=2.0)
            CreateSolidDeck(trackRoot.transform, "Bridge2LandingStart", new Vector3(0f, 1.5f, 178.75f), new Vector3(10.5f, 1.0f, 6.5f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, false);

            // 7. Swinging Wooden Bridge 2 (16 HingeJoint planks, z: 182..214, top y=2.0)
            CreateSwingingBridge(trackRoot.transform, "SwingingBridge2", 182f, 2.0f, 16, 2.0f, 6.3f, 0.36f, 195f, 6000f, 880f, 13f, assets);

            // 8. Finish Platform (z: 214..238, top y=2.0) + Checkered Pad + Grand Arch + Confetti
            CreateSolidDeck(trackRoot.transform, "FinishPlatform", new Vector3(0f, 1.5f, 226f), new Vector3(16f, 1.0f, 24f), assets.metalDeck, assets.hazardTrim, assets.gripPhys, true);
            var finishPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finishPad.name = "FinishCheckerPad";
            finishPad.transform.SetParent(trackRoot.transform, false);
            finishPad.transform.position = new Vector3(0f, 2.02f, 222f);
            finishPad.transform.localScale = new Vector3(11.6f, 0.06f, 6.2f);
            finishPad.GetComponent<Renderer>().sharedMaterial = assets.finishChecker;
            UnityEngine.Object.DestroyImmediate(finishPad.GetComponent<Collider>());

            CreateArchGate(trackRoot.transform, "FinishArch", new Vector3(0f, 2.0f, 222f), 12.2f, 6.6f, assets.truckDark, assets.star);
            PlaceBarrel(propsRoot.transform, new Vector3(-5.2f, 2.525f, 219f), assets);
            PlaceBarrel(propsRoot.transform, new Vector3(5.2f, 2.525f, 219f), assets);

            var finishZoneGo = new GameObject("FinishZone");
            finishZoneGo.transform.SetParent(trackRoot.transform, false);
            finishZoneGo.transform.position = new Vector3(0f, 4.2f, 222f);
            var finishBox = finishZoneGo.AddComponent<BoxCollider>();
            finishBox.isTrigger = true;
            finishBox.size = new Vector3(12f, 5f, 4.5f);
            var finishZone = finishZoneGo.AddComponent<FinishZone>();
            finishZone.confettiBursts = new[]
            {
                CreateConfetti(finishZoneGo.transform, new Vector3(-4.5f, 0.5f, 0f), assets.particleAlpha, new Color(1f, 0.78f, 0.12f)),
                CreateConfetti(finishZoneGo.transform, new Vector3(4.5f, 0.5f, 0f), assets.particleAlpha, new Color(0.18f, 0.88f, 1f)),
                CreateConfetti(finishZoneGo.transform, new Vector3(0f, 2.5f, 0.5f), assets.particleAlpha, new Color(0.95f, 0.28f, 0.35f)),
            };

            // 9. Ten Collectible Glowing Stars
            Vector3[] starPositions =
            {
                new Vector3(0f, 1.35f, 12f),
                new Vector3(-1.3f, 2.65f, 38f),
                new Vector3(1.3f, 2.65f, 50f),
                new Vector3(0f, 2.6f, 82.5f),
                new Vector3(0f, 2.75f, 98f),
                new Vector3(0f, 2.65f, 125f),
                new Vector3(0f, 2.75f, 135f),
                new Vector3(0f, 4.05f, 174f),
                new Vector3(-1.1f, 3.45f, 193f),
                new Vector3(1.1f, 3.45f, 205f),
            };
            var starsRoot = new GameObject("Stars");
            for (int i = 0; i < starPositions.Length; i++)
            {
                CreateStarPickup(starsRoot.transform, $"Star_{i + 1}", starPositions[i], assets);
            }

            // 10. Floating Sky Clouds & Distant Rock Pillars
            BuildSkyDecor(decorRoot.transform, assets);

            // 11. 4WD Off-Road Truck
            var truck = CreateOffRoadTruck(new Vector3(0f, 0.92f, 0f), assets);

            // 12. Chase Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 450f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var followCam = camGo.AddComponent<FollowCameraController>();
            followCam.target = truck.transform;
            followCam.truck = truck;
            followCam.ResetCamera();

            // 13. Systems: Audio & GameManager
            var sysGo = new GameObject("GameSystems");
            var audioSys = sysGo.AddComponent<ProceduralAudio>();
            audioSys.truck = truck;
            var gm = sysGo.AddComponent<GameManager>();
            gm.truck = truck;
            gm.cameraController = followCam;
            gm.audioSystem = audioSys;
            gm.initialSpawnPos = new Vector3(0f, 1.05f, 0f);
            gm.finishZ = 222f;
            gm.TotalStars = starPositions.Length;

            // 14. Responsive Touch HUD
            var hud = BuildResponsiveHud(assets, truck, gm, followCam, audioSys);
            gm.hud = hud;

            // Save scene & add to build settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void CreateSolidDeck(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat, PhysicsMaterial physMat, bool addCurbs)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = deckMat;
            go.GetComponent<Collider>().sharedMaterial = physMat;

            if (addCurbs)
            {
                float topY = center.y + size.y * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    curb.name = $"{name}_Curb_{(side < 0 ? "L" : "R")}";
                    curb.transform.SetParent(parent, false);
                    curb.transform.position = new Vector3(center.x + side * (size.x * 0.5f - 0.25f), topY + 0.18f, center.z);
                    curb.transform.localScale = new Vector3(0.45f, 0.36f, size.z);
                    curb.GetComponent<Renderer>().sharedMaterial = trimMat;
                    curb.GetComponent<Collider>().sharedMaterial = physMat;
                }
            }
        }

        private static void CreateSlopeDeck(Transform parent, string name, Vector3 startTop, Vector3 endTop, float width, float thickness, Material deckMat, Material trimMat, PhysicsMaterial physMat)
        {
            Vector3 diff = endTop - startTop;
            float len = diff.magnitude;
            float pitchRad = Mathf.Atan2(diff.y, diff.z);
            float pitchDeg = -pitchRad * Mathf.Rad2Deg;
            Vector3 midTop = (startTop + endTop) * 0.5f;
            Quaternion rot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 up = rot * Vector3.up;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.rotation = rot;
            go.transform.position = midTop - up * (thickness * 0.5f);
            go.transform.localScale = new Vector3(width, thickness, len + 0.3f);
            go.GetComponent<Renderer>().sharedMaterial = deckMat;
            go.GetComponent<Collider>().sharedMaterial = physMat;

            for (int side = -1; side <= 1; side += 2)
            {
                var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.name = $"{name}_Trim_{(side < 0 ? "L" : "R")}";
                curb.transform.SetParent(parent, false);
                curb.transform.rotation = rot;
                curb.transform.position = midTop + new Vector3(side * (width * 0.5f - 0.2f), 0.1f, 0f);
                curb.transform.localScale = new Vector3(0.35f, 0.26f, len + 0.25f);
                curb.GetComponent<Renderer>().sharedMaterial = trimMat;
                UnityEngine.Object.DestroyImmediate(curb.GetComponent<Collider>());
            }
        }

        private static void CreateSwingingBridge(Transform parent, string name, float startZ, float topY, int plankCount, float plankLen, float width, float thickness, float mass, float spring, float damper, float limitDeg, AssetBundleRefs assets)
        {
            var bridgeRoot = new GameObject(name);
            bridgeRoot.transform.SetParent(parent, false);

            float centerY = topY - thickness * 0.5f;
            float endZ = startZ + plankCount * plankLen;

            // Start & End fixed anchor blocks
            Rigidbody startAnchor = CreateAnchorBeam(bridgeRoot.transform, $"{name}_AnchorStart", new Vector3(0f, centerY, startZ - 0.25f), new Vector3(width + 0.4f, thickness + 0.25f, 0.5f), assets.cable);
            Rigidbody endAnchor = CreateAnchorBeam(bridgeRoot.transform, $"{name}_AnchorEnd", new Vector3(0f, centerY, endZ + 0.25f), new Vector3(width + 0.4f, thickness + 0.25f, 0.5f), assets.cable);

            // Tall suspension tower posts + overhead static steel cables
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * (width * 0.5f + 0.25f);
                CreateVisualTower(bridgeRoot.transform, new Vector3(px, topY + 1.6f, startZ), assets.truckDark);
                CreateVisualTower(bridgeRoot.transform, new Vector3(px, topY + 1.6f, endZ), assets.truckDark);

                // Side handrail cable
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rail.name = $"{name}_Cable_{(side < 0 ? "L" : "R")}";
                rail.transform.SetParent(bridgeRoot.transform, false);
                rail.transform.position = new Vector3(px, topY + 1.45f, (startZ + endZ) * 0.5f);
                rail.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                rail.transform.localScale = new Vector3(0.09f, (endZ - startZ) * 0.5f, 0.09f);
                rail.GetComponent<Renderer>().sharedMaterial = assets.cable;
                UnityEngine.Object.DestroyImmediate(rail.GetComponent<Collider>());
            }

            Rigidbody prevRb = startAnchor;
            for (int i = 0; i < plankCount; i++)
            {
                float z = startZ + (i + 0.5f) * plankLen;
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = $"{name}_Plank_{i:00}";
                plank.transform.SetParent(bridgeRoot.transform, false);
                plank.transform.position = new Vector3(0f, centerY, z);
                // Visual plank slightly shorter (0.06m gap) so planks read clearly as wooden slats
                plank.transform.localScale = new Vector3(width, thickness, plankLen - 0.05f);
                plank.GetComponent<Renderer>().sharedMaterial = assets.woodBridge;

                var col = plank.GetComponent<BoxCollider>();
                col.size = new Vector3(1f, 1f, plankLen / (plankLen - 0.05f)); // seamless wheel rolling
                col.sharedMaterial = assets.gripPhys;

                var rb = plank.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.linearDamping = 0.25f;
                rb.angularDamping = 3.0f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                // Keep planks aligned horizontally along X so they sway/dip naturally without twisting off
                rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;

                var hj = plank.AddComponent<HingeJoint>();
                hj.connectedBody = prevRb;
                hj.axis = Vector3.right;
                hj.autoConfigureConnectedAnchor = false;
                float localHalfZ = (plankLen * 0.5f) / (plankLen - 0.05f);
                hj.anchor = new Vector3(0f, 0f, -localHalfZ);
                if (i == 0)
                {
                    hj.connectedAnchor = new Vector3(0f, 0f, 0.5f); // front face of start anchor
                }
                else
                {
                    hj.connectedAnchor = new Vector3(0f, 0f, localHalfZ);
                }
                hj.enableCollision = false;
                hj.useLimits = true;
                hj.limits = new JointLimits { min = -limitDeg, max = limitDeg };
                hj.useSpring = true;
                hj.spring = new JointSpring { spring = spring, damper = damper, targetPosition = 0f };

                // Side decorative rope posts on every second plank (no collider)
                if (i % 2 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        post.name = "RopePost";
                        post.transform.SetParent(plank.transform, false);
                        post.transform.localPosition = new Vector3(side * 0.52f, 2.2f, 0f);
                        post.transform.localScale = new Vector3(0.025f, 4.0f, 0.08f);
                        post.GetComponent<Renderer>().sharedMaterial = assets.hazardTrim;
                        UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
                    }
                }

                prevRb = rb;

                if (i == plankCount - 1)
                {
                    var endJoint = plank.AddComponent<HingeJoint>();
                    endJoint.connectedBody = endAnchor;
                    endJoint.axis = Vector3.right;
                    endJoint.autoConfigureConnectedAnchor = false;
                    endJoint.anchor = new Vector3(0f, 0f, localHalfZ);
                    endJoint.connectedAnchor = new Vector3(0f, 0f, -0.5f); // back face of end anchor
                    endJoint.enableCollision = false;
                    endJoint.useLimits = true;
                    endJoint.limits = new JointLimits { min = -limitDeg, max = limitDeg };
                    endJoint.useSpring = true;
                    endJoint.spring = new JointSpring { spring = spring, damper = damper, targetPosition = 0f };
                }
            }
        }

        private static Rigidbody CreateAnchorBeam(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            return rb;
        }

        private static void CreateVisualTower(Transform parent, Vector3 pos, Material mat)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "BridgeTowerPost";
            p.transform.SetParent(parent, false);
            p.transform.position = pos;
            p.transform.localScale = new Vector3(0.32f, 1.8f, 0.32f);
            p.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(p.GetComponent<Collider>());
        }

        private static void CreateMovingPlatform(Transform parent, string name, Vector3 pointA, Vector3 pointB, Vector3 size, float cycleSec, AssetBundleRefs assets)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pointA;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = assets.metalDeck;
            go.GetComponent<Collider>().sharedMaterial = assets.gripPhys;

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var mp = go.AddComponent<MovingPlatform>();
            mp.pointA = pointA;
            mp.pointB = pointB;
            mp.cycleDuration = cycleSec;
            mp.topBoundsHalfExtents = new Vector3(size.x * 0.5f + 0.3f, 2f, size.z * 0.5f + 0.3f);

            // Bright hazard trim edges so player immediately reads it as a moving dock
            for (int side = -1; side <= 1; side += 2)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "MovingEdge";
                edge.transform.SetParent(go.transform, false);
                edge.transform.localPosition = new Vector3(side * 0.5f, 0.32f, 0f);
                edge.transform.localScale = new Vector3(0.06f, 0.48f, 1.0f);
                edge.GetComponent<Renderer>().sharedMaterial = assets.boostPad;
                UnityEngine.Object.DestroyImmediate(edge.GetComponent<Collider>());
            }
        }

        private static void CreateSeesawPlank(Transform parent, string name, Vector3 pivotPos, Vector3 size, AssetBundleRefs assets)
        {
            // Kinematic fulcrum pedestal visual directly below pivot
            var fulcrum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fulcrum.name = $"{name}_Fulcrum";
            fulcrum.transform.SetParent(parent, false);
            fulcrum.transform.position = pivotPos + new Vector3(0f, -0.55f, 0f);
            fulcrum.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            fulcrum.transform.localScale = new Vector3(0.75f, size.x * 0.52f, 0.75f);
            fulcrum.GetComponent<Renderer>().sharedMaterial = assets.hazardTrim;
            UnityEngine.Object.DestroyImmediate(fulcrum.GetComponent<Collider>());

            var anchorRb = CreateAnchorBeam(parent, $"{name}_Pivot", pivotPos + new Vector3(0f, -0.6f, 0f), new Vector3(0.4f, 0.4f, 0.4f), assets.cable);
            UnityEngine.Object.DestroyImmediate(anchorRb.GetComponent<Collider>());

            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = name;
            plank.transform.SetParent(parent, false);
            plank.transform.position = pivotPos;
            plank.transform.localScale = size;
            plank.GetComponent<Renderer>().sharedMaterial = assets.woodBridge;
            plank.GetComponent<Collider>().sharedMaterial = assets.gripPhys;

            var rb = plank.AddComponent<Rigidbody>();
            rb.mass = 750f;
            rb.linearDamping = 0.2f;
            rb.angularDamping = 2.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.constraints = RigidbodyConstraints.FreezePosition | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;

            var hj = plank.AddComponent<HingeJoint>();
            hj.connectedBody = anchorRb;
            hj.axis = Vector3.right;
            hj.anchor = Vector3.zero;
            hj.enableCollision = false;
            hj.useLimits = true;
            hj.limits = new JointLimits { min = -10.5f, max = 10.5f };
            hj.useSpring = true;
            hj.spring = new JointSpring { spring = 12000f, damper = 2200f, targetPosition = 0f };
        }

        private static void CreateBarrelPyramid(Transform parent, Vector3 baseCenter, int baseCount, AssetBundleRefs assets)
        {
            const float spacing = 0.70f;
            const float barrelH = 1.04f;
            for (int row = 0; row < baseCount; row++)
            {
                int count = baseCount - row;
                float y = baseCenter.y + 0.521f + row * (barrelH + 0.002f);
                float startX = baseCenter.x - (count - 1) * spacing * 0.5f;
                for (int c = 0; c < count; c++)
                {
                    PlaceBarrel(parent, new Vector3(startX + c * spacing, y, baseCenter.z), assets);
                }
            }
        }

        private static void PlaceBarrel(Transform parent, Vector3 pos, AssetBundleRefs assets)
        {
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "HazardBarrel";
            barrel.transform.SetParent(parent, false);
            barrel.transform.position = pos;
            barrel.transform.localScale = new Vector3(0.68f, 0.52f, 0.68f);
            barrel.GetComponent<Renderer>().sharedMaterial = assets.barrel;
            // Replace rounded CapsuleCollider with flat-ended convex MeshCollider so barrel pyramids stand solid until hit
            UnityEngine.Object.DestroyImmediate(barrel.GetComponent<Collider>());
            var mc = barrel.AddComponent<MeshCollider>();
            mc.sharedMesh = barrel.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
            mc.sharedMaterial = assets.barrelPhys;

            var rb = barrel.AddComponent<Rigidbody>();
            rb.mass = 12f;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            barrel.AddComponent<HazardBarrel>();
        }

        private static void CreateArchGate(Transform parent, string name, Vector3 basePos, float spanWidth, float height, Material pillarMat, Material glowMat)
        {
            var gate = new GameObject(name);
            gate.transform.SetParent(parent, false);
            gate.transform.position = basePos;

            for (int side = -1; side <= 1; side += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Pillar";
                p.transform.SetParent(gate.transform, false);
                p.transform.localPosition = new Vector3(side * spanWidth * 0.5f, height * 0.5f, 0f);
                p.transform.localScale = new Vector3(0.65f, height, 0.65f);
                p.GetComponent<Renderer>().sharedMaterial = pillarMat;

                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "GlowStrip";
                strip.transform.SetParent(gate.transform, false);
                strip.transform.localPosition = new Vector3(side * (spanWidth * 0.5f - 0.34f), height * 0.5f, 0f);
                strip.transform.localScale = new Vector3(0.10f, height * 0.85f, 0.32f);
                strip.GetComponent<Renderer>().sharedMaterial = glowMat;
                UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
            }

            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Crossbar";
            top.transform.SetParent(gate.transform, false);
            top.transform.localPosition = new Vector3(0f, height, 0f);
            top.transform.localScale = new Vector3(spanWidth + 1.2f, 0.72f, 0.82f);
            top.GetComponent<Renderer>().sharedMaterial = pillarMat;

            var banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.name = "GlowBanner";
            banner.transform.SetParent(gate.transform, false);
            banner.transform.localPosition = new Vector3(0f, height, -0.43f);
            banner.transform.localScale = new Vector3(spanWidth * 0.85f, 0.30f, 0.06f);
            banner.GetComponent<Renderer>().sharedMaterial = glowMat;
            UnityEngine.Object.DestroyImmediate(banner.GetComponent<Collider>());
        }

        private static void CreateCheckpointGate(Transform parent, string name, int index, Vector3 basePos, float spanWidth, AssetBundleRefs assets)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;

            var beacons = new List<Renderer>();
            for (int side = -1; side <= 1; side += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Post";
                p.transform.SetParent(go.transform, false);
                p.transform.localPosition = new Vector3(side * spanWidth * 0.5f, 1.8f, 0f);
                p.transform.localScale = new Vector3(0.45f, 3.6f, 0.45f);
                p.GetComponent<Renderer>().sharedMaterial = assets.truckDark;

                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Beacon";
                orb.transform.SetParent(go.transform, false);
                orb.transform.localPosition = new Vector3(side * spanWidth * 0.5f, 3.95f, 0f);
                orb.transform.localScale = Vector3.one * 0.72f;
                var r = orb.GetComponent<Renderer>();
                r.sharedMaterial = assets.checkpointAmber;
                UnityEngine.Object.DestroyImmediate(orb.GetComponent<Collider>());
                beacons.Add(r);
            }

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2.2f, 0f);
            trigger.size = new Vector3(spanWidth, 4.5f, 2.6f);

            var cp = go.AddComponent<CheckpointGate>();
            cp.checkpointIndex = index;
            cp.beaconRenderers = beacons.ToArray();
            cp.respawnOffset = new Vector3(0f, 1.0f, 0f);
        }

        private static void CreateBoostPad(Transform parent, string name, Vector3 pos, Vector3 size, AssetBundleRefs assets)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = assets.boostPad;
            var col = go.GetComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(1f, 8f, 1f);
            go.AddComponent<BoostPad>();
        }

        private static void CreateStarPickup(Transform parent, string name, Vector3 pos, AssetBundleRefs assets)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.starMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.star;
            go.transform.localScale = Vector3.one * 1.15f;

            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.25f;

            var star = go.AddComponent<CollectibleStar>();
            star.pickupBurst = CreateStarBurst(go.transform, assets.particleAdditive);
        }

        private static void BuildSkyDecor(Transform parent, AssetBundleRefs assets)
        {
            var rng = new System.Random(42);
            // Soft stylized cloud clusters beneath & flanking the track
            for (int i = 0; i < 28; i++)
            {
                float x = (float)(rng.NextDouble() * 200.0 - 100.0);
                if (Mathf.Abs(x) < 18f) x += x >= 0 ? 22f : -22f;
                float y = (float)(rng.NextDouble() * 24.0 - 20.0);
                float z = (float)(rng.NextDouble() * 310.0 - 30.0);

                var cloud = new GameObject($"Cloud_{i}");
                cloud.transform.SetParent(parent, false);
                cloud.transform.position = new Vector3(x, y, z);
                var drift = cloud.AddComponent<CloudDrift>();
                drift.driftSpeed = (float)(0.5 + rng.NextDouble() * 1.2);

                int puffs = 3 + rng.Next(3);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.transform.SetParent(cloud.transform, false);
                    puff.transform.localPosition = new Vector3((p - puffs * 0.5f) * 3.8f, (float)(rng.NextDouble() * 1.4 - 0.5), (float)(rng.NextDouble() * 2.4 - 1.2));
                    float s = (float)(4.2 + rng.NextDouble() * 4.5);
                    puff.transform.localScale = new Vector3(s * 1.45f, s * 0.62f, s);
                    puff.GetComponent<Renderer>().sharedMaterial = assets.cloud;
                    puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    UnityEngine.Object.DestroyImmediate(puff.GetComponent<Collider>());
                }
            }

            // Distant floating rock pillars for speed & parallax reference
            Vector3[] pillars =
            {
                new Vector3(-56f, -22f, 52f),
                new Vector3(64f, -26f, 78f),
                new Vector3(-68f, -18f, 128f),
                new Vector3(60f, -22f, 164f),
                new Vector3(-54f, -20f, 206f),
                new Vector3(66f, -24f, 232f),
            };
            for (int i = 0; i < pillars.Length; i++)
            {
                var isle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                isle.name = $"SkyIsland_{i}";
                isle.transform.SetParent(parent, false);
                isle.transform.position = pillars[i];
                float rad = 11f + (i % 3) * 4.5f;
                isle.transform.localScale = new Vector3(rad, rad * 0.52f, rad * 0.92f);
                isle.GetComponent<Renderer>().sharedMaterial = assets.rock;
                UnityEngine.Object.DestroyImmediate(isle.GetComponent<Collider>());
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = $"SkyIslandCap_{i}";
                cap.transform.SetParent(isle.transform, false);
                cap.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                cap.transform.localScale = new Vector3(0.95f, 0.14f, 0.95f);
                cap.GetComponent<Renderer>().sharedMaterial = assets.cloud;
                UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
            }
        }

        private static OffRoadTruckController CreateOffRoadTruck(Vector3 spawnPos, AssetBundleRefs assets)
        {
            var root = new GameObject("OffRoadTruck");
            root.transform.position = spawnPos;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1450f;
            rb.linearDamping = 0.04f;
            rb.angularDamping = 0.45f;

            // Main chassis collider
            var bodyCol = root.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.56f, 0f);
            bodyCol.size = new Vector3(1.88f, 0.72f, 4.05f);
            bodyCol.sharedMaterial = assets.truckPhys;

            var visuals = new GameObject("Visuals").transform;
            visuals.SetParent(root.transform, false);

            // Lower body tub
            AddPart(visuals, "LowerBody", PrimitiveType.Cube, new Vector3(0f, 0.44f, 0f), new Vector3(1.86f, 0.48f, 4.05f), assets.truckBody);
            // Sculpted front hood
            AddPart(visuals, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.72f, 1.15f), new Vector3(1.70f, 0.24f, 1.48f), assets.truckBody);
            // Cab roof & side pillars
            AddPart(visuals, "Cab", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.22f), new Vector3(1.60f, 0.62f, 1.55f), assets.truckDark);
            AddPart(visuals, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.04f, 0.55f), new Vector3(1.48f, 0.46f, 0.14f), assets.truckGlass, Quaternion.Euler(-22f, 0f, 0f));
            AddPart(visuals, "RearWindow", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.99f), new Vector3(1.42f, 0.36f, 0.10f), assets.truckGlass);
            // Roof light bar
            AddPart(visuals, "RoofBar", PrimitiveType.Cube, new Vector3(0f, 1.42f, 0.25f), new Vector3(1.22f, 0.10f, 0.16f), assets.truckDark);
            AddPart(visuals, "RoofLight", PrimitiveType.Cube, new Vector3(0f, 1.42f, 0.34f), new Vector3(1.06f, 0.08f, 0.05f), assets.headlight);
            // Bumpers & Rear Spoiler
            AddPart(visuals, "FrontBumper", PrimitiveType.Cube, new Vector3(0f, 0.34f, 2.08f), new Vector3(1.94f, 0.24f, 0.22f), assets.truckDark);
            AddPart(visuals, "RearBumper", PrimitiveType.Cube, new Vector3(0f, 0.34f, -2.08f), new Vector3(1.94f, 0.24f, 0.22f), assets.truckDark);
            AddPart(visuals, "RollCageL", PrimitiveType.Cylinder, new Vector3(-0.74f, 1.05f, -1.35f), new Vector3(0.08f, 0.55f, 0.08f), assets.chrome, Quaternion.Euler(35f, 0f, 0f));
            AddPart(visuals, "RollCageR", PrimitiveType.Cylinder, new Vector3(0.74f, 1.05f, -1.35f), new Vector3(0.08f, 0.55f, 0.08f), assets.chrome, Quaternion.Euler(35f, 0f, 0f));
            AddPart(visuals, "Spoiler", PrimitiveType.Cube, new Vector3(0f, 1.24f, -1.92f), new Vector3(1.75f, 0.09f, 0.38f), assets.truckBody);

            // Headlights
            AddPart(visuals, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.62f, 0.54f, 2.04f), new Vector3(0.38f, 0.16f, 0.06f), assets.headlight);
            AddPart(visuals, "HeadlightR", PrimitiveType.Cube, new Vector3(0.62f, 0.54f, 2.04f), new Vector3(0.38f, 0.16f, 0.06f), assets.headlight);

            // Taillights (dynamic brake emission)
            var tlL = AddPart(visuals, "TaillightL", PrimitiveType.Cube, new Vector3(-0.62f, 0.54f, -2.04f), new Vector3(0.42f, 0.16f, 0.06f), assets.taillight);
            var tlR = AddPart(visuals, "TaillightR", PrimitiveType.Cube, new Vector3(0.62f, 0.54f, -2.04f), new Vector3(0.42f, 0.16f, 0.06f), assets.taillight);

            // Twin Nitro Exhausts
            AddPart(visuals, "ExhaustL", PrimitiveType.Cylinder, new Vector3(-0.46f, 0.28f, -2.14f), new Vector3(0.14f, 0.18f, 0.14f), assets.chrome, Quaternion.Euler(90f, 0f, 0f));
            AddPart(visuals, "ExhaustR", PrimitiveType.Cylinder, new Vector3(0.46f, 0.28f, -2.14f), new Vector3(0.14f, 0.18f, 0.14f), assets.chrome, Quaternion.Euler(90f, 0f, 0f));
            var flameL = CreateNitroFlame(visuals, new Vector3(-0.46f, 0.28f, -2.30f), assets.particleAdditive);
            var flameR = CreateNitroFlame(visuals, new Vector3(0.46f, 0.28f, -2.30f), assets.particleAdditive);
            var dustL = CreateDustTrail(visuals, new Vector3(-0.98f, -0.25f, -1.45f), assets.particleAlpha);
            var dustR = CreateDustTrail(visuals, new Vector3(0.98f, -0.25f, -1.45f), assets.particleAlpha);

            // 4 WheelColliders + 4 Visual Wheels
            var wcRoot = new GameObject("WheelColliders").transform;
            wcRoot.SetParent(root.transform, false);
            var wmRoot = new GameObject("WheelMeshes").transform;
            wmRoot.SetParent(root.transform, false);

            var controller = root.AddComponent<OffRoadTruckController>();
            controller.frontLeftCollider = CreateWheelCollider(wcRoot, "WC_FL", new Vector3(-1.02f, 0.08f, 1.32f));
            controller.frontRightCollider = CreateWheelCollider(wcRoot, "WC_FR", new Vector3(1.02f, 0.08f, 1.32f));
            controller.rearLeftCollider = CreateWheelCollider(wcRoot, "WC_RL", new Vector3(-1.02f, 0.08f, -1.32f));
            controller.rearRightCollider = CreateWheelCollider(wcRoot, "WC_RR", new Vector3(1.02f, 0.08f, -1.32f));

            controller.frontLeftMesh = CreateWheelVisual(wmRoot, "WM_FL", assets);
            controller.frontRightMesh = CreateWheelVisual(wmRoot, "WM_FR", assets);
            controller.rearLeftMesh = CreateWheelVisual(wmRoot, "WM_RL", assets);
            controller.rearRightMesh = CreateWheelVisual(wmRoot, "WM_RR", assets);

            controller.brakeLightRenderers = new[] { tlL.GetComponent<Renderer>(), tlR.GetComponent<Renderer>() };
            controller.nitroFlames = new[] { flameL, flameR };
            controller.dustTrails = new[] { dustL, dustR };

            return controller;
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
            wc.suspensionDistance = 0.34f;
            wc.forceAppPointDistance = 0.15f;
            wc.suspensionSpring = new JointSpring
            {
                spring = 38000f,
                damper = 4400f,
                targetPosition = 0.5f,
            };
            wc.forwardFriction = new WheelFrictionCurve
            {
                extremumSlip = 0.4f,
                extremumValue = 1.45f,
                asymptoteSlip = 0.8f,
                asymptoteValue = 1.05f,
                stiffness = 1.65f,
            };
            wc.sidewaysFriction = new WheelFrictionCurve
            {
                extremumSlip = 0.25f,
                extremumValue = 1.35f,
                asymptoteSlip = 0.6f,
                asymptoteValue = 0.95f,
                stiffness = 1.55f,
            };
            return wc;
        }

        private static Transform CreateWheelVisual(Transform parent, string name, AssetBundleRefs assets)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);

            var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "Tire";
            tire.transform.SetParent(pivot, false);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(0.96f, 0.22f, 0.96f);
            tire.GetComponent<Renderer>().sharedMaterial = assets.tire;
            UnityEngine.Object.DestroyImmediate(tire.GetComponent<Collider>());

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Rim";
            rim.transform.SetParent(pivot, false);
            rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            rim.transform.localScale = new Vector3(0.56f, 0.235f, 0.56f);
            rim.GetComponent<Renderer>().sharedMaterial = assets.chrome;
            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());

            var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spoke.name = "Spoke";
            spoke.transform.SetParent(pivot, false);
            spoke.transform.localScale = new Vector3(0.49f, 0.14f, 0.50f);
            spoke.GetComponent<Renderer>().sharedMaterial = assets.truckBody;
            UnityEngine.Object.DestroyImmediate(spoke.GetComponent<Collider>());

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
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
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
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateStarBurst(Transform parent, Material mat)
        {
            var go = new GameObject("StarBurst");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.65f;
            main.startSpeed = 6.5f;
            main.startSize = 0.42f;
            main.startColor = new Color(1.0f, 0.86f, 0.22f, 1.0f);
            main.gravityModifier = 0.45f;
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.5f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateConfetti(Transform parent, Vector3 localPos, Material mat, Color color)
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 2.4f;
            main.startSpeed = 11f;
            main.startSize = 0.36f;
            main.startColor = color;
            main.gravityModifier = 0.9f;
            var em = ps.emission;
            em.rateOverTime = 45f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 32f;
            sh.radius = 0.4f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        private static HudController BuildResponsiveHud(AssetBundleRefs assets, OffRoadTruckController truck, GameManager gm, FollowCameraController followCam, ProceduralAudio audioSys)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("HUDCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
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
            hud.canvasScaler = scaler;

            // --- TOP-LEFT: Speedometer & Nitro Gauge ---
            var speedPanel = CreateUiPanel(safeRt, "SpeedPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(210f, 92f), new Color(0.06f, 0.12f, 0.22f, 0.72f), assets.roundedRectSprite);
            var spdTxt = CreateUiText(speedPanel, "SpeedVal", "0", 38, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, assets.uiFont);
            SetRect(spdTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(110f, 44f));
            var unitTxt = CreateUiText(speedPanel, "Unit", "KM/H", 13, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 1f), assets.uiFont);
            SetRect(unitTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -46f), new Vector2(70f, 18f));
            var gearTxt = CreateUiText(speedPanel, "Gear", "N", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.22f), assets.uiFont);
            SetRect(gearTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -16f), new Vector2(52f, 34f));

            var spdBar = CreateBar(speedPanel, "SpeedBar", new Vector2(24f, -65f), new Vector2(162f, 7f), new Color(0.20f, 0.90f, 1.0f), assets.roundedRectSprite);
            var nitroBar = CreateBar(speedPanel, "NitroBar", new Vector2(24f, -77f), new Vector2(162f, 7f), new Color(0.96f, 0.66f, 0.14f), assets.roundedRectSprite);

            hud.speedValueText = spdTxt;
            hud.gearText = gearTxt;
            hud.speedFillBar = spdBar;
            hud.nitroFillBar = nitroBar;

            // --- TOP-CENTER: Stars, Timer, Barrels & Course Progress ---
            var statsPanel = CreateUiPanel(safeRt, "TopStats", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(360f, 66f), new Color(0.06f, 0.12f, 0.22f, 0.72f), assets.roundedRectSprite);
            hud.topStatsGroup = statsPanel;
            var starIconGo = new GameObject("StarIcon");
            starIconGo.transform.SetParent(statsPanel, false);
            var starIconImg = starIconGo.AddComponent<Image>();
            starIconImg.sprite = assets.starIconSprite;
            starIconImg.color = new Color(1f, 0.86f, 0.18f, 1f);
            starIconImg.raycastTarget = false;
            SetRect(starIconImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -13f), new Vector2(24f, 24f));
            var starsTxt = CreateUiText(statsPanel, "Stars", "0/10", 20, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.22f), assets.uiFont);
            SetRect(starsTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -10f), new Vector2(82f, 30f));
            var timerTxt = CreateUiText(statsPanel, "Timer", "00:00", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            SetRect(timerTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(110f, 30f));
            var barrelTxt = CreateUiText(statsPanel, "Barrels", "BARRELS 0", 14, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.56f, 0.42f), assets.uiFont);
            SetRect(barrelTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -10f), new Vector2(110f, 30f));
            var progBar = CreateBar(statsPanel, "ProgressBar", new Vector2(18f, -48f), new Vector2(324f, 8f), new Color(0.28f, 0.95f, 0.52f), assets.roundedRectSprite);

            hud.starsText = starsTxt;
            hud.timerText = timerTxt;
            hud.barrelsText = barrelTxt;
            hud.progressFillBar = progBar;

            // --- TOP-RIGHT: Retry / Respawn / Cam / Mute ---
            var actions = CreateUiPanel(safeRt, "TopActions", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(228f, 52f), new Color(0f, 0f, 0f, 0f), null);
            hud.retryBtn = CreateActionButton(actions, "RetryBtn", "RETRY", new Vector2(-6f, -4f), new Vector2(68f, 44f), new Color(0.86f, 0.24f, 0.20f, 0.88f), assets);
            hud.checkpointBtn = CreateActionButton(actions, "CpBtn", "CP", new Vector2(-80f, -4f), new Vector2(44f, 44f), new Color(0.12f, 0.58f, 0.42f, 0.88f), assets);
            hud.camBtn = CreateActionButton(actions, "CamBtn", "CAM", new Vector2(-130f, -4f), new Vector2(48f, 44f), new Color(0.16f, 0.34f, 0.56f, 0.86f), assets);
            var muteBtn = CreateActionButton(actions, "MuteBtn", "SFX", new Vector2(-184f, -4f), new Vector2(44f, 44f), new Color(0.18f, 0.24f, 0.34f, 0.86f), assets);
            hud.muteBtn = muteBtn;
            hud.muteLabel = muteBtn.GetComponentInChildren<Text>();

            // Toast notification center
            var toastTxt = CreateUiText(safeRt, "Toast", "", 28, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.32f), assets.uiFont);
            SetRect(toastTxt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(420f, 44f));
            var toastShadow = toastTxt.gameObject.AddComponent<Shadow>();
            toastShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            toastShadow.effectDistance = new Vector2(2f, -2f);
            hud.toastText = toastTxt;

            // --- BOTTOM-LEFT: Left / Right Multi-Touch Steering ---
            var leftGroup = CreateUiPanel(safeRt, "LeftControls", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 28f), new Vector2(228f, 108f), new Color(0f, 0f, 0f, 0f), null);
            hud.leftControlsGroup = leftGroup;
            hud.leftBtn = CreateHoldButton(leftGroup, "SteerLeft", "", 22, new Vector2(0f, 0f), new Vector2(104f, 104f), new Color(1f, 1f, 1f, 0.28f), new Color(0.25f, 0.82f, 1f, 0.84f), assets.circleSprite, assets.uiFont);
            AddIconOverlay(hud.leftBtn.transform, assets.arrowLeftSprite, Vector2.zero, new Vector2(54f, 54f));
            hud.rightBtn = CreateHoldButton(leftGroup, "SteerRight", "", 22, new Vector2(122f, 0f), new Vector2(104f, 104f), new Color(1f, 1f, 1f, 0.28f), new Color(0.25f, 0.82f, 1f, 0.84f), assets.circleSprite, assets.uiFont);
            AddIconOverlay(hud.rightBtn.transform, assets.arrowRightSprite, Vector2.zero, new Vector2(54f, 54f));

            // --- BOTTOM-RIGHT: Brake/Rev, Gas, Nitro Multi-Touch ---
            var rightGroup = CreateUiPanel(safeRt, "RightControls", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 28f), new Vector2(246f, 206f), new Color(0f, 0f, 0f, 0f), null);
            hud.rightControlsGroup = rightGroup;
            hud.brakeBtn = CreateHoldButton(rightGroup, "BrakeBtn", "BRAKE", 18, new Vector2(0f, 0f), new Vector2(108f, 104f), new Color(0.85f, 0.18f, 0.16f, 0.48f), new Color(1f, 0.22f, 0.18f, 0.92f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            hud.brakeBtn.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(0f, 14f);
            AddIconOverlay(hud.brakeBtn.transform, assets.arrowDownSprite, new Vector2(0f, -22f), new Vector2(28f, 26f));
            hud.gasBtn = CreateHoldButton(rightGroup, "GasBtn", "GAS", 22, new Vector2(124f, 0f), new Vector2(122f, 128f), new Color(0.14f, 0.72f, 0.34f, 0.50f), new Color(0.20f, 0.95f, 0.44f, 0.94f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));
            hud.gasBtn.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(0f, -18f);
            AddIconOverlay(hud.gasBtn.transform, assets.arrowUpSprite, new Vector2(0f, 26f), new Vector2(34f, 30f));
            hud.nitroBtn = CreateHoldButton(rightGroup, "NitroBtn", "NITRO", 20, new Vector2(124f, 138f), new Vector2(122f, 66f), new Color(0.95f, 0.56f, 0.08f, 0.50f), new Color(0.14f, 0.92f, 1.0f, 0.95f), assets.roundedRectSprite, assets.uiFont, new Vector2(0f, 0f));

            // --- VICTORY OVERLAY ---
            var victoryPanel = CreateUiPanel(safeRt, "VictoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 300f), new Color(0.05f, 0.12f, 0.22f, 0.92f), assets.roundedRectSprite);
            var vicTitle = CreateUiText(victoryPanel, "Title", "FINISH!", 44, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.22f), assets.uiFont);
            SetRect(vicTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(360f, 60f));
            var vicStats = CreateUiText(victoryPanel, "Stats", "TIME 00:00\nSTARS 0/10\nBARRELS 0", 24, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, assets.uiFont);
            SetRect(vicStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(360f, 120f));
            var vicBtn = CreateActionButton(victoryPanel, "PlayAgainBtn", "PLAY AGAIN", new Vector2(0f, 0f), new Vector2(210f, 56f), new Color(0.16f, 0.72f, 0.36f, 0.95f), assets);
            SetRect((RectTransform)vicBtn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(210f, 56f));
            vicBtn.GetComponentInChildren<Text>().fontSize = 22;

            hud.victoryPanel = victoryPanel.gameObject;
            hud.victoryStatsText = vicStats;
            hud.victoryRetryBtn = vicBtn;
            victoryPanel.gameObject.SetActive(false);

            return hud;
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

        private static Button CreateActionButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color col, AssetBundleRefs assets)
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
            var sh = txt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return tb;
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
            if (Directory.Exists(docsPath))
            {
                Directory.Delete(docsPath, true);
            }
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
            PlayerSettings.WebGL.dataCaching = true;

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = docsPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            Debug.Log("[WebGLBuilder] Exporting WebGL build to " + docsPath + " ...");
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildSummary summary = report.summary;
            Debug.Log($"[WebGLBuilder] Build result={summary.result}, totalSize={summary.totalSize / (1024f * 1024f):F2} MB, time={summary.totalTime}");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"WebGL build failed with result: {summary.result} (errors: {summary.totalErrors})");
            }

            // Ensure GitHub Pages serves every asset directly without Jekyll filtering
            File.WriteAllText(Path.Combine(docsPath, ".nojekyll"), string.Empty);

            // Verify every file under docs/Build is strictly under 95 MB
            const long maxBytes = 95L * 1024L * 1024L;
            string buildDir = Path.Combine(docsPath, "Build");
            if (Directory.Exists(buildDir))
            {
                foreach (var file in Directory.GetFiles(buildDir))
                {
                    var fi = new FileInfo(file);
                    Debug.Log($"[WebGLBuilder] Artifact: {fi.Name} = {fi.Length / (1024f * 1024f):F2} MB");
                    if (fi.Length >= maxBytes)
                    {
                        throw new Exception($"Artifact {fi.Name} exceeds 95 MB GitHub limit!");
                    }
                }
            }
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
                if (isSprite && fileName.Contains("RoundedRect"))
                {
                    imp.spriteBorder = new Vector4(26, 26, 26, 26);
                }
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Sprite LoadOrCreateSprite(string assetPath, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null && border != Vector4.zero)
            {
                imp.spriteBorder = border;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Material SaveMat(string fileName, Shader shader, Action<Material> configure)
        {
            string path = MatDir + "/" + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                configure(mat);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
                configure(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static PhysicsMaterial SavePhysMat(string fileName, float dynF, float statF, float bounce)
        {
            string path = MatDir + "/" + fileName;
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm == null)
            {
                pm = new PhysicsMaterial(fileName);
                AssetDatabase.CreateAsset(pm, path);
            }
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
            float outerR = 0.78f;
            float innerR = 0.34f;
            float depth = 0.24f;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();

            // Front center (0) and Back center (1)
            verts.Add(new Vector3(0f, 0f, depth));
            uvs.Add(new Vector2(0.5f, 0.5f));
            verts.Add(new Vector3(0f, 0f, -depth));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int ringStart = 2;
            int ringCount = points * 2;
            for (int i = 0; i < ringCount; i++)
            {
                float ang = Mathf.PI * 0.5f + i * Mathf.PI / points;
                float r = (i % 2 == 0) ? outerR : innerR;
                verts.Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
            }

            for (int i = 0; i < ringCount; i++)
            {
                int a = ringStart + i;
                int b = ringStart + (i + 1) % ringCount;
                // Front face
                tris.Add(0); tris.Add(b); tris.Add(a);
                // Back face
                tris.Add(1); tris.Add(a); tris.Add(b);
            }

            var mesh = new Mesh { name = "Star3DMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Texture2D MakeWoodTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                int plankRow = y / 64;
                int localY = y % 64;
                bool seam = localY < 3 || localY > 61;
                for (int x = 0; x < w; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.045f + plankRow * 7.3f, y * 0.28f) * 0.22f
                                + Mathf.Sin((y + plankRow * 13) * 0.35f + Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 4f) * 0.04f;
                    float tint = 0.85f + (plankRow % 2) * 0.08f + grain;
                    Color c = new Color(0.58f * tint, 0.36f * tint, 0.17f * tint, 1f);
                    if (seam) c *= 0.42f;
                    // Bolt dots near edges
                    if ((x == 16 || x == w - 16) && (localY == 16 || localY == 48)) c = new Color(0.18f, 0.18f, 0.20f, 1f);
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
                float ny = 0.5f;
                if (ly < 4) ny = 0.2f;
                else if (ly > 60) ny = 0.8f;
                for (int x = 0; x < w; x++)
                {
                    float nx = 0.5f + (Mathf.PerlinNoise(x * 0.08f, y * 0.35f) - 0.5f) * 0.22f;
                    tex.SetPixel(x, y, new Color(nx, ny, 1f, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeMetalDeckTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.12f, y * 0.12f) * 0.08f;
                    bool border = x < 4 || x > w - 5 || y < 4 || y > h - 5;
                    int gx = (x % 32) - 16;
                    int gy = (y % 32) - 16;
                    bool tread = (Mathf.Abs(gx) + Mathf.Abs(gy) < 6) && ((x / 32 + y / 32) % 2 == 0);
                    float v = (border ? 0.18f : (tread ? 0.34f : 0.25f)) + n;
                    tex.SetPixel(x, y, new Color(v * 0.92f, v * 0.98f, v * 1.08f, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeMetalDeckNormal(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int gx = (x % 32) - 16;
                    int gy = (y % 32) - 16;
                    float bump = (Mathf.Abs(gx) + Mathf.Abs(gy) < 6) ? 0.16f : 0f;
                    tex.SetPixel(x, y, new Color(0.5f + Mathf.Sign(gx) * bump, 0.5f + Mathf.Sign(gy) * bump, 1f, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeHazardTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color yellow = new Color(0.98f, 0.78f, 0.10f, 1f);
            Color dark = new Color(0.12f, 0.13f, 0.16f, 1f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool stripe = ((x + y) / 28) % 2 == 0;
                    tex.SetPixel(x, y, stripe ? yellow : dark);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCheckerTexture(int w, int h, int cells)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            int cellW = w / cells;
            int cellH = h / cells;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool white = ((x / cellW) + (y / cellH)) % 2 == 0;
                    tex.SetPixel(x, y, white ? new Color(0.96f, 0.96f, 0.96f) : new Color(0.10f, 0.12f, 0.15f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeBarrelTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color red = new Color(0.84f, 0.15f, 0.12f, 1f);
            Color amber = new Color(0.98f, 0.76f, 0.12f, 1f);
            Color rim = new Color(0.18f, 0.18f, 0.20f, 1f);
            for (int y = 0; y < h; y++)
            {
                bool isRim = y < 14 || y > h - 14 || (y > h / 2 - 4 && y < h / 2 + 4);
                bool isBand = (y > 48 && y < 78) || (y > h - 78 && y < h - 48);
                Color c = isRim ? rim : (isBand ? amber : red);
                for (int x = 0; x < w; x++)
                {
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeTireTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool groove = (y % 16 < 5) && ((x + (y / 16) * 10) % 24 < 18);
                    float v = groove ? 0.06f : 0.14f;
                    tex.SetPixel(x, y, new Color(v, v, v + 0.01f, 1f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeSoftDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRoundedRectTexture(int w, int h, int radius)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (w - 1) * 0.5f) - ((w - 1) * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (h - 1) * 0.5f) - ((h - 1) * 0.5f - radius));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.75f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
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

        private static Texture2D MakeArrowTexture(int size, int dirX, int dirY)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float rx = dirX != 0 ? u * dirX : v * dirY;
                    float ry = dirX != 0 ? Mathf.Abs(v) : Mathf.Abs(u);
                    // Crisp bold chevron triangle pointing +rx
                    float halfWidth = (0.68f - rx) * 0.58f;
                    bool inside = rx >= -0.58f && rx <= 0.68f && ry <= halfWidth;
                    tex.SetPixel(x, y, inside ? Color.white : clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeStarIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size * 2f - 1f;
                    float py = (y + 0.5f) / size * 2f - 1f;
                    float ang = Mathf.Atan2(py, px) - Mathf.PI * 0.5f;
                    float r = Mathf.Sqrt(px * px + py * py);
                    float sector = Mathf.PI / 5f;
                    float a = Mathf.Repeat(ang + Mathf.PI * 2f, sector * 2f) - sector;
                    float t = Mathf.Abs(a) / sector;
                    float edge = Mathf.Lerp(0.88f, 0.36f, t);
                    float alpha = Mathf.Clamp01((edge - r) * 16f);
                    tex.SetPixel(x, y, alpha > 0f ? new Color(1f, 1f, 1f, alpha) : clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    float a = Mathf.Clamp01(c - d + 0.75f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
