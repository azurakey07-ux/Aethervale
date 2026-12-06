using Aethervale.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aethervale.UI
{
    /// <summary>
    /// Efek sentuhan & hover tombol PC/Desktop bebas bug warna:
    /// - Menggunakan CanvasRenderer tint (Button.colors) & Navigation.Mode.None sehingga TIDAK PERNAH
    ///   menimpa Image.color menjadi putih atau tersangkut pada status Selected setelah diklik!
    /// - Memberikan efek membesar halus (hover scale), pegas tekan, dan suara klik responsif.
    /// </summary>
    public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private float hoverScale = 1.04f;
        [SerializeField] private float pressedScale = 0.94f;
        [SerializeField] private float springSpeed = 20f;
        [SerializeField] private bool playClickSfx = true;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;
        private float _currentMultiplier = 1f;
        private float _targetMultiplier = 1f;
        private float _releaseBounceTimer;
        private bool _isHovered;

        private void Awake()
        {
            _button = GetComponent<Button>();
            ConfigureSafeButtonColors();

            _baseScale = transform.localScale;
            if (_baseScale.sqrMagnitude < 0.001f)
            {
                _baseScale = Vector3.one;
            }
        }

        private void ConfigureSafeButtonColors()
        {
            if (_button == null)
            {
                return;
            }

            // Matikan EventSystem sticky selection agar tombol tidak pernah tertahan putih setelah diklik!
            _button.navigation = new Navigation { mode = Navigation.Mode.None };

            ColorBlock cb = _button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.66f, 0.66f, 0.66f, 0.88f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            _button.colors = cb;
        }

        private void OnDisable()
        {
            _isHovered = false;
            _currentMultiplier = 1f;
            _targetMultiplier = 1f;
            _releaseBounceTimer = 0f;
            transform.localScale = _baseScale;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_releaseBounceTimer > 0f)
            {
                _releaseBounceTimer -= dt;
                float t = 1f - Mathf.Clamp01(_releaseBounceTimer / 0.15f);
                float baseRest = _isHovered ? hoverScale : 1f;
                _currentMultiplier = baseRest + Mathf.Sin(t * Mathf.PI) * 0.05f;
            }
            else
            {
                _currentMultiplier = Mathf.Lerp(_currentMultiplier, _targetMultiplier, dt * springSpeed);
            }

            transform.localScale = _baseScale * _currentMultiplier;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable)
            {
                return;
            }

            _isHovered = true;
            _targetMultiplier = hoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _targetMultiplier = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable)
            {
                return;
            }

            _releaseBounceTimer = 0f;
            _targetMultiplier = pressedScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_targetMultiplier < 0.99f)
            {
                _targetMultiplier = _isHovered ? hoverScale : 1f;
                _releaseBounceTimer = 0.15f;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable)
            {
                ProceduralSfxManager.Play(SfxType.Error, 0.6f);
                return;
            }

            if (playClickSfx)
            {
                ProceduralSfxManager.Play(SfxType.UiTap, 0.85f);
            }
        }
    }
}
