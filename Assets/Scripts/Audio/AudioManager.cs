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

    [Header("Seagull Delivery Audio Clips")]
    public AudioClip whistleClip;
    public AudioClip seagullCallClip;
    public AudioClip sackLandClip;
    public AudioClip healPickupClip;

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
        if (clip == null || pool2D.Count == 0) return null;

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
        if (clip == null || pool3D.Count == 0) return null;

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
}
