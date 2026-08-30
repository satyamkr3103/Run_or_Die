using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum AudioCategory
{
    Master,
    SFX,
    Environment,
    UI,
    Music
}

[DefaultExecutionOrder(-40)]
public class AudioManager : MonoBehaviour
{
    private static AudioManager instance;

    public static AudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<AudioManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[AudioManager]");
                    instance = go.AddComponent<AudioManager>();
                }
            }
            return instance;
        }
    }

    [Header("Volume Controls (0.0 to 1.0)")]
    [Range(0f, 1f)] [SerializeField] private float masterVolume = 1.0f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float environmentVolume = 0.8f;
    [Range(0f, 1f)] [SerializeField] private float uiVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.75f;

    [Header("Runner Audio Clips")]
    public AudioClip footstepWalkClip;
    public AudioClip footstepSprintClip;
    public AudioClip jumpClip;
    public AudioClip landClip;
    public AudioClip heavyLandClip;
    public AudioClip damageClip;
    public AudioClip shieldActivateClip;
    public AudioClip shieldImpactClip;

    [Header("Grapple Audio Clips")]
    public AudioClip grappleStretchClip;
    public AudioClip grappleLatchClip;
    public AudioClip grapplePullLoopClip;
    public AudioClip grappleSnapClip;

    [Header("Saboteur Audio Clips")]
    public AudioClip cctvSwitchClip;
    public AudioClip abilityActivateClip;
    public AudioClip boulderRollingLoopClip;
    public AudioClip boulderImpactClip;
    public AudioClip explosionClip;
    public AudioClip pushBlastClip;
    public AudioClip triggerBombClip;
    public AudioClip energyWarningClip;

    [Header("Environment Audio Clips")]
    public AudioClip mountainAmbienceClip;
    public AudioClip highWindLoopClip;
    public AudioClip spikeWarningClip;
    public AudioClip spikeEmergenceClip;
    public AudioClip bridgeDestructionClip;
    public AudioClip oceanAmbienceClip;

    [Header("Water Rescue Audio Clips")]
    public AudioClip waterSplashClip;
    public AudioClip underwaterAmbienceClip;
    public AudioClip heartbeatLoopClip;
    public AudioClip drowningStruggleClip;
    public AudioClip laboonCallClip;
    public AudioClip laboonSplashClip;
    public AudioClip skyLaunchWindClip;

    private const int POOL_2D_SIZE = 4;
    private const int POOL_3D_SIZE = 8;
    private readonly List<AudioSource> pool2D = new List<AudioSource>();
    private readonly List<AudioSource> pool3D = new List<AudioSource>();
    private int next2DIndex = 0;
    private int next3DIndex = 0;

    private readonly Dictionary<string, AudioSource> activeLoops = new Dictionary<string, AudioSource>();

    private readonly Dictionary<string, AudioClip> proceduralCache = new Dictionary<string, AudioClip>();

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }

        InitializePools();
    }

    private void Start()
    {
        if (mountainAmbienceClip != null)
        {
            StartLoop("MountainAmbience", mountainAmbienceClip, volume: 0.55f, category: AudioCategory.Environment);
        }

        if (oceanAmbienceClip != null)
        {
            StartLoop("OceanAmbience", oceanAmbienceClip, volume: 0.5f, category: AudioCategory.Environment);
        }
    }

    private void InitializePools()
    {
        GameObject pool2DContainer = new GameObject("Pool_2D");
        pool2DContainer.transform.SetParent(transform);
        for (int i = 0; i < POOL_2D_SIZE; i++)
        {
            AudioSource src = pool2DContainer.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            pool2D.Add(src);
        }

        GameObject pool3DContainer = new GameObject("Pool_3D");
        pool3DContainer.transform.SetParent(transform);
        for (int i = 0; i < POOL_3D_SIZE; i++)
        {
            AudioSource src = pool3DContainer.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 2f;
            src.maxDistance = 50f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.dopplerLevel = 0f;
            pool3D.Add(src);
        }
    }

    public float MasterVolume { get => masterVolume; set => masterVolume = Mathf.Clamp01(value); }
    public float SFXVolume { get => sfxVolume; set => sfxVolume = Mathf.Clamp01(value); }
    public float EnvironmentVolume { get => environmentVolume; set => environmentVolume = Mathf.Clamp01(value); }
    public float UIVolume { get => uiVolume; set => uiVolume = Mathf.Clamp01(value); }
    public float MusicVolume { get => musicVolume; set => musicVolume = Mathf.Clamp01(value); }

    public float GetCategoryVolume(AudioCategory category)
    {
        float catVol = category switch
        {
            AudioCategory.SFX => sfxVolume,
            AudioCategory.Environment => environmentVolume,
            AudioCategory.UI => uiVolume,
            AudioCategory.Music => musicVolume,
            _ => 1f
        };
        return catVol * masterVolume;
    }

    public AudioSource PlaySFX(AudioClip clip, float volume = 1f, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        if (clip == null) return null;
        if (pool2D.Count == 0) return null;

        AudioSource src = pool2D[next2DIndex];
        next2DIndex = (next2DIndex + 1) % pool2D.Count;

        src.clip = clip;
        src.volume = volume * GetCategoryVolume(category);
        src.pitch = pitch;
        src.loop = false;
        src.Play();
        return src;
    }

    public AudioSource Play3D(AudioClip clip, Vector3 position, float volume = 1f, float minDistance = 2f, float maxDistance = 45f, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        if (clip == null) return null;
        if (pool3D.Count == 0) return null;

        AudioSource src = pool3D[next3DIndex];
        next3DIndex = (next3DIndex + 1) % pool3D.Count;

        src.transform.position = position;
        src.clip = clip;
        src.volume = volume * GetCategoryVolume(category);
        src.pitch = pitch;
        src.minDistance = minDistance;
        src.maxDistance = maxDistance;
        src.loop = false;
        src.Play();
        return src;
    }

    public void StartLoop(string loopKey, AudioClip clip, float volume = 1f, Vector3? position = null, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        if (string.IsNullOrEmpty(loopKey)) return;

        if (activeLoops.TryGetValue(loopKey, out AudioSource existing))
        {
            if (existing != null && existing.isPlaying)
            {
                existing.volume = volume * GetCategoryVolume(category);
                existing.pitch = pitch;
                if (position.HasValue) existing.transform.position = position.Value;
                return;
            }
        }

        if (clip == null) return;

        GameObject loopObj = new GameObject($"Loop_{loopKey}");
        loopObj.transform.SetParent(transform);
        AudioSource src = loopObj.AddComponent<AudioSource>();

        if (position.HasValue)
        {
            loopObj.transform.position = position.Value;
            src.spatialBlend = 1f;
            src.minDistance = 3f;
            src.maxDistance = 55f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
        }
        else
        {
            src.spatialBlend = 0f;
        }

        src.clip = clip;
        src.volume = volume * GetCategoryVolume(category);
        src.pitch = pitch;
        src.loop = true;
        src.dopplerLevel = 0f;
        src.Play();

        activeLoops[loopKey] = src;
    }

    public void UpdateLoopTension(string loopKey, float volumeMultiplier, float pitch)
    {
        if (activeLoops.TryGetValue(loopKey, out AudioSource src) && src != null)
        {
            src.pitch = pitch;
            src.volume = Mathf.Clamp01(volumeMultiplier * GetCategoryVolume(AudioCategory.SFX));
        }
    }

    public void StopLoop(string loopKey, float fadeDuration = 0.2f)
    {
        if (string.IsNullOrEmpty(loopKey)) return;

        if (activeLoops.TryGetValue(loopKey, out AudioSource src))
        {
            activeLoops.Remove(loopKey);
            if (src != null && src.gameObject != null)
            {
                if (fadeDuration > 0.05f && src.gameObject.activeInHierarchy)
                {
                    StartCoroutine(FadeOutAndDestroy(src, fadeDuration));
                }
                else
                {
                    src.Stop();
                    Destroy(src.gameObject);
                }
            }
        }
    }

    private IEnumerator FadeOutAndDestroy(AudioSource src, float duration)
    {
        if (src == null) yield break;

        float startVol = src.volume;
        float elapsed = 0f;

        while (elapsed < duration && src != null)
        {
            elapsed += Time.deltaTime;
            src.volume = Mathf.Lerp(startVol, 0f, elapsed / duration);
            yield return null;
        }

        if (src != null)
        {
            src.Stop();
            if (src.gameObject != null)
            {
                Destroy(src.gameObject);
            }
        }
    }

    public AudioClip GetClipOrDefault(AudioClip clip, string proceduralType)
    {
        if (clip != null) return clip;

        if (proceduralCache.TryGetValue(proceduralType, out AudioClip cached) && cached != null)
        {
            return cached;
        }

        AudioClip generated = GenerateProceduralClip(proceduralType);
        if (generated != null)
        {
            proceduralCache[proceduralType] = generated;
        }
        return generated;
    }

    private AudioClip GenerateProceduralClip(string type)
    {
        int sampleRate = 44100;
        float length = 0.25f;
        float[] samples;

        switch (type)
        {
            case "FootstepWalk":
                length = 0.12f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float noise = (Random.value * 2f - 1f) * (1f - t);
                    float thud = Mathf.Sin(2f * Mathf.PI * 80f * (i / (float)sampleRate)) * (1f - t) * (1f - t);
                    samples[i] = (noise * 0.25f + thud * 0.75f) * 0.5f;
                }
                break;

            case "FootstepSprint":
                length = 0.14f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float noise = (Random.value * 2f - 1f) * (1f - t);
                    float thud = Mathf.Sin(2f * Mathf.PI * 110f * (i / (float)sampleRate)) * (1f - t);
                    samples[i] = (noise * 0.35f + thud * 0.85f) * 0.65f;
                }
                break;

            case "Jump":
                length = 0.22f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float freq = Mathf.Lerp(120f, 320f, t);
                    samples[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate)) * (1f - t) * 0.45f;
                }
                break;

            case "Land":
                length = 0.20f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float thud = Mathf.Sin(2f * Mathf.PI * 70f * (i / (float)sampleRate)) * (1f - t) * (1f - t);
                    samples[i] = thud * 0.65f;
                }
                break;

            case "HeavyLand":
                length = 0.45f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float sub = Mathf.Sin(2f * Mathf.PI * 50f * (i / (float)sampleRate)) * Mathf.Pow(1f - t, 1.5f);
                    float noise = (Random.value * 2f - 1f) * Mathf.Pow(1f - t, 3f);
                    samples[i] = (sub * 0.8f + noise * 0.35f) * 0.85f;
                }
                break;

            case "Explosion":
                length = 0.8f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float rumble = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(65f, 30f, t) * (i / (float)sampleRate));
                    float noise = (Random.value * 2f - 1f);
                    samples[i] = (rumble * 0.45f + noise * 0.55f) * Mathf.Pow(1f - t, 2f) * 0.9f;
                }
                break;

            case "PushBlast":
                length = 0.35f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float freq = Mathf.Lerp(380f, 90f, t);
                    float sine = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate));
                    samples[i] = sine * (1f - t) * 0.6f;
                }
                break;

            case "TriggerBomb":
                length = 0.45f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float beeps = Mathf.Sin(2f * Mathf.PI * 880f * (i / (float)sampleRate));
                    samples[i] = beeps * (1f - t) * 0.6f;
                }
                break;

            case "CCTVSwitch":
                length = 0.08f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    samples[i] = (Random.value * 2f - 1f) * (1f - t) * 0.4f;
                }
                break;

            case "EnergyWarning":
                length = 0.25f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float tone = Mathf.Sin(2f * Mathf.PI * 220f * (i / (float)sampleRate));
                    samples[i] = tone * (1f - t) * 0.5f;
                }
                break;

            case "ShieldActivate":
                length = 0.35f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float freq = Mathf.Lerp(200f, 600f, t);
                    samples[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate)) * (1f - t) * 0.55f;
                }
                break;

            case "ShieldImpact":
                length = 0.28f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float tone = Mathf.Sin(2f * Mathf.PI * 520f * (i / (float)sampleRate));
                    float noise = (Random.value * 2f - 1f);
                    samples[i] = (tone * 0.7f + noise * 0.3f) * (1f - t) * 0.7f;
                }
                break;

            case "Heartbeat":
                length = 0.38f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float beat1 = (t < 0.35f) ? Mathf.Sin(2f * Mathf.PI * 55f * (i / (float)sampleRate)) * (1f - (t / 0.35f)) : 0f;
                    float beat2 = (t > 0.4f && t < 0.85f) ? Mathf.Sin(2f * Mathf.PI * 65f * (i / (float)sampleRate)) * (1f - ((t - 0.4f) / 0.45f)) * 0.75f : 0f;
                    samples[i] = (beat1 + beat2) * 0.85f;
                }
                break;

            case "WaterSplash":
                length = 0.55f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float noise = (Random.value * 2f - 1f) * Mathf.Pow(1f - t, 1.8f);
                    float low = Mathf.Sin(2f * Mathf.PI * 75f * (i / (float)sampleRate)) * Mathf.Pow(1f - t, 2f);
                    samples[i] = (noise * 0.6f + low * 0.4f) * 0.75f;
                }
                break;

            case "GrappleStretch":
                length = 0.28f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float freq = Mathf.Lerp(160f, 440f, t);
                    samples[i] = Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate)) * (1f - t) * 0.45f;
                }
                break;

            case "GrappleLatch":
                length = 0.22f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float snap = Mathf.Sin(2f * Mathf.PI * 340f * (i / (float)sampleRate)) * (1f - t);
                    float thud = Mathf.Sin(2f * Mathf.PI * 90f * (i / (float)sampleRate)) * (1f - t);
                    samples[i] = (snap * 0.5f + thud * 0.5f) * 0.7f;
                }
                break;

            case "GrappleSnap":
                length = 0.3f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float twang = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 180f, t) * (i / (float)sampleRate));
                    samples[i] = twang * Mathf.Pow(1f - t, 2f) * 0.65f;
                }
                break;

            case "SpikeEmergence":
                length = 0.45f;
                samples = new float[(int)(sampleRate * length)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / samples.Length;
                    float crack = (Random.value * 2f - 1f) * Mathf.Pow(1f - t, 2f);
                    float thrust = Mathf.Sin(2f * Mathf.PI * 110f * (i / (float)sampleRate)) * (1f - t);
                    samples[i] = (crack * 0.65f + thrust * 0.45f) * 0.75f;
                }
                break;

            default:
                samples = new float[(int)(sampleRate * 0.1f)];
                for (int i = 0; i < samples.Length; i++)
                {
                    samples[i] = (Random.value * 2f - 1f) * 0.1f;
                }
                break;
        }

        AudioClip clip = AudioClip.Create($"Procedural_{type}", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
