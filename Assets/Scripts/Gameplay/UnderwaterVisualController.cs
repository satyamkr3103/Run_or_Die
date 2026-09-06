using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Underwater Visual Controller")]
public class UnderwaterVisualController : MonoBehaviour
{
    public static UnderwaterVisualController Instance { get; private set; }

    public enum VisualState
    {
        Normal,
        WaterEntry,
        Underwater,
        DrowningContest,
        LaboonRescue,
        ExitSkyLaunch
    }

    [Header("Visual State")]
    [SerializeField] private VisualState currentState = VisualState.Normal;
    public VisualState CurrentState => currentState;

    [Header("GLOBAL")]
    [Tooltip("Master multiplier for overall underwater presentation intensity (0 = disabled, 1 = full).")]
    [Range(0f, 1f)]
    [SerializeField] private float globalIntensity = 1.0f;

    [Header("UNDERWATER COLOR")]
    [Tooltip("Color filter applied to underwater environment.")]
    [SerializeField] private Color underwaterColor = new Color(0.06f, 0.32f, 0.44f, 1.0f);

    [Tooltip("Post exposure adjustment (negative = slightly darker ocean depths).")]
    [Range(-2f, 1f)]
    [SerializeField] private float underwaterExposure = -0.28f;

    [Tooltip("Contrast adjustment (-10 to -15 creates soft underwater haze).")]
    [Range(-50f, 20f)]
    [SerializeField] private float underwaterContrast = -12f;

    [Tooltip("Saturation adjustment (-10 to -20 desaturates non-water colors).")]
    [Range(-50f, 20f)]
    [SerializeField] private float underwaterSaturation = -16f;

    [Tooltip("Duration in seconds for underwater color and fog transitions.")]
    [SerializeField] private float transitionDuration = 0.85f;

    [Header("FOG")]
    [Tooltip("Whether to control distance fog during the underwater rescue sequence.")]
    [SerializeField] private bool enableUnderwaterFog = true;

    [Tooltip("Color of the distant underwater fog.")]
    [SerializeField] private Color underwaterFogColor = new Color(0.05f, 0.26f, 0.38f, 1.0f);

    [Tooltip("Fog mode for underwater depth.")]
    [SerializeField] private FogMode fogMode = FogMode.Linear;

    [Tooltip("Start distance for linear fog. Keeps nearby Luffy & camera crisp and readable.")]
    [SerializeField] private float fogStartDistance = 3.5f;

    [Tooltip("End distance for linear fog. Distant objects gradually fade into ocean haze.")]
    [SerializeField] private float fogEndDistance = 36.0f;

    [Tooltip("Fog density for exponential fog mode.")]
    [Range(0.001f, 0.2f)]
    [SerializeField] private float fogDensity = 0.042f;

    [Header("LIGHT RAYS")]
    [Tooltip("Particle system or billboard rays object for sunlight shafts streaming down.")]
    [SerializeField] private ParticleSystem lightRaysSystem;

    [Tooltip("Intensity of the light rays.")]
    [Range(0f, 2f)]
    [SerializeField] private float lightRayIntensity = 0.85f;

    [Tooltip("Color tint of the light rays.")]
    [SerializeField] private Color lightRayColor = new Color(0.72f, 0.92f, 1.0f, 0.22f);

    [Tooltip("Speed of gentle sunlight shimmer.")]
    [SerializeField] private float lightRaySpeed = 0.5f;

    [Header("CAUSTICS")]
    [Tooltip("MeshRenderer or plane displaying animated water caustics on surfaces.")]
    [SerializeField] private MeshRenderer causticsRenderer;

    [Tooltip("Material used for caustics.")]
    [SerializeField] private Material causticsMaterial;

    [Tooltip("Opacity/intensity of the caustics pattern.")]
    [Range(0f, 2f)]
    [SerializeField] private float causticsIntensity = 0.65f;

    [Tooltip("Speed of caustics animation.")]
    [SerializeField] private float causticsScrollSpeed = 0.45f;

    [Tooltip("Scale / tiling of caustics.")]
    [SerializeField] private float causticsScale = 3.5f;

    [Header("BUBBLES")]
    [Tooltip("Particle system for large water entry splash & bubble burst.")]
    [SerializeField] private ParticleSystem entryBubbleBurstSystem;

    [Tooltip("Particle system for gentle continuous bubbles trickling from Luffy.")]
    [SerializeField] private ParticleSystem drowningBubblesSystem;

    [Tooltip("Particle system for rapid micro-bursts when Luffy struggles / taps [X].")]
    [SerializeField] private ParticleSystem struggleBubblesSystem;

    [Tooltip("Particle system for ambient suspended marine snow/dust particles.")]
    [SerializeField] private ParticleSystem ambientParticlesSystem;

    [Tooltip("Emission rate multiplier for continuous drowning bubbles.")]
    [SerializeField] private float drowningRateMultiplier = 1.0f;

    // [Tooltip("Size scale for bubble particles.")]
    // [SerializeField] private float bubbleSizeScale = 1.0f;

    [Tooltip("Minimum time between struggle bubble bursts to prevent particle overload on rapid X mashing.")]
    [SerializeField] private float struggleBurstThrottleInterval = 0.09f;

    [Header("DISTORTION")]
    [Tooltip("Screen-space distortion overlay image or mesh renderer.")]
    [SerializeField] private GameObject distortionOverlayObject;

    [Tooltip("Material used for screen distortion.")]
    [SerializeField] private Material distortionMaterial;

    [Tooltip("Distortion strength (subtle optical refraction: 0.005 - 0.015).")]
    [Range(0f, 0.04f)]
    [SerializeField] private float distortionStrength = 0.009f;

    [Tooltip("Distortion animation speed.")]
    [SerializeField] private float distortionSpeed = 0.75f;

    [Tooltip("Distortion wave frequency / scale.")]
    [SerializeField] private float distortionScale = 4.5f;

    [Header("WATER SURFACE")]
    [Tooltip("Ceiling water surface plane in the rescue scene (e.g. Plane (1)).")]
    [SerializeField] private MeshRenderer waterSurfaceRenderer;

    [Tooltip("Material for the water surface seen from underneath.")]
    [SerializeField] private Material waterSurfaceMaterial;

    [Header("SKYBOX")]
    [Tooltip("Material for the blue underwater ocean skybox. If null, a procedural deep blue ocean skybox is automatically created.")]
    [SerializeField] private Material underwaterSkyboxMaterial;

    [Tooltip("Fallback reference to prototype skybox if not detected from RenderSettings.")]
    [SerializeField] private Material prototypeSkyboxMaterial;

    [Header("Volume Reference")]
    [SerializeField] private Volume underwaterVolume;

    // Cached original scene settings for safe restoration
    private bool cachedOriginalSettings = false;
    private Material origSkyboxMaterial;
    private bool origFogEnabled;
    private Color origFogColor;
    private FogMode origFogMode;
    private float origFogDensity;
    private float origFogStartDistance;
    private float origFogEndDistance;

    private AmbientMode origAmbientMode;
    private Color origAmbientSkyColor;
    private Color origAmbientEquatorColor;
    private Color origAmbientGroundColor;
    private Color origAmbientLight;
    private float origAmbientIntensity;

    // Runtime components
    private Material runtimeUnderwaterSkyboxMat;
    private ColorAdjustments runtimeColorAdjustments;
    private Material runtimeCausticsMat;
    private Material runtimeLightRaysMat;
    private Material runtimeDistortionMat;
    private Material runtimeSurfaceMat;

    private Coroutine transitionCoroutine;
    private float currentTransitionWeight = 0f;
    private float currentContestIntensity = 0f;
    private float lastStruggleBurstTime = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        CacheOriginalEnvironmentSettings();
        InitializeComponentsAndProceduralFallbacks();
    }

    private void Start()
    {
        // Subscribe to WaterRescueManager events if present in scene
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStateChanged += HandleRescueStateChanged;
            WaterRescueManager.Instance.OnDrowningVignetteProgressChanged += HandleVignetteProgressChanged;
        }

        // Ensure initially in normal state with 0 underwater weight
        ApplyPresentationWeight(0f);
    }

    private void OnDestroy()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStateChanged -= HandleRescueStateChanged;
            WaterRescueManager.Instance.OnDrowningVignetteProgressChanged -= HandleVignetteProgressChanged;
        }

        RestoreOriginalEnvironmentSettings();

        // Clean up runtime material instances
        if (runtimeUnderwaterSkyboxMat != null) Destroy(runtimeUnderwaterSkyboxMat);
        if (runtimeCausticsMat != null) Destroy(runtimeCausticsMat);
        if (runtimeLightRaysMat != null) Destroy(runtimeLightRaysMat);
        if (runtimeDistortionMat != null) Destroy(runtimeDistortionMat);
        if (runtimeSurfaceMat != null) Destroy(runtimeSurfaceMat);

        if (Instance == this) Instance = null;
    }

    private void OnDisable()
    {
        RestoreOriginalEnvironmentSettings();
    }

    #region Event Handlers

    private void HandleRescueStateChanged(WaterRescueState state)
    {
        switch (state)
        {
            case WaterRescueState.None:
                ExitUnderwater();
                break;

            case WaterRescueState.Falling:
                EnterUnderwater();
                Transform runnerT = FindRunnerTransform();
                Vector3 spawnPos = runnerT != null ? runnerT.position : transform.position;
                PlayWaterEntryBurst(spawnPos);
                break;

            case WaterRescueState.Drowning:
                currentState = VisualState.Underwater;
                SetContestIntensity(0.2f);
                break;

            case WaterRescueState.Contest:
                currentState = VisualState.DrowningContest;
                SetContestIntensity(0.5f);
                break;

            case WaterRescueState.RunnerWinning:
            case WaterRescueState.LaboonRescue:
                PrepareForLaboon();
                break;

            case WaterRescueState.SaboteurWinning:
                SetContestIntensity(1.0f);
                break;

            case WaterRescueState.ReturningToGame:
            case WaterRescueState.Complete:
                ExitUnderwater();
                break;
        }
    }

    private void HandleVignetteProgressChanged(float progress)
    {
        if (currentState == VisualState.DrowningContest)
        {
            SetContestIntensity(progress);
        }
    }

    #endregion

    #region Public API

    /// <summary>
    /// Smoothly transitions the environment into the underwater state.
    /// </summary>
    public void EnterUnderwater()
    {
        if (origSkyboxMaterial == null && RenderSettings.skybox != null && RenderSettings.skybox != runtimeUnderwaterSkyboxMat)
        {
            origSkyboxMaterial = RenderSettings.skybox;
        }

        currentState = VisualState.WaterEntry;
        StartTransitionTo(1.0f, transitionDuration);

        if (ambientParticlesSystem != null && !ambientParticlesSystem.isPlaying)
        {
            ambientParticlesSystem.Play();
        }

        if (drowningBubblesSystem != null && !drowningBubblesSystem.isPlaying)
        {
            drowningBubblesSystem.Play();
        }

        if (lightRaysSystem != null && !lightRaysSystem.isPlaying)
        {
            lightRaysSystem.Play();
        }

        if (distortionOverlayObject != null)
        {
            distortionOverlayObject.SetActive(true);
        }

        if (waterSurfaceRenderer != null)
        {
            waterSurfaceRenderer.gameObject.SetActive(true);
        }

        if (causticsRenderer != null)
        {
            causticsRenderer.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Scales visual tension during the rescue contest (distortion, bubbles, struggle responsiveness).
    /// </summary>
    /// <param name="intensity">0.0 (normal) to 1.0 (maximum tension)</param>
    public void SetContestIntensity(float intensity)
    {
        currentContestIntensity = Mathf.Clamp01(intensity);

        if (runtimeDistortionMat != null)
        {
            float baseDist = distortionStrength * globalIntensity;
            float tensionDist = baseDist * (1.0f + currentContestIntensity * 0.75f);
            runtimeDistortionMat.SetFloat("_DistortionStrength", tensionDist);
            runtimeDistortionMat.SetFloat("_DistortionSpeed", distortionSpeed * (1.0f + currentContestIntensity * 0.5f));
        }

        if (drowningBubblesSystem != null)
        {
            var emission = drowningBubblesSystem.emission;
            emission.rateOverTime = Mathf.Lerp(12f, 35f, currentContestIntensity) * drowningRateMultiplier * globalIntensity;
        }
    }

    /// <summary>
    /// Spawns a large, multi-stage water entry splash and bubble burst.
    /// </summary>
    public void PlayWaterEntryBurst(Vector3 position)
    {
        if (entryBubbleBurstSystem != null)
        {
            entryBubbleBurstSystem.transform.position = position;
            entryBubbleBurstSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            entryBubbleBurstSystem.Play(true);
        }
    }

    /// <summary>
    /// Spawns continuous bubbles around Luffy during the drowning sequence.
    /// </summary>
    public void PlayDrowningBubbles(Vector3 position)
    {
        if (drowningBubblesSystem != null)
        {
            drowningBubblesSystem.transform.position = position;
            if (!drowningBubblesSystem.isPlaying)
            {
                drowningBubblesSystem.Play();
            }
        }
    }

    /// <summary>
    /// Spawns a rapid micro-burst of struggle bubbles when Luffy taps [X]. Throttled to prevent particle flooding.
    /// </summary>
    public void TriggerStruggleBurst(Vector3 position)
    {
        if (Time.time - lastStruggleBurstTime < struggleBurstThrottleInterval)
            return;

        lastStruggleBurstTime = Time.time;

        if (struggleBubblesSystem != null)
        {
            struggleBubblesSystem.transform.position = position;
            struggleBubblesSystem.Emit(Random.Range(6, 12));
        }

        // Brief subtle distortion ripple on struggle
        if (runtimeDistortionMat != null)
        {
            StartCoroutine(StruggleDistortionPulse());
        }
    }

    /// <summary>
    /// Prepares the underwater scene for Laboon's rescue breach (clearing distant fog, boosting light rays).
    /// </summary>
    public void PrepareForLaboon()
    {
        currentState = VisualState.LaboonRescue;

        // Push fog distance significantly further out so Laboon is clearly visible in the distant background
        if (enableUnderwaterFog)
        {
            RenderSettings.fogEndDistance = Mathf.Max(fogEndDistance * 3.5f, 150f);
        }

        if (runtimeLightRaysMat != null)
        {
            runtimeLightRaysMat.SetFloat("_Intensity", lightRayIntensity * 1.35f * globalIntensity);
        }

        if (runtimeDistortionMat != null)
        {
            runtimeDistortionMat.SetFloat("_DistortionStrength", distortionStrength * 0.5f * globalIntensity);
        }
    }

    /// <summary>
    /// Smoothly transitions all underwater visual effects back to the normal island environment.
    /// </summary>
    public void ExitUnderwater()
    {
        currentState = VisualState.ExitSkyLaunch;
        StartTransitionTo(0.0f, transitionDuration);
    }

    /// <summary>
    /// Sets the master underwater intensity multiplier.
    /// </summary>
    public void SetGlobalIntensity(float intensity)
    {
        globalIntensity = Mathf.Clamp01(intensity);
        ApplyPresentationWeight(currentTransitionWeight);
    }

    #endregion

    #region Environment Transitions & Caching

    private void CacheOriginalEnvironmentSettings()
    {
        if (cachedOriginalSettings) return;

        origSkyboxMaterial = RenderSettings.skybox;
        if (origSkyboxMaterial == null && prototypeSkyboxMaterial != null)
        {
            origSkyboxMaterial = prototypeSkyboxMaterial;
        }

        origFogEnabled = RenderSettings.fog;
        origFogColor = RenderSettings.fogColor;
        origFogMode = RenderSettings.fogMode;
        origFogDensity = RenderSettings.fogDensity;
        origFogStartDistance = RenderSettings.fogStartDistance;
        origFogEndDistance = RenderSettings.fogEndDistance;

        origAmbientMode = RenderSettings.ambientMode;
        origAmbientSkyColor = RenderSettings.ambientSkyColor;
        origAmbientEquatorColor = RenderSettings.ambientEquatorColor;
        origAmbientGroundColor = RenderSettings.ambientGroundColor;
        origAmbientLight = RenderSettings.ambientLight;
        origAmbientIntensity = RenderSettings.ambientIntensity;

        cachedOriginalSettings = true;
    }

    private void RestoreOriginalEnvironmentSettings()
    {
        if (!cachedOriginalSettings) return;

        if (origSkyboxMaterial != null && RenderSettings.skybox != origSkyboxMaterial)
        {
            RenderSettings.skybox = origSkyboxMaterial;
            DynamicGI.UpdateEnvironment();
        }

        RenderSettings.fog = origFogEnabled;
        RenderSettings.fogColor = origFogColor;
        RenderSettings.fogMode = origFogMode;
        RenderSettings.fogDensity = origFogDensity;
        RenderSettings.fogStartDistance = origFogStartDistance;
        RenderSettings.fogEndDistance = origFogEndDistance;

        RenderSettings.ambientMode = origAmbientMode;
        RenderSettings.ambientSkyColor = origAmbientSkyColor;
        RenderSettings.ambientEquatorColor = origAmbientEquatorColor;
        RenderSettings.ambientGroundColor = origAmbientGroundColor;
        RenderSettings.ambientLight = origAmbientLight;
        RenderSettings.ambientIntensity = origAmbientIntensity;

        if (underwaterVolume != null)
        {
            underwaterVolume.weight = 0f;
        }

        if (distortionOverlayObject != null)
        {
            distortionOverlayObject.SetActive(false);
        }

        if (ambientParticlesSystem != null) ambientParticlesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (drowningBubblesSystem != null) drowningBubblesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (lightRaysSystem != null) lightRaysSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (struggleBubblesSystem != null) struggleBubblesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (entryBubbleBurstSystem != null) entryBubbleBurstSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void StartTransitionTo(float targetWeight, float duration)
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }
        transitionCoroutine = StartCoroutine(TransitionRoutine(targetWeight, duration));
    }

    private IEnumerator TransitionRoutine(float targetWeight, float duration)
    {
        float startWeight = currentTransitionWeight;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            currentTransitionWeight = Mathf.Lerp(startWeight, targetWeight, smoothT);
            ApplyPresentationWeight(currentTransitionWeight);

            yield return null;
        }

        currentTransitionWeight = targetWeight;
        ApplyPresentationWeight(currentTransitionWeight);

        if (targetWeight <= 0.001f)
        {
            currentState = VisualState.Normal;
            RestoreOriginalEnvironmentSettings();
        }
        else
        {
            currentState = VisualState.Underwater;
        }

        transitionCoroutine = null;
    }

    private void ApplyPresentationWeight(float weight)
    {
        float effectiveWeight = weight * globalIntensity;

        // 1. Color Grading via URP Volume or ColorAdjustments
        if (underwaterVolume != null)
        {
            underwaterVolume.weight = effectiveWeight;
        }

        if (runtimeColorAdjustments != null)
        {
            runtimeColorAdjustments.postExposure.value = Mathf.Lerp(0f, underwaterExposure, effectiveWeight);
            runtimeColorAdjustments.contrast.value = Mathf.Lerp(0f, underwaterContrast, effectiveWeight);
            runtimeColorAdjustments.saturation.value = Mathf.Lerp(0f, underwaterSaturation, effectiveWeight);
            runtimeColorAdjustments.colorFilter.value = Color.Lerp(Color.white, underwaterColor, effectiveWeight);
        }

        // 2. Underwater Fog
        if (enableUnderwaterFog && cachedOriginalSettings)
        {
            if (effectiveWeight > 0.01f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = Color.Lerp(origFogColor, underwaterFogColor, effectiveWeight);

                if (fogMode == FogMode.Linear)
                {
                    RenderSettings.fogStartDistance = Mathf.Lerp(origFogStartDistance, fogStartDistance, effectiveWeight);
                    RenderSettings.fogEndDistance = Mathf.Lerp(origFogEndDistance, fogEndDistance, effectiveWeight);
                }
                else
                {
                    RenderSettings.fogDensity = Mathf.Lerp(origFogDensity, fogDensity, effectiveWeight);
                }
            }
            else
            {
                RenderSettings.fog = origFogEnabled;
                RenderSettings.fogColor = origFogColor;
                RenderSettings.fogMode = origFogMode;
                RenderSettings.fogStartDistance = origFogStartDistance;
                RenderSettings.fogEndDistance = origFogEndDistance;
                RenderSettings.fogDensity = origFogDensity;
            }
        }

        // 3. Ambient Lighting Tint
        if (cachedOriginalSettings)
        {
            Color targetEquator = new Color(0.04f, 0.18f, 0.28f);
            Color targetSky = new Color(0.08f, 0.28f, 0.38f);
            RenderSettings.ambientSkyColor = Color.Lerp(origAmbientSkyColor, targetSky, effectiveWeight);
            RenderSettings.ambientEquatorColor = Color.Lerp(origAmbientEquatorColor, targetEquator, effectiveWeight);
            RenderSettings.ambientIntensity = Mathf.Lerp(origAmbientIntensity, 0.85f, effectiveWeight);
        }

        // 4. Caustics & Light Rays Materials
        if (runtimeCausticsMat != null)
        {
            runtimeCausticsMat.SetFloat("_Intensity", causticsIntensity * effectiveWeight);
        }

        if (runtimeLightRaysMat != null)
        {
            runtimeLightRaysMat.SetFloat("_Intensity", lightRayIntensity * effectiveWeight);
        }

        // 5. Distortion Overlay
        if (runtimeDistortionMat != null)
        {
            runtimeDistortionMat.SetFloat("_DistortionStrength", distortionStrength * effectiveWeight);
        }

        // 6. Surface Opacity
        if (runtimeSurfaceMat != null)
        {
            runtimeSurfaceMat.SetFloat("_Alpha", 0.65f * effectiveWeight);
        }

        // 7. Skybox Switching (Blue ocean skybox when underwater, prototype skybox when restored)
        if (runtimeUnderwaterSkyboxMat != null)
        {
            if (effectiveWeight > 0.05f)
            {
                if (RenderSettings.skybox != runtimeUnderwaterSkyboxMat)
                {
                    RenderSettings.skybox = runtimeUnderwaterSkyboxMat;
                    DynamicGI.UpdateEnvironment();
                }
            }
            else if (origSkyboxMaterial != null)
            {
                if (RenderSettings.skybox != origSkyboxMaterial)
                {
                    RenderSettings.skybox = origSkyboxMaterial;
                    DynamicGI.UpdateEnvironment();
                }
            }
        }
    }

    private IEnumerator StruggleDistortionPulse()
    {
        if (runtimeDistortionMat == null) yield break;

        float baseDist = distortionStrength * globalIntensity * (1.0f + currentContestIntensity * 0.75f);
        float peakDist = baseDist * 1.5f;

        float elapsed = 0f;
        float pulseDuration = 0.18f;

        while (elapsed < pulseDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / pulseDuration;
            float pulse = Mathf.Sin(t * Mathf.PI);
            runtimeDistortionMat.SetFloat("_DistortionStrength", Mathf.Lerp(baseDist, peakDist, pulse));
            yield return null;
        }

        runtimeDistortionMat.SetFloat("_DistortionStrength", baseDist);
    }

    #endregion

    #region Procedural Fallbacks & Component Setup

    private void InitializeComponentsAndProceduralFallbacks()
    {
        // 1. URP Volume & ColorAdjustments Setup
        SetupUnderwaterVolume();

        // 2. Underwater Skybox Setup
        SetupUnderwaterSkybox();

        // 3. Light Rays Setup
        SetupLightRays();

        // 4. Caustics Setup
        SetupCaustics();

        // 5. Bubbles & Particle Systems Setup
        SetupBubbleSystems();

        // 6. Distortion Overlay Setup
        SetupDistortionOverlay();

        // 7. Water Surface Setup
        SetupWaterSurface();
    }

    private void SetupUnderwaterSkybox()
    {
        if (underwaterSkyboxMaterial != null)
        {
            runtimeUnderwaterSkyboxMat = new Material(underwaterSkyboxMaterial);
        }
        else
        {
            Shader skyShader = Shader.Find("Underwater/Skybox") ?? Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                runtimeUnderwaterSkyboxMat = new Material(skyShader);
                if (runtimeUnderwaterSkyboxMat.HasProperty("_TopColor"))
                {
                    runtimeUnderwaterSkyboxMat.SetColor("_TopColor", new Color(0.08f, 0.36f, 0.48f, 1.0f));
                    runtimeUnderwaterSkyboxMat.SetColor("_HorizonColor", new Color(0.05f, 0.24f, 0.34f, 1.0f));
                    runtimeUnderwaterSkyboxMat.SetColor("_BottomColor", new Color(0.02f, 0.10f, 0.16f, 1.0f));
                    runtimeUnderwaterSkyboxMat.SetFloat("_Intensity", 0.85f);
                }
                else if (runtimeUnderwaterSkyboxMat.HasProperty("_SkyTint"))
                {
                    runtimeUnderwaterSkyboxMat.SetColor("_SkyTint", new Color(0.06f, 0.28f, 0.42f, 1.0f));
                    runtimeUnderwaterSkyboxMat.SetColor("_GroundColor", new Color(0.02f, 0.12f, 0.18f, 1.0f));
                    runtimeUnderwaterSkyboxMat.SetFloat("_AtmosphereThickness", 0.4f);
                    runtimeUnderwaterSkyboxMat.SetFloat("_SunSize", 0f);
                    runtimeUnderwaterSkyboxMat.SetFloat("_Exposure", 0.65f);
                }
            }
        }
    }

    private void SetupUnderwaterVolume()
    {
        if (underwaterVolume == null)
        {
            Transform volTr = transform.Find("UnderwaterVolume");
            if (volTr != null) underwaterVolume = volTr.GetComponent<Volume>();
        }

        if (underwaterVolume == null)
        {
            GameObject volObj = new GameObject("UnderwaterVolume");
            volObj.transform.SetParent(transform, false);
            underwaterVolume = volObj.AddComponent<Volume>();
            underwaterVolume.isGlobal = true;
            underwaterVolume.priority = 10f;
            underwaterVolume.weight = 0f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "UnderwaterRuntimeProfile";

            runtimeColorAdjustments = profile.Add<ColorAdjustments>(true);
            runtimeColorAdjustments.postExposure.overrideState = true;
            runtimeColorAdjustments.contrast.overrideState = true;
            runtimeColorAdjustments.saturation.overrideState = true;
            runtimeColorAdjustments.colorFilter.overrideState = true;

            underwaterVolume.profile = profile;
        }
        else if (underwaterVolume.profile != null)
        {
            if (!underwaterVolume.profile.TryGet(out runtimeColorAdjustments))
            {
                runtimeColorAdjustments = underwaterVolume.profile.Add<ColorAdjustments>(true);
            }
            runtimeColorAdjustments.postExposure.overrideState = true;
            runtimeColorAdjustments.contrast.overrideState = true;
            runtimeColorAdjustments.saturation.overrideState = true;
            runtimeColorAdjustments.colorFilter.overrideState = true;
        }
    }

    private void SetupLightRays()
    {
        if (lightRaysSystem == null)
        {
            Transform raysTr = transform.Find("LightRays");
            if (raysTr != null) lightRaysSystem = raysTr.GetComponent<ParticleSystem>();
        }

        Shader raysShader = Shader.Find("Underwater/LightRays") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        if (raysShader != null)
        {
            runtimeLightRaysMat = new Material(raysShader);
            runtimeLightRaysMat.SetColor("_Color", lightRayColor);
            runtimeLightRaysMat.SetFloat("_Intensity", lightRayIntensity);
            runtimeLightRaysMat.SetFloat("_ShimmerSpeed", lightRaySpeed);
        }

        if (lightRaysSystem == null)
        {
            GameObject raysObj = new GameObject("LightRays");
            raysObj.transform.SetParent(transform, false);
            raysObj.transform.localPosition = new Vector3(0f, 15f, 0f);
            raysObj.transform.localRotation = Quaternion.Euler(75f, -25f, 0f);

            lightRaysSystem = raysObj.AddComponent<ParticleSystem>();
            lightRaysSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = lightRaysSystem.main;
            main.duration = 5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(3.5f, 7.0f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(18f, 28f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
            main.startColor = new ParticleSystem.MinMaxGradient(lightRayColor);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 16;
            main.playOnAwake = false;

            var emission = lightRaysSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.5f;

            var shape = lightRaysSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 8f, 1f);

            var psRenderer = raysObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.alignment = ParticleSystemRenderSpace.World;
            if (runtimeLightRaysMat != null) psRenderer.material = runtimeLightRaysMat;
        }
        else if (runtimeLightRaysMat != null)
        {
            var psRenderer = lightRaysSystem.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null) psRenderer.material = runtimeLightRaysMat;
        }
    }

    private void SetupCaustics()
    {
        if (causticsRenderer == null)
        {
            Transform causticsTr = transform.Find("Caustics");
            if (causticsTr != null) causticsRenderer = causticsTr.GetComponent<MeshRenderer>();
        }

        Shader causticsShader = Shader.Find("Underwater/Caustics") ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (causticsMaterial != null)
        {
            runtimeCausticsMat = new Material(causticsMaterial);
        }
        else if (causticsShader != null)
        {
            runtimeCausticsMat = new Material(causticsShader);
            runtimeCausticsMat.SetFloat("_Intensity", causticsIntensity);
            runtimeCausticsMat.SetFloat("_Speed", causticsScrollSpeed);
            runtimeCausticsMat.SetFloat("_Scale", causticsScale);
        }

        if (causticsRenderer == null)
        {
            GameObject causticsObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            causticsObj.name = "Caustics";
            causticsObj.transform.SetParent(transform, false);
            causticsObj.transform.localPosition = new Vector3(0f, -2.5f, 0f);
            causticsObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            causticsObj.transform.localScale = new Vector3(30f, 30f, 1f);

            Collider col = causticsObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            causticsRenderer = causticsObj.GetComponent<MeshRenderer>();
            if (runtimeCausticsMat != null) causticsRenderer.material = runtimeCausticsMat;
        }
        else if (runtimeCausticsMat != null)
        {
            causticsRenderer.material = runtimeCausticsMat;
        }
    }

    private void SetupBubbleSystems()
    {
        Material bubbleMat = CreateProceduralBubbleMaterial();

        // 1. Entry Bubble Burst
        if (entryBubbleBurstSystem == null)
        {
            Transform entryTr = transform.Find("EntryBubbleBurst");
            if (entryTr != null) entryBubbleBurstSystem = entryTr.GetComponent<ParticleSystem>();
        }

        if (entryBubbleBurstSystem == null)
        {
            GameObject entryObj = new GameObject("EntryBubbleBurst");
            entryObj.transform.SetParent(transform, false);

            entryBubbleBurstSystem = entryObj.AddComponent<ParticleSystem>();
            entryBubbleBurstSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = entryBubbleBurstSystem.main;
            main.duration = 1.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            main.startColor = new Color(0.85f, 0.95f, 1.0f, 0.75f);
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            main.playOnAwake = false;

            var emission = entryBubbleBurstSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0f, 40, 70),
                new ParticleSystem.Burst(0.15f, 20, 35)
            });

            var shape = entryBubbleBurstSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;

            var psRenderer = entryObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.material = bubbleMat;
        }

        // 2. Drowning Bubbles (Continuous)
        if (drowningBubblesSystem == null)
        {
            Transform drownTr = transform.Find("DrowningBubbles");
            if (drownTr != null) drowningBubblesSystem = drownTr.GetComponent<ParticleSystem>();
        }

        if (drowningBubblesSystem == null)
        {
            GameObject drownObj = new GameObject("DrowningBubbles");
            drownObj.transform.SetParent(transform, false);

            drowningBubblesSystem = drownObj.AddComponent<ParticleSystem>();
            drowningBubblesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = drowningBubblesSystem.main;
            main.duration = 3.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.22f);
            main.startColor = new Color(0.88f, 0.96f, 1.0f, 0.65f);
            main.gravityModifier = -0.28f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.playOnAwake = false;

            var emission = drowningBubblesSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 14f * drowningRateMultiplier;

            var shape = drowningBubblesSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var vel = drowningBubblesSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            var psRenderer = drownObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.material = bubbleMat;
        }

        // 3. Struggle Bubbles (On Tap Burst)
        if (struggleBubblesSystem == null)
        {
            Transform struggleTr = transform.Find("StruggleBubbles");
            if (struggleTr != null) struggleBubblesSystem = struggleTr.GetComponent<ParticleSystem>();
        }

        if (struggleBubblesSystem == null)
        {
            GameObject struggleObj = new GameObject("StruggleBubbles");
            struggleObj.transform.SetParent(transform, false);

            struggleBubblesSystem = struggleObj.AddComponent<ParticleSystem>();
            struggleBubblesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = struggleBubblesSystem.main;
            main.duration = 0.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startColor = new Color(0.92f, 0.98f, 1.0f, 0.7f);
            main.gravityModifier = -0.32f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.playOnAwake = false;

            var emission = struggleBubblesSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = struggleBubblesSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;

            var psRenderer = struggleObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.material = bubbleMat;
        }

        // 4. Ambient Marine Snow / Micro Particles
        if (ambientParticlesSystem == null)
        {
            Transform ambientTr = transform.Find("AmbientParticles");
            if (ambientTr != null) ambientParticlesSystem = ambientTr.GetComponent<ParticleSystem>();
        }

        if (ambientParticlesSystem == null)
        {
            GameObject ambientObj = new GameObject("AmbientParticles");
            ambientObj.transform.SetParent(transform, false);

            ambientParticlesSystem = ambientObj.AddComponent<ParticleSystem>();
            ambientParticlesSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ambientParticlesSystem.main;
            main.duration = 6.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 8.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startColor = new Color(0.75f, 0.9f, 1.0f, 0.35f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 100;
            main.playOnAwake = false;

            var emission = ambientParticlesSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 12f;

            var shape = ambientParticlesSystem.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 12f, 18f);

            var vel = ambientParticlesSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var psRenderer = ambientObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.material = bubbleMat;
        }
    }

    private Material CreateProceduralBubbleMaterial()
    {
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? 
                               Shader.Find("Particles/Standard Unlit") ?? 
                               Shader.Find("Sprites/Default");

        Material mat = new Material(particleShader);
        mat.name = "UnderwaterBubble_Procedural";
        mat.SetColor("_Color", new Color(0.85f, 0.95f, 1.0f, 0.75f));
        mat.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1.0f, 0.75f));

        // Generate soft circle texture
        Texture2D circleTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[64 * 64];
        Vector2 center = new Vector2(31.5f, 31.5f);

        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / 31.5f;
                // Soft glowing sphere with bright rim
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = Mathf.SmoothStep(0f, 1f, alpha);

                float rim = Mathf.Pow(Mathf.Clamp01(dist), 2.5f) * alpha;
                float core = Mathf.Pow(alpha, 3.0f) * 0.4f;
                float finalA = Mathf.Clamp01(rim * 0.8f + core);

                pixels[y * 64 + x] = new Color(0.9f, 0.97f, 1.0f, finalA);
            }
        }

        circleTex.SetPixels(pixels);
        circleTex.Apply();

        mat.mainTexture = circleTex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", circleTex);

        return mat;
    }

    private void SetupDistortionOverlay()
    {
        if (distortionOverlayObject == null)
        {
            Transform distTr = transform.Find("DistortionOverlay");
            if (distTr != null) distortionOverlayObject = distTr.gameObject;
        }

        Shader distShader = Shader.Find("Underwater/Distortion") ?? Shader.Find("UI/Default");
        if (distortionMaterial != null)
        {
            runtimeDistortionMat = new Material(distortionMaterial);
        }
        else if (distShader != null)
        {
            runtimeDistortionMat = new Material(distShader);
            runtimeDistortionMat.SetFloat("_DistortionStrength", distortionStrength);
            runtimeDistortionMat.SetFloat("_DistortionSpeed", distortionSpeed);
            runtimeDistortionMat.SetFloat("_DistortionScale", distortionScale);
        }

        if (distortionOverlayObject == null)
        {
            // Create a small quad child on WaterRescueCamera or in scene for screen refraction
            GameObject distQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            distQuad.name = "DistortionOverlay";
            distQuad.transform.SetParent(transform, false);
            distQuad.transform.localPosition = new Vector3(0f, 0f, 2.5f);
            distQuad.transform.localScale = new Vector3(12f, 8f, 1f);

            Collider col = distQuad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            MeshRenderer mr = distQuad.GetComponent<MeshRenderer>();
            if (runtimeDistortionMat != null) mr.material = runtimeDistortionMat;

            distortionOverlayObject = distQuad;
            distQuad.SetActive(false);
        }
        else if (runtimeDistortionMat != null)
        {
            MeshRenderer mr = distortionOverlayObject.GetComponent<MeshRenderer>();
            if (mr != null) mr.material = runtimeDistortionMat;
        }
    }

    private void SetupWaterSurface()
    {
        if (waterSurfaceRenderer == null)
        {
            // Find existing "Plane (1)" or water plane in scene
            GameObject plane1 = GameObject.Find("Plane (1)");
            if (plane1 != null)
            {
                waterSurfaceRenderer = plane1.GetComponent<MeshRenderer>();
            }
        }

        Shader surfShader = Shader.Find("Underwater/Surface") ?? Shader.Find("Universal Render Pipeline/Lit");
        if (waterSurfaceMaterial != null)
        {
            runtimeSurfaceMat = new Material(waterSurfaceMaterial);
        }
        else if (surfShader != null)
        {
            runtimeSurfaceMat = new Material(surfShader);
            runtimeSurfaceMat.SetColor("_SurfaceColor", new Color(0.12f, 0.42f, 0.58f, 0.65f));
            runtimeSurfaceMat.SetColor("_SkyReflection", new Color(0.75f, 0.95f, 1.0f, 0.85f));
            runtimeSurfaceMat.SetFloat("_WaveSpeed", 0.55f);
            runtimeSurfaceMat.SetFloat("_WaveScale", 2.2f);
            runtimeSurfaceMat.SetFloat("_Alpha", 0.65f);
        }

        if (waterSurfaceRenderer != null && runtimeSurfaceMat != null)
        {
            waterSurfaceRenderer.material = runtimeSurfaceMat;
        }
    }

    private Transform FindRunnerTransform()
    {
        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.CurrentFallData.runnerNetworkObjectId != 0)
        {
            if (Unity.Netcode.NetworkManager.Singleton != null &&
                Unity.Netcode.NetworkManager.Singleton.SpawnManager != null &&
                Unity.Netcode.NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(WaterRescueManager.Instance.CurrentFallData.runnerNetworkObjectId, out var netObj))
            {
                return netObj.transform;
            }
        }

        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsRunner()) return r.transform;
        }

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null) return player.transform;

        return null;
    }

    #endregion

    #region LateUpdate & Camera Tracking

    private void LateUpdate()
    {
        if (currentTransitionWeight > 0.001f)
        {
            Camera activeRescueCam = WaterRescueManager.Instance != null ? WaterRescueManager.Instance.WaterRescueCamera : null;
            if (activeRescueCam == null) activeRescueCam = Camera.main;

            if (activeRescueCam != null)
            {
                // Align ambient particles & distortion quad with the active rescue camera
                if (ambientParticlesSystem != null)
                {
                    ambientParticlesSystem.transform.position = activeRescueCam.transform.position + activeRescueCam.transform.forward * 4f;
                }

                if (distortionOverlayObject != null)
                {
                    distortionOverlayObject.transform.position = activeRescueCam.transform.position + activeRescueCam.transform.forward * 0.45f;
                    distortionOverlayObject.transform.rotation = activeRescueCam.transform.rotation;
                }
            }

            // Keep drowning bubbles positioned on Luffy
            Transform runner = FindRunnerTransform();
            if (runner != null)
            {
                if (drowningBubblesSystem != null)
                {
                    drowningBubblesSystem.transform.position = runner.position + Vector3.up * 1.0f;
                }
                if (causticsRenderer != null)
                {
                    causticsRenderer.transform.position = new Vector3(runner.position.x, runner.position.y - 1.2f, runner.position.z);
                }
            }
        }
    }

    #endregion
}
