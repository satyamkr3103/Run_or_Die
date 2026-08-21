using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class SaboteurTargeting : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject targetPrefab;

    [Header("Targeting")]
    [SerializeField] private LayerMask targetLayers;

    private SaboteurCameraSwitcher cameraSwitcher;
    private NetworkPlayerRole playerRole;

    private GameObject targetMarker;
    private Vector3 currentTargetPosition;

    private bool initialized;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
        {
            enabled = false;
            return;
        }

        playerRole = GetComponent<NetworkPlayerRole>();

        if (playerRole == null)
        {
            enabled = false;
            return;
        }

        playerRole.Role.OnValueChanged += OnRoleChanged;

        ApplyRole(playerRole.Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        DestroyTargetMarker();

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
        if (role == PlayerRole.Saboteur)
        {
            Initialize();
        }
        else
        {
            initialized = false;
            DestroyTargetMarker();
        }
    }

    private void Initialize()
    {
        if (initialized)
            return;

        cameraSwitcher =
            FindFirstObjectByType<SaboteurCameraSwitcher>();

        if (cameraSwitcher == null)
        {
            enabled = false;
            return;
        }

        if (targetPrefab != null)
        {
            targetMarker =
                Instantiate(targetPrefab);

            targetMarker.SetActive(false);
        }

        initialized = true;
    }

    private void Update()
    {
        if (!initialized)
            return;

        UpdateTarget();
    }

    private void UpdateTarget()
    {
        Camera currentCamera =
            cameraSwitcher.CurrentCamera;

        if (currentCamera == null ||
            Mouse.current == null)
        {
            HideTargetMarker();
            return;
        }

        Ray ray =
            currentCamera.ScreenPointToRay(
                Mouse.current.position.ReadValue()
            );

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            1000f,
            targetLayers))
        {
            currentTargetPosition = hit.point;

            if (targetMarker != null)
            {
                targetMarker.SetActive(true);

                targetMarker.transform.position =
                    hit.point + Vector3.up * 0.05f;
            }
        }
        else
        {
            HideTargetMarker();
        }
    }

    private void HideTargetMarker()
    {
        if (targetMarker != null)
        {
            targetMarker.SetActive(false);
        }
    }

    private void DestroyTargetMarker()
    {
        if (targetMarker == null)
            return;

        Destroy(targetMarker);
        targetMarker = null;
    }

    public Vector3 GetTargetPosition()
    {
        return currentTargetPosition;
    }
}