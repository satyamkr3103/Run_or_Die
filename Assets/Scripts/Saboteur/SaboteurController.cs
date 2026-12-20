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
    [SerializeField] private SaboteurAbilityRestriction abilityRestriction;

    private PlayerInputActions inputActions;
    private NetworkPlayerRole playerRole;

    private bool controlsEnabled;

    private void Awake()
    {
        inputActions = new PlayerInputActions();
        playerRole = GetComponent<NetworkPlayerRole>();
        if (explosionAbility == null) explosionAbility = GetComponent<ExplosionAbility>();
        if (boulderAbility == null) boulderAbility = GetComponent<BoulderAbility>();
        if (pushBlastAbility == null) pushBlastAbility = GetComponent<PushBlastAbility>();
        if (triggerBombAbility == null) triggerBombAbility = GetComponent<TriggerBombAbility>();
        if (targeting == null) targeting = GetComponent<SaboteurTargeting>() ?? GetComponentInChildren<SaboteurTargeting>();
        if (abilityManager == null) abilityManager = GetComponent<SaboteurAbilityManager>() ?? GetComponentInChildren<SaboteurAbilityManager>();
        if (abilityRestriction == null)
        {
            abilityRestriction = GetComponent<SaboteurAbilityRestriction>();
        }
        if (abilityRestriction == null)
        {
            abilityRestriction = gameObject.AddComponent<SaboteurAbilityRestriction>();
        }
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

    private bool CanUseAbility(Vector3 targetPosition)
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

        if (abilityRestriction != null && abilityRestriction.IsTargetInsideDenialRadius(targetPosition))
        {
            GameAudio.PlayEnergyWarning();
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
    public SaboteurAbilityRestriction AbilityRestriction => abilityRestriction;
    public ExplosionAbility ExplosionAbility => explosionAbility;
    public BoulderAbility BoulderAbility => boulderAbility;
    public PushBlastAbility PushBlastAbility => pushBlastAbility;
    public TriggerBombAbility TriggerBombAbility => triggerBombAbility;

    public void TriggerExplosion()
    {
        if (targeting == null || explosionAbility == null)
            return;

        Vector3 targetPosition = targeting.GetTargetPosition();
        if (!CanUseAbility(targetPosition))
            return;

        GameAudio.PlayAbilityActivate(targetPosition);
        explosionAbility.Activate(targetPosition);
        abilityManager.StartCooldown();
    }

    public void TriggerBoulder()
    {
        if (targeting == null)
            return;

        Vector3 spawnPosition = targeting.GetTargetPosition();
        if (!CanUseAbility(spawnPosition))
            return;

        GameAudio.PlayAbilityActivate(spawnPosition);
        RequestBoulderRpc(spawnPosition);
        abilityManager.StartCooldown();
    }

    public void TriggerPushBlast()
    {

        return;
    }

    public void OnTriggerBombAbility()
    {
        if (targeting == null)
            return;

        if (triggerBombAbility == null)
        {
            triggerBombAbility = GetComponent<TriggerBombAbility>();
        }

        if (triggerBombAbility == null)
            return;

        if (triggerBombAbility.HasUsedThisRound)
            return;

        Vector3 targetPosition = targeting.GetTargetPosition();
        if (!CanUseAbility(targetPosition))
            return;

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
        if (!IsServer)
            return;

        if (abilityRestriction != null && abilityRestriction.IsTargetInsideDenialRadius(spawnPosition))
        {
            return;
        }

        if (boulderAbility == null)
        {
            boulderAbility = GetComponent<BoulderAbility>();
        }

        if (boulderAbility == null)
            return;

        Vector3 direction = Vector3.forward;
        GameObject runner = FindRunner();
        if (runner != null)
        {
            Vector3 diff = runner.transform.position - spawnPosition;
            diff.y = 0f;
            if (diff.sqrMagnitude > 0.01f)
            {
                direction = diff.normalized;
            }
        }

        boulderAbility.Activate(
            spawnPosition + Vector3.up * 0.8f,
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
        if (!IsServer)
            return;

        if (abilityRestriction != null && abilityRestriction.IsTargetInsideDenialRadius(targetPosition))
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
