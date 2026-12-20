using System.Collections;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Seagull Delivery Camera Presenter")]
public class SeagullDeliveryCameraPresenter : MonoBehaviour
{
    [Header("Manager Reference")]
    [SerializeField] private SeagullDeliveryManager deliveryManager;

    [Header("Runner Camera Framing Tuning")]
    [Tooltip("Smoothing speed for looking at the delivery scene during presentation.")]
    [SerializeField] private float runnerLookSmoothSpeed = 4.0f;

    private Coroutine runnerPresentationCoroutine;
    private ThirdPersonCamera cachedTppCam;
    private Camera cachedMainCam;

    private void Awake()
    {
        if (deliveryManager == null)
        {
            deliveryManager = GetComponent<SeagullDeliveryManager>() ?? FindFirstObjectByType<SeagullDeliveryManager>();
        }
    }

    private void Start()
    {
        if (deliveryManager != null)
        {
            deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
            deliveryManager.OnDeliveryStateChanged += HandleStateChanged;
        }
    }

    private void OnDestroy()
    {
        if (deliveryManager != null)
        {
            deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
        }

        StopPresentation();
    }

    private void HandleStateChanged(SeagullDeliveryState state)
    {
        if (state == SeagullDeliveryState.InFlight)
        {
            StartPresentation();
        }
        else if (state == SeagullDeliveryState.SackLanded || state == SeagullDeliveryState.Completed || state == SeagullDeliveryState.Idle)
        {
            StopPresentation();
        }
    }

    private void StartPresentation()
    {
        StopPresentation();

        if (deliveryManager == null) return;

        Vector3 dropPos = deliveryManager.ActiveDropPosition;
        if (dropPos == Vector3.zero) return;

        NetworkPlayerRole localRole = FindLocalPlayerRole();
        if (localRole == null) return;

        if (localRole.IsRunner())
        {
            runnerPresentationCoroutine = StartCoroutine(RunnerCameraPresentationRoutine(dropPos));
        }
        else if (localRole.IsSaboteur())
        {
            PresentSaboteurCamera(dropPos);
        }
    }

    private void StopPresentation()
    {
        if (runnerPresentationCoroutine != null)
        {
            StopCoroutine(runnerPresentationCoroutine);
            runnerPresentationCoroutine = null;
        }
    }

    private void PresentSaboteurCamera(Vector3 dropPosition)
    {
        if (SaboteurCameraSwitcher.Instance != null)
        {
            SaboteurCameraSwitcher.Instance.FocusOnPosition(dropPosition);
        }
    }

    private IEnumerator RunnerCameraPresentationRoutine(Vector3 dropTargetPos)
    {
        ResolveRunnerCamera();

        if (cachedTppCam == null && cachedMainCam == null)
            yield break;

        while (deliveryManager != null &&
               (deliveryManager.DeliveryState == SeagullDeliveryState.InFlight || deliveryManager.DeliveryState == SeagullDeliveryState.SackDropped))
        {
            Vector3 camPos = cachedMainCam != null ? cachedMainCam.transform.position : transform.position;
            Vector3 aimTarget = dropTargetPos + Vector3.up * (deliveryManager.DropFlyoverHeight * 0.4f);

            Vector3 toTarget = aimTarget - camPos;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized);
                Vector3 euler = desiredRot.eulerAngles;

                float targetPitch = Mathf.DeltaAngle(0f, euler.x);
                float targetYaw = euler.y;

                if (cachedTppCam != null)
                {
                    float currentYaw = cachedTppCam.GetYaw();
                    float currentPitch = cachedTppCam.GetPitch();

                    float newYaw = Mathf.LerpAngle(currentYaw, targetYaw, runnerLookSmoothSpeed * Time.deltaTime);
                    float newPitch = Mathf.Lerp(currentPitch, targetPitch, runnerLookSmoothSpeed * Time.deltaTime);

                    cachedTppCam.SetLookRotation(newYaw, newPitch);
                }
            }

            yield return null;
        }

        runnerPresentationCoroutine = null;
    }

    private void ResolveRunnerCamera()
    {
        if (cachedMainCam == null)
        {
            cachedMainCam = Camera.main;
        }

        if (cachedMainCam != null && cachedTppCam == null)
        {
            cachedTppCam = cachedMainCam.GetComponent<ThirdPersonCamera>();
        }
    }

    private NetworkPlayerRole FindLocalPlayerRole()
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null &&
            NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            return NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
        }

        NetworkPlayerRole[] roles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (var r in roles)
        {
            if (r.IsOwner) return r;
        }
        return null;
    }
}
