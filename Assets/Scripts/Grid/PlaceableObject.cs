using UnityEngine;

namespace Aethervale.Grid
{
    /// <summary>
    /// Komponen dasar untuk semua objek yang dapat ditempatkan pada grid
    /// (lahan tanam, kandang ternak, mesin produksi, bangunan peradaban, dekorasi).
    /// Mendukung ukuran multi-tile (1x1, 2x2, 3x2, 4x4), rotasi 90 derajat,
    /// dan pewarnaan visual preview valid/invalid yang kompatibel dengan URP.
    /// </summary>
    public class PlaceableObject : MonoBehaviour
    {
        [Header("Identity")]
        [Tooltip("ID entitas yang selaras dengan economy_data.json (mis. bld_mana_bakery, crop_plot).")]
        [SerializeField] private string objectId = "placeable_default";
        [SerializeField] private string displayName = "Building";

        [Header("Grid Footprint")]
        [SerializeField] private Vector2Int size = Vector2Int.one;
        [SerializeField] private bool canRotate = true;

        [Header("Preview Visual (URP Compatible)")]
        [Tooltip("Opsional: material khusus preview valid. Jika kosong, warna tint diaplikasikan via MaterialPropertyBlock.")]
        [SerializeField] private Material validPreviewMaterial;
        [Tooltip("Opsional: material khusus preview invalid. Jika kosong, warna tint diaplikasikan via MaterialPropertyBlock.")]
        [SerializeField] private Material invalidPreviewMaterial;
        [SerializeField] private Color validPreviewColor = new Color(0.25f, 0.95f, 0.45f, 0.75f);
        [SerializeField] private Color invalidPreviewColor = new Color(0.95f, 0.25f, 0.25f, 0.75f);

        private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorPropertyId = Shader.PropertyToID("_Color");

        private Renderer[] _cachedRenderers;
        private Material[][] _originalMaterials;
        private Collider[] _cachedColliders;
        private MaterialPropertyBlock _propertyBlock;
        private bool _cachesInitialized;

        public string ObjectId => objectId;
        public string DisplayName => displayName;
        public Vector2Int BaseSize => new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
        public bool CanRotate => canRotate;

        /// <summary>
        /// Index rotasi 0..3 (0, 90, 180, 270 derajat searah jarum jam pada sumbu Y).
        /// </summary>
        public int RotationIndex { get; private set; }

        /// <summary>
        /// Ukuran grid efektif setelah memperhitungkan rotasi 90/270 derajat.
        /// </summary>
        public Vector2Int EffectiveSize
        {
            get
            {
                Vector2Int baseSz = BaseSize;
                return (RotationIndex % 2 == 1) ? new Vector2Int(baseSz.y, baseSz.x) : baseSz;
            }
        }

        public Vector2Int OriginGridPosition { get; private set; }
        public bool IsPlaced { get; private set; }
        public bool IsPreview { get; private set; }

        private void Awake()
        {
            EnsureCachesInitialized();
        }

        private void EnsureCachesInitialized()
        {
            if (_cachesInitialized)
            {
                return;
            }

            _cachedRenderers = GetComponentsInChildren<Renderer>(true);
            _originalMaterials = new Material[_cachedRenderers.Length][];
            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                _originalMaterials[i] = _cachedRenderers[i].sharedMaterials;
            }

            _cachedColliders = GetComponentsInChildren<Collider>(true);
            _propertyBlock = new MaterialPropertyBlock();
            _cachesInitialized = true;
        }

        /// <summary>
        /// Memutar objek 90 derajat (jika diizinkan).
        /// </summary>
        public void RotateClockwise()
        {
            if (!canRotate)
            {
                return;
            }

            SetRotationIndex((RotationIndex + 1) % 4);
        }

        public void SetRotationIndex(int index)
        {
            RotationIndex = ((index % 4) + 4) % 4;
            transform.rotation = Quaternion.Euler(0f, RotationIndex * 90f, 0f);
        }

        /// <summary>
        /// Mengaktifkan atau menonaktifkan mode ghost preview.
        /// Collider dimatikan selama preview agar tidak mengganggu raycast tanah.
        /// </summary>
        public void SetPreviewMode(bool preview)
        {
            EnsureCachesInitialized();
            IsPreview = preview;

            if (_cachedColliders != null)
            {
                for (int i = 0; i < _cachedColliders.Length; i++)
                {
                    if (_cachedColliders[i] != null)
                    {
                        _cachedColliders[i].enabled = !preview;
                    }
                }
            }

            if (!preview)
            {
                RestoreOriginalVisuals();
            }
        }

        /// <summary>
        /// Memperbarui warna/material preview berdasarkan validitas posisi tile.
        /// </summary>
        public void SetPreviewValid(bool isValid)
        {
            if (!IsPreview)
            {
                return;
            }

            EnsureCachesInitialized();

            Material overrideMat = isValid ? validPreviewMaterial : invalidPreviewMaterial;
            Color tintColor = isValid ? validPreviewColor : invalidPreviewColor;

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                Renderer r = _cachedRenderers[i];
                if (r == null)
                {
                    continue;
                }

                if (overrideMat != null)
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        mats[m] = overrideMat;
                    }

                    r.sharedMaterials = mats;
                    r.SetPropertyBlock(null);
                }
                else
                {
                    r.GetPropertyBlock(_propertyBlock);
                    _propertyBlock.SetColor(BaseColorPropertyId, tintColor);
                    _propertyBlock.SetColor(LegacyColorPropertyId, tintColor);
                    r.SetPropertyBlock(_propertyBlock);
                }
            }
        }

        /// <summary>
        /// Dipanggil oleh GridManager setelah objek resmi ditempatkan di grid.
        /// </summary>
        public void OnPlaced(Vector2Int originGridPos, Vector3 worldCenterPos)
        {
            OriginGridPosition = originGridPos;
            transform.position = worldCenterPos;
            IsPlaced = true;
            SetPreviewMode(false);
        }

        /// <summary>
        /// Dipanggil oleh GridManager saat objek dilepas dari grid.
        /// </summary>
        public void OnRemovedFromGrid()
        {
            IsPlaced = false;
        }

        private void RestoreOriginalVisuals()
        {
            if (_cachedRenderers == null)
            {
                return;
            }

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                Renderer r = _cachedRenderers[i];
                if (r == null)
                {
                    continue;
                }

                if (_originalMaterials != null && i < _originalMaterials.Length)
                {
                    r.sharedMaterials = _originalMaterials[i];
                }

                r.SetPropertyBlock(null);
            }
        }
    }
}
