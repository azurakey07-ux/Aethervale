using System.Collections.Generic;
using Aethervale.Core;
using Aethervale.Grid;
using Aethervale.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Aethervale.Visuals
{
    /// <summary>
    /// Menghidupkan suasana desa seperti ilustrasi Ghibli/Eropa:
    /// - Warga desa (Villagers) berjalan santai di sepanjang jalan setapak antar bangunan.
    /// - Klik/tap warga desa untuk membuatnya melompat senang, melambai, dan sesekali memberi bonus koin!
    /// - Awan putih lembut bergerak perlahan mengelilingi lembah.
    /// </summary>
    public class VillageLifeController : MonoBehaviour
    {
        private class VillagerAgent
        {
            public Transform root;
            public Transform bodyPivot;
            public VillagerRig rig;
            public Vector3 currentTarget;
            public float speed;
            public float pauseTimer;
            public float hopTimer;
            public float phaseOffset;
        }

        private class VillagerRig
        {
            public Transform hips;
            public Transform chest;
            public Transform head;
            public Transform leftArm;
            public Transform leftLowerArm;
            public Transform rightArm;
            public Transform rightLowerArm;
            public Transform leftLeg;
            public Transform leftLowerLeg;
            public Transform rightLeg;
            public Transform rightLowerLeg;

            public Quaternion chestBaseRot;
            public Quaternion headBaseRot;
            public Quaternion leftArmBaseRot;
            public Quaternion leftLowerArmBaseRot;
            public Quaternion rightArmBaseRot;
            public Quaternion rightLowerArmBaseRot;
            public Quaternion leftLegBaseRot;
            public Quaternion leftLowerLegBaseRot;
            public Quaternion rightLegBaseRot;
            public Quaternion rightLowerLegBaseRot;

            public bool HasArticulatedRig => hips != null && leftLeg != null && rightLeg != null;
        }

        private class CreatureRig
        {
            public Transform body;
            public Transform neck;
            public Transform head;
            public Transform tail;
            public Transform tailTip;
            public Transform frontLeftLeg;
            public Transform frontLeftLowerLeg;
            public Transform frontRightLeg;
            public Transform frontRightLowerLeg;
            public Transform backLeftLeg;
            public Transform backLeftLowerLeg;
            public Transform backRightLeg;
            public Transform backRightLowerLeg;
            public Transform leftWing;
            public Transform leftWingTip;
            public Transform rightWing;
            public Transform rightWingTip;

            public Vector3 bodyBaseLocalPos;
            public Quaternion bodyBaseRot;
            public Quaternion neckBaseRot;
            public Quaternion headBaseRot;
            public Quaternion tailBaseRot;
            public Quaternion tailTipBaseRot;
            public Quaternion frontLeftLegBaseRot;
            public Quaternion frontLeftLowerLegBaseRot;
            public Quaternion frontRightLegBaseRot;
            public Quaternion frontRightLowerLegBaseRot;
            public Quaternion backLeftLegBaseRot;
            public Quaternion backLeftLowerLegBaseRot;
            public Quaternion backRightLegBaseRot;
            public Quaternion backRightLowerLegBaseRot;
            public Quaternion leftWingBaseRot;
            public Quaternion leftWingTipBaseRot;
            public Quaternion rightWingBaseRot;
            public Quaternion rightWingTipBaseRot;

            public bool HasWings => leftWing != null && rightWing != null;
            public bool HasArticulatedRig => body != null && (frontLeftLeg != null || leftWing != null);
        }

        private class CreatureAgent
        {
            public Transform root;
            public Transform visualPivot;
            public CreatureRig rig;
            public string displayName;
            public string greeting;
            public Color sparkleColor;
            public Vector3 homeCenter;
            public float roamRadius;
            public Vector3 target;
            public float speed;
            public float strideRate;
            public float wingFlapRate;
            public float walkPhase;
            public float pauseTimer;
            public float cheerTimer;
            public float baseYawOffset;
            public float nextEssenceTime;
            public MeshRenderer[] gpuAnimRenderers;
            public MaterialPropertyBlock gpuAnimBlock;
            public float walkBlend;
            public float grazeBlend;
            public bool isGrazingPause;
        }

        private class DriftingCloud
        {
            public Transform transform;
            public float speed;
            public float baseX;
            public float spanX;
        }

        private static readonly string[] DefaultVillagerAssetPaths =
        {
            "Assets/Art/Characters/MedievalVillager/medieval_villager.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_villager_female.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_farmer.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_artisan.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_baker.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_apothecary.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_blacksmith.glb",
            "Assets/Art/Characters/MedievalVillager/medieval_scholar.glb"
        };

        private static readonly string[] DefaultCreatureAssetPaths =
        {
            "Assets/Art/Creatures/FantasyCreatures/creature_feather_gryphon.glb",
            "Assets/Art/Creatures/FantasyCreatures/creature_mooncalf.glb",
            "Assets/Art/Creatures/FantasyCreatures/creature_sylvan_stag.glb",
            "Assets/Art/Creatures/FantasyCreatures/creature_aether_tortoise.glb"
        };

        public static readonly string[] DefaultV2CreatureAssetPaths =
        {
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_gryphon.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_stag.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_wolf.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_sheep.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_cow.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_tortoise.glb",
            "Assets/Art/AethervaleV2/Creatures/bg3_creature_horse.glb"
        };

        [Header("Villager Settings")]
        [SerializeField] private int villagerCount = 18;
        [SerializeField] private float villagerMoveSpeed = 1.65f;

        [Header("Villager 3D Models (Medieval Villager .glb)")]
        [SerializeField] private GameObject[] villagerModelPrefabs;
        [SerializeField, Range(0.25f, 2.2f)] private float villagerVisualScale = 0.50f;
        [SerializeField] private bool varyTunicColors = true;

        [Header("Fantasy & BG3 Wildlife Creatures (.glb)")]
        [SerializeField] private bool spawnFantasyCreatures = true;
        [SerializeField] private bool useV2Bg3Wildlife = false;
        [SerializeField] private GameObject[] creatureModelPrefabs;
        [SerializeField, Range(0.35f, 2.5f)] private float creatureVisualScale = 0.68f;

        [Header("Sky Clouds")]
        [SerializeField] private int cloudClusterCount = 14;

        private readonly List<VillagerAgent> _villagers = new List<VillagerAgent>();
        private readonly List<CreatureAgent> _creatures = new List<CreatureAgent>();
        private readonly List<DriftingCloud> _clouds = new List<DriftingCloud>();
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>(8);

        private Vector3[] _patrolPoints;
        private Camera _mainCam;
        private IsometricCameraController _camController;
        private GridManager _gridManager;
        private bool _pointerTracking;
        private Vector2 _pointerDownPos;
        private float _nextCoinGiftTime;

        private static readonly string[] VillagerGreetings =
        {
            "Pagi yang cerah di Aethervale!",
            "Roti Mana baru keluar dari tungku!",
            "Ladang gandum berkilau indah!",
            "Ramuan herbal segar siap diracik!",
            "Besi Mithril tempaan terbaik hari ini!",
            "Gulungan mantra kuno baru ditemukan!",
            "Semoga kafilah portal selamat!",
            "Hidup makmur di bawah Citadel!"
        };

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void Start()
        {
            _mainCam = Camera.main;
            _camController = FindAnyObjectByType<IsometricCameraController>();

            float ws = WorldTerrainSampler.HorizontalScale;
            _patrolPoints = new[]
            {
                new Vector3(24.0f * ws, 0f, 3.5f * ws),   // Gerbang Kembar Jembatan Selatan
                new Vector3(21.5f * ws, 0f, 7.5f * ws),   // Pelataran Warriors' Barracks
                new Vector3(32.5f * ws, 0f, 7.5f * ws),   // Jalan menuju Astral Portal Dock
                new Vector3(24.0f * ws, 0f, 15.0f * ws),  // Persimpangan Jalan Raya Selatan
                new Vector3(14.5f * ws, 0f, 14.0f * ws),  // Tepi Ladang Tanaman Irigasi
                new Vector3(8.5f * ws, 0f, 10.5f * ws),   // Halaman Grand Barn, Royal Silo & Gryphon Coop
                new Vector3(24.0f * ws, 0f, 21.5f * ws),  // Pasar Selatan Alun-Alun
                new Vector3(25.5f * ws, 0f, 24.0f * ws),  // Bundaran Air Mancur & Mana Bakery
                new Vector3(21.5f * ws, 0f, 25.5f * ws),  // Depan Arcane Apothecary & Pasar Utara
                new Vector3(28.0f * ws, 0f, 24.5f * ws),  // Depan Aethervale Guildhall & Inn
                new Vector3(15.5f * ws, 0f, 27.5f * ws),  // Lorong Runic Forge & Peasant Cottage
                new Vector3(32.5f * ws, 0f, 31.8f * ws)   // Pelataran Megah Royal Citadel
            };

            SpawnVillagers();
            if (spawnFantasyCreatures)
            {
                SpawnFantasyCreatures();
            }
            if (!WorldTerrainSampler.IsVersion2 && cloudClusterCount > 0)
            {
                SpawnClouds();
            }

            _gridManager = FindAnyObjectByType<GridManager>();
            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced += HandleBuildingPlacedForCreatures;
            }
        }

        private void OnDestroy()
        {
            if (_gridManager != null)
            {
                _gridManager.OnObjectPlaced -= HandleBuildingPlacedForCreatures;
            }
        }

        private void HandleBuildingPlacedForCreatures(PlaceableObject obj, Vector2Int _)
        {
            if (obj == null || obj.IsPreview || obj.ObjectId != "bld_aether_beast_sanctuary")
            {
                return;
            }

            Vector3 sanctuaryPos = obj.transform.position;
            bool movedGryphon = false;
            bool movedTortoise = false;
            for (int i = 0; i < _creatures.Count; i++)
            {
                CreatureAgent c = _creatures[i];
                if (!movedGryphon && c.displayName.Contains("Gryphon"))
                {
                    movedGryphon = true;
                    c.homeCenter = sanctuaryPos;
                    c.roamRadius = 4.5f;
                    c.target = PickCreatureRoamTarget(sanctuaryPos, 4.5f);
                    c.pauseTimer = 0f;
                    c.cheerTimer = 0.65f;
                }
                else if (!movedTortoise && c.displayName.Contains("Tortoise"))
                {
                    movedTortoise = true;
                    c.homeCenter = sanctuaryPos;
                    c.roamRadius = 4.5f;
                    c.target = PickCreatureRoamTarget(sanctuaryPos, 4.5f);
                    c.pauseTimer = 0f;
                    c.cheerTimer = 0.65f;
                }
            }

            WorldFeedbackManager.SpawnSparkles(sanctuaryPos + Vector3.up * 1.4f, new Color(0.45f, 0.95f, 1f), 18);
            UIManager.Instance?.ShowToast("Feather-Gryphon & Runic Tortoise mulai menuju Aether Beast Sanctuary!", 3.0f);
        }

        private void Update()
        {
            float buffMult = KingdomQuestAndHudWidget.WorkerSpeedBuffUnlocked ? 1.15f : 1.0f;
            float dt = Time.deltaTime * buffMult;
            UpdateVillagers(dt);
            UpdateFantasyCreatures(dt);
            UpdateClouds(Time.deltaTime);
            HandleVillagerTap();
        }

        private void SpawnVillagers()
        {
            Shader toonShader = Shader.Find("Aethervale/StylizedPastoralToon");
            if (toonShader == null)
            {
                toonShader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Color[] tunicColors =
            {
                new Color(0.76f, 0.64f, 0.42f), // Linen alami pria
                new Color(0.60f, 0.64f, 0.48f), // Sage alami wanita
                new Color(0.78f, 0.34f, 0.26f), // Merah terakota
                new Color(0.26f, 0.50f, 0.72f), // Biru kobalt
                new Color(0.36f, 0.60f, 0.34f), // Hijau hutan
                new Color(0.80f, 0.60f, 0.24f), // Ochre hangat
                new Color(0.58f, 0.36f, 0.62f)  // Plum abad pertengahan
            };

            List<GameObject> modelPrefabs = ResolveVillagerModelPrefabs();
            bool has3dModels = modelPrefabs.Count > 0;

            Material skinMat = null;
            Material hatMat = null;
            Material pantsMat = null;
            if (!has3dModels)
            {
                skinMat = CreateRuntimeMat(toonShader, new Color(0.96f, 0.82f, 0.69f));
                hatMat = CreateRuntimeMat(toonShader, new Color(0.90f, 0.76f, 0.46f));
                pantsMat = CreateRuntimeMat(toonShader, new Color(0.34f, 0.26f, 0.20f));
            }

            Dictionary<int, Material> cachedTunicMats = new Dictionary<int, Material>();
            Dictionary<int, Material> cachedTrimMats = new Dictionary<int, Material>();

            Transform holder = new GameObject("Villagers").transform;
            holder.SetParent(transform, false);

            for (int i = 0; i < villagerCount; i++)
            {
                GameObject rootGo = new GameObject($"Villager_{i + 1}");
                rootGo.transform.SetParent(holder, false);
                Vector3 startPos = _patrolPoints[i % _patrolPoints.Length] + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
                startPos.y = WorldTerrainSampler.SampleHeight(startPos.x, startPos.z);
                rootGo.transform.position = startPos;

                BoxCollider col = rootGo.AddComponent<BoxCollider>();
                float colliderHeight = has3dModels ? Mathf.Clamp(1.72f * villagerVisualScale, 0.65f, 2.2f) : 0.85f;
                col.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
                col.size = new Vector3(0.55f, colliderHeight, 0.55f);

                GameObject pivotGo = new GameObject("VisualPivot");
                pivotGo.transform.SetParent(rootGo.transform, false);

                VillagerRig rig = null;
                if (has3dModels)
                {
                    GameObject modelPrefab = modelPrefabs[i % modelPrefabs.Count];
                    rig = BuildArticulatedVillagerVisual(
                        pivotGo.transform,
                        modelPrefab,
                        i,
                        tunicColors,
                        cachedTunicMats,
                        cachedTrimMats);
                }
                else
                {
                    Material tunicMat = CreateRuntimeMat(toonShader, tunicColors[i % tunicColors.Length]);
                    BuildFallbackPrimitiveVisual(pivotGo.transform, i, tunicMat, skinMat, hatMat, pantsMat);
                }

                VillagerAgent agent = new VillagerAgent
                {
                    root = rootGo.transform,
                    bodyPivot = pivotGo.transform,
                    rig = rig,
                    currentTarget = _patrolPoints[(i + 2) % _patrolPoints.Length],
                    speed = villagerMoveSpeed * Random.Range(0.85f, 1.18f),
                    pauseTimer = Random.Range(0.2f, 2.0f),
                    phaseOffset = Random.Range(0f, 10f)
                };

                _villagers.Add(agent);
            }
        }

        private List<GameObject> ResolveVillagerModelPrefabs()
        {
            List<GameObject> resolved = new List<GameObject>(4);

            if (villagerModelPrefabs != null)
            {
                for (int i = 0; i < villagerModelPrefabs.Length; i++)
                {
                    if (villagerModelPrefabs[i] != null)
                    {
                        resolved.Add(villagerModelPrefabs[i]);
                    }
                }
            }

            if (resolved.Count == 0)
            {
                GameObject[] resourcePrefabs = Resources.LoadAll<GameObject>("Characters");
                if (resourcePrefabs != null)
                {
                    for (int i = 0; i < resourcePrefabs.Length; i++)
                    {
                        if (resourcePrefabs[i] != null)
                        {
                            resolved.Add(resourcePrefabs[i]);
                        }
                    }
                }
            }

#if UNITY_EDITOR
            if (resolved.Count == 0)
            {
                for (int i = 0; i < DefaultVillagerAssetPaths.Length; i++)
                {
                    GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultVillagerAssetPaths[i]);
                    if (asset != null)
                    {
                        resolved.Add(asset);
                    }
                }
            }
#endif

            return resolved;
        }

        private VillagerRig BuildArticulatedVillagerVisual(
            Transform pivot,
            GameObject modelPrefab,
            int index,
            Color[] tunicColors,
            Dictionary<int, Material> cachedTunicMats,
            Dictionary<int, Material> cachedTrimMats)
        {
            GameObject modelInstance = Instantiate(modelPrefab, pivot, false);
            modelInstance.name = modelPrefab.name;
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one * villagerVisualScale;

            Collider[] childColliders = modelInstance.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < childColliders.Length; c++)
            {
                Destroy(childColliders[c]);
            }

            Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds totalBounds = renderers[0].bounds;
                for (int r = 1; r < renderers.Length; r++)
                {
                    totalBounds.Encapsulate(renderers[r].bounds);
                }

                float minYOffset = totalBounds.min.y - pivot.position.y;
                if (Mathf.Abs(minYOffset) > 0.002f)
                {
                    Vector3 lp = modelInstance.transform.localPosition;
                    lp.y -= minYOffset;
                    modelInstance.transform.localPosition = lp;
                }
            }

            if (varyTunicColors && index >= 8 && tunicColors.Length > 0)
            {
                int colorIdx = index % tunicColors.Length;
                ApplyTunicTint(renderers, colorIdx, tunicColors[colorIdx], cachedTunicMats, cachedTrimMats);
            }

            return BindVillagerRig(modelInstance.transform);
        }

        private static void ApplyTunicTint(
            Renderer[] renderers,
            int colorIdx,
            Color baseColor,
            Dictionary<int, Material> cachedTunicMats,
            Dictionary<int, Material> cachedTrimMats)
        {
            Color trimColor = Color.Lerp(baseColor, new Color(0.18f, 0.14f, 0.10f), 0.35f);

            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                Material[] mats = rend.sharedMaterials;
                bool changed = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null)
                    {
                        continue;
                    }

                    if (src.name.StartsWith("M_Linen_Tunic"))
                    {
                        if (!cachedTunicMats.TryGetValue(colorIdx, out Material tinted))
                        {
                            tinted = CloneTintedMaterial(src, baseColor);
                            cachedTunicMats[colorIdx] = tinted;
                        }
                        mats[m] = tinted;
                        changed = true;
                    }
                    else if (src.name.StartsWith("M_Linen_Trim"))
                    {
                        if (!cachedTrimMats.TryGetValue(colorIdx, out Material tintedTrim))
                        {
                            tintedTrim = CloneTintedMaterial(src, trimColor);
                            cachedTrimMats[colorIdx] = tintedTrim;
                        }
                        mats[m] = tintedTrim;
                        changed = true;
                    }
                }

                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }
        }

        private static Material CloneTintedMaterial(Material source, Color color)
        {
            Material clone = new Material(source);
            if (clone.HasProperty("baseColorFactor"))
            {
                clone.SetColor("baseColorFactor", color);
            }
            if (clone.HasProperty("_BaseColor"))
            {
                clone.SetColor("_BaseColor", color);
            }
            if (clone.HasProperty("_Color"))
            {
                clone.SetColor("_Color", color);
            }
            return clone;
        }

        private static VillagerRig BindVillagerRig(Transform modelRoot)
        {
            VillagerRig rig = new VillagerRig
            {
                hips = FindDeep(modelRoot, "Hips"),
                chest = FindDeep(modelRoot, "Chest"),
                head = FindDeep(modelRoot, "Head"),
                leftArm = FindDeep(modelRoot, "LeftArm"),
                leftLowerArm = FindDeep(modelRoot, "LeftLowerArm"),
                rightArm = FindDeep(modelRoot, "RightArm"),
                rightLowerArm = FindDeep(modelRoot, "RightLowerArm"),
                leftLeg = FindDeep(modelRoot, "LeftLeg"),
                leftLowerLeg = FindDeep(modelRoot, "LeftLowerLeg"),
                rightLeg = FindDeep(modelRoot, "RightLeg"),
                rightLowerLeg = FindDeep(modelRoot, "RightLowerLeg")
            };

            if (rig.chest != null) rig.chestBaseRot = rig.chest.localRotation;
            if (rig.head != null) rig.headBaseRot = rig.head.localRotation;
            if (rig.leftArm != null) rig.leftArmBaseRot = rig.leftArm.localRotation;
            if (rig.leftLowerArm != null) rig.leftLowerArmBaseRot = rig.leftLowerArm.localRotation;
            if (rig.rightArm != null) rig.rightArmBaseRot = rig.rightArm.localRotation;
            if (rig.rightLowerArm != null) rig.rightLowerArmBaseRot = rig.rightLowerArm.localRotation;
            if (rig.leftLeg != null) rig.leftLegBaseRot = rig.leftLeg.localRotation;
            if (rig.leftLowerLeg != null) rig.leftLowerLegBaseRot = rig.leftLowerLeg.localRotation;
            if (rig.rightLeg != null) rig.rightLegBaseRot = rig.rightLeg.localRotation;
            if (rig.rightLowerLeg != null) rig.rightLowerLegBaseRot = rig.rightLowerLeg.localRotation;

            return rig;
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName)
                {
                    return t;
                }
            }
            return null;
        }

        private static void BuildFallbackPrimitiveVisual(Transform pivot, int index, Material tunicMat, Material skinMat, Material hatMat, Material pantsMat)
        {
            CreatePart(pivot, PrimitiveType.Cylinder, "Legs", new Vector3(0f, 0.14f, 0f), new Vector3(0.20f, 0.14f, 0.20f), pantsMat);
            CreatePart(pivot, PrimitiveType.Capsule, "Tunic", new Vector3(0f, 0.36f, 0f), new Vector3(0.28f, 0.22f, 0.26f), tunicMat);
            CreatePart(pivot, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.62f, 0f), new Vector3(0.25f, 0.25f, 0.25f), skinMat);
            if (index % 2 == 0)
            {
                CreatePart(pivot, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 0.73f, 0f), new Vector3(0.38f, 0.025f, 0.38f), hatMat);
                CreatePart(pivot, PrimitiveType.Cylinder, "HatCrown", new Vector3(0f, 0.78f, 0f), new Vector3(0.21f, 0.05f, 0.21f), hatMat);
            }
            else
            {
                CreatePart(pivot, PrimitiveType.Sphere, "Beret", new Vector3(0f, 0.73f, -0.02f), new Vector3(0.27f, 0.11f, 0.27f), tunicMat);
            }
        }

        private void SpawnClouds()
        {
            Shader toonShader = Shader.Find("Aethervale/StylizedPastoralToon");
            if (toonShader == null)
            {
                toonShader = Shader.Find("Universal Render Pipeline/Lit");
            }

            Material cloudMat = CreateRuntimeMat(toonShader, new Color(1f, 0.99f, 0.97f, 1f));
            cloudMat.SetColor("_EmissionColor", new Color(0.10f, 0.11f, 0.13f, 1f));

            Transform cloudHolder = new GameObject("DriftingClouds").transform;
            cloudHolder.SetParent(transform, false);

            for (int i = 0; i < cloudClusterCount; i++)
            {
                GameObject cluster = new GameObject($"CloudCluster_{i + 1}");
                cluster.transform.SetParent(cloudHolder, false);

                float zPos = (i % 2 == 0) ? Random.Range(72f, 120f) : Random.Range(-48f, -18f);
                float xPos = Random.Range(-55f, 115f);
                float yPos = Random.Range(22f, 30f);
                cluster.transform.position = new Vector3(xPos, yPos, zPos);

                int puffs = Random.Range(3, 5);
                for (int p = 0; p < puffs; p++)
                {
                    Vector3 offset = new Vector3((p - 1.2f) * 1.15f, (p % 2 == 0) ? 0.25f : 0f, Random.Range(-0.35f, 0.35f));
                    Vector3 scale = new Vector3(Random.Range(1.8f, 2.8f), Random.Range(0.85f, 1.35f), Random.Range(1.4f, 2.1f));
                    GameObject puff = CreatePart(cluster.transform, PrimitiveType.Sphere, $"Puff_{p}", offset, scale, cloudMat);
                    MeshRenderer mr = puff.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                _clouds.Add(new DriftingCloud
                {
                    transform = cluster.transform,
                    speed = Random.Range(0.45f, 0.95f),
                    baseX = -65f,
                    spanX = 195f
                });
            }
        }

        private void UpdateVillagers(float dt)
        {
            for (int i = 0; i < _villagers.Count; i++)
            {
                VillagerAgent v = _villagers[i];
                if (v.root == null)
                {
                    continue;
                }

                if (v.hopTimer > 0f)
                {
                    v.hopTimer = Mathf.Max(0f, v.hopTimer - dt);
                    float hopNorm = 1f - (v.hopTimer / 0.55f);
                    float hopY = Mathf.Sin(hopNorm * Mathf.PI * 2f) * 0.30f;
                    v.bodyPivot.localPosition = new Vector3(0f, Mathf.Max(0f, hopY), 0f);

                    if (v.rig != null && v.rig.HasArticulatedRig)
                    {
                        v.bodyPivot.localRotation = Quaternion.identity;
                        AnimateArticulatedCheer(v.rig, hopNorm);
                    }
                    else
                    {
                        v.bodyPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(hopNorm * Mathf.PI * 4f) * 12f);
                    }
                    continue;
                }

                if (v.pauseTimer > 0f)
                {
                    v.pauseTimer -= dt;
                    if (v.rig != null && v.rig.HasArticulatedRig)
                    {
                        v.bodyPivot.localPosition = Vector3.zero;
                        v.bodyPivot.localRotation = Quaternion.identity;
                        AnimateArticulatedIdle(v.rig, Time.time + v.phaseOffset, dt);
                    }
                    else
                    {
                        float idleBob = Mathf.Sin((Time.time + v.phaseOffset) * 2.5f) * 0.02f;
                        v.bodyPivot.localPosition = new Vector3(0f, Mathf.Max(0f, idleBob), 0f);
                        v.bodyPivot.localRotation = Quaternion.identity;
                    }
                    continue;
                }

                Vector3 toTarget = v.currentTarget - v.root.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist < 0.2f)
                {
                    v.pauseTimer = Random.Range(1.4f, 3.8f);
                    Vector3 next = _patrolPoints[Random.Range(0, _patrolPoints.Length)];
                    next += new Vector3(Random.Range(-0.55f, 0.55f), 0f, Random.Range(-0.55f, 0.55f));
                    v.currentTarget = next;
                    continue;
                }

                Vector3 dir = toTarget / dist;
                Vector3 nextPos = v.root.position + dir * (v.speed * dt);
                nextPos.y = WorldTerrainSampler.SampleHeight(nextPos.x, nextPos.z);
                v.root.position = nextPos;
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                v.root.rotation = Quaternion.Slerp(v.root.rotation, targetRot, dt * 8f);

                float walkCycle = (Time.time + v.phaseOffset) * (v.speed * 5.2f);
                if (v.rig != null && v.rig.HasArticulatedRig)
                {
                    float stepBob = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.025f;
                    v.bodyPivot.localPosition = new Vector3(0f, stepBob, 0f);
                    v.bodyPivot.localRotation = Quaternion.identity;
                    AnimateArticulatedWalk(v.rig, walkCycle);
                }
                else
                {
                    float bobY = Mathf.Abs(Mathf.Sin(walkCycle)) * 0.075f;
                    float swayZ = Mathf.Sin(walkCycle) * 6.5f;
                    v.bodyPivot.localPosition = new Vector3(0f, bobY, 0f);
                    v.bodyPivot.localRotation = Quaternion.Euler(0f, 0f, swayZ);
                }
            }
        }

        private static void AnimateArticulatedWalk(VillagerRig rig, float walkCycle)
        {
            float legSwing = Mathf.Sin(walkCycle) * 26f;
            float armSwing = legSwing * 0.72f;

            if (rig.leftLeg != null)
                rig.leftLeg.localRotation = rig.leftLegBaseRot * Quaternion.Euler(legSwing, 0f, 0f);
            if (rig.rightLeg != null)
                rig.rightLeg.localRotation = rig.rightLegBaseRot * Quaternion.Euler(-legSwing, 0f, 0f);

            if (rig.leftLowerLeg != null)
                rig.leftLowerLeg.localRotation = rig.leftLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, -legSwing) * 0.75f, 0f, 0f);
            if (rig.rightLowerLeg != null)
                rig.rightLowerLeg.localRotation = rig.rightLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, legSwing) * 0.75f, 0f, 0f);

            if (rig.leftArm != null)
                rig.leftArm.localRotation = rig.leftArmBaseRot * Quaternion.Euler(-armSwing, 0f, 0f);
            if (rig.rightArm != null)
                rig.rightArm.localRotation = rig.rightArmBaseRot * Quaternion.Euler(armSwing, 0f, 0f);

            if (rig.leftLowerArm != null)
                rig.leftLowerArm.localRotation = rig.leftLowerArmBaseRot * Quaternion.Euler(-12f, 0f, 0f);
            if (rig.rightLowerArm != null)
                rig.rightLowerArm.localRotation = rig.rightLowerArmBaseRot * Quaternion.Euler(-12f, 0f, 0f);

            if (rig.chest != null)
                rig.chest.localRotation = rig.chestBaseRot * Quaternion.Euler(3f, Mathf.Sin(walkCycle) * 4f, 0f);
            if (rig.head != null)
                rig.head.localRotation = rig.headBaseRot * Quaternion.Euler(-2f, -Mathf.Sin(walkCycle) * 2f, 0f);
        }

        private static void AnimateArticulatedIdle(VillagerRig rig, float t, float dt)
        {
            float breath = Mathf.Sin(t * 1.7f);
            float look = Mathf.Sin(t * 0.85f);
            float relaxLerp = Mathf.Clamp01(dt * 10f);

            if (rig.leftLeg != null)
                rig.leftLeg.localRotation = Quaternion.Slerp(rig.leftLeg.localRotation, rig.leftLegBaseRot, relaxLerp);
            if (rig.rightLeg != null)
                rig.rightLeg.localRotation = Quaternion.Slerp(rig.rightLeg.localRotation, rig.rightLegBaseRot, relaxLerp);
            if (rig.leftLowerLeg != null)
                rig.leftLowerLeg.localRotation = Quaternion.Slerp(rig.leftLowerLeg.localRotation, rig.leftLowerLegBaseRot, relaxLerp);
            if (rig.rightLowerLeg != null)
                rig.rightLowerLeg.localRotation = Quaternion.Slerp(rig.rightLowerLeg.localRotation, rig.rightLowerLegBaseRot, relaxLerp);

            if (rig.chest != null)
                rig.chest.localRotation = Quaternion.Slerp(rig.chest.localRotation, rig.chestBaseRot * Quaternion.Euler(breath * 1.8f, look * 1.5f, 0f), relaxLerp);
            if (rig.head != null)
                rig.head.localRotation = Quaternion.Slerp(rig.head.localRotation, rig.headBaseRot * Quaternion.Euler(-breath * 0.9f, look * 4.5f, 0f), relaxLerp);
            if (rig.leftArm != null)
                rig.leftArm.localRotation = Quaternion.Slerp(rig.leftArm.localRotation, rig.leftArmBaseRot * Quaternion.Euler(breath * 2.2f, 0f, 0f), relaxLerp);
            if (rig.rightArm != null)
                rig.rightArm.localRotation = Quaternion.Slerp(rig.rightArm.localRotation, rig.rightArmBaseRot * Quaternion.Euler(-breath * 2.2f, 0f, 0f), relaxLerp);
            if (rig.leftLowerArm != null)
                rig.leftLowerArm.localRotation = Quaternion.Slerp(rig.leftLowerArm.localRotation, rig.leftLowerArmBaseRot, relaxLerp);
            if (rig.rightLowerArm != null)
                rig.rightLowerArm.localRotation = Quaternion.Slerp(rig.rightLowerArm.localRotation, rig.rightLowerArmBaseRot, relaxLerp);
        }

        private static void AnimateArticulatedCheer(VillagerRig rig, float hopNorm)
        {
            float wave = Mathf.Sin(hopNorm * Mathf.PI * 4f);
            if (rig.leftArm != null)
                rig.leftArm.localRotation = rig.leftArmBaseRot * Quaternion.Euler(-125f + wave * 18f, 0f, 0f);
            if (rig.rightArm != null)
                rig.rightArm.localRotation = rig.rightArmBaseRot * Quaternion.Euler(-125f - wave * 18f, 0f, 0f);
            if (rig.chest != null)
                rig.chest.localRotation = rig.chestBaseRot * Quaternion.Euler(-6f, 0f, wave * 4f);
            if (rig.head != null)
                rig.head.localRotation = rig.headBaseRot * Quaternion.Euler(-10f, wave * 8f, 0f);
            if (rig.leftLeg != null)
                rig.leftLeg.localRotation = rig.leftLegBaseRot * Quaternion.Euler(-12f, 0f, 0f);
            if (rig.rightLeg != null)
                rig.rightLeg.localRotation = rig.rightLegBaseRot * Quaternion.Euler(-12f, 0f, 0f);
        }

        private GameObject[] ResolveCreatureModelSlots()
        {
            bool isV2 = useV2Bg3Wildlife || WorldTerrainSampler.IsVersion2;
            int expectedCount = isV2 ? DefaultV2CreatureAssetPaths.Length : DefaultCreatureAssetPaths.Length;
            GameObject[] slots = new GameObject[expectedCount];

            // 1. Pakai slot yang sudah terpasang di Inspector (preserve urutan 0..6 untuk v2!)
            if (creatureModelPrefabs != null && creatureModelPrefabs.Length > 0)
            {
                int copyLen = Mathf.Min(expectedCount, creatureModelPrefabs.Length);
                for (int i = 0; i < copyLen; i++)
                {
                    slots[i] = creatureModelPrefabs[i];
                }
            }

#if UNITY_EDITOR
            string[] primaryPaths = isV2 ? DefaultV2CreatureAssetPaths : DefaultCreatureAssetPaths;
            for (int i = 0; i < expectedCount; i++)
            {
                if (slots[i] == null)
                {
                    slots[i] = AssetDatabase.LoadAssetAtPath<GameObject>(primaryPaths[i]);
                }
            }

            // Fallback elegan untuk slot v2 yang GLB Hunyuan3D-nya belum didownload: pakai hewan lama terdekat
            if (isV2)
            {
                int[] v1FallbackIdx = { 0, 2, 1, 1, 2, 3, 2 }; // gryphon, stag, wolf->mooncalf, sheep->mooncalf, cow->stag, tortoise, horse->stag
                for (int i = 0; i < expectedCount; i++)
                {
                    if (slots[i] == null)
                    {
                        slots[i] = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultCreatureAssetPaths[v1FallbackIdx[i]]);
                    }
                }
            }
#endif
            return slots;
        }

        private void SpawnFantasyCreatures()
        {
            GameObject[] prefabs = ResolveCreatureModelSlots();
            bool anyLoaded = false;
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (prefabs[i] != null) { anyLoaded = true; break; }
            }
            if (!anyLoaded)
            {
                return;
            }

            bool isV2 = useV2Bg3Wildlife || WorldTerrainSampler.IsVersion2;
            float ws = WorldTerrainSampler.HorizontalScale;

            Transform container = new GameObject(isV2 ? "BG3_WildlifeAndLivestock" : "FantasyCreatures").transform;
            container.SetParent(transform, false);

            var placements = isV2
                ? new (int speciesIdx, string name, string greeting, Vector3 home, float radius, float speed, float targetHeight, Color sparkle)[]
                {
                    // 0: Feathered Gryphon (2.15m) — Peternakan & Menara Kastil
                    (0, "Feathered Gryphon", "Gryphon mengepakkan sayap emasnya di angin bukit!", new Vector3(9.5f * ws, 0f, 10.5f * ws), 14f, 3.2f, 2.15f, new Color(1f, 0.86f, 0.35f)),
                    (0, "Feathered Gryphon", "Gryphon muda menjaga langit Citadel!", new Vector3(31.0f * ws, 0f, 38.0f * ws), 16f, 3.4f, 1.95f, new Color(1f, 0.86f, 0.35f)),
                    (0, "Highland Gryphon", "Gryphon liar berpatroli di tebing timur!", new Vector3(54.0f * ws, 0f, 26.0f * ws), 18f, 3.5f, 2.25f, new Color(1f, 0.86f, 0.35f)),

                    // 1: Wild Sylvan Forest Stag (2.05m) — Padang Rumput Timur & Hutan Utara
                    (1, "Sylvan Forest Stag", "Rusa tanduk agung melangkah tenang di padang!", new Vector3(50.0f * ws, 0f, 24.0f * ws), 18f, 3.1f, 2.05f, new Color(0.45f, 0.96f, 0.68f)),
                    (1, "Sylvan Forest Stag", "Rusa rimba beristirahat di tepi Hutan Utara!", new Vector3(20.0f * ws, 0f, 44.0f * ws), 18f, 3.0f, 1.95f, new Color(0.45f, 0.96f, 0.68f)),
                    (1, "Sylvan Forest Stag", "Rusa liar merumput di bukit barat daya!", new Vector3(-16.0f * ws, 0f, 26.0f * ws), 17f, 2.9f, 2.10f, new Color(0.45f, 0.96f, 0.68f)),
                    (1, "Sylvan Forest Stag", "Rusa selatan melintas dekat jembatan batu!", new Vector3(14.0f * ws, 0f, -18.0f * ws), 16f, 3.1f, 1.98f, new Color(0.45f, 0.96f, 0.68f)),

                    // 2: Timber Forest Wolf (0.95m) — Lereng Gua Kristal & Hutan Pinggiran
                    (2, "Timber Wolf", "Serigala abu mengintai dari tepi hutan pinus!", new Vector3(-24.0f * ws, 0f, 54.0f * ws), 19f, 3.8f, 0.95f, new Color(0.76f, 0.84f, 0.92f)),
                    (2, "Timber Wolf", "Serigala gunung berpatroli di punggung bukit!", new Vector3(-20.0f * ws, 0f, 42.0f * ws), 18f, 3.7f, 0.92f, new Color(0.76f, 0.84f, 0.92f)),
                    (2, "Timber Wolf", "Lolongan pelan serigala terdengar dari rimba timur!", new Vector3(58.0f * ws, 0f, 40.0f * ws), 20f, 3.9f, 0.98f, new Color(0.76f, 0.84f, 0.92f)),

                    // 3: Woolly Highland Sheep (0.92m) — Kawanan Ternak Ladang & Kincir Angin
                    (3, "Highland Sheep", "Domba berbulu tebal merumput di dekat Kincir!", new Vector3(16.0f * ws, 0f, 11.5f * ws), 10f, 1.7f, 0.92f, new Color(0.95f, 0.92f, 0.84f)),
                    (3, "Highland Sheep", "Kawanan domba hangat siap dicukur wolnya!", new Vector3(13.5f * ws, 0f, 10.0f * ws), 9f, 1.6f, 0.88f, new Color(0.95f, 0.92f, 0.84f)),
                    (3, "Highland Sheep", "Domba desa menikmati rumput lembah pagi!", new Vector3(11.0f * ws, 0f, 14.0f * ws), 10f, 1.65f, 0.94f, new Color(0.95f, 0.92f, 0.84f)),
                    (3, "Highland Sheep", "Anak domba melompat riang dekat sawah!", new Vector3(-9.0f * ws, 0f, 16.0f * ws), 11f, 1.8f, 0.82f, new Color(0.95f, 0.92f, 0.84f)),

                    // 4: Shaggy Highland Cow / Ox (1.65m) — Peternakan Grand Barn & Silo
                    (4, "Highland Farm Ox", "Sapi ternak perkasa merumput di depan Lumbung!", new Vector3(6.5f * ws, 0f, 15.0f * ws), 11f, 1.55f, 1.65f, new Color(0.86f, 0.68f, 0.44f)),
                    (4, "Highland Farm Cow", "Susu segar melimpah dari padang Grand Barn!", new Vector3(4.0f * ws, 0f, 12.5f * ws), 11f, 1.45f, 1.58f, new Color(0.86f, 0.68f, 0.44f)),
                    (4, "Highland Farm Ox", "Lembu bajak bersiap membantu panen gandum!", new Vector3(11.5f * ws, 0f, 16.8f * ws), 10f, 1.50f, 1.68f, new Color(0.86f, 0.68f, 0.44f)),

                    // 5: Ancient Mossy Aether Tortoise (1.15m) — Tepi Sungai & Kolam Teratai
                    (5, "Ancient Aether Tortoise", "Rune kuno di tempurung kura-kura berpendar!", new Vector3(16.0f * ws, 0f, 20.0f * ws), 9f, 0.95f, 1.15f, new Color(0.38f, 0.86f, 1f)),
                    (5, "Ancient Aether Tortoise", "Kura-kura lumut berjemur di tepi sungai!", new Vector3(42.0f * ws, 0f, -2.5f * ws), 11f, 0.90f, 1.22f, new Color(0.38f, 0.86f, 1f)),
                    (5, "Ancient Aether Tortoise", "Penjaga sungai kuno melangkah perlahan!", new Vector3(-20.0f * ws, 0f, 22.0f * ws), 10f, 0.88f, 1.18f, new Color(0.38f, 0.86f, 1f)),

                    // 6: Saddled Medieval Warhorse (1.95m) — Kastil, Barak, Tavern & Gerbang Jembatan
                    (6, "Medieval Warhorse", "Kuda perang kerajaan siap berangkat ekspedisi!", new Vector3(20.5f * ws, 0f, 8.5f * ws), 11f, 3.2f, 1.95f, new Color(0.92f, 0.78f, 0.52f)),
                    (6, "Caravan Horse", "Kuda kafilah menunggu di depan Guild Tavern!", new Vector3(29.5f * ws, 0f, 24.5f * ws), 10f, 2.9f, 1.90f, new Color(0.92f, 0.78f, 0.52f)),
                    (6, "Royal Charger", "Kuda pengawal berjaga di pelataran Citadel!", new Vector3(33.5f * ws, 0f, 30.5f * ws), 12f, 3.1f, 2.00f, new Color(0.92f, 0.78f, 0.52f)),
                    (6, "Caravan Horse", "Kuda pengangkut barang melintas di gerbang jembatan!", new Vector3(24.0f * ws, 0f, 5.0f * ws), 10f, 2.8f, 1.88f, new Color(0.92f, 0.78f, 0.52f))
                }
                : new (int speciesIdx, string name, string greeting, Vector3 home, float radius, float speed, float targetHeight, Color sparkle)[]
                {
                    (0, "Feather-Gryphon", "Gryphon mengepakkan sayap emasnya!", new Vector3(9.5f, 0f, 10.5f), 4.2f, 1.55f, 1.05f, new Color(1f, 0.86f, 0.35f)),
                    (0, "Feather-Gryphon", "Gryphon muda berkicau ceria!", new Vector3(13.0f, 0f, 12.0f), 3.8f, 1.65f, 0.92f, new Color(1f, 0.86f, 0.35f)),
                    (1, "Mooncalf", "Mooncalf bersinar lembut di bawah cahaya!", new Vector3(-18.0f, 0f, 22.0f), 5.0f, 1.35f, 1.05f, new Color(0.55f, 0.90f, 1f)),
                    (1, "Mooncalf", "Mooncalf menari kecil di tepi gua!", new Vector3(-24.0f, 0f, 52.0f), 4.5f, 1.30f, 0.95f, new Color(0.55f, 0.90f, 1f)),
                    (2, "Sylvan Spirit-Stag", "Rusa Hutan menggetarkan tanduk kristalnya!", new Vector3(52.0f, 0f, 28.0f), 6.0f, 1.75f, 1.15f, new Color(0.45f, 1f, 0.72f)),
                    (2, "Sylvan Spirit-Stag", "Aura rimba menyelimuti padang selatan!", new Vector3(16.0f, 0f, -18.0f), 5.5f, 1.70f, 1.08f, new Color(0.45f, 1f, 0.72f)),
                    (3, "Runic Mossback Tortoise", "Rune kuno di tempurung kura-kura berpendar!", new Vector3(15.0f, 0f, 20.0f), 3.0f, 0.65f, 1.12f, new Color(0.38f, 0.86f, 1f)),
                    (3, "Runic Mossback Tortoise", "Kura-kura Aether beristirahat di tepi sungai!", new Vector3(44.0f, 0f, -4.0f), 3.6f, 0.60f, 1.22f, new Color(0.38f, 0.86f, 1f))
                };

            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                GameObject prefab = prefabs[p.speciesIdx % prefabs.Length];
                if (prefab == null)
                {
                    for (int k = 0; k < prefabs.Length; k++)
                    {
                        if (prefabs[k] != null) { prefab = prefabs[k]; break; }
                    }
                }
                if (prefab == null)
                {
                    continue;
                }

                float groundY = WorldTerrainSampler.SampleHeight(p.home.x, p.home.z);
                if (groundY < 0.08f)
                {
                    groundY = 0.08f;
                }

                GameObject root = new GameObject($"Creature_{i + 1}_{p.name.Replace(" ", "_")}");
                root.transform.SetParent(container, false);
                root.transform.position = new Vector3(p.home.x, groundY, p.home.z);

                CapsuleCollider col = root.AddComponent<CapsuleCollider>();
                float colHeight = isV2 ? Mathf.Clamp(p.targetHeight, 0.9f, 2.6f) : 1.2f;
                col.center = new Vector3(0f, colHeight * 0.5f, 0f);
                col.radius = isV2 ? Mathf.Clamp(p.targetHeight * 0.42f, 0.45f, 1.1f) : 0.45f;
                col.height = colHeight;

                Transform pivot = new GameObject("VisualPivot").transform;
                pivot.SetParent(root.transform, false);

                GameObject instance = Instantiate(prefab, pivot, false);
                instance.name = "CreatureModel";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = isV2 ? Vector3.one : Vector3.one * (creatureVisualScale * p.targetHeight);

                foreach (Collider childCol in instance.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(childCol);
                }

                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds totalBounds = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                    {
                        totalBounds.Encapsulate(renderers[r].bounds);
                    }

                    // Pada Aethervale 2.0, normalisasi tinggi mesh tepat ke skala meter BG3 realistis!
                    if (isV2 && totalBounds.size.y > 0.01f)
                    {
                        float normScale = p.targetHeight / totalBounds.size.y;
                        instance.transform.localScale = Vector3.one * normScale;

                        totalBounds = renderers[0].bounds;
                        for (int r = 1; r < renderers.Length; r++)
                        {
                            totalBounds.Encapsulate(renderers[r].bounds);
                        }
                    }

                    float minYOffset = totalBounds.min.y - pivot.position.y;
                    if (Mathf.Abs(minYOffset) > 0.002f)
                    {
                        Vector3 lp = instance.transform.localPosition;
                        lp.y -= minYOffset;
                        instance.transform.localPosition = lp;
                    }
                }

                CreatureRig rig = BindCreatureRig(instance.transform);
                bool isTortoise = isV2 ? (p.speciesIdx == 5) : (p.speciesIdx == 3);
                CreatureAgent agent = new CreatureAgent
                {
                    root = root.transform,
                    visualPivot = pivot,
                    rig = rig,
                    displayName = p.name,
                    greeting = p.greeting,
                    sparkleColor = p.sparkle,
                    homeCenter = p.home,
                    roamRadius = p.radius,
                    target = PickCreatureRoamTarget(p.home, p.radius),
                    speed = p.speed * Random.Range(0.90f, 1.10f),
                    strideRate = isTortoise ? 3.5f : 6.4f,
                    wingFlapRate = p.speciesIdx == 0 ? 7.5f : 0f,
                    walkPhase = Random.Range(0f, Mathf.PI * 2f),
                    pauseTimer = Random.Range(0.4f, 2.2f),
                    baseYawOffset = 0f,
                    isGrazingPause = true
                };
                if (rig == null || !rig.HasArticulatedRig)
                {
                    BindGpuCreatureAnimShader(instance.transform, agent, hasWings: p.speciesIdx == 0);
                }
                _creatures.Add(agent);
            }
        }

        private static void BindGpuCreatureAnimShader(Transform modelRoot, CreatureAgent agent, bool hasWings)
        {
            Shader animShader = Shader.Find("Aethervale/CreatureProceduralAnim");
            if (animShader == null || modelRoot == null) return;

            MeshRenderer[] renderers = modelRoot.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds lb = mf.sharedMesh.bounds;
                Material oldMat = mr.sharedMaterial;
                Material animMat = new Material(animShader) { enableInstancing = true };

                if (oldMat != null)
                {
                    Texture baseTex = null;
                    if (oldMat.HasProperty("baseColorTexture")) baseTex = oldMat.GetTexture("baseColorTexture");
                    if (baseTex == null && oldMat.HasProperty("_BaseMap")) baseTex = oldMat.GetTexture("_BaseMap");
                    if (baseTex == null && oldMat.HasProperty("_MainTex")) baseTex = oldMat.GetTexture("_MainTex");
                    if (baseTex != null) animMat.SetTexture("_BaseMap", baseTex);

                    Color col = Color.white;
                    if (oldMat.HasProperty("baseColorFactor")) col = oldMat.GetColor("baseColorFactor");
                    else if (oldMat.HasProperty("_BaseColor")) col = oldMat.GetColor("_BaseColor");
                    else if (oldMat.HasProperty("_Color")) col = oldMat.GetColor("_Color");
                    animMat.SetColor("_BaseColor", col);

                    Texture normTex = null;
                    if (oldMat.HasProperty("normalTexture")) normTex = oldMat.GetTexture("normalTexture");
                    if (normTex == null && oldMat.HasProperty("_BumpMap")) normTex = oldMat.GetTexture("_BumpMap");
                    if (normTex != null) animMat.SetTexture("_BumpMap", normTex);
                }

                bool longerAlongX = lb.size.x > lb.size.z * 1.12f;
                float halfLen = Mathf.Max(0.15f, (longerAlongX ? lb.size.x : lb.size.z) * 0.5f);
                animMat.SetFloat("_BoundsMinY", lb.min.y);
                animMat.SetFloat("_BoundsMaxY", lb.max.y);
                animMat.SetFloat("_BoundsHalfLen", halfLen);
                animMat.SetFloat("_ForwardAxis", longerAlongX ? 2.0f : 1.0f);
                animMat.SetFloat("_WingFlapStrength", hasWings ? 1.0f : 0.0f);
                mr.sharedMaterial = animMat;
            }

            agent.gpuAnimRenderers = renderers;
            agent.gpuAnimBlock = new MaterialPropertyBlock();
        }

        private static void PushGpuCreatureAnimParams(CreatureAgent c)
        {
            if (c.gpuAnimRenderers == null || c.gpuAnimBlock == null) return;
            c.gpuAnimBlock.SetFloat("_AnimPhase", c.walkPhase);
            c.gpuAnimBlock.SetFloat("_WalkWeight", c.walkBlend);
            c.gpuAnimBlock.SetFloat("_GrazeWeight", c.grazeBlend);
            for (int i = 0; i < c.gpuAnimRenderers.Length; i++)
            {
                if (c.gpuAnimRenderers[i] != null)
                {
                    c.gpuAnimRenderers[i].SetPropertyBlock(c.gpuAnimBlock);
                }
            }
        }

        private static CreatureRig BindCreatureRig(Transform modelRoot)
        {
            CreatureRig rig = new CreatureRig
            {
                body = FindDeep(modelRoot, "Body"),
                neck = FindDeep(modelRoot, "Neck"),
                head = FindDeep(modelRoot, "Head"),
                tail = FindDeep(modelRoot, "Tail"),
                tailTip = FindDeep(modelRoot, "TailTip"),
                frontLeftLeg = FindDeep(modelRoot, "FrontLeftLeg"),
                frontLeftLowerLeg = FindDeep(modelRoot, "FrontLeftLowerLeg"),
                frontRightLeg = FindDeep(modelRoot, "FrontRightLeg"),
                frontRightLowerLeg = FindDeep(modelRoot, "FrontRightLowerLeg"),
                backLeftLeg = FindDeep(modelRoot, "BackLeftLeg"),
                backLeftLowerLeg = FindDeep(modelRoot, "BackLeftLowerLeg"),
                backRightLeg = FindDeep(modelRoot, "BackRightLeg"),
                backRightLowerLeg = FindDeep(modelRoot, "BackRightLowerLeg"),
                leftWing = FindDeep(modelRoot, "LeftWing"),
                leftWingTip = FindDeep(modelRoot, "LeftWingTip"),
                rightWing = FindDeep(modelRoot, "RightWing"),
                rightWingTip = FindDeep(modelRoot, "RightWingTip")
            };

            if (rig.body != null)
            {
                rig.bodyBaseLocalPos = rig.body.localPosition;
                rig.bodyBaseRot = rig.body.localRotation;
            }
            if (rig.neck != null) rig.neckBaseRot = rig.neck.localRotation;
            if (rig.head != null) rig.headBaseRot = rig.head.localRotation;
            if (rig.tail != null) rig.tailBaseRot = rig.tail.localRotation;
            if (rig.tailTip != null) rig.tailTipBaseRot = rig.tailTip.localRotation;
            if (rig.frontLeftLeg != null) rig.frontLeftLegBaseRot = rig.frontLeftLeg.localRotation;
            if (rig.frontLeftLowerLeg != null) rig.frontLeftLowerLegBaseRot = rig.frontLeftLowerLeg.localRotation;
            if (rig.frontRightLeg != null) rig.frontRightLegBaseRot = rig.frontRightLeg.localRotation;
            if (rig.frontRightLowerLeg != null) rig.frontRightLowerLegBaseRot = rig.frontRightLowerLeg.localRotation;
            if (rig.backLeftLeg != null) rig.backLeftLegBaseRot = rig.backLeftLeg.localRotation;
            if (rig.backLeftLowerLeg != null) rig.backLeftLowerLegBaseRot = rig.backLeftLowerLeg.localRotation;
            if (rig.backRightLeg != null) rig.backRightLegBaseRot = rig.backRightLeg.localRotation;
            if (rig.backRightLowerLeg != null) rig.backRightLowerLegBaseRot = rig.backRightLowerLeg.localRotation;
            if (rig.leftWing != null) rig.leftWingBaseRot = rig.leftWing.localRotation;
            if (rig.leftWingTip != null) rig.leftWingTipBaseRot = rig.leftWingTip.localRotation;
            if (rig.rightWing != null) rig.rightWingBaseRot = rig.rightWing.localRotation;
            if (rig.rightWingTip != null) rig.rightWingTipBaseRot = rig.rightWingTip.localRotation;

            return rig;
        }

        private static Vector3 PickCreatureRoamTarget(Vector3 home, float radius)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * radius;
                float x = home.x + offset.x;
                float z = home.z + offset.y;
                float y = WorldTerrainSampler.SampleHeight(x, z);
                if (y >= 0.02f)
                {
                    return new Vector3(x, y, z);
                }
            }
            return new Vector3(home.x, Mathf.Max(0.05f, WorldTerrainSampler.SampleHeight(home.x, home.z)), home.z);
        }

        private void UpdateFantasyCreatures(float dt)
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                CreatureAgent c = _creatures[i];
                if (c.root == null)
                {
                    continue;
                }

                if (c.cheerTimer > 0f)
                {
                    c.cheerTimer = Mathf.Max(0f, c.cheerTimer - dt);
                    float hopNorm = 1f - (c.cheerTimer / 0.65f);
                    float hopHeight = Mathf.Sin(hopNorm * Mathf.PI) * ((c.rig != null && c.rig.HasWings) || c.wingFlapRate > 0f ? 0.65f : 0.38f);
                    if (c.visualPivot != null)
                    {
                        c.visualPivot.localPosition = new Vector3(0f, hopHeight, 0f);
                        if (c.rig == null || !c.rig.HasArticulatedRig)
                        {
                            float cheerPitch = -Mathf.Sin(hopNorm * Mathf.PI) * 10f;
                            float cheerRoll = Mathf.Sin(hopNorm * Mathf.PI * 4f) * 8f;
                            c.visualPivot.localRotation = Quaternion.Euler(cheerPitch, 0f, cheerRoll);
                            c.visualPivot.localScale = Vector3.one;
                        }
                    }
                    if (c.rig != null && c.rig.HasArticulatedRig)
                    {
                        AnimateCreatureCheer(c.rig, hopNorm);
                    }
                    continue;
                }

                if (c.pauseTimer > 0f)
                {
                    c.pauseTimer -= dt;
                    c.walkPhase += dt * 1.6f;
                    c.walkBlend = Mathf.MoveTowards(c.walkBlend, 0f, dt * 3.5f);
                    c.grazeBlend = Mathf.MoveTowards(c.grazeBlend, c.isGrazingPause ? 1f : 0f, dt * 1.4f);
                    PushGpuCreatureAnimParams(c);
                    if (c.visualPivot != null)
                    {
                        c.visualPivot.localPosition = Vector3.Lerp(c.visualPivot.localPosition, Vector3.zero, dt * 5f);
                        if (c.rig == null || !c.rig.HasArticulatedRig)
                        {
                            float lookYaw = Mathf.Sin(c.walkPhase * 0.42f) * (c.isGrazingPause ? 3.5f : 9.0f);
                            c.visualPivot.localRotation = Quaternion.Slerp(
                                c.visualPivot.localRotation,
                                Quaternion.Euler(0f, lookYaw, 0f),
                                dt * 3.5f);
                            c.visualPivot.localScale = Vector3.Lerp(c.visualPivot.localScale, Vector3.one, dt * 5f);
                        }
                    }
                    if (c.rig != null && c.rig.HasArticulatedRig)
                    {
                        AnimateCreatureIdle(c.rig, c.walkPhase);
                    }
                    continue;
                }

                Vector3 currentPos = c.root.position;
                Vector3 toTarget = c.target - currentPos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist < 0.45f)
                {
                    c.target = PickCreatureRoamTarget(c.homeCenter, c.roamRadius);
                    c.pauseTimer = Random.Range(2.4f, 6.2f);
                    c.isGrazingPause = Random.value > 0.35f;
                    continue;
                }

                Vector3 dir = toTarget / dist;
                Vector3 nextPos = currentPos + dir * (c.speed * dt);
                float groundY = WorldTerrainSampler.SampleWalkableHeight(nextPos.x, nextPos.z);
                if (groundY < WorldTerrainSampler.WaterLevelY + 0.12f)
                {
                    c.target = PickCreatureRoamTarget(c.homeCenter, c.roamRadius);
                    c.pauseTimer = 0.8f;
                    continue;
                }

                nextPos.y = groundY;
                c.root.position = nextPos;

                Vector3 terrainNormal = WorldTerrainSampler.SampleNormal(nextPos.x, nextPos.z);
                Vector3 slopeForward = Vector3.ProjectOnPlane(dir, terrainNormal);
                if (slopeForward.sqrMagnitude < 0.001f) slopeForward = dir;
                Quaternion desiredRot = Quaternion.LookRotation(slopeForward.normalized, Vector3.Slerp(Vector3.up, terrainNormal, 0.55f))
                                      * Quaternion.Euler(0f, c.baseYawOffset, 0f);
                c.root.rotation = Quaternion.Slerp(c.root.rotation, desiredRot, dt * 4.8f);

                c.walkPhase += dt * c.strideRate;
                c.walkBlend = Mathf.MoveTowards(c.walkBlend, 1f, dt * 3.8f);
                c.grazeBlend = Mathf.MoveTowards(c.grazeBlend, 0f, dt * 4.5f);
                PushGpuCreatureAnimParams(c);
                if (c.visualPivot != null)
                {
                    bool isStaticMesh = c.rig == null || !c.rig.HasArticulatedRig;
                    if (isStaticMesh)
                    {
                        // Shader GPU menangani langkah kaki, ayunan tulang belakang & sayap — pivot cukup miring halus saat berbelok!
                        float turnDelta = Vector3.SignedAngle(c.root.forward, dir, Vector3.up);
                        float bankRoll = Mathf.Clamp(-turnDelta * 0.22f, -6f, 6f);
                        c.visualPivot.localPosition = Vector3.Lerp(c.visualPivot.localPosition, Vector3.zero, dt * 6f);
                        c.visualPivot.localRotation = Quaternion.Slerp(c.visualPivot.localRotation, Quaternion.Euler(0f, 0f, bankRoll), dt * 6f);
                        c.visualPivot.localScale = Vector3.one;
                    }
                    else
                    {
                        float bob = Mathf.Abs(Mathf.Sin(c.walkPhase)) * 0.035f;
                        c.visualPivot.localPosition = new Vector3(0f, bob, 0f);
                    }
                }

                if (c.rig != null && c.rig.HasArticulatedRig)
                {
                    AnimateCreatureWalk(c.rig, c.walkPhase, c.wingFlapRate);
                }
            }
        }

        private static void AnimateCreatureWalk(CreatureRig rig, float phase, float wingFlapRate)
        {
            float s = Mathf.Sin(phase);
            float c = Mathf.Cos(phase);

            if (rig.frontLeftLeg != null)
                rig.frontLeftLeg.localRotation = rig.frontLeftLegBaseRot * Quaternion.Euler(s * 24f, 0f, 0f);
            if (rig.frontLeftLowerLeg != null)
                rig.frontLeftLowerLeg.localRotation = rig.frontLeftLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, -s) * 20f, 0f, 0f);

            if (rig.backRightLeg != null)
                rig.backRightLeg.localRotation = rig.backRightLegBaseRot * Quaternion.Euler(s * 24f, 0f, 0f);
            if (rig.backRightLowerLeg != null)
                rig.backRightLowerLeg.localRotation = rig.backRightLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, -s) * 20f, 0f, 0f);

            if (rig.frontRightLeg != null)
                rig.frontRightLeg.localRotation = rig.frontRightLegBaseRot * Quaternion.Euler(-s * 24f, 0f, 0f);
            if (rig.frontRightLowerLeg != null)
                rig.frontRightLowerLeg.localRotation = rig.frontRightLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, s) * 20f, 0f, 0f);

            if (rig.backLeftLeg != null)
                rig.backLeftLeg.localRotation = rig.backLeftLegBaseRot * Quaternion.Euler(-s * 24f, 0f, 0f);
            if (rig.backLeftLowerLeg != null)
                rig.backLeftLowerLeg.localRotation = rig.backLeftLowerLegBaseRot * Quaternion.Euler(Mathf.Max(0f, s) * 20f, 0f, 0f);

            if (rig.neck != null)
                rig.neck.localRotation = rig.neckBaseRot * Quaternion.Euler(c * 4f, s * 3f, 0f);
            if (rig.head != null)
                rig.head.localRotation = rig.headBaseRot * Quaternion.Euler(-c * 3f, s * 4f, 0f);
            if (rig.tail != null)
                rig.tail.localRotation = rig.tailBaseRot * Quaternion.Euler(c * 5f, s * 14f, 0f);
            if (rig.tailTip != null)
                rig.tailTip.localRotation = rig.tailTipBaseRot * Quaternion.Euler(0f, c * 16f, 0f);

            if (rig.HasWings && wingFlapRate > 0f)
            {
                float flap = Mathf.Sin(phase * 1.15f);
                rig.leftWing.localRotation = rig.leftWingBaseRot * Quaternion.Euler(0f, 0f, flap * 26f + 8f);
                rig.rightWing.localRotation = rig.rightWingBaseRot * Quaternion.Euler(0f, 0f, -flap * 26f - 8f);
                if (rig.leftWingTip != null)
                    rig.leftWingTip.localRotation = rig.leftWingTipBaseRot * Quaternion.Euler(0f, 0f, flap * 18f);
                if (rig.rightWingTip != null)
                    rig.rightWingTip.localRotation = rig.rightWingTipBaseRot * Quaternion.Euler(0f, 0f, -flap * 18f);
            }
        }

        private static void AnimateCreatureIdle(CreatureRig rig, float phase)
        {
            float breathe = Mathf.Sin(phase);
            if (rig.body != null)
                rig.body.localPosition = rig.bodyBaseLocalPos + new Vector3(0f, breathe * 0.012f, 0f);
            if (rig.neck != null)
                rig.neck.localRotation = rig.neckBaseRot * Quaternion.Euler(breathe * 3f, Mathf.Sin(phase * 0.5f) * 6f, 0f);
            if (rig.head != null)
                rig.head.localRotation = rig.headBaseRot * Quaternion.Euler(breathe * 2f, Mathf.Sin(phase * 0.6f) * 8f, 0f);
            if (rig.tail != null)
                rig.tail.localRotation = rig.tailBaseRot * Quaternion.Euler(0f, Mathf.Sin(phase * 1.1f) * 10f, 0f);

            if (rig.frontLeftLeg != null) rig.frontLeftLeg.localRotation = rig.frontLeftLegBaseRot;
            if (rig.frontRightLeg != null) rig.frontRightLeg.localRotation = rig.frontRightLegBaseRot;
            if (rig.backLeftLeg != null) rig.backLeftLeg.localRotation = rig.backLeftLegBaseRot;
            if (rig.backRightLeg != null) rig.backRightLeg.localRotation = rig.backRightLegBaseRot;

            if (rig.HasWings)
            {
                float gentle = Mathf.Sin(phase * 0.9f) * 8f;
                rig.leftWing.localRotation = rig.leftWingBaseRot * Quaternion.Euler(0f, 0f, gentle);
                rig.rightWing.localRotation = rig.rightWingBaseRot * Quaternion.Euler(0f, 0f, -gentle);
            }
        }

        private static void AnimateCreatureCheer(CreatureRig rig, float hopNorm)
        {
            float wave = Mathf.Sin(hopNorm * Mathf.PI * 4f);
            if (rig.neck != null)
                rig.neck.localRotation = rig.neckBaseRot * Quaternion.Euler(-12f, wave * 8f, 0f);
            if (rig.head != null)
                rig.head.localRotation = rig.headBaseRot * Quaternion.Euler(-10f, wave * 10f, 0f);
            if (rig.tail != null)
                rig.tail.localRotation = rig.tailBaseRot * Quaternion.Euler(14f, wave * 24f, 0f);
            if (rig.HasWings)
            {
                float flap = Mathf.Sin(hopNorm * Mathf.PI * 5f);
                rig.leftWing.localRotation = rig.leftWingBaseRot * Quaternion.Euler(0f, 0f, flap * 48f + 16f);
                rig.rightWing.localRotation = rig.rightWingBaseRot * Quaternion.Euler(0f, 0f, -flap * 48f - 16f);
            }
        }

        private void UpdateClouds(float dt)
        {
            for (int i = 0; i < _clouds.Count; i++)
            {
                DriftingCloud c = _clouds[i];
                if (c.transform == null)
                {
                    continue;
                }

                Vector3 p = c.transform.position;
                p.x += c.speed * dt;
                if (p.x > c.baseX + c.spanX)
                {
                    p.x = c.baseX;
                }

                c.transform.position = p;
            }
        }

        private void HandleVillagerTap()
        {
            if (!TryGetTapUpPosition(out Vector2 screenPos))
            {
                return;
            }

            if (_camController != null && _camController.IsDragging)
            {
                return;
            }

            if (IsPointerOverUi(screenPos))
            {
                return;
            }

            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam == null)
                {
                    return;
                }
            }

            Ray ray = _mainCam.ScreenPointToRay(screenPos);
            float maxRayDist = WorldTerrainSampler.IsVersion2 ? 420f : 120f;
            if (!Physics.Raycast(ray, out RaycastHit hit, maxRayDist))
            {
                return;
            }

            for (int i = 0; i < _villagers.Count; i++)
            {
                VillagerAgent v = _villagers[i];
                if (v.root != null && (hit.transform == v.root || hit.transform.IsChildOf(v.root)))
                {
                    v.hopTimer = 0.55f;
                    v.pauseTimer = 1.6f;
                    ProceduralSfxManager.Play(SfxType.VillagerCheer);

                    if (Time.unscaledTime >= _nextCoinGiftTime && InventoryManager.Instance != null)
                    {
                        _nextCoinGiftTime = Time.unscaledTime + 12f;
                        int bonus = Random.Range(2, 5);
                        InventoryManager.Instance.AddCoins(bonus);
                        WorldFeedbackManager.SpawnPopup(v.root.position + Vector3.up * 1.0f, $"+{bonus} Koin Warga!", new Color(1f, 0.88f, 0.28f));
                    }
                    else
                    {
                        string msg = VillagerGreetings[Random.Range(0, VillagerGreetings.Length)];
                        WorldFeedbackManager.SpawnPopup(v.root.position + Vector3.up * 1.0f, msg, new Color(1f, 0.97f, 0.86f));
                    }

                    WorldFeedbackManager.SpawnSparkles(v.root.position + Vector3.up * 0.6f, new Color(1f, 0.90f, 0.35f), 8);
                    return;
                }
            }

            for (int i = 0; i < _creatures.Count; i++)
            {
                CreatureAgent c = _creatures[i];
                if (c.root != null && (hit.transform == c.root || hit.transform.IsChildOf(c.root)))
                {
                    c.cheerTimer = 0.65f;
                    c.pauseTimer = 1.4f;
                    ProceduralSfxManager.Play(SfxType.VillagerCheer);

                    bool givesMoonEssence = c.displayName.Contains("Mooncalf") || c.displayName.Contains("Stag");
                    if (givesMoonEssence && Time.unscaledTime >= c.nextEssenceTime && InventoryManager.Instance != null && InventoryManager.Instance.HasSpaceFor("item_moon_essence", 1))
                    {
                        c.nextEssenceTime = Time.unscaledTime + 6f;
                        InventoryManager.Instance.TryAddItem("item_moon_essence", 1);
                        WorldFeedbackManager.SpawnPopup(c.root.position + Vector3.up * 1.15f, "+1 Embun Bulan!", new Color(0.55f, 0.96f, 1f));
                    }
                    else if (Time.unscaledTime >= _nextCoinGiftTime && InventoryManager.Instance != null)
                    {
                        _nextCoinGiftTime = Time.unscaledTime + 12f;
                        int bonus = Random.Range(3, 7);
                        InventoryManager.Instance.AddCoins(bonus);
                        WorldFeedbackManager.SpawnPopup(c.root.position + Vector3.up * 1.15f, $"+{bonus} Koin {c.displayName}!", c.sparkleColor);
                    }
                    else
                    {
                        WorldFeedbackManager.SpawnPopup(c.root.position + Vector3.up * 1.15f, c.greeting, c.sparkleColor);
                    }

                    WorldFeedbackManager.SpawnSparkles(c.root.position + Vector3.up * 0.7f, c.sparkleColor, 10);
                    return;
                }
            }
        }

        private bool TryGetTapUpPosition(out Vector2 releasePos)
        {
            releasePos = default;

            if (EnhancedTouch.activeTouches.Count > 0)
            {
                if (EnhancedTouch.activeTouches.Count > 1)
                {
                    _pointerTracking = false;
                    return false;
                }

                EnhancedTouch t = EnhancedTouch.activeTouches[0];
                if (t.phase == InputTouchPhase.Began)
                {
                    _pointerTracking = true;
                    _pointerDownPos = t.screenPosition;
                }
                else if (_pointerTracking && t.phase == InputTouchPhase.Ended)
                {
                    _pointerTracking = false;
                    if (Vector2.Distance(_pointerDownPos, t.screenPosition) <= 18f)
                    {
                        releasePos = t.screenPosition;
                        return true;
                    }
                }
                return false;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _pointerTracking = true;
                _pointerDownPos = mouse.position.ReadValue();
            }
            else if (_pointerTracking && mouse.leftButton.wasReleasedThisFrame)
            {
                _pointerTracking = false;
                Vector2 up = mouse.position.ReadValue();
                if (Vector2.Distance(_pointerDownPos, up) <= 18f)
                {
                    releasePos = up;
                    return true;
                }
            }

            return false;
        }

        private bool IsPointerOverUi(Vector2 screenPos)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            PointerEventData eventData = new PointerEventData(EventSystem.current) { position = screenPos };
            _uiHits.Clear();
            EventSystem.current.RaycastAll(eventData, _uiHits);
            return _uiHits.Count > 0;
        }

        private static Material CreateRuntimeMat(Shader shader, Color color)
        {
            Material mat = new Material(shader);
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            return mat;
        }

        private static GameObject CreatePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            return go;
        }

#if UNITY_EDITOR
        private void Reset()
        {
            AutoAssignEditorModels();
        }

        private void OnValidate()
        {
            AutoAssignEditorModels();
        }

        private void AutoAssignEditorModels()
        {
            List<GameObject> defaults = new List<GameObject>(DefaultVillagerAssetPaths.Length);
            for (int i = 0; i < DefaultVillagerAssetPaths.Length; i++)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(DefaultVillagerAssetPaths[i]);
                if (asset != null)
                {
                    defaults.Add(asset);
                }
            }

            if (defaults.Count > 0 && (villagerModelPrefabs == null || villagerModelPrefabs.Length < defaults.Count))
            {
                villagerModelPrefabs = defaults.ToArray();
            }

            string[] targetCreaturePaths = useV2Bg3Wildlife ? DefaultV2CreatureAssetPaths : DefaultCreatureAssetPaths;
            if (!useV2Bg3Wildlife)
            {
                List<GameObject> creatureDefaults = new List<GameObject>(targetCreaturePaths.Length);
                for (int i = 0; i < targetCreaturePaths.Length; i++)
                {
                    GameObject cAsset = AssetDatabase.LoadAssetAtPath<GameObject>(targetCreaturePaths[i]);
                    if (cAsset != null)
                    {
                        creatureDefaults.Add(cAsset);
                    }
                }

                if (creatureDefaults.Count > 0 && (creatureModelPrefabs == null || creatureModelPrefabs.Length < creatureDefaults.Count))
                {
                    creatureModelPrefabs = creatureDefaults.ToArray();
                }
            }
        }
#endif
    }
}
