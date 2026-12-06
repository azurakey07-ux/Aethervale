using System;
using System.Collections.Generic;
using Aethervale.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Aethervale.Grid
{
    /// <summary>
    /// Antarmuka opsional pada komponen bangunan/ladang yang ingin beradaptasi
    /// dengan kontur kemiringan tanah saat preview maupun saat resmi ditempatkan.
    /// </summary>
    public interface ISlopeAdaptivePlacement
    {
        void AdaptToTerrain(Vector3 footprintCenterXZ, Vector2 worldFootprintSize, int rotationIndex, bool isPreview);
    }

    /// <summary>
    /// Sistem penempatan dunia terbuka berbasis Sparse Spatial Hash (528m x 528m):
    /// - Memungkinkan penempatan bangunan & pertanian bebas di lembah, bukit landai, lereng, maupun atas plateau!
    /// - Menjamin 0% tumpang tindih antar bangunan/pertanian (validasi sel 1m x 1m ketat di koordinat negatif & positif).
    /// - Menolak air sungai/laut/kolam dan dinding tebing vertikal curam (> 33 derajat).
    /// - Otomatis menebang/membersihkan pohon atau semak liar dekoratif yang berada tepat di bawah tapak bangunan baru.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class GridManager : MonoBehaviour
    {
        [Header("Core Town Reference Dimensions (Expanded World Uses Unlimited Spatial Hash)")]
        [SerializeField] private int gridWidth = 48;
        [SerializeField] private int gridHeight = 48;
        [SerializeField] private float cellSize = 1f;
        [SerializeField] private Vector3 gridOrigin = Vector3.zero;

        [Header("Open-World Build Limits & Slope Rules")]
        [SerializeField] private Vector2 buildableMinXZ = new Vector2(-188f, -178f);
        [SerializeField] private Vector2 buildableMaxXZ = new Vector2(316f, 326f);
        [Tooltip("Kemiringan maksimum lereng (derajat) yang diizinkan untuk membangun rumah/ladang.")]
        [SerializeField] private float maxAllowedSlopeDegrees = 34f;
        [Tooltip("Selisih tinggi maksimum (meter) antar sudut bangunan agar tidak dibangun menggantung di bibir jurang.")]
        [SerializeField] private float maxBuildingHeightDrop = 2.85f;
        [SerializeField] private float maxCropHeightDrop = 1.65f;

        [Header("Scene References")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private IsometricCameraController cameraController;
        [SerializeField] private LayerMask groundLayerMask = ~0;
        [SerializeField] private Transform placedObjectsParent;

        [Header("Placement Behavior")]
        [SerializeField] private bool autoRegisterSceneObjects = true;
        [SerializeField] private bool continuousPlacement = false;
        [SerializeField] private float tapMaxMovePixels = 14f;
        [SerializeField] private float previewYOffset = 0.03f;

        [Header("Quick Play Mode Test (Optional)")]
        [SerializeField] private PlaceableObject[] testPlaceablePrefabs;

        [Header("Gizmo Visualization")]
        [SerializeField] private bool drawGridGizmos = false;
        [SerializeField] private Color freeGridLineColor = new Color(1f, 1f, 1f, 0.20f);
        [SerializeField] private Color occupiedTileColor = new Color(0.95f, 0.3f, 0.25f, 0.35f);
        [SerializeField] private Color lockedTileColor = new Color(0.2f, 0.2f, 0.25f, 0.45f);

        // Sparse Spatial Hash: mendukung koordinat negatif maupun positif di seluruh dunia 528m x 528m!
        private readonly Dictionary<Vector2Int, PlaceableObject> _occupiedCells = new Dictionary<Vector2Int, PlaceableObject>(2048);
        private readonly Dictionary<PlaceableObject, List<Vector2Int>> _objectToCells = new Dictionary<PlaceableObject, List<Vector2Int>>(256);
        private readonly HashSet<Vector2Int> _lockedCells = new HashSet<Vector2Int>();

        private Plane _fallbackGroundPlane;
        private PlaceableObject _activePrefab;
        private PlaceableObject _previewInstance;
        private Vector2Int _currentPreviewGridPos;
        private bool _hasValidPreviewPosition;
        private bool _isCurrentPreviewValid;

        private bool _touchTrackingTap;
        private Vector2 _touchStartPos;
        private bool _mouseTrackingClick;
        private Vector2 _mouseDownPos;
        private Vector2Int _lastTappedGridPos = new Vector2Int(int.MinValue, int.MinValue);

        public event Action<PlaceableObject, Vector2Int> OnObjectPlaced;
        public event Action<PlaceableObject> OnObjectRemoved;
        public event Action<bool> OnPlacementModeChanged;

        public Func<PlaceableObject, string> PlacementValidator { get; set; }
        public Action<PlaceableObject> OnPlacementCostCommit { get; set; }

        public int GridWidth => gridWidth;
        public int GridHeight => gridHeight;
        public float CellSize => cellSize;
        public Vector3 GridOrigin => gridOrigin;
        public bool IsPlacing => _previewInstance != null;
        public PlaceableObject CurrentPreview => _previewInstance;
        public Vector2Int CurrentPreviewGridPos => _currentPreviewGridPos;
        public bool HasValidPreviewPosition => _hasValidPreviewPosition;

        private void Awake()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            InitializeGrid();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void Start()
        {
            if (autoRegisterSceneObjects)
            {
                RegisterPrePlacedObjects();
            }
        }

        private void Update()
        {
            HandleQuickTestHotkeys();

            if (!IsPlacing)
            {
                return;
            }

            HandlePlacementInput();
        }

        public void InitializeGrid()
        {
            cellSize = Mathf.Max(0.25f, cellSize);
            _occupiedCells.Clear();
            _objectToCells.Clear();
            _fallbackGroundPlane = new Plane(Vector3.up, gridOrigin);
        }

        #region Coordinate Conversion & Terrain Elevation

        public Vector2Int WorldToGrid(Vector3 worldPosition)
        {
            int x = Mathf.FloorToInt((worldPosition.x - gridOrigin.x) / cellSize);
            int y = Mathf.FloorToInt((worldPosition.z - gridOrigin.z) / cellSize);
            return new Vector2Int(x, y);
        }

        public Vector2Int WorldToFootprintOrigin(Vector3 worldPosition, Vector2Int footprintSize)
        {
            float halfW = footprintSize.x * cellSize * 0.5f;
            float halfH = footprintSize.y * cellSize * 0.5f;
            int x = Mathf.RoundToInt((worldPosition.x - gridOrigin.x - halfW) / cellSize);
            int y = Mathf.RoundToInt((worldPosition.z - gridOrigin.z - halfH) / cellSize);
            return new Vector2Int(x, y);
        }

        public Vector3 GridToWorldCorner(Vector2Int gridPos)
        {
            float wx = gridOrigin.x + gridPos.x * cellSize;
            float wz = gridOrigin.z + gridPos.y * cellSize;
            return new Vector3(wx, WorldTerrainSampler.SampleHeight(wx, wz), wz);
        }

        public Vector3 GridToWorldCenter(Vector2Int gridPos)
        {
            return GridToWorldFootprintCenter(gridPos, Vector2Int.one);
        }

        public Vector3 GridToWorldFootprintCenter(Vector2Int originGridPos, Vector2Int footprintSize)
        {
            float wx = gridOrigin.x + (originGridPos.x + footprintSize.x * 0.5f) * cellSize;
            float wz = gridOrigin.z + (originGridPos.y + footprintSize.y * 0.5f) * cellSize;
            float wy = WorldTerrainSampler.SampleHeight(wx, wz);
            return new Vector3(wx, wy, wz);
        }

        /// <summary>
        /// Mengembalikan batas dunia terbuka 528m x 528m agar kamera dapat menjelajahi seluruh lembah, bukit, dan pantai!
        /// </summary>
        public void GetWorldBounds(out Vector2 minXZ, out Vector2 maxXZ)
        {
            minXZ = buildableMinXZ;
            maxXZ = buildableMaxXZ;
        }

        #endregion

        #region Open-World Occupancy, Anti-Overlap & Slope Validation

        public bool IsInsideGrid(Vector2Int gridPos)
        {
            float wx = gridOrigin.x + (gridPos.x + 0.5f) * cellSize;
            float wz = gridOrigin.z + (gridPos.y + 0.5f) * cellSize;
            return wx >= buildableMinXZ.x && wx <= buildableMaxXZ.x &&
                   wz >= buildableMinXZ.y && wz <= buildableMaxXZ.y;
        }

        public bool IsAreaInsideGrid(Vector2Int origin, Vector2Int size)
        {
            return IsInsideGrid(origin) && IsInsideGrid(new Vector2Int(origin.x + size.x - 1, origin.y + size.y - 1));
        }

        public bool IsTileUnlocked(Vector2Int gridPos)
        {
            return IsInsideGrid(gridPos) && !_lockedCells.Contains(gridPos);
        }

        public bool IsTileOccupied(Vector2Int gridPos)
        {
            return _occupiedCells.TryGetValue(gridPos, out PlaceableObject occ) && occ != null;
        }

        public PlaceableObject GetOccupant(Vector2Int gridPos)
        {
            return _occupiedCells.TryGetValue(gridPos, out PlaceableObject occ) ? occ : null;
        }

        /// <summary>
        /// Memeriksa:
        /// 1. Bebas tumpang tindih dengan bangunan/ladang lain (0% overlap!).
        /// 2. Tidak berada di zona ekspansi terkunci.
        /// 3. Tidak berada di dalam sungai/laut/kolam atau menabrak dek jembatan batu.
        /// 4. Kemiringan lereng masih dalam batas wajar (bukan dinding tebing vertikal).
        /// </summary>
        public bool CanPlaceAt(Vector2Int origin, Vector2Int size, PlaceableObject ignoreObject = null)
        {
            if (!IsAreaInsideGrid(origin, size))
            {
                return false;
            }

            // 1. Cek ketiadaan tumpang tindih & zona terkunci pada setiap sel footprint
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    Vector2Int cellPos = new Vector2Int(origin.x + x, origin.y + y);
                    if (_lockedCells.Contains(cellPos))
                    {
                        return false;
                    }

                    if (_occupiedCells.TryGetValue(cellPos, out PlaceableObject occ) && occ != null && occ != ignoreObject)
                    {
                        return false;
                    }
                }
            }

            // 2. Cek kontur tanah, air, jembatan, & batas kemiringan tebing
            return IsTerrainBuildableForFootprint(origin, size, out _);
        }

        public bool IsTerrainBuildableForFootprint(Vector2Int origin, Vector2Int size, out float placementBaseY)
        {
            float minX = gridOrigin.x + origin.x * cellSize + 0.1f;
            float maxX = gridOrigin.x + (origin.x + size.x) * cellSize - 0.1f;
            float minZ = gridOrigin.z + origin.y * cellSize + 0.1f;
            float maxZ = gridOrigin.z + (origin.y + size.y) * cellSize - 0.1f;
            float midX = (minX + maxX) * 0.5f;
            float midZ = (minZ + maxZ) * 0.5f;

            float h00 = WorldTerrainSampler.SampleHeight(minX, minZ);
            float h10 = WorldTerrainSampler.SampleHeight(maxX, minZ);
            float h01 = WorldTerrainSampler.SampleHeight(minX, maxZ);
            float h11 = WorldTerrainSampler.SampleHeight(maxX, maxZ);
            float hMid = WorldTerrainSampler.SampleHeight(midX, midZ);

            float minY = Mathf.Min(hMid, Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11)));
            float maxY = Mathf.Max(hMid, Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11)));

            // Bangunan berdiri di ketinggian tertinggi tapak agar lantai tidak tenggelam, sawah memakai rata-rata kontur
            bool isSingleTilePlot = size.x == 1 && size.y == 1;
            placementBaseY = isSingleTilePlot ? hMid : maxY;

            // Tolak jika menyentuh air sungai/laut/kolam atau dek jembatan utama
            float minSafeGroundY = WorldTerrainSampler.WaterLevelY + 0.20f;
            if (minY < minSafeGroundY || WorldTerrainSampler.IsNearBridgeDeck(midX, midZ))
            {
                return false;
            }

            // Tolak jika berada di dinding tebing vertikal yang terlalu curam
            float allowedDrop = isSingleTilePlot ? maxCropHeightDrop : maxBuildingHeightDrop;
            if ((maxY - minY) > allowedDrop)
            {
                return false;
            }

            Vector3 centerNormal = WorldTerrainSampler.SampleNormal(midX, midZ);
            float slopeAngle = Vector3.Angle(centerNormal, Vector3.up);
            return slopeAngle <= maxAllowedSlopeDegrees;
        }

        /// <summary>
        /// Memberikan diagnostik penempatan real-time (sudut kemiringan, mode terasering/fondasi, atau alasan penolakan)
        /// untuk ditampilkan pada kursor interaktif pemain di PC.
        /// </summary>
        public void InspectPlacementAt(Vector2Int origin, PlaceableObject obj, out bool isValid, out float slopeDegrees, out string diagnosticMessage)
        {
            isValid = false;
            slopeDegrees = 0f;
            diagnosticMessage = string.Empty;

            if (obj == null)
            {
                return;
            }

            Vector2Int size = obj.EffectiveSize;
            float minX = gridOrigin.x + origin.x * cellSize;
            float maxX = gridOrigin.x + (origin.x + size.x) * cellSize;
            float minZ = gridOrigin.z + origin.y * cellSize;
            float maxZ = gridOrigin.z + (origin.y + size.y) * cellSize;
            float midX = (minX + maxX) * 0.5f;
            float midZ = (minZ + maxZ) * 0.5f;

            Vector3 centerNormal = WorldTerrainSampler.SampleNormal(midX, midZ);
            slopeDegrees = Vector3.Angle(centerNormal, Vector3.up);

            if (minX < buildableMinXZ.x || maxX > buildableMaxXZ.x ||
                minZ < buildableMinXZ.y || maxZ > buildableMaxXZ.y)
            {
                diagnosticMessage = "✕ Di luar batas peta kerajaan";
                return;
            }

            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    Vector2Int cellPos = new Vector2Int(origin.x + x, origin.y + y);
                    if (_lockedCells.Contains(cellPos))
                    {
                        diagnosticMessage = "✕ Zona Ekspansi Terkunci (Buka di Kerajaan [C])";
                        return;
                    }

                    if (_occupiedCells.TryGetValue(cellPos, out PlaceableObject occ) && occ != null && occ != obj)
                    {
                        diagnosticMessage = $"✕ Bertabrakan dengan {occ.DisplayName}";
                        return;
                    }
                }
            }

            float h00 = WorldTerrainSampler.SampleHeight(minX + 0.1f, minZ + 0.1f);
            float h10 = WorldTerrainSampler.SampleHeight(maxX - 0.1f, minZ + 0.1f);
            float h01 = WorldTerrainSampler.SampleHeight(minX + 0.1f, maxZ - 0.1f);
            float h11 = WorldTerrainSampler.SampleHeight(maxX - 0.1f, maxZ - 0.1f);
            float hMid = WorldTerrainSampler.SampleHeight(midX, midZ);

            float minY = Mathf.Min(hMid, Mathf.Min(Mathf.Min(h00, h10), Mathf.Min(h01, h11)));
            float maxY = Mathf.Max(hMid, Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11)));

            if (WorldTerrainSampler.IsNearBridgeDeck(midX, midZ))
            {
                diagnosticMessage = "✕ Tidak bisa membangun di atas Jembatan Utama";
                return;
            }

            if (minY < WorldTerrainSampler.WaterLevelY + 0.20f)
            {
                diagnosticMessage = "✕ Menyentuh Aliran Air Sungai / Laut / Kolam";
                return;
            }

            bool isSingleTilePlot = size.x == 1 && size.y == 1;
            float allowedDrop = isSingleTilePlot ? maxCropHeightDrop : maxBuildingHeightDrop;
            if ((maxY - minY) > allowedDrop || slopeDegrees > maxAllowedSlopeDegrees)
            {
                diagnosticMessage = $"✕ Tebing Terlalu Curam ({slopeDegrees:F0}° > Maks {maxAllowedSlopeDegrees:F0}°)";
                return;
            }

            if (PlacementValidator != null)
            {
                string econReject = PlacementValidator(obj);
                if (!string.IsNullOrEmpty(econReject))
                {
                    diagnosticMessage = $"✕ {econReject}";
                    return;
                }
            }

            isValid = true;
            if (isSingleTilePlot)
            {
                if (slopeDegrees >= 14f)
                    diagnosticMessage = $"✓ Siap Pasang • Sawah Terasering Batu (Lereng {slopeDegrees:F0}°)";
                else if (slopeDegrees >= 3f)
                    diagnosticMessage = $"✓ Siap Pasang • Ladang Mengikuti Bukit ({slopeDegrees:F0}°)";
                else
                    diagnosticMessage = "✓ Siap Pasang • Tanah Lembah Subur";
            }
            else
            {
                float drop = maxY - minY;
                if (drop >= 0.22f || slopeDegrees >= 5f)
                    diagnosticMessage = $"✓ Siap Pasang • Fondasi Batu Tebing Otomatis (Lereng {slopeDegrees:F0}°)";
                else
                    diagnosticMessage = $"✓ Siap Pasang • Lahan Rata ({size.x}x{size.y})";
            }
        }

        public void SetAreaUnlocked(Vector2Int origin, Vector2Int size, bool unlocked)
        {
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    Vector2Int pos = new Vector2Int(origin.x + x, origin.y + y);
                    if (unlocked)
                    {
                        _lockedCells.Remove(pos);
                    }
                    else
                    {
                        _lockedCells.Add(pos);
                    }
                }
            }
        }

        public bool TryPlaceObject(PlaceableObject obj, Vector2Int origin)
        {
            if (obj == null)
            {
                return false;
            }

            Vector2Int size = obj.EffectiveSize;
            if (!CanPlaceAt(origin, size, obj))
            {
                return false;
            }

            IsTerrainBuildableForFootprint(origin, size, out float placementY);

            if (obj.IsPlaced)
            {
                ClearObjectTiles(obj);
            }

            List<Vector2Int> occupiedList = new List<Vector2Int>(size.x * size.y);
            for (int x = 0; x < size.x; x++)
            {
                for (int y = 0; y < size.y; y++)
                {
                    Vector2Int cellPos = new Vector2Int(origin.x + x, origin.y + y);
                    _occupiedCells[cellPos] = obj;
                    occupiedList.Add(cellPos);
                }
            }

            _objectToCells[obj] = occupiedList;

            if (placedObjectsParent != null)
            {
                obj.transform.SetParent(placedObjectsParent, true);
            }

            Vector3 worldCenter = GridToWorldFootprintCenter(origin, size);
            worldCenter.y = placementY;

            // Bersihkan pohon/semak/batu liar dekoratif yang berada tepat di bawah tapak bangunan baru!
            ClearWildVegetationUnderFootprint(worldCenter, new Vector2(size.x * cellSize, size.y * cellSize));

            obj.OnPlaced(origin, worldCenter);
            NotifySlopeAdaptation(obj, worldCenter, size, isPreview: false);

            OnObjectPlaced?.Invoke(obj, origin);
            return true;
        }

        public bool RemoveObject(PlaceableObject obj, bool destroyGameObject = false)
        {
            if (obj == null || !obj.IsPlaced)
            {
                return false;
            }

            ClearObjectTiles(obj);
            obj.OnRemovedFromGrid();
            OnObjectRemoved?.Invoke(obj);

            if (destroyGameObject)
            {
                Destroy(obj.gameObject);
            }

            return true;
        }

        private void ClearObjectTiles(PlaceableObject obj)
        {
            if (_objectToCells.TryGetValue(obj, out List<Vector2Int> cells))
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (_occupiedCells.TryGetValue(cells[i], out PlaceableObject occ) && occ == obj)
                    {
                        _occupiedCells.Remove(cells[i]);
                    }
                }

                _objectToCells.Remove(obj);
            }
        }

        private static void NotifySlopeAdaptation(PlaceableObject obj, Vector3 worldPos, Vector2Int effectiveSize, bool isPreview)
        {
            ISlopeAdaptivePlacement[] adapters = obj.GetComponents<ISlopeAdaptivePlacement>();
            if (adapters == null || adapters.Length == 0)
            {
                return;
            }

            Vector2 worldFootprint = new Vector2(effectiveSize.x, effectiveSize.y);
            for (int i = 0; i < adapters.Length; i++)
            {
                adapters[i].AdaptToTerrain(worldPos, worldFootprint, obj.RotationIndex, isPreview);
            }
        }

        private static void ClearWildVegetationUnderFootprint(Vector3 center, Vector2 worldSize)
        {
            GameObject wildForest = GameObject.Find("MassiveOrganicForestAndBoulders");
            if (wildForest == null)
            {
                return;
            }

            float halfX = worldSize.x * 0.5f + 0.65f;
            float halfZ = worldSize.y * 0.5f + 0.65f;

            Transform root = wildForest.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                {
                    continue;
                }

                Vector3 p = child.position;
                if (Mathf.Abs(p.x - center.x) <= halfX && Mathf.Abs(p.z - center.z) <= halfZ)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private void RegisterPrePlacedObjects()
        {
            PlaceableObject[] existingObjects = FindObjectsByType<PlaceableObject>();
            for (int i = 0; i < existingObjects.Length; i++)
            {
                PlaceableObject obj = existingObjects[i];
                if (obj == null || obj == _previewInstance || obj.IsPlaced)
                {
                    continue;
                }

                Vector2Int origin = WorldToFootprintOrigin(obj.transform.position, obj.EffectiveSize);
                if (!TryPlaceObject(obj, origin))
                {
                    Debug.LogWarning(
                        $"[GridManager] Pre-placed object '{obj.name}' di grid {origin} gagal didaftarkan.",
                        obj);
                }
            }
        }

        #endregion

        #region Placement Preview Workflow

        public void StartPlacement(PlaceableObject prefab)
        {
            if (prefab == null)
            {
                return;
            }

            CancelPlacement();

            _activePrefab = prefab;
            _previewInstance = Instantiate(prefab, placedObjectsParent);
            _previewInstance.name = $"{prefab.DisplayName}_Preview";
            _previewInstance.SetPreviewMode(true);
            _lastTappedGridPos = new Vector2Int(int.MinValue, int.MinValue);

            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            UpdatePreviewFromScreenPosition(screenCenter);

            OnPlacementModeChanged?.Invoke(true);
        }

        public void RotatePreview()
        {
            if (!IsPlacing || !_previewInstance.CanRotate)
            {
                return;
            }

            _previewInstance.RotateClockwise();
            RefreshPreviewVisual(_currentPreviewGridPos);
        }

        public bool ConfirmPlacement()
        {
            if (!IsPlacing || !_hasValidPreviewPosition || !_isCurrentPreviewValid)
            {
                return false;
            }

            PlaceableObject placedObj = _previewInstance;
            PlaceableObject prefabToContinue = _activePrefab;
            int prevRotation = placedObj.RotationIndex;

            if (PlacementValidator != null)
            {
                string rejectReason = PlacementValidator(placedObj);
                if (!string.IsNullOrEmpty(rejectReason))
                {
                    Debug.LogWarning($"[GridManager] Penempatan '{placedObj.DisplayName}' ditolak: {rejectReason}");
                    return false;
                }
            }

            if (!TryPlaceObject(placedObj, _currentPreviewGridPos))
            {
                return false;
            }

            OnPlacementCostCommit?.Invoke(placedObj);

            placedObj.name = $"{prefabToContinue.DisplayName}_{_currentPreviewGridPos.x}_{_currentPreviewGridPos.y}";
            _previewInstance = null;
            _hasValidPreviewPosition = false;
            _isCurrentPreviewValid = false;

            // Di PC/Laptop: Tahan tombol Shift saat klik kiri untuk memasang banyak petak/bangunan beruntun!
            Keyboard kb = Keyboard.current;
            bool shiftMultiBuild = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if ((continuousPlacement || shiftMultiBuild) && prefabToContinue != null)
            {
                StartPlacement(prefabToContinue);
                if (_previewInstance != null && _previewInstance.CanRotate)
                {
                    _previewInstance.SetRotationIndex(prevRotation);
                }
            }
            else
            {
                _activePrefab = null;
                OnPlacementModeChanged?.Invoke(false);
            }

            return true;
        }

        public void CancelPlacement()
        {
            if (_previewInstance != null)
            {
                Destroy(_previewInstance.gameObject);
                _previewInstance = null;
            }

            _activePrefab = null;
            _hasValidPreviewPosition = false;
            _isCurrentPreviewValid = false;
            _lastTappedGridPos = new Vector2Int(int.MinValue, int.MinValue);

            OnPlacementModeChanged?.Invoke(false);
        }

        private void HandlePlacementInput()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame)
                {
                    RotatePreview();
                }
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    CancelPlacement();
                    return;
                }
            }

            var touches = EnhancedTouch.activeTouches;
            if (touches.Count > 0)
            {
                HandleTouchPlacement(touches);
            }
            else
            {
                HandleMousePlacement();
            }
        }

        private void HandleTouchPlacement(UnityEngine.InputSystem.Utilities.ReadOnlyArray<EnhancedTouch> touches)
        {
            if (touches.Count > 1)
            {
                _touchTrackingTap = false;
                return;
            }

            EnhancedTouch touch = touches[0];
            switch (touch.phase)
            {
                case InputTouchPhase.Began:
                    _touchTrackingTap = !IsScreenPointOverUI(touch.screenPosition);
                    _touchStartPos = touch.screenPosition;
                    break;

                case InputTouchPhase.Moved:
                    if (_touchTrackingTap &&
                        Vector2.Distance(_touchStartPos, touch.screenPosition) > tapMaxMovePixels)
                    {
                        _touchTrackingTap = false;
                    }
                    break;

                case InputTouchPhase.Ended:
                    if (_touchTrackingTap && !IsCameraDragging())
                    {
                        if (TryScreenToWorld(touch.screenPosition, out Vector3 worldPos))
                        {
                            Vector2Int tappedOrigin = WorldToFootprintOrigin(worldPos, _previewInstance.EffectiveSize);
                            if (tappedOrigin == _lastTappedGridPos && _isCurrentPreviewValid)
                            {
                                ConfirmPlacement();
                            }
                            else
                            {
                                _lastTappedGridPos = tappedOrigin;
                                RefreshPreviewVisual(tappedOrigin);
                            }
                        }
                    }

                    _touchTrackingTap = false;
                    break;

                case InputTouchPhase.Canceled:
                    _touchTrackingTap = false;
                    break;
            }
        }

        private Vector2 _rightMouseDownPos;

        private void HandleMousePlacement()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 mousePos = mouse.position.ReadValue();

            // Di PC: Klik-kanan singkat membatalkan bangun, sedangkan Klik-kanan tahan tetap menggeser kamera dengan bebas!
            if (mouse.rightButton.wasPressedThisFrame)
            {
                _rightMouseDownPos = mousePos;
            }
            else if (mouse.rightButton.wasReleasedThisFrame &&
                     Vector2.Distance(_rightMouseDownPos, mousePos) <= tapMaxMovePixels &&
                     !IsCameraDragging())
            {
                CancelPlacement();
                return;
            }

            bool overUI = IsScreenPointOverUI(mousePos);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _mouseTrackingClick = !overUI;
                _mouseDownPos = mousePos;
            }

            if (!overUI)
            {
                UpdatePreviewFromScreenPosition(mousePos);

                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    bool movedTooFar = Vector2.Distance(_mouseDownPos, mousePos) > tapMaxMovePixels;
                    if (_mouseTrackingClick && !movedTooFar && !IsCameraDragging())
                    {
                        ConfirmPlacement();
                    }

                    _mouseTrackingClick = false;
                }
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                _mouseTrackingClick = false;
            }
        }

        private void HandleQuickTestHotkeys()
        {
            if (testPlaceablePrefabs == null || testPlaceablePrefabs.Length == 0)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame && testPlaceablePrefabs.Length >= 1 && testPlaceablePrefabs[0] != null)
            {
                StartPlacement(testPlaceablePrefabs[0]);
            }
            else if (kb.digit2Key.wasPressedThisFrame && testPlaceablePrefabs.Length >= 2 && testPlaceablePrefabs[1] != null)
            {
                StartPlacement(testPlaceablePrefabs[1]);
            }
            else if (kb.digit3Key.wasPressedThisFrame && testPlaceablePrefabs.Length >= 3 && testPlaceablePrefabs[2] != null)
            {
                StartPlacement(testPlaceablePrefabs[2]);
            }
            else if (kb.digit4Key.wasPressedThisFrame && testPlaceablePrefabs.Length >= 4 && testPlaceablePrefabs[3] != null)
            {
                StartPlacement(testPlaceablePrefabs[3]);
            }
        }

        public void UpdatePreviewFromScreenPosition(Vector2 screenPosition)
        {
            if (!IsPlacing)
            {
                return;
            }

            if (TryScreenToWorld(screenPosition, out Vector3 worldPos))
            {
                Vector2Int origin = WorldToFootprintOrigin(worldPos, _previewInstance.EffectiveSize);
                RefreshPreviewVisual(origin);
            }
        }

        private void RefreshPreviewVisual(Vector2Int originGridPos)
        {
            if (_previewInstance == null)
            {
                return;
            }

            Vector2Int size = _previewInstance.EffectiveSize;
            _currentPreviewGridPos = originGridPos;
            _hasValidPreviewPosition = true;
            _isCurrentPreviewValid = CanPlaceAt(originGridPos, size);

            IsTerrainBuildableForFootprint(originGridPos, size, out float baseY);
            Vector3 worldCenter = GridToWorldFootprintCenter(originGridPos, size);
            worldCenter.y = baseY + previewYOffset;

            _previewInstance.transform.position = worldCenter;
            NotifySlopeAdaptation(_previewInstance, worldCenter, size, isPreview: true);
            _previewInstance.SetPreviewValid(_isCurrentPreviewValid);
        }

        private bool TryScreenToWorld(Vector2 screenPosition, out Vector3 worldPosition)
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera == null)
            {
                worldPosition = Vector3.zero;
                return false;
            }

            Ray ray = mainCamera.ScreenPointToRay(screenPosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 1200f, groundLayerMask))
            {
                worldPosition = hit.point;
                return true;
            }

            if (_fallbackGroundPlane.Raycast(ray, out float enter) && enter > 0f)
            {
                Vector3 pt = ray.GetPoint(enter);
                pt.y = WorldTerrainSampler.SampleHeight(pt.x, pt.z);
                worldPosition = pt;
                return true;
            }

            worldPosition = Vector3.zero;
            return false;
        }

        private bool IsCameraDragging()
        {
            return cameraController != null && cameraController.IsDragging;
        }

        public PlaceableObject FindPrefabByObjectId(string objectId)
        {
            if (string.IsNullOrEmpty(objectId) || testPlaceablePrefabs == null)
            {
                return null;
            }

            for (int i = 0; i < testPlaceablePrefabs.Length; i++)
            {
                if (testPlaceablePrefabs[i] != null && testPlaceablePrefabs[i].ObjectId == objectId)
                {
                    return testPlaceablePrefabs[i];
                }
            }

            return null;
        }

        private bool IsScreenPointOverUI(Vector2 screenPosition)
        {
            return UIInputGuard.IsPointerOverUI(screenPosition);
        }

        #endregion

        #region Gizmos

        private void OnDrawGizmos()
        {
            if (!drawGridGizmos)
            {
                return;
            }

            Vector3 tileCubeSize = new Vector3(cellSize * 0.94f, 0.05f, cellSize * 0.94f);
            Gizmos.color = occupiedTileColor;
            foreach (KeyValuePair<Vector2Int, PlaceableObject> kv in _occupiedCells)
            {
                if (kv.Value != null)
                {
                    Gizmos.DrawCube(GridToWorldCenter(kv.Key) + Vector3.up * 0.05f, tileCubeSize);
                }
            }

            Gizmos.color = lockedTileColor;
            foreach (Vector2Int locked in _lockedCells)
            {
                Gizmos.DrawCube(GridToWorldCenter(locked) + Vector3.up * 0.05f, tileCubeSize);
            }
        }

        #endregion
    }
}
