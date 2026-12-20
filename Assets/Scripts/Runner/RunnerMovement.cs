using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class RunnerMovement : NetworkBehaviour
{
    [Header("Movement Speeds")]
    [SerializeField] private float walkSpeed = 4.5f;
    [SerializeField] private float sprintSpeed = 8.0f;
    [SerializeField] private float rotationSpeed = 10f;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float groundCheckDistance = 1.1f;
    [SerializeField] private float maxGroundAngle = 55f;
    [SerializeField] private float jumpCooldown = 0.15f;

    [Header("Knockback")]
    [SerializeField] private float defaultKnockbackDuration = 0.5f;

    public bool IsSprinting { get; private set; }
    public bool IsMoving => moveInput.sqrMagnitude > 0.001f;
    public float CurrentSpeed => IsMoving ? (IsSprinting ? sprintSpeed : walkSpeed) : 0f;

    private Rigidbody rb;
    private PlayerInputActions inputActions;
    private NetworkPlayerRole playerRole;

    private Transform cameraTransform;
    private Vector2 moveInput;

    private bool inputEnabled;
    private bool grappleOverride;
    private bool waterHitLocked;
    private bool rescueLocked;
    private float knockbackTimer;
    private float jumpCooldownTimer;
    private float jumpBufferTimer;
    private float coyoteTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        playerRole = GetComponent<NetworkPlayerRole>();
        inputActions = new PlayerInputActions();
    }

    public void SetGrappleOverride(bool active)
    {
        grappleOverride = active;
    }

    public void SetWaterHitLock(bool locked)
    {
        waterHitLocked = locked;
    }

    public void SetRescueLock(bool locked)
    {
        rescueLocked = locked;
        if (locked)
        {
            moveInput = Vector2.zero;
            IsSprinting = false;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;

            DisableInput();

            LuffyGrapple grapple = GetComponent<LuffyGrapple>();
            if (grapple != null)
            {
                grapple.SetRescueLock(true);
            }

            if (IsOwner && rb != null && !rb.isKinematic)
            {
                rb.useGravity = false;
                rb.linearVelocity = new Vector3(0f, -2.5f, 0f);
            }
        }
        else
        {
            if (IsOwner && rb != null && !rb.isKinematic)
            {
                rb.useGravity = true;
            }

            if (IsOwner && playerRole != null && playerRole.IsRunner())
            {
                EnableInput();
            }

            LuffyGrapple grapple = GetComponent<LuffyGrapple>();
            if (grapple != null)
            {
                grapple.SetRescueLock(false);
            }
        }
    }

    public bool IsInKnockback => knockbackTimer > 0f;

    public void ApplyKnockback(float duration = -1f)
    {
        if (duration < 0f)
            duration = defaultKnockbackDuration;

        knockbackTimer = duration;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
        {
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.None;
            }
            return;
        }

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (playerRole == null)
            return;

        playerRole.Role.OnValueChanged += OnRoleChanged;

        ApplyRole(playerRole.Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        DisableInput();

        base.OnNetworkDespawn();
    }

    private void OnRoleChanged(
        PlayerRole oldRole,
        PlayerRole newRole)
    {
        ApplyRole(newRole);
    }

    private void ApplyRole(PlayerRole role)
    {
        if (role == PlayerRole.Runner)
        {
            EnableInput();
            SetupCamera();
        }
        else
        {
            DisableInput();
        }
    }

    private void EnableInput()
    {
        if (inputEnabled)
            return;

        inputActions.Player.Enable();
        inputActions.Player.Jump.performed += OnJump;

        inputEnabled = true;
    }

    private void DisableInput()
    {
        if (!inputEnabled)
            return;

        inputActions.Player.Jump.performed -= OnJump;
        inputActions.Player.Disable();

        inputEnabled = false;
        moveInput = Vector2.zero;
        jumpBufferTimer = 0f;
    }

    private void SetupCamera()
    {
        if (cameraTransform != null)
            return;

        Camera mainCamera = Camera.main;

        if (mainCamera != null)
        {
            cameraTransform = mainCamera.transform;

            ThirdPersonCamera tppCamera =
                mainCamera.GetComponent<ThirdPersonCamera>();

            if (tppCamera != null)
            {
                tppCamera.SetTarget(transform);
            }

            FirstPersonCamera fppCamera =
                mainCamera.GetComponent<FirstPersonCamera>();

            if (fppCamera != null)
            {
                fppCamera.SetTarget(transform);
            }

            CameraPerspectiveSwitcher switcher =
                mainCamera.GetComponent<CameraPerspectiveSwitcher>();

            if (switcher != null)
            {
                switcher.SetTarget(transform);
            }
        }
    }

    private void Update()
    {
        if (!IsOwner)
            return;

        if (!inputEnabled || !CanControl())
        {
            moveInput = Vector2.zero;
            IsSprinting = false;
            jumpBufferTimer = 0f;
            return;
        }

        if (cameraTransform == null)
        {
            SetupCamera();
        }

        moveInput =
            inputActions.Player.Move.ReadValue<Vector2>();

        IsSprinting = CheckSprintInput();

        if (jumpCooldownTimer > 0f)
        {
            jumpCooldownTimer -= Time.deltaTime;
        }

        if (inputActions.Player.Jump.WasPressedThisFrame())
        {
            jumpBufferTimer = 0.15f;
        }

        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        bool grounded = IsGrounded();
        if (grounded)
        {
            coyoteTimer = 0.12f;
        }
        else if (coyoteTimer > 0f)
        {
            coyoteTimer -= Time.deltaTime;
        }

        if (jumpBufferTimer > 0f && (grounded || coyoteTimer > 0f) && jumpCooldownTimer <= 0f)
        {
            ExecuteJump();
        }
    }

    private bool CheckSprintInput()
    {
        if (inputActions != null && inputActions.Player.Run.IsPressed())
            return true;

        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
    }

    private void FixedUpdate()
    {
        if (rb == null)
            return;

        if (!IsOwner)
        {
            if (!rb.isKinematic)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            return;
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (!rb.isKinematic)
        {
            rb.angularVelocity = Vector3.zero;

            Vector3 currentEuler = rb.rotation.eulerAngles;
            if (Mathf.Abs(currentEuler.x) > 0.01f || Mathf.Abs(currentEuler.z) > 0.01f)
            {
                rb.rotation = Quaternion.Euler(0f, currentEuler.y, 0f);
            }
        }

        if (!CanControl())
        {
            if (rescueLocked && rb != null && !rb.isKinematic)
            {
                rb.linearVelocity = new Vector3(0f, -2.5f, 0f);
            }
            else if (rb != null && !rb.isKinematic && IsGrounded() && rb.linearVelocity.y < 0f)
            {
                Vector3 vel = rb.linearVelocity;
                vel.y = 0f;
                rb.linearVelocity = vel;
            }
            return;
        }

        if (jumpBufferTimer > 0f && (IsGrounded() || coyoteTimer > 0f) && jumpCooldownTimer <= 0f)
        {
            ExecuteJump();
        }

        Move();
        UpdateFootsteps();
    }

    private float footstepTimer;

    private void UpdateFootsteps()
    {
        if (!IsOwner || !IsGrounded() || !IsMoving)
        {
            footstepTimer = 0f;
            return;
        }

        float stepInterval = IsSprinting ? 0.32f : 0.48f;
        footstepTimer += Time.fixedDeltaTime;

        if (footstepTimer >= stepInterval)
        {
            footstepTimer = 0f;
            GameAudio.PlayFootstep(transform.position, IsSprinting);
        }
    }

    public bool CanControl()
    {
        if (!inputEnabled)
            return false;

        if (rescueLocked)
            return false;

        if (waterHitLocked)
            return false;

        if (grappleOverride)
            return false;

        if (playerRole == null ||
            !playerRole.IsRunner())
        {
            return false;
        }

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return false;
        }

        return true;
    }

    private void Move()
    {
        if (rb == null)
            return;

        if (cameraTransform == null)
        {
            SetupCamera();

            if (cameraTransform == null)
                return;
        }

        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;

        forward.y = 0f;
        right.y = 0f;

        forward.Normalize();
        right.Normalize();

        Vector3 movement =
            forward * moveInput.y +
            right * moveInput.x;

        if (movement.sqrMagnitude > 1f)
        {
            movement.Normalize();
        }

        if (movement.sqrMagnitude <= 0.0001f)
            return;

        float activeSpeed = IsSprinting ? sprintSpeed : walkSpeed;

        Vector3 targetPosition =
            rb.position +
            movement *
            activeSpeed *
            Time.fixedDeltaTime;

        rb.MovePosition(targetPosition);

        Quaternion targetRotation =
            Quaternion.LookRotation(movement);

        Quaternion smoothRotation =
            Quaternion.Slerp(
                rb.rotation,
                targetRotation,
                rotationSpeed *
                Time.fixedDeltaTime
            );

        rb.MoveRotation(smoothRotation);
    }

    public event System.Action OnJumped;

    private void OnJump(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (!IsOwner || !CanControl())
            return;

        jumpBufferTimer = 0.15f;

        if ((IsGrounded() || coyoteTimer > 0f) && jumpCooldownTimer <= 0f)
        {
            ExecuteJump();
        }
    }

    private void ExecuteJump()
    {
        if (rb == null)
            return;

        Vector3 velocity = rb.linearVelocity;
        velocity.y = jumpForce;
        rb.linearVelocity = velocity;

        jumpCooldownTimer = jumpCooldown;
        jumpBufferTimer = 0f;
        coyoteTimer = 0f;

        GameAudio.PlayJump(transform.position);
        OnJumped?.Invoke();
    }

    public bool IsGrounded()
    {
        if (rescueLocked)
            return false;

        if (rb == null)
            return false;

        Vector3 rayStart = transform.position + Vector3.up * 0.25f;
        float rayDist = groundCheckDistance + 0.25f;
        float sphereRadius = 0.2f;

        if (Physics.SphereCast(
            rayStart,
            sphereRadius,
            Vector3.down,
            out RaycastHit hit,
            rayDist - sphereRadius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            float groundAngle = Vector3.Angle(hit.normal, Vector3.up);
            if (groundAngle <= maxGroundAngle)
            {
                if (hit.collider.GetComponentInParent<GroundSurface>() != null || hit.normal.y > 0.4f)
                    return true;
            }
        }

        if (!Physics.Raycast(
            rayStart,
            Vector3.down,
            out RaycastHit rayHit,
            rayDist,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        float directGroundAngle = Vector3.Angle(rayHit.normal, Vector3.up);
        if (directGroundAngle > maxGroundAngle)
            return false;

        if (rayHit.collider.GetComponentInParent<GroundSurface>() != null)
            return true;

        return rayHit.normal.y > 0.4f;
    }
}
