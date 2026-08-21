using UnityEngine;
using Unity.Netcode;

public class RoleCameraManager : NetworkBehaviour
{
    private NetworkPlayerRole playerRole;

    private GameObject runnerCamera;
    private GameObject saboteurCameraSystem;

    private GameObject runnerHUD;
    private GameObject saboteurHUD;

    private void Awake()
    {
        playerRole = GetComponent<NetworkPlayerRole>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner || playerRole == null)
            return;

        FindSceneObjects();

        playerRole.Role.OnValueChanged += OnRoleChanged;

        ApplyLocalRole(playerRole.Role.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        base.OnNetworkDespawn();
    }

    private void FindSceneObjects()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            runnerCamera = mainCam.gameObject;
        }
        else
        {
            GameObject mainCamObj = GameObject.Find("Main Camera");
            if (mainCamObj != null)
            {
                runnerCamera = mainCamObj;
            }
        }

        SaboteurCameraSwitcher cameraSwitcher =
            FindFirstObjectByType<SaboteurCameraSwitcher>(
                FindObjectsInactive.Include
            );

        if (cameraSwitcher != null)
        {
            saboteurCameraSystem =
                cameraSwitcher.gameObject;
        }

        RunnerHUD runnerHUDComponent =
            FindFirstObjectByType<RunnerHUD>(
                FindObjectsInactive.Include
            );

        if (runnerHUDComponent != null)
        {
            runnerHUD = runnerHUDComponent.gameObject;
        }

        SaboteurHUD saboteurHUDComponent =
            FindFirstObjectByType<SaboteurHUD>(
                FindObjectsInactive.Include
            );

        if (saboteurHUDComponent != null)
        {
            saboteurHUD =
                saboteurHUDComponent.gameObject;
        }
    }

    private void OnRoleChanged(
        PlayerRole oldRole,
        PlayerRole newRole)
    {
        ApplyLocalRole(newRole);
    }

    private void ApplyLocalRole(PlayerRole role)
    {
        if (role == PlayerRole.Unknown)
            return;

        bool isRunner = role == PlayerRole.Runner;
        bool isSaboteur = role == PlayerRole.Saboteur;

        SetActive(runnerCamera, isRunner);
        SetActive(saboteurCameraSystem, isSaboteur);

        SetActive(runnerHUD, isRunner);
        SetActive(saboteurHUD, isSaboteur);

        if (isRunner)
        {
            SetupRunnerCamera();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (isSaboteur)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
        }
    }

    private void SetupRunnerCamera()
    {
        if (runnerCamera == null)
            return;

        ThirdPersonCamera tppCamera =
            runnerCamera.GetComponent<ThirdPersonCamera>();

        if (tppCamera != null)
        {
            tppCamera.SetTarget(transform);
        }

        FirstPersonCamera fppCamera =
            runnerCamera.GetComponent<FirstPersonCamera>();

        if (fppCamera != null)
        {
            fppCamera.SetTarget(transform);
        }

        CameraPerspectiveSwitcher switcher =
            runnerCamera.GetComponent<CameraPerspectiveSwitcher>();

        if (switcher != null)
        {
            switcher.SetTarget(transform);
        }
    }

    private void SetActive(
        GameObject target,
        bool active)
    {
        if (target != null)
        {
            target.SetActive(active);
        }
    }
}