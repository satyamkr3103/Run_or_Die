using UnityEngine;
using Unity.Netcode;

public class SaboteurController : NetworkBehaviour
{
    [Header("Abilities")]
    [SerializeField] private ExplosionAbility explosionAbility;
    [SerializeField] private BoulderAbility boulderAbility;
    [SerializeField] private PushBlastAbility pushBlastAbility;
    [SerializeField] private TriggerBombAbility triggerBombAbility;

    [Header("References")]
    [SerializeField] private SaboteurTargeting targeting;
    [SerializeField] private SaboteurAbilityManager abilityManager;

    private PlayerInputActions inputActions;
    private NetworkPlayerRole playerRole;

    private bool controlsEnabled;

    private void Awake()
    {
        inputActions = new PlayerInputActions();
        playerRole = GetComponent<NetworkPlayerRole>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner || playerRole == null)
            return;

        playerRole.Role.OnValueChanged += OnRoleChanged;

        if (playerRole.IsSaboteur())
        {
            EnableControls();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        DisableControls();
        base.OnNetworkDespawn();
    }

    private void OnRoleChanged(PlayerRole oldRole, PlayerRole newRole)
    {
        if (newRole == PlayerRole.Saboteur && IsOwner)
        {
            EnableControls();
        }
        else
        {
            DisableControls();
        }
    }

    private void EnableControls()
    {
        if (controlsEnabled)
            return;

        inputActions.Saboteur.Enable();

        inputActions.Saboteur.Explosion.performed += OnExplosion;
        inputActions.Saboteur.Boulder.performed += OnBoulder;
        inputActions.Saboteur.PushBlast.performed += OnPushBlast;
        inputActions.Saboteur.TriggerBomb.performed += OnTriggerBomb;

        controlsEnabled = true;
    }

    private void DisableControls()
    {
        if (!controlsEnabled)
            return;

        inputActions.Saboteur.Explosion.performed -= OnExplosion;
        inputActions.Saboteur.Boulder.performed -= OnBoulder;
        inputActions.Saboteur.PushBlast.performed -= OnPushBlast;
        inputActions.Saboteur.TriggerBomb.performed -= OnTriggerBomb;

        inputActions.Saboteur.Disable();

        controlsEnabled = false;
    }

    private bool CanUseAbility()
    {
        if (!IsOwner)
            return false;

        if (playerRole == null ||
            !playerRole.IsSaboteur())
        {
            return false;
        }

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return false;
        }

        if (targeting == null ||
            abilityManager == null)
        {
            return false;
        }

        bool canUse = abilityManager.CanUseAbility();
        if (!canUse)
        {
            GameAudio.PlayEnergyWarning();
        }
        return canUse;
    }

    public SaboteurAbilityManager AbilityManager => abilityManager;
    public ExplosionAbility ExplosionAbility => explosionAbility;
    public BoulderAbility BoulderAbility => boulderAbility;
    public PushBlastAbility PushBlastAbility => pushBlastAbility;
    public TriggerBombAbility TriggerBombAbility => triggerBombAbility;

    public void TriggerExplosion()
    {
        if (!CanUseAbility() || explosionAbility == null || targeting == null)
            return;

        Vector3 targetPosition = targeting.GetTargetPosition();
        GameAudio.PlayAbilityActivate(targetPosition);
        explosionAbility.Activate(targetPosition);
        abilityManager.StartCooldown();
    }

    public void TriggerBoulder()
    {
        if (!CanUseAbility() || targeting == null)
            return;

        Vector3 spawnPosition = targeting.GetTargetPosition();
        GameAudio.PlayAbilityActivate(spawnPosition);
        RequestBoulderRpc(spawnPosition);
        abilityManager.StartCooldown();
    }

    public void TriggerPushBlast()
    {
        if (!CanUseAbility() || targeting == null)
            return;

        if (pushBlastAbility == null)
        {
            pushBlastAbility = GetComponent<PushBlastAbility>();
        }

        if (pushBlastAbility == null)
            return;

        Vector3 targetPosition = targeting.GetTargetPosition();
        GameAudio.PlayAbilityActivate(targetPosition);
        RequestPushBlastRpc(targetPosition);
        abilityManager.StartCooldown();
    }

    public void OnTriggerBombAbility()
    {
        if (!CanUseAbility() || targeting == null)
            return;

        if (triggerBombAbility == null)
        {
            triggerBombAbility = GetComponent<TriggerBombAbility>();
        }

        if (triggerBombAbility == null)
            return;

        Vector3 targetPosition = targeting.GetTargetPosition();
        GameAudio.PlayAbilityActivate(targetPosition);
        triggerBombAbility.Activate(targetPosition);
        abilityManager.StartCooldown();
    }

    private void OnExplosion(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        TriggerExplosion();
    }

    private void OnBoulder(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        TriggerBoulder();
    }

    private void OnPushBlast(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        TriggerPushBlast();
    }

    private void OnTriggerBomb(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        OnTriggerBombAbility();
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Owner
    )]
    private void RequestBoulderRpc(
        Vector3 spawnPosition)
    {
        if (!IsServer ||
            !IsSaboteurServer())
        {
            return;
        }

        if (boulderAbility == null)
            return;

        GameObject runner = FindRunner();

        if (runner == null)
            return;

        Vector3 direction =
            runner.transform.position -
            spawnPosition;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
            return;

        boulderAbility.Activate(
            spawnPosition + Vector3.up,
            direction
        );
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Owner
    )]
    private void RequestPushBlastRpc(
        Vector3 targetPosition)
    {
        if (!IsServer ||
            !IsSaboteurServer())
        {
            return;
        }

        if (pushBlastAbility == null)
        {
            pushBlastAbility = GetComponent<PushBlastAbility>();
        }

        if (pushBlastAbility == null)
            return;

        pushBlastAbility.Activate(targetPosition);
    }

    private bool IsSaboteurServer()
    {
        return playerRole != null &&
               playerRole.IsSaboteur();
    }

    private GameObject FindRunner()
    {
        NetworkPlayerRole[] players =
            FindObjectsByType<NetworkPlayerRole>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerRole player in players)
        {
            if (player.IsRunner())
                return player.gameObject;
        }

        return null;
    }
}
