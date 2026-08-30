using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using Unity.Netcode;

public class LuffyGrapple : NetworkBehaviour
{
    public enum GrappleState
    {
        Idle,
        Stretching,
        Attached,
        Pulling,
        Retracting,
        Cooldown
    }

    [Header("Grapple Distance & Speed")]
    [Tooltip("Maximum reach of the grapple in meters.")]
    [SerializeField] private float maxDistance = 65f;

    [Tooltip("Minimum distance required to initiate a grapple.")]
    [SerializeField] private float minDistance = 1.0f;

    [Tooltip("Speed at which the player is pulled toward the target.")]
    [SerializeField] private float grappleSpeed = 28f;

    [Tooltip("Speed at which the rubber arm stretches out.")]
    [SerializeField] private float stretchSpeed = 65f;

    [Tooltip("Speed at which the rubber arm retracts back.")]
    [SerializeField] private float retractSpeed = 40f;

    [Tooltip("Distance from target where the grapple automatically releases.")]
    [SerializeField] private float releaseDistance = 1.6f;

    [Tooltip("Cooldown duration before another grapple can be fired.")]
    [SerializeField] private float cooldownDuration = 0.4f;

    [Header("Physics & Wall Vaulting")]
    [Tooltip("Forward velocity boost applied when the grapple releases.")]
    [SerializeField] private float releaseForwardBoost = 8f;

    [Tooltip("Upward velocity boost applied when the grapple releases (enables ledge/wall vaulting).")]
    [SerializeField] private float releaseUpwardBoost = 6f;

    [Tooltip("Maximum velocity allowed during pull.")]
    [SerializeField] private float maxPullVelocity = 40f;

    [Tooltip("Maximum seconds allowed in pulling state before auto-releasing.")]
    [SerializeField] private float maxPullDuration = 3.0f;

    [Header("Input Mode")]
    [Tooltip("If true, hold RMB to grapple and release RMB to let go. If false (default), tap RMB to grapple all the way.")]
    [SerializeField] private bool holdToGrapple = false;

    [Header("Target Settings")]
    [Tooltip("Target reticle component. Auto-created if left empty.")]
    [SerializeField] private LuffyGrappleReticle targetReticle;

    [Header("Arm References")]
    [Tooltip("The Rig component on the GrappleRig child object.")]
    [SerializeField] private Rig grappleRig;

    [Tooltip("The hand target transform (IK target).")]
    [SerializeField] private Transform handTarget;

    [Tooltip("The elbow hint transform (IK hint).")]
    [SerializeField] private Transform elbowHint;

    [Tooltip("Optional transform for the Right Shoulder bone (auto-found if null).")]
    [SerializeField] private Transform rightShoulderBone;

    [Tooltip("Rest position of the hand target (local to GrappleRig parent).")]
    [SerializeField] private Vector3 handRestLocalPosition =
        new Vector3(0.239f, 0.154f, 1.533f);

    [Header("Visual Settings")]
    [Tooltip("Easing curve for the stretch phase.")]
    [SerializeField] private AnimationCurve stretchCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("Easing curve for the retract phase.")]
    [SerializeField] private AnimationCurve retractCurve =
        AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("How fast the Rig weight transitions (0→1 or 1→0).")]
    [SerializeField] private float rigWeightSpeed = 12f;

    private NetworkVariable<GrappleState> networkState =
        new NetworkVariable<GrappleState>(
            GrappleState.Idle,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<Vector3> networkTargetPosition =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<Vector3> networkSurfaceNormal =
        new NetworkVariable<Vector3>(
            Vector3.up,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private GrappleState localState = GrappleState.Idle;
    private Vector3 grappleTarget;
    private Vector3 grappleHitPoint;
    private Vector3 grappleSurfaceNormal = Vector3.up;
    private Vector3 stretchStartPos;
    private float stretchProgress;
    private float cooldownTimer;
    private float targetRigWeight;
    private float pullTimer;
    private bool originalUseGravity = true;

    private Rigidbody rb;
    private RunnerMovement runnerMovement;
    private LuffyGrappleVisual grappleVisual;
    private NetworkPlayerRole playerRole;
    private PlayerInputActions inputActions;
    private Transform cameraTransform;
    private CameraPerspectiveSwitcher cameraSwitcher;
    private bool autoSwitchedCameraForGrapple = false;
    private bool waitingForGrappleLanding = false;

    private bool inputEnabled;
    private TwoBoneIKConstraint twoBoneIK;
    private RunnerAnimationController animationController;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            originalUseGravity = rb.useGravity;
        }

        runnerMovement = GetComponent<RunnerMovement>();
        grappleVisual = GetComponent<LuffyGrappleVisual>();
        playerRole = GetComponent<NetworkPlayerRole>();
        inputActions = new PlayerInputActions();
        animationController = GetComponent<RunnerAnimationController>();

        FindRigComponents();
        EnsureReticleExists();
    }

    private void FindRigComponents()
    {
        if (grappleRig == null)
        {
            grappleRig = GetComponentInChildren<Rig>();
        }

        if (twoBoneIK == null)
        {
            twoBoneIK = GetComponentInChildren<TwoBoneIKConstraint>();
        }

        if (handTarget == null)
        {
            Transform t = transform.Find("Rig/GrappleRig/LeftHandTarget") ??
                          transform.Find("GrappleRig/LeftHandTarget") ??
                          (twoBoneIK != null ? twoBoneIK.data.target : null);
            if (t != null) handTarget = t;
        }

        if (elbowHint == null)
        {
            Transform h = transform.Find("Rig/GrappleRig/LeftElbowHint") ??
                          transform.Find("GrappleRig/LeftElbowHint") ??
                          (twoBoneIK != null ? twoBoneIK.data.hint : null);
            if (h != null) elbowHint = h;
        }
    }

    private void EnsureReticleExists()
    {
        if (targetReticle == null)
        {
            targetReticle = GetComponentInChildren<LuffyGrappleReticle>();
        }

        if (targetReticle == null)
        {
            GameObject reticleObj = new GameObject("LuffyGrappleReticle");
            reticleObj.transform.SetParent(transform, false);
            targetReticle = reticleObj.AddComponent<LuffyGrappleReticle>();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (grappleVisual != null)
        {
            grappleVisual.Initialize();
        }

        if (grappleRig != null)
        {
            grappleRig.weight = 0f;
        }
        targetRigWeight = 0f;

        networkState.OnValueChanged += OnNetworkStateChanged;
        networkTargetPosition.OnValueChanged += OnNetworkTargetChanged;
        networkSurfaceNormal.OnValueChanged += OnNetworkNormalChanged;

        if (!IsOwner) return;

        if (playerRole == null)
        {
            EnableInput();
            SetupCamera();
            return;
        }

        playerRole.Role.OnValueChanged += OnRoleChanged;
        ApplyRole(playerRole.Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        networkState.OnValueChanged -= OnNetworkStateChanged;
        networkTargetPosition.OnValueChanged -= OnNetworkTargetChanged;
        networkSurfaceNormal.OnValueChanged -= OnNetworkNormalChanged;

        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        DisableInput();
        CancelGrappleLocal();

        base.OnNetworkDespawn();
    }

    private void Start()
    {
        targetRigWeight = 0f;
        if (grappleRig != null) grappleRig.weight = 0f;
        if (twoBoneIK != null) twoBoneIK.weight = 0f;

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
        {
            if (grappleVisual != null) grappleVisual.Initialize();
            EnableInput();
            SetupCamera();
        }
    }

    private void OnRoleChanged(PlayerRole oldRole, PlayerRole newRole)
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
        if (inputEnabled) return;

        inputActions.Player.Enable();
        inputActions.Player.Grapple.performed += OnGrapplePerformed;
        inputActions.Player.Grapple.canceled += OnGrappleCanceled;
        inputActions.Player.Jump.performed += OnJumpDuringGrapple;

        inputEnabled = true;
    }

    private void DisableInput()
    {
        if (!inputEnabled) return;

        inputActions.Player.Grapple.performed -= OnGrapplePerformed;
        inputActions.Player.Grapple.canceled -= OnGrappleCanceled;
        inputActions.Player.Jump.performed -= OnJumpDuringGrapple;
        inputActions.Player.Disable();

        inputEnabled = false;
    }

    public void SetRescueLock(bool locked)
    {
        if (locked)
        {
            if (IsGrappling())
            {
                RequestCancelGrapple();
            }

            DisableInput();

            if (targetReticle != null)
            {
                targetReticle.Hide();
            }
        }
        else
        {
            if (IsOwner && playerRole != null && playerRole.IsRunner())
            {
                EnableInput();
            }
        }
    }

    private void SetupCamera()
    {
        if (cameraTransform == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                cameraTransform = mainCamera.transform;
                cameraSwitcher = mainCamera.GetComponent<CameraPerspectiveSwitcher>();
            }
        }

        if (cameraSwitcher == null)
        {
            cameraSwitcher = FindFirstObjectByType<CameraPerspectiveSwitcher>(FindObjectsInactive.Include);
        }
    }

    private void OnGrapplePerformed(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (IsSpawned && !IsOwner) return;

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive) return;

        if (runnerMovement != null && !runnerMovement.CanControl()) return;

        if (localState == GrappleState.Idle)
        {
            if (CanGrapple())
            {
                TryStartGrapple();
            }
        }
        else if (!holdToGrapple && (localState == GrappleState.Stretching || localState == GrappleState.Pulling || localState == GrappleState.Attached))
        {
            RequestCancelGrapple();
        }
    }

    private void OnGrappleCanceled(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (IsSpawned && !IsOwner) return;

        if (holdToGrapple && IsGrappling())
        {
            RequestCancelGrapple();
        }
    }

    private void OnJumpDuringGrapple(
        UnityEngine.InputSystem.InputAction.CallbackContext context)
    {
        if (IsSpawned && !IsOwner) return;

        if (IsGrappling())
        {
            RequestCancelGrapple();
        }
    }

    private bool CanGrapple()
    {
        if (localState != GrappleState.Idle)
            return false;

        if (runnerMovement != null && !runnerMovement.CanControl())
            return false;

        if (playerRole != null && !playerRole.IsRunner())
            return false;

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return false;
        }

        return true;
    }

    private bool FindGrappleTarget(out RaycastHit hitInfo, out Vector3 pullTargetPos)
    {
        hitInfo = default;
        pullTargetPos = Vector3.zero;

        if (cameraTransform == null)
        {
            SetupCamera();
            if (cameraTransform == null) return false;
        }

        Vector3 camPos = cameraTransform.position;
        Vector3 camForward = cameraTransform.forward;

        RaycastHit[] hits = Physics.RaycastAll(
            camPos,
            camForward,
            maxDistance + 12f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        if (hits.Length == 0)
            return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit validHit = default;
        bool foundValid = false;

        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];

            if (IsMyCollider(h.collider)) continue;
            if (h.collider.isTrigger) continue;

            if (h.collider.GetComponentInParent<NonGrappleableSurface>() != null) continue;

            if (h.collider.GetComponentInParent<GrappleableSurface>() == null) continue;

            validHit = h;
            foundValid = true;
            break;
        }

        if (!foundValid)
            return false;

        Vector3 playerChest = GetShoulderWorldPosition();
        float distFromPlayer = Vector3.Distance(playerChest, validHit.point);

        if (distFromPlayer < minDistance || distFromPlayer > maxDistance)
            return false;

        hitInfo = validHit;

        Vector3 normal = validHit.normal;

        if (normal.y < 0.6f && normal.y > -0.6f)
        {
            pullTargetPos = validHit.point + normal * 0.8f + Vector3.up * 0.4f;
        }
        else if (normal.y <= -0.6f)
        {
            pullTargetPos = validHit.point + Vector3.down * 1.0f;
        }
        else
        {
            pullTargetPos = validHit.point + Vector3.up * 0.3f;
        }

        return true;
    }

    private bool IsMyCollider(Collider col)
    {
        return col != null && col.transform.IsChildOf(transform);
    }

    private void TryStartGrapple()
    {
        if (!FindGrappleTarget(out RaycastHit hit, out Vector3 pullTarget))
            return;

        grappleHitPoint = hit.point;
        grappleSurfaceNormal = hit.normal;

        if (IsSpawned)
        {
            if (IsServer)
            {
                StartGrappleServer(pullTarget, hit.point, hit.normal);
            }
            else
            {
                RequestGrappleRpc(pullTarget, hit.point, hit.normal);
            }
        }
        else
        {
            StartGrappleLocal(pullTarget, hit.point, hit.normal);
        }
    }

    public void RequestCancelGrapple()
    {
        if (IsSpawned)
        {
            if (IsServer)
            {
                CancelGrappleServer();
            }
            else
            {
                RequestCancelGrappleRpc();
            }
        }
        else
        {
            CancelGrappleLocal();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestGrappleRpc(Vector3 pullTarget, Vector3 hitPoint, Vector3 normal)
    {
        StartGrappleServer(pullTarget, hitPoint, normal);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RequestCancelGrappleRpc()
    {
        CancelGrappleServer();
    }

    private void StartGrappleServer(Vector3 pullTarget, Vector3 hitPoint, Vector3 normal)
    {
        if (networkState.Value != GrappleState.Idle)
            return;

        float dist = Vector3.Distance(transform.position, pullTarget);
        if (dist > maxDistance + 5f)
            return;

        networkTargetPosition.Value = pullTarget;
        networkSurfaceNormal.Value = normal;
        networkState.Value = GrappleState.Stretching;
    }

    private void CancelGrappleServer()
    {
        if (networkState.Value == GrappleState.Idle ||
            networkState.Value == GrappleState.Cooldown)
        {
            return;
        }

        networkState.Value = GrappleState.Retracting;
    }

    private void StartGrappleLocal(Vector3 pullTarget, Vector3 hitPoint, Vector3 normal)
    {
        grappleTarget = pullTarget;
        grappleHitPoint = hitPoint;
        grappleSurfaceNormal = normal;
        HandleStateTransition(localState, GrappleState.Stretching);
    }

    private void OnNetworkStateChanged(
        GrappleState oldState, GrappleState newState)
    {
        HandleStateTransition(oldState, newState);
    }

    private void OnNetworkTargetChanged(
        Vector3 oldTarget, Vector3 newTarget)
    {
        grappleTarget = newTarget;
    }

    private void OnNetworkNormalChanged(
        Vector3 oldNormal, Vector3 newNormal)
    {
        grappleSurfaceNormal = newNormal;
    }

    private void HandleStateTransition(
        GrappleState from, GrappleState to)
    {
        if (from == GrappleState.Pulling)
        {
            GameAudio.StopGrapplePullLoop();
            GameAudio.PlayGrappleSnap(transform.position);

            if (runnerMovement != null)
                runnerMovement.SetGrappleOverride(false);

            if (rb != null)
                rb.useGravity = originalUseGravity;
        }

        localState = to;

        switch (to)
        {
            case GrappleState.Idle:
                targetRigWeight = 0f;
                if (grappleVisual != null)
                    grappleVisual.HideLine();
                if (animationController != null)
                    animationController.StopGrappleAnimation();
                break;

            case GrappleState.Stretching:
                GameAudio.PlayGrappleStretch(transform.position);

                if (IsSpawned)
                {
                    grappleTarget = networkTargetPosition.Value;
                    grappleSurfaceNormal = networkSurfaceNormal.Value;
                }
                stretchProgress = 0f;
                stretchStartPos = GetShoulderWorldPosition();
                targetRigWeight = 1f;
                if (grappleVisual != null)
                    grappleVisual.ShowLine();
                if (animationController != null)
                    animationController.PlayGrappleAnimation();

                if (!IsSpawned || IsOwner)
                {
                    SetupCamera();
                    if (cameraSwitcher != null && !cameraSwitcher.IsFirstPerson())
                    {
                        autoSwitchedCameraForGrapple = true;
                        cameraSwitcher.SetCameraMode(CameraPerspectiveSwitcher.CameraMode.FirstPerson, smooth: true);
                    }
                    waitingForGrappleLanding = true;
                }
                break;

            case GrappleState.Attached:
                stretchProgress = 1f;
                GameAudio.PlayGrappleLatch(grappleTarget);
                break;

            case GrappleState.Pulling:
                pullTimer = 0f;
                GameAudio.StartGrapplePullLoop(transform.position);
                if (runnerMovement != null)
                    runnerMovement.SetGrappleOverride(true);

                if (rb != null)
                {
                    originalUseGravity = rb.useGravity;
                    rb.useGravity = false;
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                    }
                }
                break;

            case GrappleState.Retracting:
                stretchStartPos = handTarget != null
                    ? handTarget.position
                    : transform.position;
                stretchProgress = 1f;
                targetRigWeight = 0f;
                if (animationController != null)
                    animationController.StopGrappleAnimation();

                ApplyReleaseBoost();
                break;

            case GrappleState.Cooldown:
                if (grappleVisual != null)
                    grappleVisual.HideLine();
                if (animationController != null)
                    animationController.StopGrappleAnimation();

                cooldownTimer = cooldownDuration;
                targetRigWeight = 0f;
                break;
        }
    }

    private void ApplyReleaseBoost()
    {
        if (rb == null) return;
        if (IsSpawned && !IsOwner && !IsServer) return;

        Vector3 toTarget = (grappleTarget - transform.position).normalized;

        float upBoost = releaseUpwardBoost;
        if (grappleSurfaceNormal.y < 0.6f)
        {
            upBoost += 2f;
        }

        Vector3 boost = toTarget * releaseForwardBoost + Vector3.up * upBoost;
        if (!rb.isKinematic)
        {
            rb.linearVelocity = boost;
        }
    }

    private void Update()
    {
        UpdateRigWeight();
        UpdateTargetReticle();
        UpdateGrappleCameraLanding();

        switch (localState)
        {
            case GrappleState.Stretching:
                UpdateStretching();
                break;

            case GrappleState.Attached:
                UpdateAttached();
                break;

            case GrappleState.Pulling:
                UpdatePullingVisual();
                break;

            case GrappleState.Retracting:
                UpdateRetracting();
                break;

            case GrappleState.Cooldown:
                UpdateCooldown();
                break;
        }
    }

    private void UpdateGrappleCameraLanding()
    {
        if (!waitingForGrappleLanding) return;
        if (IsSpawned && !IsOwner) return;

        if (localState == GrappleState.Stretching ||
            localState == GrappleState.Attached ||
            localState == GrappleState.Pulling)
        {
            return;
        }

        bool isGrounded = (runnerMovement != null) ? runnerMovement.IsGrounded() : true;

        if (isGrounded)
        {
            waitingForGrappleLanding = false;

            if (autoSwitchedCameraForGrapple)
            {
                SetupCamera();
                if (cameraSwitcher != null)
                {
                    cameraSwitcher.SetCameraMode(CameraPerspectiveSwitcher.CameraMode.ThirdPerson, smooth: true);
                }
                autoSwitchedCameraForGrapple = false;
            }
        }
    }

    private void UpdateTargetReticle()
    {
        if (targetReticle == null) return;
        if (IsSpawned && !IsOwner)
        {
            targetReticle.Hide();
            return;
        }

        if (runnerMovement != null && !runnerMovement.CanControl())
        {
            targetReticle.Hide();
            return;
        }

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
        {
            targetReticle.Hide();
            return;
        }

        if (localState == GrappleState.Idle)
        {
            if (FindGrappleTarget(out RaycastHit hit, out Vector3 pullTarget))
            {
                targetReticle.SetTarget(hit.point, hit.normal, false);
            }
            else
            {
                targetReticle.Hide();
            }
        }
        else if (IsGrappling())
        {
            targetReticle.SetTarget(grappleTarget, grappleSurfaceNormal, true);
        }
        else
        {
            targetReticle.Hide();
        }
    }

    private void FixedUpdate()
    {
        if (localState == GrappleState.Pulling)
        {
            UpdatePullingPhysics();
        }
    }

    private void UpdateRigWeight()
    {
        if (grappleRig != null)
        {
            grappleRig.weight = Mathf.MoveTowards(
                grappleRig.weight,
                targetRigWeight,
                rigWeightSpeed * Time.deltaTime
            );
        }
        else if (twoBoneIK != null)
        {
            twoBoneIK.weight = Mathf.MoveTowards(
                twoBoneIK.weight,
                targetRigWeight,
                rigWeightSpeed * Time.deltaTime
            );
        }
    }

    private void UpdateStretching()
    {
        if (handTarget == null) return;

        Vector3 targetPoint = (grappleHitPoint != Vector3.zero) ? grappleHitPoint : grappleTarget;
        float distance = Vector3.Distance(stretchStartPos, targetPoint);
        float speedNormalized = stretchSpeed / Mathf.Max(distance, 1f);
        stretchProgress += speedNormalized * Time.deltaTime;
        stretchProgress = Mathf.Clamp01(stretchProgress);

        float curvedProgress = stretchCurve.Evaluate(stretchProgress);

        Vector3 currentHandPos = Vector3.Lerp(
            stretchStartPos,
            targetPoint,
            curvedProgress
        );

        handTarget.position = currentHandPos;
        UpdateElbowHint(currentHandPos);

        if (grappleVisual != null)
        {
            grappleVisual.UpdateArmVisual(currentHandPos, curvedProgress);
        }

        RotateTowardsGrappleTarget(25f);

        if (stretchProgress >= 0.98f)
        {
            handTarget.position = targetPoint;

            if (IsSpawned)
            {
                if (IsServer) networkState.Value = GrappleState.Attached;
            }
            else
            {
                HandleStateTransition(localState, GrappleState.Attached);
            }
        }
    }

    private void UpdateAttached()
    {
        if (handTarget != null) handTarget.position = grappleTarget;

        if (grappleVisual != null)
        {
            grappleVisual.UpdateArmVisual(grappleTarget, 1f);
        }

        RotateTowardsGrappleTarget(20f);

        if (IsSpawned)
        {
            if (IsServer) networkState.Value = GrappleState.Pulling;
        }
        else
        {
            HandleStateTransition(localState, GrappleState.Pulling);
        }
    }

    private void UpdatePullingVisual()
    {
        pullTimer += Time.deltaTime;

        if (handTarget != null)
        {
            handTarget.position = grappleTarget;
        }

        if (grappleVisual != null)
        {
            grappleVisual.UpdateArmVisual(grappleTarget, 1f);
        }

        RotateTowardsGrappleTarget(25f);

        Vector3 playerChest = GetShoulderWorldPosition();
        float dist = Vector3.Distance(playerChest, grappleTarget);

        bool shouldRelease = dist <= releaseDistance || pullTimer >= maxPullDuration;

        if (shouldRelease)
        {
            if (IsSpawned)
            {
                if (IsServer) networkState.Value = GrappleState.Retracting;
            }
            else
            {
                HandleStateTransition(localState, GrappleState.Retracting);
            }
        }
    }

    private void UpdatePullingPhysics()
    {
        if (rb == null) return;
        if (IsSpawned && !IsServer && !IsOwner) return;

        if (!rb.isKinematic)
        {
            rb.angularVelocity = Vector3.zero;
        }

        Vector3 playerChest = GetShoulderWorldPosition();
        Vector3 direction = (grappleTarget - playerChest);
        float dist = direction.magnitude;

        if (dist <= releaseDistance)
            return;

        direction.Normalize();

        Vector3 pullVelocity = direction * grappleSpeed;
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.ClampMagnitude(pullVelocity, maxPullVelocity);
        }

        Vector3 deltaMove = pullVelocity * Time.fixedDeltaTime;
        if (deltaMove.magnitude > dist - releaseDistance)
        {
            deltaMove = direction * (dist - releaseDistance);
        }

        rb.MovePosition(rb.position + deltaMove);

        Vector3 horizontalDir = direction;
        horizontalDir.y = 0f;
        if (horizontalDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(horizontalDir.normalized);
            Quaternion smoothRot = Quaternion.Slerp(rb.rotation, targetRot, 20f * Time.fixedDeltaTime);
            rb.MoveRotation(smoothRot);
        }
    }

    private void RotateTowardsGrappleTarget(float turnSpeed)
    {
        if (rb == null) return;
        if (IsSpawned && !IsOwner && !IsServer) return;

        Vector3 lookDir = grappleTarget - transform.position;
        lookDir.y = 0f;

        if (lookDir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDir.normalized);
            Quaternion smoothRotation = Quaternion.Slerp(
                rb.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime
            );

            smoothRotation = Quaternion.Euler(0f, smoothRotation.eulerAngles.y, 0f);
            rb.rotation = smoothRotation;
        }
    }

    private void UpdateRetracting()
    {
        if (handTarget == null)
        {
            FinishRetract();
            return;
        }

        Vector3 restPos = GetHandRestWorldPosition();
        float distance = Vector3.Distance(stretchStartPos, restPos);
        float speedNormalized = retractSpeed / Mathf.Max(distance, 1f);

        stretchProgress -= speedNormalized * Time.deltaTime;
        stretchProgress = Mathf.Clamp01(stretchProgress);

        float curvedProgress = retractCurve.Evaluate(stretchProgress);

        Vector3 currentHandPos = Vector3.Lerp(
            restPos,
            stretchStartPos,
            curvedProgress
        );

        handTarget.position = currentHandPos;
        UpdateElbowHint(currentHandPos);

        if (grappleVisual != null)
        {
            grappleVisual.UpdateArmVisual(currentHandPos, curvedProgress);
        }

        if (stretchProgress <= 0.02f)
        {
            FinishRetract();
        }
    }

    private void FinishRetract()
    {
        if (handTarget != null)
        {
            handTarget.localPosition = handRestLocalPosition;
        }

        if (grappleVisual != null)
        {
            grappleVisual.HideLine();
        }

        if (IsSpawned)
        {
            if (IsServer) networkState.Value = GrappleState.Cooldown;
        }
        else
        {
            HandleStateTransition(localState, GrappleState.Cooldown);
        }
    }

    private void UpdateCooldown()
    {
        cooldownTimer -= Time.deltaTime;

        if (cooldownTimer <= 0f)
        {
            cooldownTimer = 0f;

            if (IsSpawned)
            {
                if (IsServer) networkState.Value = GrappleState.Idle;
            }
            else
            {
                HandleStateTransition(localState, GrappleState.Idle);
            }
        }
    }

    private void UpdateElbowHint(Vector3 handPosition)
    {
        if (elbowHint == null) return;

        Vector3 shoulder = GetShoulderWorldPosition();
        Vector3 midpoint = (shoulder + handPosition) * 0.5f;

        Vector3 back = -transform.forward;
        Vector3 down = -transform.up;
        Vector3 outward = transform.right * 0.25f;

        elbowHint.position = midpoint + back * 0.3f + down * 0.2f + outward;
    }

    private Vector3 GetHandRestWorldPosition()
    {
        if (handTarget == null) return transform.position;

        Transform rigParent = handTarget.parent;
        if (rigParent != null)
        {
            return rigParent.TransformPoint(handRestLocalPosition);
        }

        return transform.position + transform.TransformDirection(handRestLocalPosition);
    }

    private Vector3 GetShoulderWorldPosition()
    {
        Transform rShoulder = FindRightShoulderTransform();
        if (rShoulder != null)
        {
            return rShoulder.position;
        }

        return transform.position + Vector3.up * 1.25f + transform.right * 0.3f + transform.forward * 0.1f;
    }

    private Transform FindRightShoulderTransform()
    {
        if (rightShoulderBone != null) return rightShoulderBone;

        rightShoulderBone = FindChildRecursive(transform, "Shoulder.R") ??
                            FindChildRecursive(transform, "UpperArm.R") ??
                            FindChildRecursive(transform, "RightShoulder") ??
                            FindChildRecursive(transform, "RightArm");
        return rightShoulderBone;
    }

    private Transform FindChildRecursive(Transform parent, string boneName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(boneName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform found = FindChildRecursive(child, boneName);
            if (found != null) return found;
        }
        return null;
    }

    private void CancelGrappleLocal()
    {
        GameAudio.StopGrapplePullLoop();

        if (localState == GrappleState.Pulling)
        {
            if (runnerMovement != null)
                runnerMovement.SetGrappleOverride(false);

            if (rb != null)
                rb.useGravity = originalUseGravity;
        }

        localState = GrappleState.Idle;
        targetRigWeight = 0f;

        if (animationController != null) animationController.StopGrappleAnimation();
        if (grappleRig != null) grappleRig.weight = 0f;
        if (handTarget != null) handTarget.localPosition = handRestLocalPosition;
        if (grappleVisual != null) grappleVisual.HideLine();
        if (targetReticle != null) targetReticle.Hide();

        if (autoSwitchedCameraForGrapple && (!IsSpawned || IsOwner))
        {
            SetupCamera();
            if (cameraSwitcher != null)
            {
                cameraSwitcher.SetCameraMode(CameraPerspectiveSwitcher.CameraMode.ThirdPerson, smooth: true);
            }
            autoSwitchedCameraForGrapple = false;
        }
        waitingForGrappleLanding = false;
    }

    public void ResetGrapple()
    {
        if (IsSpawned && IsServer)
        {
            networkState.Value = GrappleState.Idle;
            networkTargetPosition.Value = Vector3.zero;
            networkSurfaceNormal.Value = Vector3.up;
        }

        CancelGrappleLocal();
        cooldownTimer = 0f;
    }

    public GrappleState GetCurrentState() => localState;

    public bool IsGrappling() =>
        localState != GrappleState.Idle && localState != GrappleState.Cooldown;

    public float GetCooldownRemaining() => Mathf.Max(cooldownTimer, 0f);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0.5f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, maxDistance);

        if (IsGrappling())
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(grappleTarget, 0.4f);
            Gizmos.DrawLine(GetShoulderWorldPosition(), grappleTarget);
        }
    }
}
