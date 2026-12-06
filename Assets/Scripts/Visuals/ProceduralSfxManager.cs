using System.Collections.Generic;
using UnityEngine;

namespace Aethervale.Visuals
{
    public enum SfxType
    {
        UiTap,
        Plant,
        Harvest,
        Coin,
        CraftStart,
        Collect,
        BuildPlace,
        UpgradeFanfare,
        VillagerCheer,
        Error
    }

    /// <summary>
    /// Synthesizer efek suara prosedural tanpa file eksternal (.wav/.mp3).
    /// Menghasilkan suara marimba/chime/pop hangat ala game mobile kasual populer.
    /// </summary>
    public class ProceduralSfxManager : MonoBehaviour
    {
        public static ProceduralSfxManager Instance { get; private set; }

        [SerializeField] private bool isMuted;
        [SerializeField] [Range(0f, 1f)] private float masterVolume = 0.55f;

        private AudioSource _sfxSource;
        private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>();
        private float _lastHarvestPitchTime;
        private int _harvestComboIndex;

        public bool IsMuted
        {
            get => isMuted;
            set
            {
                isMuted = value;
                PlayerPrefs.SetInt("Aethervale_Muted", isMuted ? 1 : 0);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            isMuted = PlayerPrefs.GetInt("Aethervale_Muted", 0) == 1;

            _sfxSource = gameObject.GetComponent<AudioSource>();
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
            }

            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            BuildAllClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void Play(SfxType type, float volumeScale = 1f)
        {
            if (Instance == null)
            {
                return;
            }

            Instance.PlayInternal(type, volumeScale);
        }

        private void PlayInternal(SfxType type, float volumeScale)
        {
            if (isMuted || _sfxSource == null || !_clips.TryGetValue(type, out AudioClip clip) || clip == null)
            {
                return;
            }

            float pitch = 1f;
            if (type == SfxType.Harvest)
            {
                // Efek tangga nada naik saat swipe panen beruntun ala Hay Day!
                if (Time.unscaledTime - _lastHarvestPitchTime < 0.85f)
                {
                    _harvestComboIndex = Mathf.Min(_harvestComboIndex + 1, 7);
                }
                else
                {
                    _harvestComboIndex = 0;
                }

                _lastHarvestPitchTime = Time.unscaledTime;
                pitch = 1f + (_harvestComboIndex * 0.065f);
            }
            else if (type == SfxType.Plant)
            {
                pitch = Random.Range(0.95f, 1.08f);
            }
            else if (type == SfxType.UiTap)
            {
                pitch = Random.Range(0.97f, 1.04f);
            }

            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(masterVolume * volumeScale));
        }

        private void BuildAllClips()
        {
            _clips[SfxType.UiTap] = SynthesizeTone("Sfx_UiTap", 0.075f, new[] { 587.33f, 880f }, 0.35f, true);
            _clips[SfxType.Plant] = SynthesizeTone("Sfx_Plant", 0.11f, new[] { 330f, 440f }, 0.42f, true);
            _clips[SfxType.Harvest] = SynthesizeTone("Sfx_Harvest", 0.16f, new[] { 523.25f, 659.25f, 1046.5f }, 0.50f, false);
            _clips[SfxType.Coin] = SynthesizeArpeggio("Sfx_Coin", new[] { 987.77f, 1318.51f }, 0.07f, 0.45f);
            _clips[SfxType.CraftStart] = SynthesizeArpeggio("Sfx_Craft", new[] { 440f, 554.37f, 659.25f }, 0.065f, 0.40f);
            _clips[SfxType.Collect] = SynthesizeArpeggio("Sfx_Collect", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.06f, 0.48f);
            _clips[SfxType.BuildPlace] = SynthesizeTone("Sfx_Build", 0.18f, new[] { 196f, 392f, 587.33f }, 0.55f, true);
            _clips[SfxType.UpgradeFanfare] = SynthesizeArpeggio("Sfx_Fanfare", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.085f, 0.55f);
            _clips[SfxType.VillagerCheer] = SynthesizeArpeggio("Sfx_Cheer", new[] { 659.25f, 880f, 1174.66f }, 0.055f, 0.42f);
            _clips[SfxType.Error] = SynthesizeArpeggio("Sfx_Error", new[] { 280f, 210f }, 0.09f, 0.40f);
        }

        private static AudioClip SynthesizeTone(string name, float duration, float[] freqs, float amp, bool percussive)
        {
            const int sampleRate = 22050;
            int sampleCount = Mathf.Max(256, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float norm = i / (float)sampleCount;
                float env = percussive
                    ? Mathf.Exp(-norm * 9.5f) * Mathf.Clamp01(norm * 45f)
                    : Mathf.Exp(-norm * 6.0f) * Mathf.Clamp01(norm * 35f);

                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    float weight = 1f / (f + 1f);
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * weight;
                }

                data[i] = Mathf.Clamp(sum * env * amp, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeArpeggio(string name, float[] notes, float noteDuration, float amp)
        {
            const int sampleRate = 22050;
            int perNote = Mathf.Max(256, Mathf.RoundToInt(sampleRate * noteDuration));
            int totalSamples = perNote * notes.Length + (sampleRate / 10);
            float[] data = new float[totalSamples];

            for (int n = 0; n < notes.Length; n++)
            {
                int startIdx = n * perNote;
                int len = Mathf.Min(perNote * 2, totalSamples - startIdx);
                float freq = notes[n];

                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sampleRate;
                    float norm = i / (float)len;
                    float env = Mathf.Exp(-norm * 6.5f) * Mathf.Clamp01(norm * 40f);
                    float sample = (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * freq * t)) * env * amp;
                    data[startIdx + i] = Mathf.Clamp(data[startIdx + i] + sample, -0.95f, 0.95f);
                }
            }

            AudioClip clip = AudioClip.Create(name, totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
