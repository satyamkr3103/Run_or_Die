using System;
using System.Collections;
using UnityEngine;
using Unity.Netcode;

public enum SeagullDeliveryState : byte
{
    Idle = 0,
    Ready = 1,
    InFlight = 2,
    SackDropped = 3,
    SackLanded = 4,
    Completed = 5
}

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Seagull Delivery Manager")]
public class SeagullDeliveryManager : NetworkBehaviour
{
    public static SeagullDeliveryManager Instance { get; private set; }

    [Header("Authoritative State")]
    private readonly NetworkVariable<float> dodgeMeterPercent =
        new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<SeagullDeliveryState> deliveryState =
        new NetworkVariable<SeagullDeliveryState>(
            SeagullDeliveryState.Idle,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<Vector3> activeDropPosition =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<Vector3> activeSeagullSpawnPos =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private readonly NetworkVariable<Vector3> activeSeagullExitPos =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    [Header("Dodge Reward Amounts (Meter % Per Dodge)")]
    [Tooltip("Dodge meter percentage awarded for successfully avoiding a rolling Boulder.")]
    [SerializeField] private float boulderDodgeAmount = 35f;

    [Tooltip("Dodge meter percentage awarded for successfully escaping an Explosion blast radius.")]
    [SerializeField] private float explosionDodgeAmount = 35f;

    [Tooltip("Dodge meter percentage awarded for successfully surviving/avoiding a Trigger Bomb trap.")]
    [SerializeField] private float bombDodgeAmount = 40f;

    [Tooltip("Dodge meter percentage awarded for successfully avoiding an emerging Mountain Spike.")]
    [SerializeField] private float spikeDodgeAmount = 30f;

    [Tooltip("Dodge meter percentage awarded for successfully avoiding a Push Blast pulse.")]
    [SerializeField] private float pushBlastDodgeAmount = 25f;

    [Header("Healing")]
    [Tooltip("Amount of HP restored to the Runner upon collecting the food sack.")]
    [SerializeField] private float healingAmount = 30f;

    [Header("Flight & Drop Timing")]
    [Tooltip("Duration in seconds for the Seagull to fly from spawn sky position to drop point.")]
    [SerializeField] private float seagullFlightDuration = 3.2f;

    [Tooltip("Duration in seconds for the sack to fall from the Seagull to the ground.")]
    [SerializeField] private float sackFallDuration = 1.0f;

    [Tooltip("Height above ground at which the Seagull flies over the drop point.")]
    [SerializeField] private float dropFlyoverHeight = 11.0f;

    [Tooltip("Spawn altitude for Seagull relative to ground.")]
    [SerializeField] private float seagullSpawnAltitude = 22.0f;

    [Tooltip("Horizontal distance from drop point where Seagull spawns.")]
    [SerializeField] private float seagullSpawnDistance = 45.0f;

    [Header("Collection Settings")]
    [Tooltip("Maximum distance from Runner to Sack to trigger collection.")]
    [SerializeField] private float collectionRadius = 2.4f;

    [Header("Drop Point Search Settings")]
    [SerializeField] private float minDropDistance = 6.0f;
    [SerializeField] private float maxDropDistance = 45.0f;

    [Header("Visual & VFX Prefab Overrides (Optional)")]
    [SerializeField] private GameObject seagullPrefab;
    [SerializeField] private GameObject sackPrefab;
    [SerializeField] private GameObject healVfxPrefab;

    public event Action<float> OnDodgeMeterChanged;
    public event Action<SeagullDeliveryState> OnDeliveryStateChanged;
    public event Action<Vector3> OnWhistleTriggered;
    public event Action<Vector3, float> OnHealConfirmed;

    public float DodgeMeter => dodgeMeterPercent.Value;
    public SeagullDeliveryState DeliveryState => deliveryState.Value;
    public Vector3 ActiveDropPosition => activeDropPosition.Value;
    public Vector3 ActiveSeagullSpawnPos => activeSeagullSpawnPos.Value;
    public Vector3 ActiveSeagullExitPos => activeSeagullExitPos.Value;
    public float SeagullFlightDuration => seagullFlightDuration;
    public float SackFallDuration => sackFallDuration;
    public float DropFlyoverHeight => dropFlyoverHeight;
    public float CollectionRadius => collectionRadius;
    public float HealingAmount => healingAmount;

    public GameObject SeagullPrefab => seagullPrefab;
    public GameObject SackPrefab => sackPrefab;
    public GameObject HealVfxPrefab => healVfxPrefab;

    public bool IsWhistleReady => deliveryState.Value == SeagullDeliveryState.Ready && dodgeMeterPercent.Value >= 100f;
    public bool IsDeliveryActive => deliveryState.Value == SeagullDeliveryState.InFlight ||
                                    deliveryState.Value == SeagullDeliveryState.SackDropped ||
                                    deliveryState.Value == SeagullDeliveryState.SackLanded;

    private Coroutine activeDeliveryCoroutine;
    private float lastWhistleRequestTime = -10f;
    private const float WHISTLE_COOLDOWN = 1.0f;

    private NetworkPlayerRole cachedRunnerRole;
    private PlayerHealth cachedRunnerHealth;
    private bool isCollectionPending = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        dodgeMeterPercent.OnValueChanged += HandleDodgeMeterChanged;
        deliveryState.OnValueChanged += HandleDeliveryStateChanged;

        if (IsServer)
        {
            dodgeMeterPercent.Value = 0f;
            deliveryState.Value = SeagullDeliveryState.Idle;
            activeDropPosition.Value = Vector3.zero;
        }

        SubscribeInterruptionEvents();
    }

    public override void OnNetworkDespawn()
    {
        dodgeMeterPercent.OnValueChanged -= HandleDodgeMeterChanged;
        deliveryState.OnValueChanged -= HandleDeliveryStateChanged;

        UnsubscribeInterruptionEvents();

        if (activeDeliveryCoroutine != null)
        {
            StopCoroutine(activeDeliveryCoroutine);
            activeDeliveryCoroutine = null;
        }

        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        UnsubscribeInterruptionEvents();

        if (Instance == this)
        {
            Instance = null;
        }

        base.OnDestroy();
    }

    private void SubscribeInterruptionEvents()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStarted -= HandleRescueStarted;
            WaterRescueManager.Instance.OnRescueStarted += HandleRescueStarted;
        }
    }

    private void UnsubscribeInterruptionEvents()
    {
        if (WaterRescueManager.Instance != null)
        {
            WaterRescueManager.Instance.OnRescueStarted -= HandleRescueStarted;
        }

        if (cachedRunnerHealth != null)
        {
            cachedRunnerHealth.OnDied -= HandleRunnerDied;
        }
    }

    private void HandleDodgeMeterChanged(float oldVal, float newVal)
    {
        OnDodgeMeterChanged?.Invoke(newVal);
    }

    private void HandleDeliveryStateChanged(SeagullDeliveryState oldState, SeagullDeliveryState newState)
    {
        OnDeliveryStateChanged?.Invoke(newState);
    }

    #region Authoritative Dodge Registration (Server)

    public void RegisterBoulderDodge(Vector3 hazardPosition)
    {
        if (!IsServer) return;
        if (!ValidateDodgeOpportunity()) return;

        AddDodgeProgress(boulderDodgeAmount);
    }

    public void RegisterExplosionDodge(Vector3 hazardPosition)
    {
        if (!IsServer) return;
        if (!ValidateDodgeOpportunity()) return;

        AddDodgeProgress(explosionDodgeAmount);
    }

    public void RegisterBombDodge(Vector3 hazardPosition)
    {
        if (!IsServer) return;
        if (!ValidateDodgeOpportunity()) return;

        AddDodgeProgress(bombDodgeAmount);
    }

    public void RegisterSpikeDodge(Vector3 hazardPosition)
    {
        if (!IsServer) return;
        if (!ValidateDodgeOpportunity()) return;

        AddDodgeProgress(spikeDodgeAmount);
    }

    public void RegisterPushBlastDodge(Vector3 hazardPosition)
    {
        if (!IsServer) return;
        if (!ValidateDodgeOpportunity()) return;

        AddDodgeProgress(pushBlastDodgeAmount);
    }

    private bool ValidateDodgeOpportunity()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return false;

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
            return false;

        if (deliveryState.Value != SeagullDeliveryState.Idle)
            return false;

        if (dodgeMeterPercent.Value >= 100f)
            return false;

        NetworkPlayerRole runner = GetRunnerPlayer();
        if (runner == null)
            return false;

        PlayerHealth health = runner.GetComponent<PlayerHealth>();
        if (health != null && health.IsDead)
            return false;

        return true;
    }

    private void AddDodgeProgress(float amount)
    {
        if (!IsServer || amount <= 0f)
            return;

        if (deliveryState.Value != SeagullDeliveryState.Idle)
            return;

        float current = dodgeMeterPercent.Value;
        float updated = Mathf.Clamp(current + amount, 0f, 100f);
        dodgeMeterPercent.Value = updated;

        if (updated >= 100f)
        {
            deliveryState.Value = SeagullDeliveryState.Ready;
        }
    }

    #endregion

    #region Whistle Activation

    public void RequestWhistle()
    {
        if (Time.time - lastWhistleRequestTime < WHISTLE_COOLDOWN)
            return;

        lastWhistleRequestTime = Time.time;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
            {
                ValidateAndStartDelivery(NetworkManager.ServerClientId);
            }
            else
            {
                RequestWhistleServerRpc();
            }
        }
        else
        {

            ValidateAndStartDelivery(0);
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestWhistleServerRpc(RpcParams rpcParams = default)
    {
        ulong senderClientId = rpcParams.Receive.SenderClientId;
        ValidateAndStartDelivery(senderClientId);
    }

    private void ValidateAndStartDelivery(ulong senderClientId)
    {
        if (!IsServer)
            return;

        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying())
            return;

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
            return;

        if (deliveryState.Value != SeagullDeliveryState.Ready || dodgeMeterPercent.Value < 100f)
            return;

        if (IsDeliveryActive)
            return;

        NetworkPlayerRole runner = GetRunnerPlayer();
        if (runner == null)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (runner.OwnerClientId != senderClientId && senderClientId != NetworkManager.ServerClientId)
            {
                return;
            }
        }

        PlayerHealth health = runner.GetComponent<PlayerHealth>();
        if (health != null && health.IsDead)
            return;

        Vector3 runnerPos = runner.transform.position;
        Vector3 runnerFwd = runner.transform.forward;

        if (!SeagullDropPoint.TrySelectBestDropPoint(runnerPos, runnerFwd, minDropDistance, maxDropDistance, out Vector3 selectedDropPos, out _))
        {
            selectedDropPos = CalculateFallbackDropPoint(runnerPos, runnerFwd);
        }

        Vector3 approachDir = runnerFwd.sqrMagnitude > 0.01f ? runnerFwd : Vector3.forward;
        Vector3 spawnPos = selectedDropPos - (approachDir * seagullSpawnDistance) + Vector3.up * seagullSpawnAltitude;
        Vector3 exitPos = selectedDropPos + (approachDir * (seagullSpawnDistance * 1.5f)) + Vector3.up * (seagullSpawnAltitude * 1.3f);

        activeDropPosition.Value = selectedDropPos;
        activeSeagullSpawnPos.Value = spawnPos;
        activeSeagullExitPos.Value = exitPos;
        deliveryState.Value = SeagullDeliveryState.InFlight;
        isCollectionPending = false;

        BroadcastWhistleEffectsRpc(runnerPos);

        if (activeDeliveryCoroutine != null)
        {
            StopCoroutine(activeDeliveryCoroutine);
        }
        activeDeliveryCoroutine = StartCoroutine(DeliveryLifecycleRoutine());
    }

    private Vector3 CalculateFallbackDropPoint(Vector3 runnerPos, Vector3 runnerFwd)
    {
        Vector3 target = runnerPos + (runnerFwd * 14.0f) + Vector3.up * 1.5f;
        if (Physics.Raycast(target, Vector3.down, out RaycastHit hit, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * 0.35f;
        }
        return runnerPos + (runnerFwd * 12.0f);
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastWhistleEffectsRpc(Vector3 runnerPos)
    {
        GameAudio.PlayWhistle(runnerPos);

        NetworkPlayerRole runner = GetRunnerPlayer();
        if (runner != null)
        {
            RunnerAnimationController anim = runner.GetComponent<RunnerAnimationController>();
            if (anim != null)
            {
                anim.PlayWhistleAnimation();
            }
        }

        OnWhistleTriggered?.Invoke(runnerPos);
    }

    private IEnumerator DeliveryLifecycleRoutine()
    {

        yield return new WaitForSeconds(seagullFlightDuration);

        if (deliveryState.Value != SeagullDeliveryState.InFlight)
            yield break;

        deliveryState.Value = SeagullDeliveryState.SackDropped;

        yield return new WaitForSeconds(sackFallDuration);

        if (deliveryState.Value != SeagullDeliveryState.SackDropped)
            yield break;

        deliveryState.Value = SeagullDeliveryState.SackLanded;
        activeDeliveryCoroutine = null;
    }

    #endregion

    #region Authoritative Sack Collection & Healing

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void RequestCollectSackRpc(RpcParams rpcParams = default)
    {
        if (!IsServer || isCollectionPending)
            return;

        if (deliveryState.Value != SeagullDeliveryState.SackLanded)
            return;

        NetworkPlayerRole runner = GetRunnerPlayer();
        if (runner == null)
            return;

        PlayerHealth health = runner.GetComponent<PlayerHealth>();
        if (health == null || health.IsDead)
            return;

        float distance = Vector3.Distance(runner.transform.position, activeDropPosition.Value);
        if (distance > collectionRadius + 1.2f)
        {
            return;
        }

        isCollectionPending = true;

        float oldHealth = health.GetCurrentHealth();
        health.Heal(healingAmount);
        float healedDelta = health.GetCurrentHealth() - oldHealth;

        dodgeMeterPercent.Value = 0f;
        deliveryState.Value = SeagullDeliveryState.Completed;

        BroadcastHealConfirmedRpc(runner.transform.position, healedDelta);

        deliveryState.Value = SeagullDeliveryState.Idle;
        activeDropPosition.Value = Vector3.zero;
        isCollectionPending = false;
    }

    [Rpc(SendTo.Everyone)]
    private void BroadcastHealConfirmedRpc(Vector3 runnerPos, float amount)
    {
        GameAudio.PlayHeal(runnerPos);

        SpawnHealVFX(runnerPos);

        OnHealConfirmed?.Invoke(runnerPos, amount);
    }

    private void SpawnHealVFX(Vector3 position)
    {
        GameObject prefabToUse = healVfxPrefab;
        if (prefabToUse == null)
        {

            prefabToUse = Resources.Load<GameObject>("Heal Azure VFX");
        }

        if (prefabToUse != null)
        {
            GameObject vfx = Instantiate(prefabToUse, position + Vector3.up * 0.1f, Quaternion.identity);
            Destroy(vfx, 3.5f);
        }
    }

    #endregion

    #region Interruption & Reset Conditions

    private void HandleRescueStarted(WaterFallData fallData)
    {
        CancelDeliveryOnInterruption();
    }

    private void HandleRunnerDied()
    {
        CancelDeliveryOnInterruption();
    }

    public void CancelDeliveryOnInterruption()
    {
        if (!IsServer)
            return;

        if (activeDeliveryCoroutine != null)
        {
            StopCoroutine(activeDeliveryCoroutine);
            activeDeliveryCoroutine = null;
        }

        if (IsDeliveryActive || deliveryState.Value == SeagullDeliveryState.Ready)
        {
            deliveryState.Value = SeagullDeliveryState.Idle;
            dodgeMeterPercent.Value = 0f;
            activeDropPosition.Value = Vector3.zero;
        }

        isCollectionPending = false;
    }

    public void ResetDeliveryState()
    {
        if (!IsServer)
            return;

        if (activeDeliveryCoroutine != null)
        {
            StopCoroutine(activeDeliveryCoroutine);
            activeDeliveryCoroutine = null;
        }

        dodgeMeterPercent.Value = 0f;
        deliveryState.Value = SeagullDeliveryState.Idle;
        activeDropPosition.Value = Vector3.zero;
        activeSeagullSpawnPos.Value = Vector3.zero;
        activeSeagullExitPos.Value = Vector3.zero;
        isCollectionPending = false;
    }

    #endregion

    #region Helper & Utility

    public NetworkPlayerRole GetRunnerPlayer()
    {
        if (cachedRunnerRole != null && cachedRunnerRole.gameObject.activeInHierarchy && cachedRunnerRole.IsRunner())
        {
            return cachedRunnerRole;
        }

        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player != null && player.IsRunner())
            {
                cachedRunnerRole = player;
                cachedRunnerHealth = player.GetComponent<PlayerHealth>();
                if (cachedRunnerHealth != null)
                {
                    cachedRunnerHealth.OnDied -= HandleRunnerDied;
                    cachedRunnerHealth.OnDied += HandleRunnerDied;
                }
                return cachedRunnerRole;
            }
        }

        return null;
    }

    #endregion
}
