using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(RunnerMovement))]
public class RunnerAnimationController : NetworkBehaviour
{
    [Header("Animator Reference")]
    [SerializeField] private Animator animator;

    [Header("Speed & Locomotion Tuning")]
    [SerializeField] private float speedDampTime = 0.1f;

    [Header("Fall & Land Settings")]
    [SerializeField] private float fallVelocityThreshold = -2.0f;
    [SerializeField] private float minAirTimeForLanding = 0.2f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsSprintingHash = Animator.StringToHash("IsSprinting");
    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsGroundeShortHash = Animator.StringToHash("IsGrounde");
    private static readonly int VerticalVelocityHash = Animator.StringToHash("VerticalVelocity");
    private static readonly int VerticalVeShortHash = Animator.StringToHash("VerticalVe");
    private static readonly int IsFallingHash = Animator.StringToHash("IsFalling");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int LandHash = Animator.StringToHash("Land");
    private static readonly int DefeatedHash = Animator.StringToHash("Defeated");
    private static readonly int WinHash = Animator.StringToHash("Win");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int GrappleHash = Animator.StringToHash("Grapple");
    private static readonly int IsGrapplingHash = Animator.StringToHash("IsGrappling");
    private static readonly int ArmLiftHash = Animator.StringToHash("ArmLift");
    private static readonly int ShootGrappleHash = Animator.StringToHash("ShootGrapple");

    private Rigidbody rb;
    private RunnerMovement movement;
    private PlayerHealth health;

    private readonly System.Collections.Generic.HashSet<int> validParameterHashes =
        new System.Collections.Generic.HashSet<int>();

    private float currentSpeed;
    private float airTime;
    private bool wasGrounded = true;
    private bool isDead;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        movement = GetComponent<RunnerMovement>();
        health = GetComponent<PlayerHealth>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        CacheAnimatorParameters();
    }

    private void Start()
    {
        CacheAnimatorParameters();

        if (movement != null)
        {
            movement.OnJumped += HandleJump;
        }

        if (health != null)
        {
            health.OnDied += HandleDeath;
        }

        if (GameManager.Instance != null)
        {
            CheckGameOutcome();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        CacheAnimatorParameters();

        if (health != null)
        {
            health.OnDied += HandleDeath;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (movement != null)
        {
            movement.OnJumped -= HandleJump;
        }

        if (health != null)
        {
            health.OnDied -= HandleDeath;
        }

        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        if (movement != null)
        {
            movement.OnJumped -= HandleJump;
        }

        if (health != null)
        {
            health.OnDied -= HandleDeath;
        }

        base.OnDestroy();
    }

    public void CacheAnimatorParameters()
    {
        validParameterHashes.Clear();
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            validParameterHashes.Add(param.nameHash);
        }
    }

    private void SafeSetFloat(int hash, float value)
    {
        if (animator != null && validParameterHashes.Contains(hash))
        {
            animator.SetFloat(hash, value);
        }
    }

    private void SafeSetBool(int hash, bool value)
    {
        if (animator != null && validParameterHashes.Contains(hash))
        {
            animator.SetBool(hash, value);
        }
    }

    private void SafeSetTrigger(int hash)
    {
        if (animator != null && validParameterHashes.Contains(hash))
        {
            animator.SetTrigger(hash);
        }
    }

    private void Update()
    {
        if (animator == null)
            return;

        CheckGameOutcome();

        if (isDead)
            return;

        UpdateLocomotion();
        UpdateAirborneState();
    }

    private void UpdateLocomotion()
    {
        float targetSpeed = 0f;
        bool isSprinting = false;

        if (movement != null)
        {
            if (movement.IsMoving)
            {
                isSprinting = movement.IsSprinting;
                targetSpeed = isSprinting ? 5.0f : 2.0f;
            }
            else
            {
                targetSpeed = 0f;
                isSprinting = false;
            }
        }
        else if (rb != null)
        {
            Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            targetSpeed = horizontalVel.magnitude;
            isSprinting = targetSpeed > 3.5f;
        }

        currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, 1f - Mathf.Exp(-(1f / speedDampTime) * Time.deltaTime));

        if (targetSpeed == 0f && currentSpeed < 0.05f)
        {
            currentSpeed = 0f;
        }

        SafeSetFloat(SpeedHash, currentSpeed);
        SafeSetBool(IsSprintingHash, isSprinting);
        SafeSetBool(IsRunningHash, isSprinting);
    }

    private void UpdateAirborneState()
    {
        bool isGrounded = movement != null && movement.IsGrounded();
        float verticalVelocity = rb != null ? rb.linearVelocity.y : 0f;

        SafeSetBool(IsGroundedHash, isGrounded);
        SafeSetBool(IsGroundeShortHash, isGrounded);

        SafeSetFloat(VerticalVelocityHash, verticalVelocity);
        SafeSetFloat(VerticalVeShortHash, verticalVelocity);

        if (!isGrounded)
        {
            airTime += Time.deltaTime;

            bool isFalling = verticalVelocity < fallVelocityThreshold;
            SafeSetBool(IsFallingHash, isFalling);
        }
        else
        {
            if (!wasGrounded && airTime >= minAirTimeForLanding)
            {
                SafeSetTrigger(LandHash);
                SafeSetBool(IsFallingHash, false);
            }

            airTime = 0f;
            SafeSetBool(IsFallingHash, false);
        }

        wasGrounded = isGrounded;
    }

    private void HandleJump()
    {
        if (animator != null && !isDead)
        {
            SafeSetTrigger(JumpHash);
            SafeSetBool(IsGroundedHash, false);

            if (IsServer)
            {
                PlayJumpRpc();
            }
            else if (IsOwner)
            {
                PlayJumpServerRpc();
            }
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void PlayJumpServerRpc()
    {
        PlayJumpRpc();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayJumpRpc()
    {
        if (!IsOwner && animator != null)
        {
            SafeSetTrigger(JumpHash);
            SafeSetBool(IsGroundedHash, false);
        }
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;

        if (animator != null)
        {
            SafeSetBool(IsDeadHash, true);
            SafeSetTrigger(DefeatedHash);
        }
    }

    private void CheckGameOutcome()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.IsRunnerWinner() && !isDead)
        {
            TriggerWin();
        }
        else if (GameManager.Instance.IsSaboteurWinner() && !isDead)
        {
            HandleDeath();
        }
    }

    public void PlayGrappleAnimation()
    {
        if (animator != null && !isDead)
        {
            SafeSetTrigger(GrappleHash);
            SafeSetTrigger(ArmLiftHash);
            SafeSetTrigger(ShootGrappleHash);
            SafeSetBool(IsGrapplingHash, true);
        }
    }

    public void StopGrappleAnimation()
    {
        if (animator != null)
        {
            SafeSetBool(IsGrapplingHash, false);
        }
    }

    public void TriggerWin()
    {
        if (animator != null && !isDead)
        {
            SafeSetTrigger(WinHash);
        }
    }

    public void TriggerDefeat()
    {
        HandleDeath();
    }

    public void ResetAnimations()
    {
        isDead = false;
        airTime = 0f;
        wasGrounded = true;

        if (animator != null)
        {
            SafeSetBool(IsDeadHash, false);
            SafeSetBool(IsFallingHash, false);
            SafeSetBool(IsGroundedHash, true);
            SafeSetFloat(SpeedHash, 0f);
            animator.Rebind();
        }
    }
}
