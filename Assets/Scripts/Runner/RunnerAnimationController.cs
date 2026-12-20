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

    [Header("Rescue & Sky Fall Animations (Optional Overrides)")]
    [Tooltip("Optional custom animation clip for drowning (defaults to Falling Into Pool in Animator).")]
    [SerializeField] private AnimationClip customDrowningClip;

    [Tooltip("Optional custom animation clip for sky falling (defaults to Falling in Animator).")]
    [SerializeField] private AnimationClip customFallingClip;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsSprintingHash = Animator.StringToHash("IsSprinting");
    private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int IsGroundeShortHash = Animator.StringToHash("IsGrounde");
    private static readonly int VerticalVelocityHash = Animator.StringToHash("VerticalVelocity");
    private static readonly int VerticalVeShortHash = Animator.StringToHash("VerticalVe");
    private static readonly int IsFallingHash = Animator.StringToHash("IsFalling");
    private static readonly int IsDrowningHash = Animator.StringToHash("IsDrowning");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int LandHash = Animator.StringToHash("Land");
    private static readonly int DefeatedHash = Animator.StringToHash("Defeated");
    private static readonly int WinHash = Animator.StringToHash("Win");
    private static readonly int IsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int GrappleHash = Animator.StringToHash("Grapple");
    private static readonly int IsGrapplingHash = Animator.StringToHash("IsGrappling");
    private static readonly int ArmLiftHash = Animator.StringToHash("ArmLift");
    private static readonly int ShootGrappleHash = Animator.StringToHash("ShootGrapple");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int WhistleHash = Animator.StringToHash("Whistle");

    private Rigidbody rb;
    private RunnerMovement movement;
    private PlayerHealth health;

    private readonly NetworkVariable<float> networkSpeed =
        new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> networkIsGrounded =
        new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> networkIsSprinting =
        new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> networkIsFalling =
        new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> networkIsDrowning =
        new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly NetworkVariable<bool> networkIsGrappling =
        new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    private readonly System.Collections.Generic.HashSet<int> validParameterHashes =
        new System.Collections.Generic.HashSet<int>();

    private float currentSpeed;
    private float airTime;
    private bool wasGrounded = true;
    private bool isDead;
    private bool isJumping;
    private float jumpTimer;

    private float lastSpeedSyncTime = 0f;
    private const float SpeedSyncInterval = 0.04f;
    private Vector3 lastRemotePosition;
    private float remoteSpeed;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        movement = GetComponent<RunnerMovement>();
        health = GetComponent<PlayerHealth>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator != null && (customDrowningClip != null || customFallingClip != null))
        {
            var overrideController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            if (customDrowningClip != null) overrideController["Falling Into Pool (1)"] = customDrowningClip;
            if (customFallingClip != null) overrideController["Falling"] = customFallingClip;
            animator.runtimeAnimatorController = overrideController;
        }

        CacheAnimatorParameters();
    }

    private void Start()
    {
        CacheAnimatorParameters();

        if (movement != null)
        {
            movement.OnJumped -= HandleJump;
            movement.OnJumped += HandleJump;
        }

        if (health != null)
        {
            health.OnDied -= HandleDeath;
            health.OnDied += HandleDeath;
            health.OnDamaged -= PlayHitReaction;
            health.OnDamaged += PlayHitReaction;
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
        lastRemotePosition = transform.position;

        if (health != null)
        {
            health.OnDied -= HandleDeath;
            health.OnDied += HandleDeath;
            health.OnDamaged -= PlayHitReaction;
            health.OnDamaged += PlayHitReaction;
        }

        if (!IsOwner)
        {
            ApplyNetworkAnimationValues();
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
            health.OnDamaged -= PlayHitReaction;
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
            health.OnDamaged -= PlayHitReaction;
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

    private void SafeResetTrigger(int hash)
    {
        if (animator != null && validParameterHashes.Contains(hash))
        {
            animator.ResetTrigger(hash);
        }
    }

    private void Update()
    {
        if (animator == null)
            return;

        CheckGameOutcome();

        if (isDead)
            return;

        bool isDrowning = false;
        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
        {
            WaterRescueState state = WaterRescueManager.Instance.CurrentState;
            isDrowning = state == WaterRescueState.Falling ||
                         state == WaterRescueState.Drowning ||
                         state == WaterRescueState.Contest ||
                         state == WaterRescueState.LaboonRescue;
        }

        SafeSetBool(IsDrowningHash, isDrowning);

        if (!IsSpawned || IsOwner)
        {
            UpdateLocomotion();
            UpdateAirborneState(isDrowning);

            if (IsSpawned && IsOwner)
            {
                SyncNetworkVariables(isDrowning);
            }
        }
        else
        {
            ApplyNetworkAnimationValues();
        }
    }

    private void SyncNetworkVariables(bool isDrowning)
    {
        float speedDelta = Mathf.Abs(networkSpeed.Value - currentSpeed);
        bool timeElapsed = (Time.time - lastSpeedSyncTime) >= SpeedSyncInterval;
        bool stateChanged = (currentSpeed > 0.01f != networkSpeed.Value > 0.01f) || (currentSpeed > 3.5f != networkSpeed.Value > 3.5f);
        bool shouldSyncSpeed = stateChanged || (speedDelta > 0.05f && timeElapsed);

        if (shouldSyncSpeed)
        {
            networkSpeed.Value = currentSpeed;
            lastSpeedSyncTime = Time.time;
        }

        bool isGrounded = movement != null && movement.IsGrounded() && !isJumping;
        if (networkIsGrounded.Value != isGrounded)
            networkIsGrounded.Value = isGrounded;

        bool isSprinting = movement != null && movement.IsSprinting;
        if (networkIsSprinting.Value != isSprinting)
            networkIsSprinting.Value = isSprinting;

        float verticalVelocity = rb != null ? rb.linearVelocity.y : 0f;
        bool isFalling = CalculateIsFalling(isGrounded, verticalVelocity, isDrowning);
        if (networkIsFalling.Value != isFalling)
            networkIsFalling.Value = isFalling;

        if (networkIsDrowning.Value != isDrowning)
            networkIsDrowning.Value = isDrowning;
    }

    private void ApplyNetworkAnimationValues()
    {
        float dt = Time.deltaTime;
        float displacementSpeed = 0f;
        if (dt > 0.0001f)
        {
            Vector3 deltaPos = transform.position - lastRemotePosition;
            deltaPos.y = 0f;
            displacementSpeed = deltaPos.magnitude / dt;
        }
        lastRemotePosition = transform.position;

        float targetSpeed = networkSpeed.Value;
        if (targetSpeed <= 0.1f && displacementSpeed > 1.2f)
        {
            targetSpeed = displacementSpeed > 4.0f ? 5.0f : 2.0f;
        }

        remoteSpeed = Mathf.Lerp(remoteSpeed, targetSpeed, 1f - Mathf.Exp(-16f * dt));
        if (targetSpeed == 0f && remoteSpeed < 0.05f)
        {
            remoteSpeed = 0f;
        }

        if (isJumping)
        {
            jumpTimer += dt;
            if (jumpTimer > 1.3f || (jumpTimer > 0.45f && networkIsGrounded.Value))
            {
                isJumping = false;
            }
        }

        bool effectiveGrounded = !isJumping && networkIsGrounded.Value;
        bool isSprinting = networkIsSprinting.Value || remoteSpeed > 3.5f;

        SafeSetFloat(SpeedHash, remoteSpeed);
        SafeSetBool(IsGroundedHash, effectiveGrounded);
        SafeSetBool(IsGroundeShortHash, effectiveGrounded);
        SafeSetBool(IsSprintingHash, isSprinting);
        SafeSetBool(IsRunningHash, isSprinting);
        SafeSetBool(IsFallingHash, networkIsFalling.Value && !effectiveGrounded && !isJumping);
        SafeSetBool(IsDrowningHash, networkIsDrowning.Value);
        SafeSetBool(IsGrapplingHash, networkIsGrappling.Value);

        if (!wasGrounded && effectiveGrounded && !isJumping)
        {
            SafeSetTrigger(LandHash);
        }
        wasGrounded = effectiveGrounded;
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

    private bool CalculateIsFalling(bool isGrounded, float verticalVelocity, bool isDrowning)
    {
        if (isGrounded || isDrowning || isJumping)
            return false;

        if (animator != null)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Jump") || state.shortNameHash == JumpHash)
                return false;
        }

        return airTime > 0.9f || verticalVelocity < (fallVelocityThreshold * 6f);
    }

    private void UpdateAirborneState(bool isDrowning)
    {
        bool isGrounded = movement != null && movement.IsGrounded();
        float verticalVelocity = rb != null ? rb.linearVelocity.y : 0f;

        SafeSetBool(IsGroundedHash, isGrounded);
        SafeSetBool(IsGroundeShortHash, isGrounded);

        SafeSetFloat(VerticalVelocityHash, verticalVelocity);
        SafeSetFloat(VerticalVeShortHash, verticalVelocity);

        if (isJumping)
        {
            jumpTimer += Time.deltaTime;

            if (isGrounded && jumpTimer > 0.1f)
            {
                isJumping = false;
            }
            else if (jumpTimer > 1.3f)
            {
                isJumping = false;
            }
        }

        if (!isGrounded)
        {
            airTime += Time.deltaTime;
            bool isFalling = CalculateIsFalling(isGrounded, verticalVelocity, isDrowning);
            SafeSetBool(IsFallingHash, isFalling);
        }
        else
        {
            if (!wasGrounded && airTime >= minAirTimeForLanding)
            {
                SafeSetTrigger(LandHash);

                bool isHeavy = airTime >= 0.8f;
                GameAudio.PlayLanding(transform.position, isHeavy);
            }

            airTime = 0f;
            isJumping = false;
            SafeSetBool(IsFallingHash, false);
        }

        wasGrounded = isGrounded;
    }

    private void HandleJump()
    {
        if (animator != null && !isDead)
        {
            isJumping = true;
            jumpTimer = 0f;
            airTime = 0f;

            SafeSetBool(IsFallingHash, false);
            SafeSetTrigger(JumpHash);
            SafeSetBool(IsGroundedHash, false);

            if (IsSpawned && IsOwner)
            {
                networkIsGrounded.Value = false;
                networkIsFalling.Value = false;
            }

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
            isJumping = true;
            jumpTimer = 0f;
            airTime = 0f;

            SafeSetBool(IsFallingHash, false);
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
            SafeSetBool(IsGrapplingHash, true);
            SafeSetTrigger(ShootGrappleHash);
            SafeSetTrigger(ArmLiftHash);

            if (IsSpawned && IsOwner)
            {
                networkIsGrappling.Value = true;
            }
        }
    }

    public void StopGrappleAnimation()
    {
        if (animator != null)
        {
            SafeSetBool(IsGrapplingHash, false);

            if (IsSpawned && IsOwner)
            {
                networkIsGrappling.Value = false;
            }
        }
    }

    public void PlayWhistleAnimation()
    {
        if (animator != null && !isDead)
        {
            if (validParameterHashes.Contains(WhistleHash))
            {
                SafeSetTrigger(WhistleHash);
            }
            else
            {
                SafeSetTrigger(ArmLiftHash);
            }
        }
    }

    public void PlayHitReaction()
    {
        if (animator != null && !isDead)
        {
            SafeSetTrigger(HitHash);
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
            SafeResetTrigger(HitHash);
            SafeResetTrigger(JumpHash);
            animator.Rebind();
        }
    }
}
