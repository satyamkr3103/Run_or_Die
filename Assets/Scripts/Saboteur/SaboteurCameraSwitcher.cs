using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class SaboteurCameraSwitcher : MonoBehaviour
{
    [Header("Cameras")]
    [SerializeField] private Camera[] cameras;

    private PlayerInputActions inputActions;

    private int currentCameraIndex;
    private bool controlsEnabled;

    public Camera CurrentCamera
    {
        get
        {
            if (cameras == null ||
                cameras.Length == 0 ||
                currentCameraIndex < 0 ||
                currentCameraIndex >= cameras.Length)
            {
                return null;
            }

            return cameras[currentCameraIndex];
        }
    }

    public Camera[] AllCameras => cameras;
    public int CurrentCameraIndex => currentCameraIndex;
    public int TotalCameras => cameras != null ? cameras.Length : 0;
    public event System.Action<int> OnCameraChanged;

    public bool ContainsCamera(Camera cam)
    {
        if (cam == null || cameras == null) return false;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] == cam) return true;
        }
        return false;
    }

    private void Awake()
    {
        transform.localRotation = Quaternion.identity;
        inputActions = new PlayerInputActions();
        StripCCTVAudioListeners();

        AudioListener existing = GetComponent<AudioListener>();
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }
    }

    private void StripCCTVAudioListeners()
    {
        if (cameras == null) return;
        AudioListenerManager.Instance.StripCCTVAudioListeners(cameras);
    }

    private void SyncListenerToCurrentCamera()
    {
        if (CurrentCamera != null && AudioListenerManager.Instance != null)
        {
            AudioListenerManager.Instance.SyncSaboteurListener(CurrentCamera.transform);
        }
    }

    private void OnEnable()
    {
        transform.localRotation = Quaternion.identity;
        StartCoroutine(Initialize());
        SyncListenerToCurrentCamera();
    }

    private void OnDisable()
    {
        DisableControls();
    }

    private void LateUpdate()
    {
        if (CurrentCamera != null && AudioListenerManager.Instance != null)
        {
            AudioListenerManager.Instance.SyncSaboteurListener(CurrentCamera.transform);
        }
    }

    private IEnumerator Initialize()
    {
        while (NetworkManager.Singleton == null ||
               NetworkManager.Singleton.LocalClient == null ||
               NetworkManager.Singleton.LocalClient.PlayerObject == null)
        {
            yield return null;
        }

        NetworkPlayerRole playerRole =
            NetworkManager.Singleton.LocalClient.PlayerObject
                .GetComponent<NetworkPlayerRole>();

        while (playerRole == null ||
               playerRole.Role.Value == PlayerRole.Unknown)
        {
            yield return null;

            if (NetworkManager.Singleton == null ||
                NetworkManager.Singleton.LocalClient == null ||
                NetworkManager.Singleton.LocalClient.PlayerObject == null)
            {
                yield break;
            }

            playerRole =
                NetworkManager.Singleton.LocalClient.PlayerObject
                    .GetComponent<NetworkPlayerRole>();
        }

        if (!playerRole.IsSaboteur())
        {
            DisableAllCameras();
            yield break;
        }

        ActivateCamera(0);
        EnableControls();
    }

    private void EnableControls()
    {
        if (controlsEnabled)
            return;

        inputActions.Saboteur.CameraLeft.performed += OnCameraLeft;
        inputActions.Saboteur.CameraRight.performed += OnCameraRight;

        inputActions.Saboteur.Enable();

        controlsEnabled = true;
    }

    private void DisableControls()
    {
        if (!controlsEnabled)
            return;

        inputActions.Saboteur.CameraLeft.performed -= OnCameraLeft;
        inputActions.Saboteur.CameraRight.performed -= OnCameraRight;

        inputActions.Saboteur.Disable();

        controlsEnabled = false;
    }

    private void OnCameraLeft(
        InputAction.CallbackContext context)
    {
        SwitchCamera(-1);
    }

    private void OnCameraRight(
        InputAction.CallbackContext context)
    {
        SwitchCamera(1);
    }

    private void SwitchCamera(int direction)
    {
        if (cameras == null ||
            cameras.Length <= 1)
        {
            return;
        }

        int nextIndex =
            currentCameraIndex + direction;

        if (nextIndex < 0)
        {
            nextIndex = cameras.Length - 1;
        }
        else if (nextIndex >= cameras.Length)
        {
            nextIndex = 0;
        }

        ActivateCamera(nextIndex);
    }

    private void ActivateCamera(int index)
    {
        if (cameras == null ||
            index < 0 ||
            index >= cameras.Length)
        {
            return;
        }

        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
            {
                cameras[i].gameObject.SetActive(i == index);
            }
        }

        currentCameraIndex = index;
        SyncListenerToCurrentCamera();
        GameAudio.PlayCCTVSwitch();
        OnCameraChanged?.Invoke(index);
    }

    private void DisableAllCameras()
    {
        if (cameras == null)
            return;

        foreach (Camera camera in cameras)
        {
            if (camera != null)
            {
                camera.gameObject.SetActive(false);
            }
        }
    }
}
