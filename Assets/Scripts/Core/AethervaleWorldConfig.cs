using UnityEngine;

namespace Aethervale.Core
{
    /// <summary>
    /// Automatically activates Aethervale 2.0 realistic BG3 world scale (1 grid cell = 3.0m, 1.8km continent)
    /// whenever Aethervale_v2.unity is open in Edit Mode or running in Play Mode.
    /// Keeps v1.0 SampleScene completely untouched at scale 1.0.
    /// </summary>
    [ExecuteAlways]
    public class AethervaleWorldConfig : MonoBehaviour
    {
        [SerializeField] private float horizontalScale = 3.0f;
        [SerializeField] private float verticalScale = 1.65f;

        public float HorizontalScale => horizontalScale;
        public float VerticalScale => verticalScale;

        public void Configure(float hScale, float vScale)
        {
            horizontalScale = Mathf.Max(0.5f, hScale);
            verticalScale = Mathf.Max(0.5f, vScale);
            Apply();
        }

        private void Awake() => Apply();
        private void OnEnable() => Apply();

        private void OnDisable()
        {
            if (!Application.isPlaying)
            {
                WorldTerrainSampler.SetWorldScale(1.0f, 1.0f);
            }
        }

        public void Apply()
        {
            WorldTerrainSampler.SetWorldScale(horizontalScale, verticalScale);
        }
    }
}
