using System.Collections.Generic;
using UnityEngine;
using Aethervale.Core;

namespace Aethervale.Trading
{
    /// <summary>
    /// Fase 3: Visualisasi fisik Kafilah Darat (gerobak dagang) & Kapal Niaga (Cog Ship)
    /// yang bergerak di jalan jembatan kota & aliran sungai setiap kali transaksi dagang terjadi.
    /// Ringan di GTX 1650 (maksimal 3 entitas aktif tanpa komponen Rigidbody/physics berat).
    /// </summary>
    public sealed class PhysicalTradeRouteController : MonoBehaviour
    {
        [Header("Wave 2 Prefabs (Fallback Prosedural Otomatis Jika Belum Di-import)")]
        [SerializeField] private GameObject caravanWagonPrefab;
        [SerializeField] private GameObject merchantShipPrefab;
        [SerializeField] private Material woodMaterial;
        [SerializeField] private Material canvasMaterial;

        private sealed class ActiveCarrier
        {
            public GameObject go;
            public Vector3 startPos;
            public Vector3 endPos;
            public float duration;
            public float elapsed;
            public bool isMaritime;
        }

        private readonly List<ActiveCarrier> _carriers = new List<ActiveCarrier>();
        private Transform _carriersRoot;

        public void ConfigureVisuals(GameObject wagonPrefab, GameObject shipPrefab, Material woodMat, Material canvasMat)
        {
            if (wagonPrefab != null) caravanWagonPrefab = wagonPrefab;
            if (shipPrefab != null) merchantShipPrefab = shipPrefab;
            if (woodMat != null) woodMaterial = woodMat;
            if (canvasMat != null) canvasMaterial = canvasMat;
        }

        private void Start()
        {
            GameObject root = new GameObject("PhysicalTradeCarriers");
            _carriersRoot = root.transform;

            if (RealWorldEconomyEngine.Instance != null)
            {
                RealWorldEconomyEngine.Instance.OnTradeExecuted += HandleTradeExecuted;
            }
        }

        private void OnDestroy()
        {
            if (RealWorldEconomyEngine.Instance != null)
            {
                RealWorldEconomyEngine.Instance.OnTradeExecuted -= HandleTradeExecuted;
            }
        }

        private void HandleTradeExecuted(TradeChannelType channel, string itemId, int qty, bool isSell)
        {
            if (channel == TradeChannelType.AstralPortal) return;
            if (_carriers.Count >= 3) return;

            bool maritime = channel == TradeChannelType.MaritimeCog;
            SpawnCarrier(maritime, outbound: isSell);
        }

        private void SpawnCarrier(bool maritime, bool outbound)
        {
            if (_carriersRoot == null) return;

            Vector3 townRoad = new Vector3(72f, 0f, 52f);
            Vector3 southBridge = new Vector3(72f, 0f, -58f);
            Vector3 riverHarbor = new Vector3(96f, WorldTerrainSampler.WaterLevelY + 0.12f, -18f);
            Vector3 riverExit = new Vector3(175f, WorldTerrainSampler.WaterLevelY + 0.12f, -88f);

            Vector3 a = maritime ? (outbound ? riverHarbor : riverExit) : (outbound ? townRoad : southBridge);
            Vector3 b = maritime ? (outbound ? riverExit : riverHarbor) : (outbound ? southBridge : townRoad);

            GameObject go;
            if (maritime)
            {
                go = merchantShipPrefab != null ? Instantiate(merchantShipPrefab, _carriersRoot) : BuildProceduralShip(_carriersRoot);
                go.name = "TradeCarrier_MerchantCog";
            }
            else
            {
                go = caravanWagonPrefab != null ? Instantiate(caravanWagonPrefab, _carriersRoot) : BuildProceduralWagon(_carriersRoot);
                go.name = "TradeCarrier_CaravanWagon";
            }

            go.transform.position = a;
            _carriers.Add(new ActiveCarrier
            {
                go = go,
                startPos = a,
                endPos = b,
                duration = maritime ? 28f : 24f,
                elapsed = 0f,
                isMaritime = maritime
            });
        }

        private void Update()
        {
            for (int i = _carriers.Count - 1; i >= 0; i--)
            {
                ActiveCarrier c = _carriers[i];
                if (c.go == null)
                {
                    _carriers.RemoveAt(i);
                    continue;
                }

                c.elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(c.elapsed / c.duration);
                Vector3 pos = Vector3.Lerp(c.startPos, c.endPos, t);

                if (c.isMaritime)
                {
                    pos.y = WorldTerrainSampler.WaterLevelY + 0.14f + Mathf.Sin(Time.time * 2.2f + i) * 0.08f;
                }
                else
                {
                    float groundY = WorldTerrainSampler.SampleHeight(pos.x, pos.z);
                    if (WorldTerrainSampler.IsNearBridgeDeck(pos.x, pos.z))
                    {
                        groundY = Mathf.Max(groundY, WorldTerrainSampler.WaterLevelY + 2.8f);
                    }
                    pos.y = groundY + 0.15f;
                }

                Vector3 dir = c.endPos - c.startPos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    c.go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
                c.go.transform.position = pos;

                if (t >= 1f)
                {
                    Destroy(c.go);
                    _carriers.RemoveAt(i);
                }
            }
        }

        private GameObject BuildProceduralWagon(Transform parent)
        {
            GameObject root = new GameObject("ProcCaravanWagon");
            root.transform.SetParent(parent, false);
            Material wMat = woodMaterial != null ? woodMaterial : CreateMat(new Color(0.42f, 0.28f, 0.16f));
            Material cMat = canvasMaterial != null ? canvasMaterial : CreateMat(new Color(0.86f, 0.80f, 0.68f));

            MakePart(PrimitiveType.Cube, "Bed", root.transform, new Vector3(0f, 0.85f, 0f), new Vector3(1.8f, 0.55f, 3.2f), wMat);
            MakePart(PrimitiveType.Cylinder, "Canopy", root.transform, new Vector3(0f, 1.75f, 0f), new Vector3(1.7f, 1.55f, 1.7f), cMat, Quaternion.Euler(90f, 0f, 0f));
            return root;
        }

        private GameObject BuildProceduralShip(Transform parent)
        {
            GameObject root = new GameObject("ProcMerchantCog");
            root.transform.SetParent(parent, false);
            Material wMat = woodMaterial != null ? woodMaterial : CreateMat(new Color(0.38f, 0.25f, 0.14f));
            Material cMat = canvasMaterial != null ? canvasMaterial : CreateMat(new Color(0.92f, 0.88f, 0.78f));

            MakePart(PrimitiveType.Cube, "Hull", root.transform, new Vector3(0f, 0.7f, 0f), new Vector3(2.8f, 1.4f, 7.2f), wMat);
            MakePart(PrimitiveType.Cylinder, "Mast", root.transform, new Vector3(0f, 3.6f, 0f), new Vector3(0.24f, 3.2f, 0.24f), wMat);
            MakePart(PrimitiveType.Cube, "Sail", root.transform, new Vector3(0f, 4.0f, 0.35f), new Vector3(3.6f, 3.2f, 0.18f), cMat);
            return root;
        }

        private static void MakePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
        }

        private static Material CreateMat(Color col)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(sh) { enableInstancing = true };
            m.SetColor("_BaseColor", col);
            return m;
        }
    }
}
