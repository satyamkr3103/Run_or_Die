using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Water Sprinkle")]
public class WaterSprinkle : NetworkBehaviour
{
    [Header("Sprinkle Points")]
    [Tooltip("4–5 Transform positions where water can burst. Each should have a child ParticleSystem and a trigger collider.")]
    [SerializeField] private Transform[] sprinklePoints;

    [Header("Timing")]
    [SerializeField] private float minDelay = 2f;
    [SerializeField] private float maxDelay = 5f;
    [SerializeField] private float burstDuration = 0.8f;

    [Header("Random Points")]
    [SerializeField] private int minActivePoints = 1;
    [SerializeField] private int maxActivePoints = 3;

    [Header("Player Launch")]
    [SerializeField] private float launchForce = 8f;
    [SerializeField] private float horizontalForce = 0.5f;

    [Header("Hit Detection")]
    [Tooltip("Radius around each sprinkle point to detect runners.")]
    [SerializeField] private float hitCheckRadius = 2f;
    [SerializeField] private float hitCooldown = 1.5f;

    [Header("Safety")]
    [Tooltip("Maximum time the Runner stays movement-locked before a forced unlock.")]
    [SerializeField] private float maxAirborneLockTime = 3f;

    [Header("Audio")]
    [Tooltip("Seconds of rumble/charge sound before the water burst.")]
    [SerializeField] private float preChargeDuration = 0.6f;

    private bool[] activePoints;

    private Dictionary<ulong, float> hitCooldowns = new Dictionary<ulong, float>();

    private ParticleSystem[] particles;
    private Collider[] triggers;
    private AudioSource[] audioSources;
    private AudioClip preChargeClip;
    private AudioClip burstClip;

    private Coroutine burstLoopCoroutine;

    private readonly Collider[] overlapBuffer = new Collider[20];

    private void Awake()
    {
        CachePointComponents();
        GenerateProceduralAudioClips();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        StopAllEffects();

        if (IsServer)
        {
            burstLoopCoroutine = StartCoroutine(BurstLoop());
        }
    }

    public override void OnNetworkDespawn()
    {
        StopBurstLoop();
        StopAllEffects();
        base.OnNetworkDespawn();
    }

    private void CachePointComponents()
    {
        if (sprinklePoints == null)
            return;

        int count = sprinklePoints.Length;
        activePoints = new bool[count];
        particles = new ParticleSystem[count];
        triggers = new Collider[count];
        audioSources = new AudioSource[count];

        for (int i = 0; i < count; i++)
        {
            if (sprinklePoints[i] == null)
                continue;

            particles[i] = sprinklePoints[i].GetComponentInChildren<ParticleSystem>();
            if (particles[i] == null)
            {
                particles[i] = CreateProceduralWaterParticleSystem(sprinklePoints[i]);
            }

            Collider col = sprinklePoints[i].GetComponent<Collider>();
            if (col == null)
                col = sprinklePoints[i].GetComponentInChildren<Collider>();
            triggers[i] = col;

            AudioSource src = sprinklePoints[i].GetComponent<AudioSource>();
            if (src == null)
                src = sprinklePoints[i].GetComponentInChildren<AudioSource>();
            if (src == null)
                src = sprinklePoints[i].gameObject.AddComponent<AudioSource>();

            src.spatialBlend = 1f;
            src.minDistance = 2f;
            src.maxDistance = 40f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0f;
            src.playOnAwake = false;
            src.loop = false;

            audioSources[i] = src;
        }
    }

    private void GenerateProceduralAudioClips()
    {
        preChargeClip = CreatePreChargeClip();
        burstClip = CreateBurstClip();
    }

    private AudioClip CreatePreChargeClip()
    {
        int sampleRate = 44100;
        float duration = Mathf.Max(preChargeDuration, 0.4f);
        int sampleCount = Mathf.FloorToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;

            float freq = Mathf.Lerp(35f, 80f, progress);
            float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f;
            float subWave = Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t) * 0.3f;
            float noise = (Random.value * 2f - 1f) * (0.15f + 0.25f * progress);

            float envelope = Mathf.Clamp01(t / 0.1f) * Mathf.Lerp(0.4f, 1f, progress);
            samples[i] = Mathf.Clamp((wave + subWave + noise) * envelope * 0.6f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("WaterPreCharge", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateBurstClip()
    {
        int sampleRate = 44100;
        float duration = Mathf.Max(burstDuration, 0.5f);
        int sampleCount = Mathf.FloorToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;

            float noise = (Random.value * 2f - 1f);
            float lowRumble = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.2f;

            float attack = Mathf.Clamp01(t / 0.03f);
            float decay = 1f - Mathf.Pow(progress, 0.6f);

            samples[i] = Mathf.Clamp((noise * 0.7f + lowRumble) * attack * decay * 0.8f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("WaterBurst", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private ParticleSystem CreateProceduralWaterParticleSystem(Transform parent)
    {
        GameObject psObj = new GameObject("WaterBurstVFX");
        psObj.transform.SetParent(parent, false);
        psObj.transform.localPosition = Vector3.zero;
        psObj.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = burstDuration;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.7f, 0.85f, 1f, 0.85f),
            new Color(0.4f, 0.7f, 1f, 0.65f)
        );
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.playOnAwake = false;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0f, 60, 100, 1, 0.05f)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 15f;
        shape.radius = 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-1f, 1f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-1f, 1f);

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 1f);
        sizeCurve.AddKey(0.3f, 0.8f);
        sizeCurve.AddKey(1f, 0.1f);
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(0.6f, 0.85f, 1f), 0f),
                new GradientColorKey(new Color(0.5f, 0.75f, 1f), 0.5f),
                new GradientColorKey(new Color(0.4f, 0.65f, 0.95f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0.7f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLife.color = new ParticleSystem.MinMaxGradient(gradient);

        var renderer = psObj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        renderer.material = CreateWaterParticleMaterial(new Color(0.5f, 0.8f, 1f, 0.7f));
        renderer.material.EnableKeyword("SOFTPARTICLES_ON");

        GameObject mistObj = new GameObject("MistTrail");
        mistObj.transform.SetParent(psObj.transform, false);
        mistObj.transform.localPosition = Vector3.zero;

        ParticleSystem mistPS = mistObj.AddComponent<ParticleSystem>();
        mistPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var mistMain = mistPS.main;
        mistMain.duration = burstDuration;
        mistMain.loop = false;
        mistMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        mistMain.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
        mistMain.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        mistMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.8f, 0.9f, 1f, 0.2f),
            new Color(0.6f, 0.8f, 1f, 0.1f)
        );
        mistMain.gravityModifier = -0.05f;
        mistMain.simulationSpace = ParticleSystemSimulationSpace.World;
        mistMain.maxParticles = 50;
        mistMain.playOnAwake = false;

        var mistEmission = mistPS.emission;
        mistEmission.enabled = true;
        mistEmission.rateOverTime = 0f;
        mistEmission.SetBursts(new ParticleSystem.Burst[]
        {
            new ParticleSystem.Burst(0.05f, 15, 30)
        });

        var mistShape = mistPS.shape;
        mistShape.enabled = true;
        mistShape.shapeType = ParticleSystemShapeType.Sphere;
        mistShape.radius = 0.5f;

        var mistSizeOverLife = mistPS.sizeOverLifetime;
        mistSizeOverLife.enabled = true;
        AnimationCurve mistSizeCurve = new AnimationCurve();
        mistSizeCurve.AddKey(0f, 0.5f);
        mistSizeCurve.AddKey(0.5f, 1f);
        mistSizeCurve.AddKey(1f, 0.3f);
        mistSizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, mistSizeCurve);

        var mistColorOverLife = mistPS.colorOverLifetime;
        mistColorOverLife.enabled = true;
        Gradient mistGradient = new Gradient();
        mistGradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(0.8f, 0.9f, 1f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.15f, 0f),
                new GradientAlphaKey(0.2f, 0.3f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        mistColorOverLife.color = new ParticleSystem.MinMaxGradient(mistGradient);

        var mistRenderer = mistObj.GetComponent<ParticleSystemRenderer>();
        mistRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        mistRenderer.material = CreateWaterParticleMaterial(new Color(0.8f, 0.95f, 1f, 0.2f));

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        return ps;
    }

    private static Material CreateWaterParticleMaterial(Color tint)
    {
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                               Shader.Find("Particles/Standard Unlit") ??
                               Shader.Find("Sprites/Default");

        Material mat = new Material(particleShader);
        mat.SetColor("_Color", tint);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);

        Texture2D circleTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[32 * 32];
        Vector2 center = new Vector2(15.5f, 15.5f);

        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), center) / 15.5f;
                float alpha = Mathf.SmoothStep(1f, 0f, dist);
                pixels[y * 32 + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        circleTex.SetPixels(pixels);
        circleTex.Apply();

        mat.mainTexture = circleTex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", circleTex);

        return mat;
    }

    private IEnumerator BurstLoop()
    {
        yield return new WaitForSeconds(Random.Range(minDelay, maxDelay));

        while (true)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            {
                yield return null;
                continue;
            }

            int count = Random.Range(minActivePoints, Mathf.Min(maxActivePoints, sprinklePoints.Length) + 1);

            int[] selected = PickRandomIndices(count);

            PreChargeRpc(selected);
            yield return new WaitForSeconds(preChargeDuration);

            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            {
                StopAllEffectsRpc();
                continue;
            }

            for (int i = 0; i < selected.Length; i++)
            {
                activePoints[selected[i]] = true;
            }

            ActivateBurstRpc(selected);

            yield return new WaitForSeconds(burstDuration);

            for (int i = 0; i < selected.Length; i++)
            {
                activePoints[selected[i]] = false;
            }

            DeactivateBurstRpc(selected);

            yield return new WaitForSeconds(Random.Range(minDelay, maxDelay));
        }
    }

    private int[] PickRandomIndices(int count)
    {
        List<int> pool = new List<int>();
        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            if (sprinklePoints[i] != null)
                pool.Add(i);
        }

        count = Mathf.Min(count, pool.Count);
        int[] result = new int[count];

        for (int i = 0; i < count; i++)
        {
            int pick = Random.Range(0, pool.Count);
            result[i] = pool[pick];
            pool.RemoveAt(pick);
        }

        return result;
    }

    [Rpc(SendTo.Everyone)]
    private void PreChargeRpc(int[] pointIndices)
    {
        for (int i = 0; i < pointIndices.Length; i++)
        {
            int idx = pointIndices[i];
            if (idx < 0 || idx >= audioSources.Length)
                continue;

            if (audioSources[idx] != null && preChargeClip != null)
            {
                audioSources[idx].clip = preChargeClip;
                audioSources[idx].Play();
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ActivateBurstRpc(int[] pointIndices)
    {
        for (int i = 0; i < pointIndices.Length; i++)
        {
            int idx = pointIndices[i];
            if (idx < 0 || idx >= sprinklePoints.Length)
                continue;

            if (particles[idx] != null)
            {
                particles[idx].Play();
            }

            if (audioSources[idx] != null && burstClip != null)
            {
                audioSources[idx].clip = burstClip;
                audioSources[idx].Play();
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void DeactivateBurstRpc(int[] pointIndices)
    {
        for (int i = 0; i < pointIndices.Length; i++)
        {
            int idx = pointIndices[i];
            if (idx < 0 || idx >= sprinklePoints.Length)
                continue;

            if (particles[idx] != null)
            {
                particles[idx].Stop();
            }

            if (audioSources[idx] != null)
            {
                audioSources[idx].Stop();
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void StopAllEffectsRpc()
    {
        StopAllEffects();
    }

    [Rpc(SendTo.Everyone)]
    private void ApplyWaterHitRpc(ulong targetNetworkId, float upForce, float hMultiplier)
    {
        if (!NetworkManager.Singleton.SpawnManager
            .SpawnedObjects.TryGetValue(targetNetworkId, out NetworkObject netObj))
        {
            return;
        }

        Rigidbody targetRb = netObj.GetComponent<Rigidbody>();
        RunnerMovement movement = netObj.GetComponent<RunnerMovement>();

        if (targetRb != null && !targetRb.isKinematic)
        {
            Vector3 vel = targetRb.linearVelocity;
            targetRb.linearVelocity = new Vector3(
                vel.x * hMultiplier,
                0f,
                vel.z * hMultiplier
            );

            targetRb.AddForce(Vector3.up * upForce, ForceMode.Impulse);
        }

        if (movement != null)
        {
            movement.SetWaterHitLock(true);
        }

        if (netObj.IsOwner && movement != null)
        {
            StartCoroutine(WaitForLanding(movement));
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned)
            return;

        if (activePoints == null || sprinklePoints == null)
            return;

        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            if (!activePoints[i] || sprinklePoints[i] == null)
                continue;

            Vector3 center = sprinklePoints[i].position;
            int hitCount = Physics.OverlapSphereNonAlloc(
                center, hitCheckRadius, overlapBuffer,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int h = 0; h < hitCount; h++)
            {
                Collider col = overlapBuffer[h];
                if (col == null)
                    continue;

                NetworkPlayerRole role = col.GetComponentInParent<NetworkPlayerRole>();
                if (role == null || !role.IsRunner())
                    continue;

                NetworkObject netObj = col.GetComponentInParent<NetworkObject>();
                if (netObj == null)
                    continue;

                ulong id = netObj.NetworkObjectId;
                if (hitCooldowns.TryGetValue(id, out float lastHit))
                {
                    if (Time.time - lastHit < hitCooldown)
                        continue;
                }

                hitCooldowns[id] = Time.time;

                ApplyWaterHitRpc(id, launchForce, horizontalForce);
            }
        }
    }

    private IEnumerator WaitForLanding(RunnerMovement movement)
    {
        yield return new WaitForSeconds(0.3f);

        float elapsed = 0.3f;

        while (elapsed < maxAirborneLockTime)
        {
            if (movement == null)
                yield break;

            if (movement.IsGrounded())
            {
                movement.SetWaterHitLock(false);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (movement != null)
        {
            movement.SetWaterHitLock(false);
        }
    }

    public void ResetHazard()
    {
        StopBurstLoop();
        StopAllEffects();

        if (activePoints != null)
        {
            for (int i = 0; i < activePoints.Length; i++)
                activePoints[i] = false;
        }

        hitCooldowns.Clear();

        RunnerMovement[] runners = FindObjectsByType<RunnerMovement>(FindObjectsSortMode.None);
        foreach (RunnerMovement rm in runners)
        {
            rm.SetWaterHitLock(false);
        }

        if (IsServer && IsSpawned)
        {
            burstLoopCoroutine = StartCoroutine(BurstLoop());
        }
    }

    private void StopBurstLoop()
    {
        if (burstLoopCoroutine != null)
        {
            StopCoroutine(burstLoopCoroutine);
            burstLoopCoroutine = null;
        }
    }

    private void StopAllEffects()
    {
        if (particles == null)
            return;

        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i] != null)
                particles[i].Stop();
        }

        if (audioSources == null)
            return;

        for (int i = 0; i < audioSources.Length; i++)
        {
            if (audioSources[i] != null)
                audioSources[i].Stop();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (sprinklePoints == null)
            return;

        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            if (sprinklePoints[i] == null)
                continue;

            Vector3 pos = sprinklePoints[i].position;

            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.9f);
            Gizmos.DrawSphere(pos, 0.25f);

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawLine(pos, pos + Vector3.up * 4f);

            Gizmos.color = new Color(0.2f, 0.5f, 1f, 0.15f);
            Gizmos.DrawCube(pos + Vector3.up * 2f, new Vector3(1.5f, 4f, 1.5f));

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(pos, 0.4f);
        }
    }
}
