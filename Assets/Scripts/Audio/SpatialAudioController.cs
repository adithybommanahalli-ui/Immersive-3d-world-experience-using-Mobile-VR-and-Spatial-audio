using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    /// <summary>
    /// Manages pooled 3D spatial AudioSources positioned at real environmental landmarks.
    /// Supports VR headphone spatialization (full 3D pan + attenuation) vs Normal mode,
    /// distance-based voice culling for mobile performance, and periodic spatial one-shots.
    /// Strictly creates child emitters under its own root without touching scene Transforms.
    /// </summary>
    public class SpatialAudioController : MonoBehaviour
    {
        private class ActiveEmitter
        {
            public SpatialSoundEntry config;
            public AudioSource source;
            public float currentDayNightMultiplier;
            public float nextOneShotTime;
        }

        [Header("Mobile Performance Pool")]
        [SerializeField] private int poolSize = 14;

        private readonly Queue<AudioSource> sourcePool = new Queue<AudioSource>();
        private readonly List<ActiveEmitter> activeEmitters = new List<ActiveEmitter>();
        private Transform poolRoot;
        private bool isVRMode = false;
        private Transform listenerTransform;

        public int ActiveEmitterCount => activeEmitters.Count;

        public void Initialize()
        {
            if (poolRoot != null) return;

            var rootGO = new GameObject("SpatialEmitterPool");
            rootGO.transform.SetParent(transform, false);
            poolRoot = rootGO.transform;

            for (int i = 0; i < poolSize; i++)
            {
                sourcePool.Enqueue(CreatePooledSource(i));
            }
        }

        private AudioSource CreatePooledSource(int index)
        {
            var go = new GameObject($"SpatialVoice_{index}");
            go.transform.SetParent(poolRoot, false);
            go.SetActive(false);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0f; // Prevent head-turn pitch distortion in VR
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.priority = 64;
            return src;
        }

        public void SetVRMode(bool vrActive)
        {
            if (isVRMode == vrActive) return;
            isVRMode = vrActive;

            for (int i = 0; i < activeEmitters.Count; i++)
            {
                var em = activeEmitters[i];
                if (em.source != null && em.config != null)
                {
                    em.source.spatialBlend = isVRMode ? em.config.vrSpatialBlend : em.config.normalSpatialBlend;
                }
            }
        }

        public void SetListenerTransform(Transform listener)
        {
            listenerTransform = listener;
        }

        public void LoadSpatialSounds(List<SpatialSoundEntry> entries, float initialDayFactor)
        {
            ClearSpatialSounds();
            Initialize();

            if (entries == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.clip == null) continue;
                if (sourcePool.Count == 0)
                {
                    Debug.LogWarning("[SpatialAudioController] Voice pool exhausted; skipping extra emitter: " + entry.label);
                    break;
                }

                AudioSource src = sourcePool.Dequeue();
                src.gameObject.name = $"Emitter_{entry.label}";
                src.transform.position = entry.worldPosition;
                src.clip = entry.clip;
                src.loop = entry.loop;
                src.minDistance = Mathf.Max(0.5f, entry.minDistance);
                src.maxDistance = Mathf.Max(src.minDistance + 1f, entry.maxDistance);
                src.spread = entry.spreadAngle;
                src.dopplerLevel = 0f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.spatialBlend = isVRMode ? entry.vrSpatialBlend : entry.normalSpatialBlend;
                src.volume = 0f;
                src.gameObject.SetActive(true);

                float initWeight = Mathf.Lerp(entry.nightWeight, entry.dayWeight, initialDayFactor);
                var em = new ActiveEmitter
                {
                    config = entry,
                    source = src,
                    currentDayNightMultiplier = initWeight,
                    nextOneShotTime = Time.unscaledTime + Random.Range(3f, Mathf.Max(4f, entry.minIntervalSeconds))
                };

                if (entry.loop)
                {
                    // Stagger loop start phase so identical clips don't phase-cancel
                    if (entry.clip.length > 1.5f)
                        src.time = Random.Range(0f, entry.clip.length * 0.8f);
                    src.Play();
                }

                activeEmitters.Add(em);
            }
        }

        public void ClearSpatialSounds()
        {
            for (int i = 0; i < activeEmitters.Count; i++)
            {
                var src = activeEmitters[i].source;
                if (src != null)
                {
                    src.Stop();
                    src.clip = null;
                    src.volume = 0f;
                    src.gameObject.SetActive(false);
                    sourcePool.Enqueue(src);
                }
            }
            activeEmitters.Clear();
        }

        /// <summary>
        /// Updates per-emitter volumes smoothly from dayFactor, global SFX scale,
        /// master envelope, and distance culling.
        /// </summary>
        public void UpdateEmitters(float dayFactor, float sfxVolumeScale, float sceneFadeEnvelope)
        {
            Vector3 listenerPos = listenerTransform != null ? listenerTransform.position : Vector3.zero;
            bool hasListener = listenerTransform != null;
            float smoothRate = Time.unscaledDeltaTime * 2.5f;

            for (int i = 0; i < activeEmitters.Count; i++)
            {
                var em = activeEmitters[i];
                if (em.source == null || em.config == null) continue;

                float targetWeight = Mathf.Lerp(em.config.nightWeight, em.config.dayWeight, dayFactor);
                em.currentDayNightMultiplier = Mathf.Lerp(em.currentDayNightMultiplier, targetWeight, smoothRate);

                float targetVol = em.config.baseVolume * em.currentDayNightMultiplier * sfxVolumeScale * sceneFadeEnvelope;

                // Distance culling for mobile CPU efficiency
                bool outOfRange = false;
                if (hasListener)
                {
                    float sqrDist = (em.source.transform.position - listenerPos).sqrMagnitude;
                    float cullDist = em.config.maxDistance * 1.15f;
                    outOfRange = sqrDist > (cullDist * cullDist);
                }

                if (em.config.loop)
                {
                    if (outOfRange || targetVol < 0.002f)
                    {
                        em.source.volume = 0f;
                        if (em.source.isPlaying) em.source.Pause();
                    }
                    else
                    {
                        if (!em.source.isPlaying) em.source.UnPause();
                        if (!em.source.isPlaying) em.source.Play();
                        em.source.volume = targetVol;
                    }
                }
                else
                {
                    // Periodic spatial one-shot (e.g., temple chime)
                    em.source.volume = targetVol;
                    if (!outOfRange && targetVol >= 0.01f && Time.unscaledTime >= em.nextOneShotTime)
                    {
                        if (!em.source.isPlaying)
                        {
                            em.source.pitch = Random.Range(0.95f, 1.05f);
                            em.source.Play();
                        }
                        float minI = Mathf.Max(2f, em.config.minIntervalSeconds);
                        float maxI = Mathf.Max(minI + 1f, em.config.maxIntervalSeconds);
                        em.nextOneShotTime = Time.unscaledTime + Random.Range(minI, maxI);
                    }
                }
            }
        }
    }
}
