using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class RunnerVisualVisibility : NetworkBehaviour
{
    [Header("Local Runner Visuals (First-Person vs Third-Person)")]
    [SerializeField] private Renderer runnerLocalRenderer;
    [SerializeField] private Renderer[] additionalLocalRenderers;

    [Header("Saboteur / Remote Visuals")]
    [SerializeField] private Renderer saboteurViewRenderer;
    [SerializeField] private Renderer[] additionalSaboteurRenderers;

    private CameraPerspectiveSwitcher cameraSwitcher;
    private CameraPerspectiveSwitcher.CameraMode currentPerspective = CameraPerspectiveSwitcher.CameraMode.ThirdPerson;

    private void Awake()
    {
        AutoFindRenderersIfNull();
    }

    private void Start()
    {
        FindAndSubscribeToCameraSwitcher();
        ApplyVisibility();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        FindAndSubscribeToCameraSwitcher();
        ApplyVisibility();
    }

    public override void OnNetworkDespawn()
    {
        UnsubscribeFromCameraSwitcher();
        base.OnNetworkDespawn();
    }

    public override void OnDestroy()
    {
        UnsubscribeFromCameraSwitcher();
        base.OnDestroy();
    }

    private void FindAndSubscribeToCameraSwitcher()
    {
        if (cameraSwitcher == null)
        {
            cameraSwitcher = FindFirstObjectByType<CameraPerspectiveSwitcher>(FindObjectsInactive.Include);
        }

        if (cameraSwitcher != null)
        {
            cameraSwitcher.OnPerspectiveChanged -= OnPerspectiveChanged;
            cameraSwitcher.OnPerspectiveChanged += OnPerspectiveChanged;
            cameraSwitcher.OnLocalMeshVisibilityChanged -= OnLocalMeshVisibilityChanged;
            cameraSwitcher.OnLocalMeshVisibilityChanged += OnLocalMeshVisibilityChanged;
            currentPerspective = cameraSwitcher.GetCurrentMode();
        }
    }

    private void UnsubscribeFromCameraSwitcher()
    {
        if (cameraSwitcher != null)
        {
            cameraSwitcher.OnPerspectiveChanged -= OnPerspectiveChanged;
            cameraSwitcher.OnLocalMeshVisibilityChanged -= OnLocalMeshVisibilityChanged;
        }
    }

    private void OnPerspectiveChanged(CameraPerspectiveSwitcher.CameraMode mode)
    {
        currentPerspective = mode;
        ApplyVisibility();
    }

    private void OnLocalMeshVisibilityChanged(bool isVisible)
    {
        SetMeshVisibility(isVisible);
    }

    public void SetPerspective(CameraPerspectiveSwitcher.CameraMode mode)
    {
        currentPerspective = mode;
        ApplyVisibility();
    }

    public void SetMeshVisibility(bool isVisible)
    {

        if (!IsLocalRunner())
        {
            EnsureAllRenderersVisible();
            return;
        }

        SetRenderer(runnerLocalRenderer, isVisible);
        if (additionalLocalRenderers != null)
        {
            foreach (var rend in additionalLocalRenderers)
            {
                SetRenderer(rend, isVisible);
            }
        }
    }

    private bool IsLocalRunner()
    {
        if (IsSpawned)
        {
            return IsOwner;
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.RunnerHost)
            return true;
        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
            return false;

        return true;
    }

    public void ApplyVisibility()
    {
        bool isLocal = IsLocalRunner();

        if (isLocal)
        {

            SetRenderer(saboteurViewRenderer, false);
            if (additionalSaboteurRenderers != null)
            {
                foreach (var rend in additionalSaboteurRenderers)
                    SetRenderer(rend, false);
            }

            bool showLocalMesh = (currentPerspective == CameraPerspectiveSwitcher.CameraMode.ThirdPerson);
            SetRenderer(runnerLocalRenderer, showLocalMesh);
            if (additionalLocalRenderers != null)
            {
                foreach (var rend in additionalLocalRenderers)
                    SetRenderer(rend, showLocalMesh);
            }
        }
        else
        {

            EnsureAllRenderersVisible();
        }
    }

    private void EnsureAllRenderersVisible()
    {
        SetRenderer(runnerLocalRenderer, true);

        if (additionalLocalRenderers != null)
        {
            foreach (var rend in additionalLocalRenderers)
                SetRenderer(rend, true);
        }

        if (saboteurViewRenderer != null)
        {
            SetRenderer(saboteurViewRenderer, true);
        }

        if (additionalSaboteurRenderers != null)
        {
            foreach (var rend in additionalSaboteurRenderers)
                SetRenderer(rend, true);
        }
    }

    private void SetRenderer(Renderer rend, bool isVisible)
    {
        if (rend != null && rend.enabled != isVisible)
        {
            rend.enabled = isVisible;
        }
    }

    private void AutoFindRenderersIfNull()
    {
        if (runnerLocalRenderer == null)
        {
            Transform cubeTrans = transform.Find("Luffy/Cube") ?? transform.Find("Cube");
            if (cubeTrans != null)
            {
                runnerLocalRenderer = cubeTrans.GetComponent<Renderer>();
            }
            if (runnerLocalRenderer == null)
            {
                runnerLocalRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }
            if (runnerLocalRenderer == null)
            {
                runnerLocalRenderer = GetComponentInChildren<MeshRenderer>(true);
            }
        }

        if (saboteurViewRenderer == null)
        {
            Transform cube1Trans = transform.Find("Luffy/Cube (1)") ?? transform.Find("Cube (1)");
            if (cube1Trans != null)
            {
                saboteurViewRenderer = cube1Trans.GetComponent<Renderer>();
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoFindRenderersIfNull();
    }
#endif
}
