using System.Collections.Generic;
using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Deterministic seeded generator for all 50 unique levels across 5 themed worlds.
    /// Runs at runtime in &lt; 30ms with zero extra WebGL data bloat.
    /// </summary>
    public class LevelBuilder : MonoBehaviour
    {
        public LevelSharedAssets assets;
        public Transform levelRoot;

        public Vector3 SpawnPosition { get; private set; }
        public float FinishZ { get; private set; }
        public int TotalStars { get; private set; } = 10;
        public float RecommendedWindStrength { get; private set; }

        private readonly List<BreakablePlank> _breakablePlanks = new List<BreakablePlank>();
        private readonly List<GameObject> _staticBatchList = new List<GameObject>();
        public readonly List<Rigidbody> SyncedBridgePlanks = new List<Rigidbody>();
        public readonly List<Rigidbody> SyncedBarrels = new List<Rigidbody>();

        public void ResetBreakables()
        {
            for (int i = 0; i < _breakablePlanks.Count; i++)
            {
                if (_breakablePlanks[i] != null) _breakablePlanks[i].ResetPlank();
            }
        }

        public void BuildLevel(int level)
        {
            level = Mathf.Clamp(level, 1, SaveSystem.TotalLevels);
            ClearCurrentLevel();

            if (levelRoot == null)
            {
                var rootGo = new GameObject("LevelRoot");
                levelRoot = rootGo.transform;
            }

            WorldTheme world = WorldMeta.GetWorldForLevel(level);
            int subIdx = (level - 1) % 10; // 0..9 difficulty ramp inside each world
            var rng = new System.Random(level * 7919 + 1337);

            // World materials & surface typing
            Material deckMat = assets.metalDeck;
            Material bridgeMat = assets.woodBridge;
            Material trimMat = assets.hazardTrim;
            PhysicsMaterial deckPhys = assets.gripPhys;
            SurfaceType deckSurface = SurfaceType.Metal;
            SurfaceType bridgeSurface = SurfaceType.Wood;
            RecommendedWindStrength = 0f;

            switch (world)
            {
                case WorldTheme.Industrial:
                    deckMat = assets.industrialDeck != null ? assets.industrialDeck : assets.metalDeck;
                    bridgeMat = assets.industrialDeck != null ? assets.industrialDeck : assets.metalDeck;
                    bridgeSurface = SurfaceType.Metal;
                    break;
                case WorldTheme.StormRain:
                    deckMat = assets.metalDeck;
                    bridgeMat = assets.woodBridge;
                    RecommendedWindStrength = 2600f + subIdx * 240f;
                    break;
                case WorldTheme.IcyPeaks:
                    deckMat = assets.iceDeck != null ? assets.iceDeck : assets.metalDeck;
                    bridgeMat = assets.glassBridge != null ? assets.glassBridge : assets.woodBridge;
                    trimMat = assets.neonEdge != null ? assets.neonEdge : assets.boostPad;
                    deckPhys = assets.icePhys != null ? assets.icePhys : assets.gripPhys;
                    deckSurface = SurfaceType.Ice;
                    bridgeSurface = SurfaceType.Glass;
                    break;
                case WorldTheme.LegendGauntlet:
                    deckMat = assets.neonDeck != null ? assets.neonDeck : assets.metalDeck;
                    bridgeMat = assets.woodBridge;
                    trimMat = assets.neonEdge != null ? assets.neonEdge : assets.boostPad;
                    RecommendedWindStrength = subIdx >= 5 ? 2400f : 1200f;
                    break;
            }

            var trackT = new GameObject("Track").transform;
            trackT.SetParent(levelRoot, false);
            var propsT = new GameObject("Props").transform;
            propsT.SetParent(levelRoot, false);
            var decorT = new GameObject("SkyDecor").transform;
            decorT.SetParent(levelRoot, false);
            var starsT = new GameObject("Stars").transform;
            starsT.SetParent(levelRoot, false);

            var starSpots = new List<Vector3>();
            int segCount = 4 + (subIdx >= 4 ? 1 : 0) + (world == WorldTheme.LegendGauntlet ? 1 : 0);
            float cursorZ = 16f;
            float cursorY = 0f;

            // Start Platform (z: -8..16)
            float startW = 14f;
            CreateSolidDeck(trackT, "StartPlatform", new Vector3(0f, -0.5f, 4f), new Vector3(startW, 1.0f, 24f), deckMat, trimMat, deckPhys, deckSurface, true);
            CreateArchGate(trackT, "StartArch", new Vector3(0f, 0f, 9f), startW - 2.4f, 5.8f, assets.truckDark, world == WorldTheme.LegendGauntlet ? trimMat : assets.boostPad);
            PlaceBarrel(propsT, new Vector3(4.8f, 0.521f, 11.5f), false);
            PlaceBarrel(propsT, new Vector3(-4.8f, 0.521f, 11.8f), false);
            starSpots.Add(new Vector3(0f, 1.35f, 12f));
            SpawnPosition = new Vector3(0f, 1.05f, 0f);

            int cpCount = 0;
            int cpSlotA = Mathf.Max(1, segCount / 3);
            int cpSlotB = Mathf.Max(cpSlotA + 1, (segCount * 2) / 3);

            for (int s = 0; s < segCount; s++)
            {
                // Approach ramp if elevation changes slightly
                float deltaY = (s == 0) ? 1.2f : (float)(rng.NextDouble() * 1.4 - 0.5);
                if (cursorY + deltaY < -1.0f) deltaY = 0.8f;
                if (cursorY + deltaY > 5.0f) deltaY = -0.6f;

                if (Mathf.Abs(deltaY) > 0.2f)
                {
                    float rampLen = 7.5f + Mathf.Abs(deltaY) * 1.8f;
                    CreateSlopeDeck(trackT, $"Ramp_{s}", new Vector3(0f, cursorY, cursorZ), new Vector3(0f, cursorY + deltaY, cursorZ + rampLen), Mathf.Lerp(9.8f, 7.6f, subIdx / 9f), 0.75f, bridgeMat, trimMat, deckPhys, bridgeSurface);
                    cursorZ += rampLen;
                    cursorY += deltaY;
                }

                // Transition pad before obstacle
                float padLen = 6f;
                float padW = Mathf.Max(9.0f, 13.5f - (int)world * 0.65f - subIdx * 0.16f);
                CreateSolidDeck(trackT, $"Pad_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + padLen * 0.5f), new Vector3(padW, 1.0f, padLen), deckMat, trimMat, deckPhys, deckSurface, true);

                // Checkpoint gates at 1/3 and 2/3
                if (s == cpSlotA || s == cpSlotB)
                {
                    CreateCheckpointGate(trackT, $"Checkpoint_{cpCount + 1}", cpCount, new Vector3(0f, cursorY, cursorZ + padLen * 0.5f), padW - 2.0f);
                    cpCount++;
                }
                cursorZ += padLen;

                // Pick world-authentic obstacle segment
                int choice = PickSegmentType(world, s, segCount, rng);
                float segWidth = Mathf.Max(5.8f, 7.6f - (int)world * 0.25f - subIdx * 0.12f);

                switch (choice)
                {
                    case 0: // Swinging HingeJoint Bridge
                        int planks = 10 + rng.Next(5) + (subIdx >= 5 ? 2 : 0);
                        CreateSwingingBridge(trackT, $"SwingBridge_{s}", cursorZ, cursorY, planks, 2.0f, segWidth, 0.36f, 210f - subIdx * 4f, 6400f - subIdx * 120f, 900f, 12f, bridgeMat, trimMat, deckPhys, bridgeSurface);
                        starSpots.Add(new Vector3((float)(rng.NextDouble() * 2.4 - 1.2), cursorY + 1.45f, cursorZ + planks * 0.9f));
                        if (world == WorldTheme.LegendGauntlet || (world == WorldTheme.StormRain && subIdx >= 4))
                        {
                            // Optional swinging pendulum hammer over the legend bridge
                            if (world == WorldTheme.LegendGauntlet && s % 2 == 1)
                                CreatePendulumHammer(trackT, $"Pendulum_{s}", new Vector3(0f, cursorY + 7.2f, cursorZ + planks * 1.0f), 5.6f, 1.45f + subIdx * 0.08f, (float)rng.NextDouble() * 3.14f);
                        }
                        cursorZ += planks * 2.0f;
                        break;

                    case 1: // Moving Sky Platform
                        float span = 16f + rng.Next(7);
                        float platLen = Mathf.Max(7.2f, 9.5f - subIdx * 0.15f);
                        CreateMovingPlatform(trackT, $"MovingPlat_{s}", new Vector3(0f, cursorY - 0.3f, cursorZ + platLen * 0.5f + 0.5f), new Vector3(0f, cursorY - 0.3f, cursorZ + span - platLen * 0.5f - 0.5f), new Vector3(segWidth + 1.4f, 0.6f, platLen), Mathf.Max(4.6f, 6.8f - subIdx * 0.16f), deckMat, deckPhys, deckSurface);
                        starSpots.Add(new Vector3(0f, cursorY + 1.55f, cursorZ + span * 0.5f));
                        cursorZ += span;
                        break;

                    case 2: // Barrel Pyramid + Island
                        float islLen = 18f;
                        CreateSolidDeck(trackT, $"BarrelIsland_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + islLen * 0.5f), new Vector3(padW + 1.5f, 1.0f, islLen), deckMat, trimMat, deckPhys, deckSurface, true);
                        bool useExplosive = world == WorldTheme.Industrial || world == WorldTheme.LegendGauntlet;
                        CreateBarrelPyramid(propsT, new Vector3(0f, cursorY, cursorZ + 7.5f), 3, useExplosive && subIdx >= 1);
                        if (useExplosive)
                        {
                            PlaceBarrel(propsT, new Vector3(-2.6f, cursorY + 0.521f, cursorZ + 12.5f), true);
                            PlaceBarrel(propsT, new Vector3(2.6f, cursorY + 0.521f, cursorZ + 12.5f), true);
                        }
                        starSpots.Add(new Vector3(0f, cursorY + 1.4f, cursorZ + 14f));
                        cursorZ += islLen;
                        break;

                    case 3: // Physics Seesaw Balance Plank
                        float seeLen = 18.0f + rng.Next(4);
                        CreateSeesawPlank(trackT, $"Seesaw_{s}", new Vector3(0f, cursorY - 0.225f, cursorZ + seeLen * 0.5f), new Vector3(segWidth + 0.2f, 0.45f, seeLen - 0.4f), bridgeMat, trimMat, deckPhys, bridgeSurface);
                        starSpots.Add(new Vector3(0f, cursorY + 1.5f, cursorZ + seeLen * 0.35f));
                        starSpots.Add(new Vector3(0f, cursorY + 1.6f, cursorZ + seeLen * 0.70f));
                        cursorZ += seeLen;
                        break;

                    case 4: // Industrial Rotating Crane + Narrow Deck
                        float crLen = 22f;
                        CreateSolidDeck(trackT, $"CraneDeck_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + crLen * 0.5f), new Vector3(Mathf.Max(9.5f, padW - 0.8f), 1.0f, crLen), deckMat, trimMat, deckPhys, deckSurface, true);
                        CreateRotatingCrane(trackT, $"Crane_{s}", new Vector3(0f, cursorY + 1.05f, cursorZ + crLen * 0.5f), Mathf.Min(padW - 1.2f, 9.6f), (rng.Next(2) == 0 ? 1f : -1f) * (24f + subIdx * 2.1f));
                        CreateLaserGate(trackT, $"Laser_{s}", new Vector3(0f, cursorY, cursorZ + 4.0f), 4.6f - subIdx * 0.08f, s * 1.1f);
                        starSpots.Add(new Vector3(0f, cursorY + 1.55f, cursorZ + crLen * 0.5f));
                        cursorZ += crLen;
                        break;

                    case 5: // Hydraulic Moving Pistons + Timed Hydraulic Bridge Gate
                        float pisLen = 24f;
                        CreateSolidDeck(trackT, $"PistonDeck_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + pisLen * 0.5f), new Vector3(padW, 1.0f, pisLen), deckMat, trimMat, deckPhys, deckSurface, true);
                        CreatePiston(trackT, $"PistonA_{s}", new Vector3(-2.5f, cursorY + 0.9f, cursorZ + 7.5f), new Vector3(4.5f, 0f, 0f), 3.4f - subIdx * 0.08f, 0f);
                        CreatePiston(trackT, $"PistonB_{s}", new Vector3(2.5f, cursorY + 0.9f, cursorZ + 16.5f), new Vector3(-4.5f, 0f, 0f), 3.2f - subIdx * 0.08f, 1.57f);
                        CreateHydraulicLeafDecor(trackT, $"HydBridge_{s}", new Vector3(0f, cursorY + 0.05f, cursorZ + 12f), 7.8f, s * 0.9f);
                        starSpots.Add(new Vector3(0f, cursorY + 1.5f, cursorZ + 12f));
                        cursorZ += pisLen;
                        break;

                    case 6: // Breakable Collapsing Wooden Planks
                        int bCount = 6 + rng.Next(4);
                        float bLen = 3.2f;
                        for (int b = 0; b < bCount; b++)
                        {
                            float bx = (b % 2 == 0 ? -0.4f : 0.4f) * (subIdx >= 5 ? 1f : 0f);
                            float delay = Mathf.Max(0.85f, 1.45f - subIdx * 0.045f);
                            CreateBreakablePlank(trackT, $"BreakPlank_{s}_{b}", new Vector3(bx, cursorY - 0.2f, cursorZ + (b + 0.5f) * bLen), new Vector3(segWidth, 0.4f, bLen - 0.14f), delay, bridgeMat, deckPhys, bridgeSurface);
                        }
                        starSpots.Add(new Vector3(0f, cursorY + 1.45f, cursorZ + bCount * bLen * 0.5f));
                        cursorZ += bCount * bLen;
                        break;

                    case 7: // High-Speed Illuminated Neon Jump Kicker + Aerial Fire Ring
                        float appLen = 10f;
                        CreateSolidDeck(trackT, $"JumpApp_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + appLen * 0.5f), new Vector3(padW, 1.0f, appLen), deckMat, trimMat, deckPhys, deckSurface, true);
                        CreateBoostPad(trackT, $"Boost_{s}", new Vector3(0f, cursorY + 0.03f, cursorZ + 4.5f), new Vector3(4.2f, 0.08f, 5.5f));
                        cursorZ += appLen;
                        CreateSlopeDeck(trackT, $"Kicker_{s}", new Vector3(0f, cursorY, cursorZ), new Vector3(0f, cursorY + 2.1f, cursorZ + 8.5f), 8.2f, 0.7f, bridgeMat, trimMat, deckPhys, bridgeSurface);
                        if (assets.advNeonRampMesh != null)
                        {
                            var nr = new GameObject($"NeonRampVis_{s}");
                            nr.transform.SetParent(trackT, false);
                            nr.transform.position = new Vector3(0f, cursorY - 0.05f, cursorZ + 4.25f);
                            nr.transform.localScale = new Vector3(1.0f, 0.70f, 0.80f);
                            nr.AddComponent<MeshFilter>().sharedMesh = assets.advNeonRampMesh;
                            nr.AddComponent<MeshRenderer>().sharedMaterials = assets.advNeonRampMats;
                        }
                        cursorZ += 8.5f;
                        float gap = 8.5f + rng.Next(4);
                        CreateFireRing(trackT, $"FireRing_{s}", new Vector3(0f, cursorY + 4.1f, cursorZ + gap * 0.5f));
                        starSpots.Add(new Vector3(0f, cursorY + 4.1f, cursorZ + gap * 0.5f));
                        cursorZ += gap;
                        // Generous landing deck
                        CreateSolidDeck(trackT, $"JumpLand_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + 6f), new Vector3(padW + 2.0f, 1.0f, 12f), deckMat, trimMat, deckPhys, deckSurface, true);
                        cursorZ += 12f;
                        break;

                    case 8: // Magnetic Boost Gate + Laser Barrier + Swinging Pendulum Alley
                        float gLen = 26f;
                        CreateSolidDeck(trackT, $"LegendAlley_{s}", new Vector3(0f, cursorY - 0.5f, cursorZ + gLen * 0.5f), new Vector3(segWidth + 1.8f, 1.0f, gLen), deckMat, trimMat, deckPhys, deckSurface, true);
                        CreateBoostPad(trackT, $"MagGate_{s}", new Vector3(0f, cursorY + 0.03f, cursorZ + 4.0f), new Vector3(4.4f, 0.08f, 5.0f));
                        CreateLaserGate(trackT, $"MagLaser_{s}", new Vector3(0f, cursorY, cursorZ + 4.0f), 4.2f, s * 0.7f);
                        CreatePendulumHammer(trackT, $"HammerA_{s}", new Vector3(0f, cursorY + 7.2f, cursorZ + 12f), 5.6f, 1.55f + subIdx * 0.08f, 0f);
                        CreatePendulumHammer(trackT, $"HammerB_{s}", new Vector3(0f, cursorY + 7.2f, cursorZ + 20f), 5.6f, 1.55f + subIdx * 0.08f, 2.2f);
                        starSpots.Add(new Vector3(0f, cursorY + 1.5f, cursorZ + 16f));
                        cursorZ += gLen;
                        break;
                }
            }

            // Finish Platform
            float finLen = 26f;
            float finZ = cursorZ;
            CreateSolidDeck(trackT, "FinishPlatform", new Vector3(0f, cursorY - 0.5f, finZ + finLen * 0.5f), new Vector3(16f, 1.0f, finLen), deckMat, trimMat, deckPhys, deckSurface, true);
            float archZ = finZ + 9f;
            var finishPad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            finishPad.name = "FinishCheckerPad";
            finishPad.transform.SetParent(trackT, false);
            finishPad.transform.position = new Vector3(0f, cursorY + 0.03f, archZ);
            finishPad.transform.localScale = new Vector3(11.6f, 0.06f, 6.2f);
            finishPad.GetComponent<Renderer>().sharedMaterial = assets.finishChecker;
            Destroy(finishPad.GetComponent<Collider>());

            CreateArchGate(trackT, "FinishArch", new Vector3(0f, cursorY, archZ), 12.2f, 6.6f, assets.truckDark, assets.star);
            PlaceBarrel(propsT, new Vector3(-5.2f, cursorY + 0.521f, archZ - 3f), false);
            PlaceBarrel(propsT, new Vector3(5.2f, cursorY + 0.521f, archZ - 3f), false);

            var finishZoneGo = new GameObject("FinishZone");
            finishZoneGo.transform.SetParent(trackT, false);
            finishZoneGo.transform.position = new Vector3(0f, cursorY + 2.2f, archZ);
            var finishBox = finishZoneGo.AddComponent<BoxCollider>();
            finishBox.isTrigger = true;
            finishBox.size = new Vector3(12f, 5f, 4.5f);
            var fz = finishZoneGo.AddComponent<FinishZone>();
            fz.confettiBursts = new[]
            {
                CreateConfetti(finishZoneGo.transform, new Vector3(-4.5f, 0.5f, 0f), new Color(1f, 0.78f, 0.12f)),
                CreateConfetti(finishZoneGo.transform, new Vector3(4.5f, 0.5f, 0f), new Color(0.18f, 0.88f, 1f)),
                CreateConfetti(finishZoneGo.transform, new Vector3(0f, 2.5f, 0.5f), new Color(0.95f, 0.28f, 0.35f)),
            };

            FinishZ = archZ;

            // Ensure exactly 10 collectible stars distributed cleanly across the track
            while (starSpots.Count < 10)
            {
                float frac = (starSpots.Count + 1) / 11f;
                starSpots.Add(new Vector3((float)(rng.NextDouble() * 3.0 - 1.5), cursorY + 1.5f, Mathf.Lerp(24f, archZ - 14f, frac)));
            }
            if (starSpots.Count > 10) starSpots.RemoveRange(10, starSpots.Count - 10);
            TotalStars = starSpots.Count;
            for (int i = 0; i < starSpots.Count; i++)
            {
                CreateStarPickup(starsT, $"Star_{i + 1}", starSpots[i]);
            }

            // World-themed clouds, floating sky islands & giant rotating Blender wind turbines
            BuildSkyDecor(decorT, rng, archZ + 50f, world);
            if (assets.advWindTurbineMesh != null && assets.advTurbineBladesMesh != null)
            {
                float[] tZs = { 38f, Mathf.Lerp(40f, archZ, 0.52f), archZ - 14f };
                for (int ti = 0; ti < tZs.Length; ti++)
                {
                    float side = (ti % 2 == 0) ? 1f : -1f;
                    CreateWindTurbine(decorT, $"WindTurbine_{ti}", new Vector3(side * 22f, -7.5f, tZs[ti]), side > 0 ? 180f : 0f, 62f + ti * 14f);
                }
            }

            // Static Batching for non-moving decks, slopes & curbs (reduces mobile WebGL draw calls)
            if (_staticBatchList.Count > 0)
            {
                StaticBatchingUtility.Combine(_staticBatchList.ToArray(), trackT.gameObject);
            }
        }

        private int PickSegmentType(WorldTheme world, int s, int segCount, System.Random rng)
        {
            switch (world)
            {
                case WorldTheme.SkyBridges:
                    int[] w1 = { 0, 2, 3, 1 };
                    return w1[(s + rng.Next(2)) % w1.Length];
                case WorldTheme.Industrial:
                    int[] w2 = { 4, 5, 2, 1, 0 };
                    return s == 0 ? 4 : w2[(s + rng.Next(3)) % w2.Length];
                case WorldTheme.StormRain:
                    int[] w3 = { 6, 0, 1, 6, 3 };
                    return s == 0 ? 6 : w3[(s + rng.Next(2)) % w3.Length];
                case WorldTheme.IcyPeaks:
                    int[] w4 = { 7, 3, 0, 7, 1 };
                    return s == 1 ? 7 : w4[(s + rng.Next(3)) % w4.Length];
                case WorldTheme.LegendGauntlet:
                    int[] w5 = { 8, 0, 6, 7, 4, 2 };
                    return s == 0 ? 8 : w5[(s + rng.Next(3)) % w5.Length];
                default:
                    return 0;
            }
        }

        public void ClearCurrentLevel()
        {
            _breakablePlanks.Clear();
            _staticBatchList.Clear();
            SyncedBridgePlanks.Clear();
            SyncedBarrels.Clear();
            if (levelRoot == null) return;
            for (int i = levelRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(levelRoot.GetChild(i).gameObject);
            }
        }

        private void CreateSolidDeck(Transform parent, string name, Vector3 center, Vector3 size, Material deckMat, Material trimMat, PhysicsMaterial physMat, SurfaceType st, bool addCurbs)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = deckMat;
            go.GetComponent<Collider>().sharedMaterial = physMat;
            var ts = go.AddComponent<TrackSurface>();
            ts.surfaceType = st;
            ts.frictionScale = (st == SurfaceType.Ice || st == SurfaceType.Glass) ? 0.85f : 1.0f;
            _staticBatchList.Add(go);

            if (addCurbs)
            {
                float topY = center.y + size.y * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    curb.transform.SetParent(parent, false);
                    curb.transform.position = new Vector3(center.x + side * (size.x * 0.5f - 0.22f), topY + 0.16f, center.z);
                    curb.transform.localScale = new Vector3(0.45f, 0.36f, size.z);
                    curb.GetComponent<Renderer>().sharedMaterial = trimMat;
                    curb.GetComponent<Collider>().sharedMaterial = physMat;
                    _staticBatchList.Add(curb);
                }
            }
        }

        private void CreateSlopeDeck(Transform parent, string name, Vector3 startTop, Vector3 endTop, float width, float thickness, Material deckMat, Material trimMat, PhysicsMaterial physMat, SurfaceType st)
        {
            Vector3 diff = endTop - startTop;
            float len = diff.magnitude;
            float pitchDeg = -Mathf.Atan2(diff.y, diff.z) * Mathf.Rad2Deg;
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
            go.AddComponent<TrackSurface>().surfaceType = st;
            _staticBatchList.Add(go);

            for (int side = -1; side <= 1; side += 2)
            {
                var curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.transform.SetParent(parent, false);
                curb.transform.rotation = rot;
                curb.transform.position = midTop + new Vector3(side * (width * 0.5f - 0.2f), 0.1f, 0f);
                curb.transform.localScale = new Vector3(0.35f, 0.26f, len + 0.25f);
                curb.GetComponent<Renderer>().sharedMaterial = trimMat;
                Destroy(curb.GetComponent<Collider>());
                _staticBatchList.Add(curb);
            }
        }

        private void CreateSwingingBridge(Transform parent, string name, float startZ, float topY, int plankCount, float plankLen, float width, float thickness, float mass, float spring, float damper, float limitDeg, Material mat, Material trimMat, PhysicsMaterial phys, SurfaceType st)
        {
            var bridgeRoot = new GameObject(name);
            bridgeRoot.transform.SetParent(parent, false);

            float centerY = topY - thickness * 0.5f;
            float endZ = startZ + plankCount * plankLen;

            Rigidbody startAnchor = CreateAnchorBeam(bridgeRoot.transform, $"{name}_AnchorStart", new Vector3(0f, centerY, startZ - 0.25f), new Vector3(width + 0.4f, thickness + 0.25f, 0.5f), assets.cable);
            Rigidbody endAnchor = CreateAnchorBeam(bridgeRoot.transform, $"{name}_AnchorEnd", new Vector3(0f, centerY, endZ + 0.25f), new Vector3(width + 0.4f, thickness + 0.25f, 0.5f), assets.cable);

            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * (width * 0.5f + 0.25f);
                CreateVisualTower(bridgeRoot.transform, new Vector3(px, topY + 1.6f, startZ));
                CreateVisualTower(bridgeRoot.transform, new Vector3(px, topY + 1.6f, endZ));

                var rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rail.transform.SetParent(bridgeRoot.transform, false);
                rail.transform.position = new Vector3(px, topY + 1.45f, (startZ + endZ) * 0.5f);
                rail.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                rail.transform.localScale = new Vector3(0.09f, (endZ - startZ) * 0.5f, 0.09f);
                rail.GetComponent<Renderer>().sharedMaterial = assets.cable;
                Destroy(rail.GetComponent<Collider>());
            }

            Rigidbody prevRb = startAnchor;
            for (int i = 0; i < plankCount; i++)
            {
                float z = startZ + (i + 0.5f) * plankLen;
                var plank = new GameObject($"Plank_{i:00}");
                plank.transform.SetParent(bridgeRoot.transform, false);
                plank.transform.position = new Vector3(0f, centerY, z);
                plank.transform.localScale = new Vector3(width, thickness, plankLen - 0.05f);
                plank.AddComponent<TrackSurface>().surfaceType = st;

                var col = plank.AddComponent<BoxCollider>();
                col.size = new Vector3(1f, 1f, plankLen / (plankLen - 0.05f));
                col.sharedMaterial = phys;

                if (assets.envBridgePlankMesh != null && st == SurfaceType.Wood)
                {
                    var vis = new GameObject("Visual");
                    vis.transform.SetParent(plank.transform, false);
                    vis.transform.localPosition = Vector3.zero;
                    vis.transform.localScale = new Vector3(1f / 6.40f, 1f / 0.36f, 1f / 1.94f);
                    vis.AddComponent<MeshFilter>().sharedMesh = assets.envBridgePlankMesh;
                    var vr = vis.AddComponent<MeshRenderer>();
                    if (assets.envBridgePlankMats != null && assets.envBridgePlankMats.Length > 0)
                        vr.sharedMaterials = assets.envBridgePlankMats;
                    else
                        vr.sharedMaterial = mat;
                }
                else
                {
                    var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    vis.transform.SetParent(plank.transform, false);
                    vis.transform.localPosition = Vector3.zero;
                    vis.transform.localScale = Vector3.one;
                    vis.GetComponent<Renderer>().sharedMaterial = mat;
                    Destroy(vis.GetComponent<Collider>());
                }

                var rb = plank.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(140f, mass);
                rb.linearDamping = 0.25f;
                rb.angularDamping = 3.0f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
                SyncedBridgePlanks.Add(rb);

                float localHalfZ = (plankLen * 0.5f) / (plankLen - 0.05f);
                var hj = plank.AddComponent<HingeJoint>();
                hj.connectedBody = prevRb;
                hj.axis = Vector3.right;
                hj.autoConfigureConnectedAnchor = false;
                hj.anchor = new Vector3(0f, 0f, -localHalfZ);
                hj.connectedAnchor = i == 0 ? new Vector3(0f, 0f, 0.5f) : new Vector3(0f, 0f, localHalfZ);
                hj.enableCollision = false;
                hj.useLimits = true;
                hj.limits = new JointLimits { min = -limitDeg, max = limitDeg };
                hj.useSpring = true;
                hj.spring = new JointSpring { spring = spring, damper = damper, targetPosition = 0f };

                if (i % 2 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        post.transform.SetParent(plank.transform, false);
                        post.transform.localPosition = new Vector3(side * 0.52f, 2.2f, 0f);
                        post.transform.localScale = new Vector3(0.025f, 4.0f, 0.08f);
                        post.GetComponent<Renderer>().sharedMaterial = trimMat;
                        Destroy(post.GetComponent<Collider>());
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
                    endJoint.connectedAnchor = new Vector3(0f, 0f, -0.5f);
                    endJoint.enableCollision = false;
                    endJoint.useLimits = true;
                    endJoint.limits = new JointLimits { min = -limitDeg, max = limitDeg };
                    endJoint.useSpring = true;
                    endJoint.spring = new JointSpring { spring = spring, damper = damper, targetPosition = 0f };
                }
            }
        }

        private Rigidbody CreateAnchorBeam(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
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

        private void CreateVisualTower(Transform parent, Vector3 pos)
        {
            if (assets.envBridgeTowerMesh != null)
            {
                var p = new GameObject("BridgeTower");
                p.transform.SetParent(parent, false);
                p.transform.position = new Vector3(pos.x, pos.y - 1.6f, pos.z);
                p.AddComponent<MeshFilter>().sharedMesh = assets.envBridgeTowerMesh;
                var mr = p.AddComponent<MeshRenderer>();
                if (assets.envBridgeTowerMats != null && assets.envBridgeTowerMats.Length > 0)
                    mr.sharedMaterials = assets.envBridgeTowerMats;
                else
                    mr.sharedMaterial = assets.truckDark;
                return;
            }
            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.transform.SetParent(parent, false);
            cyl.transform.position = pos;
            cyl.transform.localScale = new Vector3(0.32f, 1.8f, 0.32f);
            cyl.GetComponent<Renderer>().sharedMaterial = assets.truckDark;
            Destroy(cyl.GetComponent<Collider>());
        }

        private void CreateMovingPlatform(Transform parent, string name, Vector3 pointA, Vector3 pointB, Vector3 size, float cycleSec, Material mat, PhysicsMaterial phys, SurfaceType st)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pointA;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Collider>().sharedMaterial = phys;
            go.AddComponent<TrackSurface>().surfaceType = st;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var mp = go.AddComponent<MovingPlatform>();
            mp.pointA = pointA;
            mp.pointB = pointB;
            mp.cycleDuration = cycleSec;
            mp.topBoundsHalfExtents = new Vector3(size.x * 0.5f + 0.3f, 2f, size.z * 0.5f + 0.3f);

            for (int side = -1; side <= 1; side += 2)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.transform.SetParent(go.transform, false);
                edge.transform.localPosition = new Vector3(side * 0.5f, 0.32f, 0f);
                edge.transform.localScale = new Vector3(0.06f, 0.48f, 1.0f);
                edge.GetComponent<Renderer>().sharedMaterial = assets.boostPad;
                Destroy(edge.GetComponent<Collider>());
            }
        }

        private void CreateSeesawPlank(Transform parent, string name, Vector3 pivotPos, Vector3 size, Material mat, Material trimMat, PhysicsMaterial phys, SurfaceType st)
        {
            var fulcrum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fulcrum.transform.SetParent(parent, false);
            fulcrum.transform.position = pivotPos + new Vector3(0f, -0.55f, 0f);
            fulcrum.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            fulcrum.transform.localScale = new Vector3(0.75f, size.x * 0.52f, 0.75f);
            fulcrum.GetComponent<Renderer>().sharedMaterial = trimMat;
            Destroy(fulcrum.GetComponent<Collider>());

            var anchorRb = CreateAnchorBeam(parent, $"{name}_Pivot", pivotPos + new Vector3(0f, -0.6f, 0f), new Vector3(0.4f, 0.4f, 0.4f), assets.cable);
            Destroy(anchorRb.GetComponent<Collider>());

            var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = name;
            plank.transform.SetParent(parent, false);
            plank.transform.position = pivotPos;
            plank.transform.localScale = size;
            plank.GetComponent<Renderer>().sharedMaterial = mat;
            plank.GetComponent<Collider>().sharedMaterial = phys;
            plank.AddComponent<TrackSurface>().surfaceType = st;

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

        private void CreateRotatingCrane(Transform parent, string name, Vector3 pos, float beamLen, float degPerSec)
        {
            var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = name;
            hub.transform.SetParent(parent, false);
            hub.transform.position = pos;
            hub.transform.localScale = new Vector3(1.1f, 0.9f, 1.1f);
            hub.GetComponent<Renderer>().sharedMaterial = assets.truckDark;
            hub.AddComponent<TrackSurface>().surfaceType = SurfaceType.Metal;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.transform.SetParent(hub.transform, false);
            beam.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            beam.transform.localScale = new Vector3(beamLen / 1.1f, 0.55f / 0.9f, 0.85f / 1.1f);
            beam.GetComponent<Renderer>().sharedMaterial = assets.hazardTrim;
            beam.AddComponent<TrackSurface>().surfaceType = SurfaceType.Metal;

            var rb = hub.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var rh = hub.AddComponent<RotatingHazard>();
            rh.degreesPerSecond = degPerSec;
        }

        private void CreatePiston(Transform parent, string name, Vector3 pos, Vector3 offset, float cycleSec, float phase)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(3.2f, 1.6f, 1.6f);
            go.GetComponent<Renderer>().sharedMaterial = assets.hazardTrim;
            go.AddComponent<TrackSurface>().surfaceType = SurfaceType.Metal;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            var mp = go.AddComponent<MovingPiston>();
            mp.offset = offset;
            mp.cycleDuration = cycleSec;
            mp.phaseOffset = phase;
        }

        private void CreateBreakablePlank(Transform parent, string name, Vector3 pos, Vector3 size, float delay, Material mat, PhysicsMaterial phys, SurfaceType st)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Collider>().sharedMaterial = phys;
            go.AddComponent<TrackSurface>().surfaceType = st;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.mass = 90f;
            var bp = go.AddComponent<BreakablePlank>();
            bp.collapseDelay = delay;
            _breakablePlanks.Add(bp);
        }

        private void CreatePendulumHammer(Transform parent, string name, Vector3 pivotPos, float armLen, float speed, float phase)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = pivotPos;

            var mount = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mount.transform.SetParent(pivot.transform, false);
            mount.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            mount.transform.localScale = new Vector3(0.8f, 0.4f, 0.8f);
            mount.GetComponent<Renderer>().sharedMaterial = assets.truckDark;
            Destroy(mount.GetComponent<Collider>());

            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.transform.SetParent(pivot.transform, false);
            arm.transform.localPosition = new Vector3(0f, -armLen * 0.5f, 0f);
            arm.transform.localScale = new Vector3(0.32f, armLen, 0.32f);
            arm.GetComponent<Renderer>().sharedMaterial = assets.cable;
            Destroy(arm.GetComponent<Collider>());

            var head = new GameObject("HammerHead");
            head.transform.SetParent(pivot.transform, false);
            head.transform.localPosition = new Vector3(0f, -armLen, 0f);
            var hCol = head.AddComponent<BoxCollider>();
            hCol.size = new Vector3(2.6f, 1.4f, 1.4f);
            head.AddComponent<TrackSurface>().surfaceType = SurfaceType.Metal;
            if (assets.envPendulumHammerMesh != null)
            {
                head.AddComponent<MeshFilter>().sharedMesh = assets.envPendulumHammerMesh;
                var mr = head.AddComponent<MeshRenderer>();
                if (assets.envPendulumHammerMats != null && assets.envPendulumHammerMats.Length > 0)
                    mr.sharedMaterials = assets.envPendulumHammerMats;
                else
                    mr.sharedMaterial = assets.explosiveBarrel != null ? assets.explosiveBarrel : assets.hazardTrim;
            }
            else
            {
                var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                prim.transform.SetParent(head.transform, false);
                prim.transform.localScale = new Vector3(2.4f, 1.4f, 1.4f);
                prim.GetComponent<Renderer>().sharedMaterial = assets.explosiveBarrel != null ? assets.explosiveBarrel : assets.hazardTrim;
                Destroy(prim.GetComponent<Collider>());
            }

            var ph = pivot.AddComponent<PendulumHammer>();
            ph.maxAngleDeg = 48f;
            ph.swingSpeed = speed;
            ph.phaseOffset = phase;
        }

        private void CreateFireRing(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            const int segs = 12;
            const float radius = 2.85f;
            for (int i = 0; i < segs; i++)
            {
                float ang = i * Mathf.PI * 2f / segs;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.transform.SetParent(go.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
                seg.transform.localScale = new Vector3(0.46f, 1.55f, 0.46f);
                seg.GetComponent<Renderer>().sharedMaterial = assets.fireRing != null ? assets.fireRing : assets.star;
                Destroy(seg.GetComponent<Collider>());
            }

            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius * 0.9f;
            go.AddComponent<FireRing>();
        }

        private void CreateBarrelPyramid(Transform parent, Vector3 baseCenter, int baseCount, bool explosiveTop)
        {
            const float spacing = 0.78f;
            const float barrelH = 1.095f;
            for (int row = 0; row < baseCount; row++)
            {
                int count = baseCount - row;
                float y = baseCenter.y + 0.526f + row * barrelH;
                float startX = baseCenter.x - (count - 1) * spacing * 0.5f;
                for (int c = 0; c < count; c++)
                {
                    bool isExp = explosiveTop && (row >= 1 || c == count / 2);
                    PlaceBarrel(parent, new Vector3(startX + c * spacing, y, baseCenter.z), isExp);
                }
            }
        }

        private void PlaceBarrel(Transform parent, Vector3 pos, bool explosive)
        {
            Mesh bMesh = explosive ? assets.envExplosiveBarrelMesh : assets.envFuelBarrelMesh;
            Material[] bMats = explosive ? assets.envExplosiveBarrelMats : assets.envFuelBarrelMats;
            GameObject barrel;
            if (bMesh != null)
            {
                barrel = new GameObject(explosive ? "ExplosiveBarrel" : "HazardBarrel");
                barrel.transform.SetParent(parent, false);
                barrel.transform.position = new Vector3(pos.x, pos.y + 0.006f, pos.z);
                barrel.AddComponent<MeshFilter>().sharedMesh = bMesh;
                var mr = barrel.AddComponent<MeshRenderer>();
                if (bMats != null && bMats.Length > 0) mr.sharedMaterials = bMats;
                else mr.sharedMaterial = (explosive && assets.explosiveBarrel != null) ? assets.explosiveBarrel : assets.barrel;
                var mc = barrel.AddComponent<MeshCollider>();
                mc.sharedMesh = bMesh;
                mc.convex = true;
                mc.sharedMaterial = assets.barrelPhys;
            }
            else
            {
                barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                barrel.name = explosive ? "ExplosiveBarrel" : "HazardBarrel";
                barrel.transform.SetParent(parent, false);
                barrel.transform.position = pos;
                barrel.transform.localScale = new Vector3(0.68f, 0.52f, 0.68f);
                barrel.GetComponent<Renderer>().sharedMaterial = (explosive && assets.explosiveBarrel != null) ? assets.explosiveBarrel : assets.barrel;
                Destroy(barrel.GetComponent<Collider>());
                var mc = barrel.AddComponent<MeshCollider>();
                mc.sharedMesh = barrel.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
                mc.sharedMaterial = assets.barrelPhys;
            }

            var rb = barrel.AddComponent<Rigidbody>();
            rb.mass = 12f;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.Sleep();
            int barrelIdx = SyncedBarrels.Count;
            SyncedBarrels.Add(rb);

            if (explosive)
            {
                var eb = barrel.AddComponent<ExplosiveBarrel>();
                eb.blastMaterial = assets.particleAdditive;
                eb.barrelIndex = barrelIdx;
            }
            else
            {
                barrel.AddComponent<HazardBarrel>();
            }
        }

        private void CreateArchGate(Transform parent, string name, Vector3 basePos, float spanWidth, float height, Material pillarMat, Material glowMat)
        {
            var gate = new GameObject(name);
            gate.transform.SetParent(parent, false);
            gate.transform.position = basePos;

            if (assets.envArchGateMesh != null)
            {
                var vis = new GameObject("ArchVisual");
                vis.transform.SetParent(gate.transform, false);
                vis.transform.localScale = new Vector3(spanWidth / 11.2f, height / 6.0f, 1.0f);
                vis.AddComponent<MeshFilter>().sharedMesh = assets.envArchGateMesh;
                var mr = vis.AddComponent<MeshRenderer>();
                if (assets.envArchGateMats != null && assets.envArchGateMats.Length > 0)
                {
                    var mats = (Material[])assets.envArchGateMats.Clone();
                    if (mats.Length >= 3 && glowMat != null) mats[2] = glowMat;
                    mr.sharedMaterials = mats;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    var pCol = gate.AddComponent<BoxCollider>();
                    pCol.center = new Vector3(side * spanWidth * 0.5f, height * 0.5f, 0f);
                    pCol.size = new Vector3(0.85f, height, 0.95f);
                }
                return;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.SetParent(gate.transform, false);
                p.transform.localPosition = new Vector3(side * spanWidth * 0.5f, height * 0.5f, 0f);
                p.transform.localScale = new Vector3(0.65f, height, 0.65f);
                p.GetComponent<Renderer>().sharedMaterial = pillarMat;

                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.transform.SetParent(gate.transform, false);
                strip.transform.localPosition = new Vector3(side * (spanWidth * 0.5f - 0.34f), height * 0.5f, 0f);
                strip.transform.localScale = new Vector3(0.10f, height * 0.85f, 0.32f);
                strip.GetComponent<Renderer>().sharedMaterial = glowMat;
                Destroy(strip.GetComponent<Collider>());
            }

            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.transform.SetParent(gate.transform, false);
            top.transform.localPosition = new Vector3(0f, height, 0f);
            top.transform.localScale = new Vector3(spanWidth + 1.2f, 0.72f, 0.82f);
            top.GetComponent<Renderer>().sharedMaterial = pillarMat;

            var banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            banner.transform.SetParent(gate.transform, false);
            banner.transform.localPosition = new Vector3(0f, height, -0.43f);
            banner.transform.localScale = new Vector3(spanWidth * 0.85f, 0.30f, 0.06f);
            banner.GetComponent<Renderer>().sharedMaterial = glowMat;
            Destroy(banner.GetComponent<Collider>());
        }

        private void CreateCheckpointGate(Transform parent, string name, int index, Vector3 basePos, float spanWidth)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;

            var beacons = new List<Renderer>();
            for (int side = -1; side <= 1; side += 2)
            {
                if (assets.envBeaconPostMesh != null)
                {
                    var bp = new GameObject("BeaconPost");
                    bp.transform.SetParent(go.transform, false);
                    bp.transform.localPosition = new Vector3(side * spanWidth * 0.5f, 0f, 0f);
                    bp.AddComponent<MeshFilter>().sharedMesh = assets.envBeaconPostMesh;
                    var mr = bp.AddComponent<MeshRenderer>();
                    if (assets.envBeaconPostMats != null && assets.envBeaconPostMats.Length > 0)
                        mr.sharedMaterials = assets.envBeaconPostMats;
                    var pCol = bp.AddComponent<BoxCollider>();
                    pCol.center = new Vector3(0f, 1.9f, 0f);
                    pCol.size = new Vector3(0.55f, 3.8f, 0.55f);
                    beacons.Add(mr);
                }
                else
                {
                    var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    p.transform.SetParent(go.transform, false);
                    p.transform.localPosition = new Vector3(side * spanWidth * 0.5f, 1.8f, 0f);
                    p.transform.localScale = new Vector3(0.45f, 3.6f, 0.45f);
                    p.GetComponent<Renderer>().sharedMaterial = assets.truckDark;

                    var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    orb.transform.SetParent(go.transform, false);
                    orb.transform.localPosition = new Vector3(side * spanWidth * 0.5f, 3.95f, 0f);
                    orb.transform.localScale = Vector3.one * 0.72f;
                    var r = orb.GetComponent<Renderer>();
                    r.sharedMaterial = assets.checkpointAmber;
                    Destroy(orb.GetComponent<Collider>());
                    beacons.Add(r);
                }
            }

            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2.2f, 0f);
            trigger.size = new Vector3(spanWidth, 4.5f, 2.6f);
            var cp = go.AddComponent<CheckpointGate>();
            cp.checkpointIndex = index;
            cp.beaconRenderers = beacons.ToArray();
            cp.respawnOffset = new Vector3(0f, 1.1f, 0f);
        }

        private void CreateBoostPad(Transform parent, string name, Vector3 pos, Vector3 size)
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

        private void CreateStarPickup(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = assets.envStarMesh != null ? assets.envStarMesh : assets.starMesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (assets.envStarMats != null && assets.envStarMats.Length > 0) mr.sharedMaterials = assets.envStarMats;
            else mr.sharedMaterial = assets.star;
            go.transform.localScale = Vector3.one * 1.15f;
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.3f;
            var star = go.AddComponent<CollectibleStar>();

            var burstGo = new GameObject("StarBurst");
            burstGo.transform.SetParent(go.transform, false);
            var ps = burstGo.AddComponent<ParticleSystem>();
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
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });
            em.rateOverTime = 0f;
            burstGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.particleAdditive;
            star.pickupBurst = ps;
        }

        private ParticleSystem CreateConfetti(Transform parent, Vector3 localPos, Color color)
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
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = assets.particleAlpha;
            return ps;
        }

        private void BuildSkyDecor(Transform parent, System.Random rng, float maxZ, WorldTheme world)
        {
            int cloudCount = Mathf.Min(36, 22 + Mathf.RoundToInt(maxZ / 40f));
            for (int i = 0; i < cloudCount; i++)
            {
                float x = (float)(rng.NextDouble() * 220.0 - 110.0);
                if (Mathf.Abs(x) < 18f) x += x >= 0 ? 24f : -24f;
                float y = (float)(rng.NextDouble() * 24.0 - 18.0);
                float z = (float)(rng.NextDouble() * maxZ - 24.0);

                var cloud = new GameObject($"Cloud_{i}");
                cloud.transform.SetParent(parent, false);
                cloud.transform.position = new Vector3(x, y, z);
                var drift = cloud.AddComponent<CloudDrift>();
                drift.driftSpeed = (float)(0.5 + rng.NextDouble() * 1.2);

                int puffs = 3 + rng.Next(2);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.transform.SetParent(cloud.transform, false);
                    puff.transform.localPosition = new Vector3((p - puffs * 0.5f) * 3.8f, (float)(rng.NextDouble() * 1.4 - 0.5), (float)(rng.NextDouble() * 2.4 - 1.2));
                    float sc = (float)(4.2 + rng.NextDouble() * 4.5);
                    puff.transform.localScale = new Vector3(sc * 1.45f, sc * 0.62f, sc);
                    puff.GetComponent<Renderer>().sharedMaterial = assets.cloud;
                    puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Destroy(puff.GetComponent<Collider>());
                }
            }

            // Scenic floating sky islands
            for (int i = 0; i < 8; i++)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                var isle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                isle.transform.SetParent(parent, false);
                isle.transform.position = new Vector3(side * (50f + (float)rng.NextDouble() * 26f), -18f - (float)rng.NextDouble() * 12f, 35f + i * (maxZ / 8.5f));
                float rad = 11f + (i % 3) * 4.5f;
                isle.transform.localScale = new Vector3(rad, rad * 0.52f, rad * 0.92f);
                isle.GetComponent<Renderer>().sharedMaterial = world == WorldTheme.IcyPeaks ? assets.cloud : assets.rock;
                Destroy(isle.GetComponent<Collider>());

                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.transform.SetParent(isle.transform, false);
                cap.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                cap.transform.localScale = new Vector3(0.95f, 0.14f, 0.95f);
                cap.GetComponent<Renderer>().sharedMaterial = assets.cloud;
                Destroy(cap.GetComponent<Collider>());
            }
        }

        private void CreateLaserGate(Transform parent, string name, Vector3 basePos, float cycleSec, float phase)
        {
            if (assets.advLaserGateMesh == null) return;
            var gate = new GameObject(name);
            gate.transform.SetParent(parent, false);
            gate.transform.position = basePos;
            gate.AddComponent<MeshFilter>().sharedMesh = assets.advLaserGateMesh;
            gate.AddComponent<MeshRenderer>().sharedMaterials = assets.advLaserGateMats;

            if (assets.advLaserBeamsMesh != null)
            {
                var beams = new GameObject("Beams");
                beams.transform.SetParent(gate.transform, false);
                beams.AddComponent<MeshFilter>().sharedMesh = assets.advLaserBeamsMesh;
                beams.AddComponent<MeshRenderer>().sharedMaterial = assets.advLaserBeamsMat;

                var col = gate.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.center = new Vector3(0f, 2.4f, 0f);
                col.size = new Vector3(9.0f, 3.6f, 0.7f);

                var lg = gate.AddComponent<LaserGate>();
                lg.beamsObject = beams;
                lg.cycleDuration = cycleSec;
                lg.phaseOffset = phase;
            }
        }

        private void CreateHydraulicLeafDecor(Transform parent, string name, Vector3 pivotPos, float width, float phase)
        {
            if (assets.advHydraulicBridgeMesh == null) return;
            var leaf = new GameObject(name);
            leaf.transform.SetParent(parent, false);
            leaf.transform.position = pivotPos + new Vector3(0f, 0.04f, -4.6f);
            leaf.AddComponent<MeshFilter>().sharedMesh = assets.advHydraulicBridgeMesh;
            leaf.AddComponent<MeshRenderer>().sharedMaterials = assets.advHydraulicBridgeMats;
            leaf.AddComponent<BoxCollider>().size = new Vector3(width, 0.52f, 9.2f);
            leaf.GetComponent<BoxCollider>().center = new Vector3(0f, -0.25f, 4.6f);
            leaf.AddComponent<TrackSurface>().surfaceType = SurfaceType.Metal;
            var hb = leaf.AddComponent<HydraulicBridge>();
            hb.maxOpenAngleDeg = 38f;
            hb.cycleDuration = 7.4f;
            hb.phaseOffset = phase;
        }

        private void CreateWindTurbine(Transform parent, string name, Vector3 basePos, float yawDeg, float bladeSpeed)
        {
            var tower = new GameObject(name);
            tower.transform.SetParent(parent, false);
            tower.transform.position = basePos;
            tower.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            tower.AddComponent<MeshFilter>().sharedMesh = assets.advWindTurbineMesh;
            tower.AddComponent<MeshRenderer>().sharedMaterials = assets.advWindTurbineMats;

            var blades = new GameObject("RotorBlades");
            blades.transform.SetParent(tower.transform, false);
            blades.transform.localPosition = new Vector3(0f, 16.0f, -1.05f);
            blades.AddComponent<MeshFilter>().sharedMesh = assets.advTurbineBladesMesh;
            blades.AddComponent<MeshRenderer>().sharedMaterials = assets.advTurbineBladesMats;
            var rot = blades.AddComponent<WindTurbineRotor>();
            rot.degreesPerSecond = bladeSpeed;
        }
    }
}
