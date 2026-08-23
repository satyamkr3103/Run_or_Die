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
    private float knockbackTimer;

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
            return;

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
            return;
        }

        if (cameraTransform == null)
        {
            SetupCamera();
        }

        moveInput =
            inputActions.Player.Move.ReadValue<Vector2>();

        IsSprinting = CheckSprintInput();
    }

    private bool CheckSprintInput()
    {
        if (!IsMoving)
            return false;

        Keyboard keyboard = Keyboard.current;
        return keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
    }

    private void FixedUpdate()
    {
        if (rb == null)
            return;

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

        if (!IsOwner || !CanControl())
            return;

        Move();
    }

    private bool CanControl()
    {
        if (!inputEnabled)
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

        if (!IsGrounded())
            return;

        rb.AddForce(
            Vector3.up * jumpForce,
            ForceMode.Impulse
        );

        OnJumped?.Invoke();
    }

    public bool IsGrounded()
    {
        if (rb == null)
            return false;

        if (!Physics.Raycast(
            transform.position,
            Vector3.down,
            out RaycastHit hit,
            groundCheckDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // Validate using GroundSurface marker component
        if (hit.collider.GetComponentInParent<GroundSurface>() != null)
            return true;

        // Fallback: any sufficiently flat surface is walkable ground
        return hit.normal.y > 0.5f;
    }
}