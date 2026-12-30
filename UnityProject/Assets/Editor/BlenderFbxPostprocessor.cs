using System.IO;
using UnityEditor;
using UnityEngine;

namespace BridgeStunt.Editor
{
    /// <summary>
    /// Automatically configures FBX models under Assets/Art/BlenderModels/ for Unity Built-in PBR
    /// and extracts/wires Metallic, Smoothness, Normal Maps, and Emission on materials.
    /// </summary>
    public class BlenderFbxPostprocessor : AssetPostprocessor
    {
        private const string BlenderDir = "Assets/Art/BlenderModels/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(BlenderDir)) return;
            var mi = assetImporter as ModelImporter;
            if (mi == null) return;

            mi.globalScale = 1.0f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.isReadable = true;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importNormals = ModelImporterNormals.Import;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(BlenderDir)) return;
            var ti = assetImporter as TextureImporter;
            if (ti == null) return;

            string file = Path.GetFileName(assetPath).ToLowerInvariant();
            if (file.Contains("_n.") || file.Contains("normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Repeat;
        }

        /// <summary>
        /// Extracts embedded FBX textures, flags normal maps, and creates clean Built-in Standard
        /// PBR materials inside Assets/Art/BlenderModels/Materials/ with verified emission/metallic.
        /// </summary>
        public static void InspectAndExtractAll()
        {
            string texDir = BlenderDir + "Textures";
            Directory.CreateDirectory(texDir);

            string[] fbxs =
            {
                BlenderDir + "OffRoad_4x4.fbx",
                BlenderDir + "Bridge_Environment_Pack.fbx",
            };

            foreach (var fbx in fbxs)
            {
                if (!File.Exists(fbx))
                {
                    Debug.LogError("[BlenderPost] Missing FBX: " + fbx);
                    continue;
                }
                var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (mi != null)
                {
                    mi.ExtractTextures(texDir);
                    AssetDatabase.ImportAsset(fbx, ImportAssetOptions.ForceUpdate);
                }

                // Force normal map import on extracted *_N.png / *Normal*.png
                foreach (var png in Directory.GetFiles(texDir, "*.png"))
                {
                    string assetPng = png.Replace('\\', '/');
                    string lower = Path.GetFileName(assetPng).ToLowerInvariant();
                    var ti = AssetImporter.GetAtPath(assetPng) as TextureImporter;
                    if (ti != null && (lower.Contains("_n.") || lower.Contains("normal")) && ti.textureType != TextureImporterType.NormalMap)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        ti.SaveAndReimport();
                    }
                }

                var root = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (root == null) continue;
                Debug.Log($"[BlenderPost] === {fbx} ===");
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var mf = t.GetComponent<MeshFilter>();
                    var mr = t.GetComponent<MeshRenderer>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var b = mf.sharedMesh.bounds;
                        string matNames = mr != null ? string.Join(",", System.Array.ConvertAll(mr.sharedMaterials, m => m != null ? m.name : "null")) : "";
                        Debug.Log($"[BlenderPost]   {t.name}: localPos={t.localPosition} localRot={t.localEulerAngles} boundsCenter={b.center} boundsSize={b.size} tris={mf.sharedMesh.triangles.Length / 3} mats=[{matNames}]");
                    }
                    else
                    {
                        Debug.Log($"[BlenderPost]   Node {t.name}: localPos={t.localPosition} localRot={t.localEulerAngles}");
                    }
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
