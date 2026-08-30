using System.Collections;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.InputSystem;

public class RunnerShield : NetworkBehaviour
{
    [Header("Shield")]
    [SerializeField] private float shieldDuration = 3f;
    [SerializeField] private float cooldownDuration = 5f;

    [Header("Visual")]
    [SerializeField] private GameObject shieldVisual;

    private PlayerInputActions inputActions;

    private NetworkVariable<bool> shieldActive =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private float cooldownTimer;

    private void Awake()
    {
        inputActions = new PlayerInputActions();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        shieldActive.OnValueChanged += OnShieldStateChanged;

        UpdateShieldVisual(shieldActive.Value);

        if (!IsOwner)
            return;

        inputActions.Player.Enable();
        inputActions.Player.Shield.performed += OnShieldPressed;
    }

    public override void OnNetworkDespawn()
    {
        shieldActive.OnValueChanged -= OnShieldStateChanged;

        if (IsOwner)
        {
            inputActions.Player.Shield.performed -= OnShieldPressed;
            inputActions.Player.Disable();
        }

        base.OnNetworkDespawn();
    }

    private void Update()
    {
        if (!IsOwner || cooldownTimer <= 0f)
            return;

        cooldownTimer -= Time.deltaTime;

        if (cooldownTimer < 0f)
        {
            cooldownTimer = 0f;
        }
    }

    private void OnShieldPressed(
        InputAction.CallbackContext context)
    {
        if (!IsOwner)
            return;

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
        {
            return;
        }

        RunnerMovement movement = GetComponent<RunnerMovement>();
        if (movement != null && !movement.CanControl())
        {
            return;
        }

        if (cooldownTimer > 0f ||
            shieldActive.Value)
        {
            return;
        }

        ActivateShieldRpc();
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Owner
    )]
    private void ActivateShieldRpc()
    {
        if (shieldActive.Value)
            return;

        shieldActive.Value = true;

        StartCoroutine(ShieldRoutine());
    }

    private IEnumerator ShieldRoutine()
    {
        yield return new WaitForSeconds(shieldDuration);

        shieldActive.Value = false;
    }

    private void OnShieldStateChanged(
        bool previousValue,
        bool newValue)
    {
        UpdateShieldVisual(newValue);

        if (newValue)
        {
            GameAudio.PlayShieldActivate(transform.position);
        }

        if (!newValue && IsOwner)
        {
            cooldownTimer = cooldownDuration;
        }
    }

    private void UpdateShieldVisual(bool active)
    {
        if (shieldVisual != null)
        {
            shieldVisual.SetActive(active);
        }
    }

    public bool IsShieldActive()
    {
        return shieldActive.Value;
    }

    public float GetCooldownRemaining()
    {
        return Mathf.Max(cooldownTimer, 0f);
    }

    public void ResetShield()
    {
        if (!IsServer)
            return;

        StopAllCoroutines();

        shieldActive.Value = false;
        cooldownTimer = 0f;
    }
}
