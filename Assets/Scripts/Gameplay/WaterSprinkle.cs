using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Water Sprinkle")]
public class WaterSprinkle : NetworkBehaviour
{
    [Header("Sprinkle Points")]
    [Tooltip("Transform positions where water fountains and trigger colliders are placed.")]
    [SerializeField] private Transform[] sprinklePoints;

    [Header("Water Visuals (Assign Your Particle System)")]
    [Tooltip("Custom ParticleSystem prefab/template to instantiate at each sprinkle point (if the point does not already have a ParticleSystem child).")]
    [SerializeField] private ParticleSystem waterParticlePrefab;

    [Tooltip("Local position offset for the particle system transform relative to each sprinkle point.")]
    [SerializeField] private Vector3 particleLocalPosition = new Vector3(0f, 0f, 0f);

    [Tooltip("Local rotation (Euler angles) for the particle system transform relative to each sprinkle point (e.g. -90 on X for upward spray).")]
    [SerializeField] private Vector3 particleLocalRotation = new Vector3(-90f, 0f, 0f);

    [Header("Fountain Cycle Timing")]
    [Tooltip("How many seconds all/most fountains remain continuously active before a safe gap opens.")]
    [SerializeField] private float activeIntervalMin = 2.5f;
    [SerializeField] private float activeIntervalMax = 4.0f;

    [Tooltip("How many seconds the closed fountain point(s) stay turned OFF so the Runner can safely cross.")]
    [SerializeField] private float safeGapDurationMin = 1.8f;
    [SerializeField] private float safeGapDurationMax = 2.5f;

    [Header("Safe Gap Configuration")]
    [Tooltip("Minimum number of fountain points to close simultaneously.")]
    [SerializeField] private int minClosedPoints = 1;

    [Tooltip("Maximum number of fountain points to close simultaneously.")]
    [SerializeField] private int maxClosedPoints = 2;

    [Header("Player Launch (Upward Flight)")]
    [Tooltip("Upward impulse force applied to the Runner when touching an active water fountain trigger.")]
    [SerializeField] private float launchForce = 35f;

    [Tooltip("Horizontal velocity multiplier on hit (0 = cancel horizontal inertia, 1 = preserve full inertia).")]
    [SerializeField] private float horizontalMultiplier = 0.5f;

    [Tooltip("Cooldown in seconds before the same player can be launched again.")]
    [SerializeField] private float hitCooldown = 1.2f;

    [Tooltip("Maximum seconds the Runner's movement stays locked in mid-air before automatically unlocking.")]
    [SerializeField] private float maxAirborneLockTime = 4.0f;

    [Header("Audio (Optional)")]
    [Tooltip("Continuous looping sound played while a fountain point is actively spraying.")]
    [SerializeField] private AudioClip waterSprayLoopClip;

    [Tooltip("Burst sound played when a fountain reactivates.")]
    [SerializeField] private AudioClip fountainBurstClip;

    [Tooltip("Impact sound played when a player gets hit by water.")]
    [SerializeField] private AudioClip waterHitClip;

    private bool[] isPointActive;
    private ParticleSystem[] pointParticles;
    private AudioSource[] pointAudioSources;

    private readonly Dictionary<ulong, float> hitCooldowns = new Dictionary<ulong, float>();
    private Coroutine cycleCoroutine;

    private void Awake()
    {
        InitializePoints();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        ActivateAllFountains();

        if (IsServer)
        {
            cycleCoroutine = StartCoroutine(FountainCycleLoop());
        }
    }

    public override void OnNetworkDespawn()
    {
        StopCycleLoop();
        StopAllEffects();
        base.OnNetworkDespawn();
    }

    private void InitializePoints()
    {
        if (sprinklePoints == null)
            return;

        int count = sprinklePoints.Length;
        isPointActive = new bool[count];
        pointParticles = new ParticleSystem[count];
        pointAudioSources = new AudioSource[count];

        for (int i = 0; i < count; i++)
        {
            if (sprinklePoints[i] == null)
                continue;

            ParticleSystem ps = sprinklePoints[i].GetComponentInChildren<ParticleSystem>();
            if (ps == null && waterParticlePrefab != null)
            {
                ps = Instantiate(waterParticlePrefab, sprinklePoints[i]);
                ps.transform.localPosition = particleLocalPosition;
                ps.transform.localRotation = Quaternion.Euler(particleLocalRotation);
            }
            else if (ps != null)
            {
                ps.transform.localPosition = particleLocalPosition;
                ps.transform.localRotation = Quaternion.Euler(particleLocalRotation);
            }
            pointParticles[i] = ps;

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
            src.loop = true;

            pointAudioSources[i] = src;
            isPointActive[i] = true;

            SetupPointTriggers(sprinklePoints[i], i);
        }
    }

    private void SetupPointTriggers(Transform pointTransform, int pointIndex)
    {
        if (pointTransform == null)
            return;

        Collider[] colliders = pointTransform.GetComponentsInChildren<Collider>(true);
        if (colliders != null && colliders.Length > 0)
        {
            foreach (Collider col in colliders)
            {
                col.isTrigger = true;
                WaterSprinklePointTrigger relay = col.GetComponent<WaterSprinklePointTrigger>();
                if (relay == null)
                {
                    relay = col.gameObject.AddComponent<WaterSprinklePointTrigger>();
                }
                relay.Initialize(this, pointIndex);
            }
        }
        else
        {

            BoxCollider box = pointTransform.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 2.5f, 0f);
            box.size = new Vector3(1.5f, 5.0f, 1.5f);

            WaterSprinklePointTrigger relay = pointTransform.gameObject.AddComponent<WaterSprinklePointTrigger>();
            relay.Initialize(this, pointIndex);
        }
    }

    private void ActivateAllFountains()
    {
        if (sprinklePoints == null)
            return;

        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            isPointActive[i] = true;
            PlayPointEffect(i);
        }
    }

    private void StopAllEffects()
    {
        if (sprinklePoints == null)
            return;

        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            isPointActive[i] = false;
            StopPointEffect(i);
        }
    }

    private void PlayPointEffect(int index)
    {
        if (index < 0 || index >= sprinklePoints.Length)
            return;

        if (pointParticles[index] != null)
        {
            if (!pointParticles[index].isPlaying)
            {
                pointParticles[index].Play(true);
            }
        }

        if (pointAudioSources[index] != null)
        {
            if (waterSprayLoopClip != null)
            {
                pointAudioSources[index].clip = waterSprayLoopClip;
                pointAudioSources[index].loop = true;
                if (!pointAudioSources[index].isPlaying)
                    pointAudioSources[index].Play();
            }
        }
    }

    private void StopPointEffect(int index)
    {
        if (index < 0 || index >= sprinklePoints.Length)
            return;

        if (pointParticles[index] != null)
        {
            pointParticles[index].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (pointAudioSources[index] != null)
        {
            pointAudioSources[index].Stop();
        }
    }

    private IEnumerator FountainCycleLoop()
    {
        while (true)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            {
                yield return null;
                continue;
            }

            float activeTime = Random.Range(activeIntervalMin, activeIntervalMax);
            yield return new WaitForSeconds(activeTime);

            if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
                continue;

            int numToClose = Random.Range(minClosedPoints, Mathf.Min(maxClosedPoints, sprinklePoints.Length) + 1);
            int[] closedIndices = PickRandomIndices(numToClose);

            ClosePointsRpc(closedIndices);

            float safeTime = Random.Range(safeGapDurationMin, safeGapDurationMax);
            yield return new WaitForSeconds(safeTime);

            ReopenPointsRpc(closedIndices);
        }
    }

    private int[] PickRandomIndices(int count)
    {
        List<int> available = new List<int>();
        for (int i = 0; i < sprinklePoints.Length; i++)
        {
            if (sprinklePoints[i] != null)
                available.Add(i);
        }

        count = Mathf.Clamp(count, 1, available.Count);
        int[] result = new int[count];

        for (int i = 0; i < count; i++)
        {
            int pick = Random.Range(0, available.Count);
            result[i] = available[pick];
            available.RemoveAt(pick);
        }

        return result;
    }

    [Rpc(SendTo.Everyone)]
    private void ClosePointsRpc(int[] closedIndices)
    {
        for (int i = 0; i < closedIndices.Length; i++)
        {
            int idx = closedIndices[i];
            if (idx >= 0 && idx < isPointActive.Length)
            {
                isPointActive[idx] = false;
                StopPointEffect(idx);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ReopenPointsRpc(int[] reopenedIndices)
    {
        for (int i = 0; i < reopenedIndices.Length; i++)
        {
            int idx = reopenedIndices[i];
            if (idx >= 0 && idx < isPointActive.Length)
            {
                isPointActive[idx] = true;
                PlayPointEffect(idx);

                if (fountainBurstClip != null && pointAudioSources[idx] != null)
                {
                    pointAudioSources[idx].PlayOneShot(fountainBurstClip);
                }
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ReopenAllFountainsRpc()
    {
        ActivateAllFountains();
    }

    public void HandlePointTrigger(int pointIndex, Collider other)
    {
        if (!IsServer || !IsSpawned)
            return;

        if (isPointActive == null || pointIndex < 0 || pointIndex >= isPointActive.Length)
            return;

        if (!isPointActive[pointIndex])
            return;

        if (other == null)
            return;

        NetworkPlayerRole role = other.GetComponentInParent<NetworkPlayerRole>();
        if (role == null || !role.IsRunner())
            return;

        NetworkObject netObj = role.GetComponent<NetworkObject>();
        if (netObj == null)
            return;

        ulong id = netObj.NetworkObjectId;
        if (hitCooldowns.TryGetValue(id, out float lastHit))
        {
            if (Time.time - lastHit < hitCooldown)
                return;
        }

        hitCooldowns[id] = Time.time;

        Vector3 fountainPos = (pointParticles != null && pointIndex < pointParticles.Length && pointParticles[pointIndex] != null)
            ? pointParticles[pointIndex].transform.position
            : (sprinklePoints[pointIndex] != null ? sprinklePoints[pointIndex].position : Vector3.zero);

        ApplyWaterLaunchRpc(id, launchForce, horizontalMultiplier, fountainPos);
    }

    [Rpc(SendTo.Everyone)]
    private void ApplyWaterLaunchRpc(ulong targetNetworkId, float upForce, float hMultiplier, Vector3 fountainPos)
    {
        if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkId, out NetworkObject netObj))
            return;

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

        if (waterHitClip != null)
        {
            AudioSource.PlayClipAtPoint(waterHitClip, fountainPos, 1f);
        }

        if (netObj.IsOwner && movement != null)
        {
            StartCoroutine(WaitForLanding(movement));
        }
    }

    private IEnumerator WaitForLanding(RunnerMovement movement)
    {
        yield return new WaitForSeconds(0.25f);

        float elapsed = 0.25f;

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
        StopCycleLoop();
        ActivateAllFountains();
        ReopenAllFountainsRpc();

        hitCooldowns.Clear();

        RunnerMovement[] runners = FindObjectsByType<RunnerMovement>(FindObjectsSortMode.None);
        foreach (RunnerMovement rm in runners)
        {
            if (rm != null)
                rm.SetWaterHitLock(false);
        }

        if (IsServer && IsSpawned)
        {
            cycleCoroutine = StartCoroutine(FountainCycleLoop());
        }
    }

    private void StopCycleLoop()
    {
        if (cycleCoroutine != null)
        {
            StopCoroutine(cycleCoroutine);
            cycleCoroutine = null;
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

            Vector3 pos = (pointParticles != null && i < pointParticles.Length && pointParticles[i] != null)
                ? pointParticles[i].transform.position
                : sprinklePoints[i].TransformPoint(particleLocalPosition);

            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.9f);
            Gizmos.DrawSphere(pos, 0.25f);

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawLine(pos, pos + Vector3.up * 5f);
        }
    }
}

public class WaterSprinklePointTrigger : MonoBehaviour
{
    private WaterSprinkle parentSprinkle;
    private int pointIndex;

    public void Initialize(WaterSprinkle sprinkle, int index)
    {
        parentSprinkle = sprinkle;
        pointIndex = index;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (parentSprinkle != null)
        {
            parentSprinkle.HandlePointTrigger(pointIndex, other);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (parentSprinkle != null)
        {
            parentSprinkle.HandlePointTrigger(pointIndex, other);
        }
    }
}
