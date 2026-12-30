using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Serialized palette of procedural PBR materials, meshes, and PhysicsMaterials
    /// so LevelBuilder can generate all 50 levels at runtime with zero Shader.Find issues on WebGL.
    /// </summary>
    public class LevelSharedAssets : MonoBehaviour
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
        public Material truckDark;
        public Material chrome;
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
        public Mesh starMesh;

        [Header("Blender Sculpted Environment Meshes")]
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

        [Header("v5.0 Advanced Stunt Pack Meshes")]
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
}
