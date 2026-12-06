using Aethervale.Core;
using Aethervale.Grid;
using UnityEngine;

namespace Aethervale.Farming
{
    /// <summary>
    /// Adaptasi Petak Pertanian / Sawah di Lahan Miring (Terrain-Conforming & Terraced Paddy):
    /// - Pada lereng landai-sedang (0..15 derajat): petak tanah beralur & pagar tepi miring menempel mulus
    ///   mengikuti bidang normal lereng bukit, sedangkan batang tanaman tetap tumbuh tegak ke arah matahari!
    /// - Pada lereng agak curam (15..34 derajat): membentuk Sawah Sengkedan / Terasering dengan dinding batu
    ///   penahan tanah otomatis di bagian bawah lereng!
    /// </summary>
    [DisallowMultipleComponent]
    public class TerrainConformingFarm : MonoBehaviour, ISlopeAdaptivePlacement
    {
        [SerializeField] private Material terraceStoneMaterial;
        [SerializeField] private Transform soilBedGroup;
        [SerializeField] private Transform growingCropsGroup;
        [SerializeField] private Transform readyCropsGroup;

        private Transform _terraceSkirt;

        public void ConfigureReferences(Transform soilGroup, Transform growingGroup, Transform readyGroup, Material stoneMat)
        {
            soilBedGroup = soilGroup;
            growingCropsGroup = growingGroup;
            readyCropsGroup = readyGroup;
            terraceStoneMaterial = stoneMat;
        }

        private void Start()
        {
            PlaceableObject po = GetComponent<PlaceableObject>();
            if (po != null && po.IsPlaced)
            {
                float hs = WorldTerrainSampler.HorizontalScale;
                AdaptToTerrain(transform.position, Vector2.one * hs, po.RotationIndex, false);
            }
        }

        public void AdaptToTerrain(Vector3 worldPos, Vector2 worldFootprintSize, int rotationIndex, bool isPreview)
        {
            AutoResolveGroups();

            float hs = WorldTerrainSampler.HorizontalScale;
            float halfSample = 0.45f * hs;
            Vector3 normal = WorldTerrainSampler.SampleNormal(worldPos.x, worldPos.z);
            float slopeDeg = Vector3.Angle(normal, Vector3.up);

            float h00 = WorldTerrainSampler.SampleHeight(worldPos.x - halfSample, worldPos.z - halfSample);
            float h10 = WorldTerrainSampler.SampleHeight(worldPos.x + halfSample, worldPos.z - halfSample);
            float h01 = WorldTerrainSampler.SampleHeight(worldPos.x - halfSample, worldPos.z + halfSample);
            float h11 = WorldTerrainSampler.SampleHeight(worldPos.x + halfSample, worldPos.z + halfSample);
            float minY = Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11));
            float maxY = Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11));
            float drop = Mathf.Max(0f, maxY - minY);

            // Lereng < 15 derajat: tanah menempel 100% miring mengikuti kontur; > 15 derajat: mode Sawah Terasering (setengah miring + benteng batu bawah)
            float tiltBlend = slopeDeg <= 15f ? 1.0f : 0.48f;
            Vector3 blendedUp = Vector3.Slerp(Vector3.up, normal, tiltBlend).normalized;
            Quaternion slopeRot = Quaternion.FromToRotation(Vector3.up, blendedUp);

            if (soilBedGroup != null)
            {
                soilBedGroup.rotation = slopeRot * Quaternion.Euler(0f, rotationIndex * 90f, 0f);
                // Sedikit turunkan pusat tanah pada lereng agar seluruh tepi atas menancap rapat tanpa celah
                soilBedGroup.localPosition = new Vector3(0f, -drop * 0.12f, 0f);
            }

            // Batang tanaman tetap tegak ke langit (Vector3.up), tetapi akar tiap baris mengikuti bidang miring tanah!
            AlignCropStalksToSlope(growingCropsGroup, blendedUp, -drop * 0.12f + 0.15f);
            AlignCropStalksToSlope(readyCropsGroup, blendedUp, -drop * 0.12f + 0.15f);

            // Aktifkan Dinding Batu Terasering Sawah apabila kemiringan cukup terasa
            EnsureTerraceSkirt();
            if (_terraceSkirt != null)
            {
                if (drop > 0.10f)
                {
                    _terraceSkirt.gameObject.SetActive(true);
                    float h = drop + 0.36f * Mathf.Lerp(1f, 1.4f, (hs - 1f) * 0.5f);
                    _terraceSkirt.localPosition = new Vector3(0f, 0.05f - h * 0.5f, 0f);
                    _terraceSkirt.localScale = new Vector3(0.94f * hs, h, 0.94f * hs);
                }
                else
                {
                    _terraceSkirt.gameObject.SetActive(false);
                }
            }
        }

        private static void AlignCropStalksToSlope(Transform cropGroup, Vector3 planeNormal, float centerOffsetY)
        {
            if (cropGroup == null)
            {
                return;
            }

            cropGroup.rotation = Quaternion.identity;
            cropGroup.localPosition = new Vector3(0f, centerOffsetY, 0f);

            // Geser Y tiap tunas/batang berdasarkan kemiringan bidang (n.x * x + n.y * y + n.z * z = 0 -> y = -(nx*x + nz*z)/ny)
            float ny = Mathf.Max(0.35f, planeNormal.y);
            for (int i = 0; i < cropGroup.childCount; i++)
            {
                Transform child = cropGroup.GetChild(i);
                Vector3 lp = child.localPosition;
                float slopeDeltaY = -(planeNormal.x * lp.x + planeNormal.z * lp.z) / ny;

                // Simpan tinggi dasar batang vs kepala gandum berdasarkan nama
                float basePartY = 0.14f;
                if (child.name.StartsWith("Stalk")) basePartY = 0.25f;
                else if (child.name.StartsWith("WheatEar")) basePartY = 0.52f;

                child.localPosition = new Vector3(lp.x, basePartY + slopeDeltaY, lp.z);
            }
        }

        private void AutoResolveGroups()
        {
            if (soilBedGroup == null)
            {
                soilBedGroup = transform.Find("SoilBedPivot");
            }

            if (growingCropsGroup == null)
            {
                growingCropsGroup = transform.Find("GrowingVisual");
            }

            if (readyCropsGroup == null)
            {
                readyCropsGroup = transform.Find("ReadyVisual");
            }
        }

        private void EnsureTerraceSkirt()
        {
            if (_terraceSkirt != null)
            {
                return;
            }

            Transform existing = transform.Find("PaddyTerraceStoneSkirt");
            if (existing != null)
            {
                _terraceSkirt = existing;
                return;
            }

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PaddyTerraceStoneSkirt";
            go.transform.SetParent(transform, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            if (terraceStoneMaterial != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = terraceStoneMaterial;
            }

            _terraceSkirt = go.transform;
            _terraceSkirt.gameObject.SetActive(false);
        }
    }
}
