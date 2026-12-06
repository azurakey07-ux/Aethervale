using Aethervale.Core;
using Aethervale.Visuals;
using UnityEngine;

namespace Aethervale.Grid
{
    /// <summary>
    /// Pondasi Dinding Batu Penahan Otomatis (Adaptive Cobblestone Retaining Foundation — sesuai Referensi Gambar 6 & 7):
    /// - Dinding & atap rumah tetap berdiri tegak lurus gravitasi (tidak miring seperti mau roboh).
    /// - Saat ditaruh atau digeser (preview) di tanah miring, pondasi batu pahat beserta 4 pilar sudutnya
    ///   otomatis memanjang ke bawah menembus sisi lereng terendah sehingga tidak pernah melayang!
    /// - Dilengkapi undakan tangga batu otomatis pada sisi pintu depan jika tanah di depan lebih rendah.
    /// </summary>
    [DisallowMultipleComponent]
    public class SlopeAdaptiveFoundation : MonoBehaviour, ISlopeAdaptivePlacement
    {
        [SerializeField] private Material stoneMasonryMaterial;
        [SerializeField] private float embedMargin = 0.42f;

        private Transform _foundationRoot;
        private Transform _mainSkirtBlock;
        private Transform[] _cornerButtresses;
        private Transform[] _entrySteps;
        private bool _builtParts;

        public void SetStoneMaterial(Material mat)
        {
            stoneMasonryMaterial = mat;
        }

        private void Start()
        {
            PlaceableObject po = GetComponent<PlaceableObject>();
            if (po != null && po.IsPlaced)
            {
                float hs = WorldTerrainSampler.HorizontalScale;
                Vector2Int sz = po.EffectiveSize;
                AdaptToTerrain(transform.position, new Vector2(sz.x * hs, sz.y * hs), po.RotationIndex, false);
            }
        }

        public void AdaptToTerrain(Vector3 worldPos, Vector2 worldFootprintSize, int rotationIndex, bool isPreview)
        {
            EnsureFoundationParts();

            float hx = Mathf.Max(0.4f, worldFootprintSize.x * 0.5f - 0.06f);
            float hz = Mathf.Max(0.4f, worldFootprintSize.y * 0.5f - 0.06f);

            float h00 = WorldTerrainSampler.SampleHeight(worldPos.x - hx, worldPos.z - hz);
            float h10 = WorldTerrainSampler.SampleHeight(worldPos.x + hx, worldPos.z - hz);
            float h01 = WorldTerrainSampler.SampleHeight(worldPos.x - hx, worldPos.z + hz);
            float h11 = WorldTerrainSampler.SampleHeight(worldPos.x + hx, worldPos.z + hz);
            float hMid = WorldTerrainSampler.SampleHeight(worldPos.x, worldPos.z);

            float minY = Mathf.Min(hMid, Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11)));
            float drop = worldPos.y - minY;

            // Di tanah rata sempurna, sembunyikan dinding penahan tambahan agar tetap ramping
            if (drop < 0.08f)
            {
                if (_foundationRoot.gameObject.activeSelf)
                {
                    _foundationRoot.gameObject.SetActive(false);
                }
                return;
            }

            if (!_foundationRoot.gameObject.activeSelf)
            {
                _foundationRoot.gameObject.SetActive(true);
            }

            // Panjang lokal menggunakan BaseSize * HorizontalScale (v1 = 1m/sel, v2 = 3m/sel)
            float hs = WorldTerrainSampler.HorizontalScale;
            PlaceableObject po = GetComponent<PlaceableObject>();
            Vector2Int baseSz = po != null ? po.BaseSize : new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(worldFootprintSize.x / hs)), Mathf.Max(1, Mathf.RoundToInt(worldFootprintSize.y / hs)));
            float localW = Mathf.Max(0.85f * hs, baseSz.x * hs - 0.10f * hs);
            float localL = Mathf.Max(0.85f * hs, baseSz.y * hs - 0.10f * hs);

            float skirtHeight = drop + embedMargin * Mathf.Lerp(1f, 1.5f, (hs - 1f) * 0.5f);
            float topY = 0.08f;
            _mainSkirtBlock.localPosition = new Vector3(0f, topY - skirtHeight * 0.5f, 0f);
            _mainSkirtBlock.localScale = new Vector3(localW, skirtHeight, localL);

            // 4 Pilar Batu Sudut Penopang (Corner Retaining Buttresses)
            float bx = localW * 0.5f;
            float bz = localL * 0.5f;
            float buttressW = 0.24f * Mathf.Lerp(1f, 1.8f, (hs - 1f) * 0.5f);
            Vector3[] localCorners =
            {
                new Vector3(-bx, topY - skirtHeight * 0.5f, -bz),
                new Vector3( bx, topY - skirtHeight * 0.5f, -bz),
                new Vector3(-bx, topY - skirtHeight * 0.5f,  bz),
                new Vector3( bx, topY - skirtHeight * 0.5f,  bz)
            };

            for (int i = 0; i < 4; i++)
            {
                _cornerButtresses[i].localPosition = localCorners[i];
                _cornerButtresses[i].localScale = new Vector3(buttressW, skirtHeight + 0.04f, buttressW);
            }

            // Tangga Batu Otomatis di sisi depan bangunan (-Z lokal) jika tanah depan lebih rendah!
            Vector3 frontWorld = transform.TransformPoint(new Vector3(0f, 0f, -(localL * 0.5f + 0.35f)));
            float frontGroundY = WorldTerrainSampler.SampleHeight(frontWorld.x, frontWorld.z);
            float frontDrop = Mathf.Clamp(worldPos.y - frontGroundY, 0f, 2.2f);
            int neededSteps = frontDrop > 0.16f ? Mathf.Clamp(Mathf.CeilToInt(frontDrop / 0.28f), 1, _entrySteps.Length) : 0;

            for (int s = 0; s < _entrySteps.Length; s++)
            {
                if (s < neededSteps)
                {
                    _entrySteps[s].gameObject.SetActive(true);
                    float t = (s + 1) / (float)neededSteps;
                    float stepTopY = Mathf.Lerp(0.06f, -frontDrop, t);
                    float stepH = Mathf.Max(0.22f, frontDrop / neededSteps + 0.25f);
                    float zOut = -(localL * 0.5f + 0.16f + s * 0.24f);
                    _entrySteps[s].localPosition = new Vector3(0f, stepTopY - stepH * 0.5f, zOut);
                    _entrySteps[s].localScale = new Vector3(Mathf.Min(1.1f, localW * 0.52f), stepH, 0.28f);
                }
                else
                {
                    _entrySteps[s].gameObject.SetActive(false);
                }
            }
        }

        private void EnsureFoundationParts()
        {
            if (_builtParts && _foundationRoot != null)
            {
                return;
            }

            Transform existing = transform.Find("SlopeRetainingFoundation");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            Material mat = stoneMasonryMaterial;
            if (mat == null)
            {
                Shader sh = Shader.Find("Aethervale/StylizedPastoralToon") ?? Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(sh) { color = new Color(0.68f, 0.65f, 0.60f) };
                mat.SetColor("_BaseColor", mat.color);
            }

            _foundationRoot = new GameObject("SlopeRetainingFoundation").transform;
            _foundationRoot.SetParent(transform, false);
            _foundationRoot.localPosition = Vector3.zero;
            _foundationRoot.localRotation = Quaternion.identity;

            _mainSkirtBlock = CreateBlock(_foundationRoot, "RetainingMasonryWall", mat);
            _cornerButtresses = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                _cornerButtresses[i] = CreateBlock(_foundationRoot, $"CornerButtress_{i}", mat);
            }

            _entrySteps = new Transform[5];
            for (int s = 0; s < _entrySteps.Length; s++)
            {
                _entrySteps[s] = CreateBlock(_foundationRoot, $"AutoStoneStep_{s}", mat);
                _entrySteps[s].gameObject.SetActive(false);
            }

            _builtParts = true;
        }

        private static Transform CreateBlock(Transform parent, string name, Material mat)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = ProceduralMeshBuilder.GetOrCreateRuntimeChamferBox();

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            return go.transform;
        }
    }
}
