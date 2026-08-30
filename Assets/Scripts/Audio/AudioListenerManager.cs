using System;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class AudioListenerManager : MonoBehaviour
{
    private static AudioListenerManager instance;

    public static AudioListenerManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<AudioListenerManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[AudioListenerManager]");
                    instance = go.AddComponent<AudioListenerManager>();
                }
            }
            return instance;
        }
    }

    [Header("Tracked Listeners")]
    [SerializeField] private AudioListener runnerListener;
    [SerializeField] private AudioListener saboteurListener;
    [SerializeField] private AudioListener rescueListener;

    private AudioListener cachedGameplayListener;
    private bool isInRescueMode = false;
    private PlayerRole currentRole = PlayerRole.Unknown;

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else if (instance != this)
        {
            Destroy(gameObject);
            return;
        }

        DiscoverSceneListeners();
        EnforceSingleActiveListener();
    }

    public void DiscoverSceneListeners()
    {
        if (runnerListener == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                runnerListener = mainCam.GetComponent<AudioListener>();
                if (runnerListener == null)
                {
                    runnerListener = mainCam.gameObject.AddComponent<AudioListener>();
                }
            }
        }

        if (saboteurListener == null)
        {
            GameObject saboteurListenerObj = new GameObject("[SaboteurAudioListener]");
            saboteurListenerObj.transform.SetParent(transform);
            saboteurListener = saboteurListenerObj.AddComponent<AudioListener>();
            saboteurListener.enabled = false;
        }

        SaboteurCameraSwitcher switcher = FindFirstObjectByType<SaboteurCameraSwitcher>(FindObjectsInactive.Include);
        if (switcher != null)
        {
            AudioListener oldListener = switcher.GetComponent<AudioListener>();
            if (oldListener != null && oldListener != saboteurListener)
            {
                if (Application.isPlaying) Destroy(oldListener);
                else DestroyImmediate(oldListener);
            }
        }

        if (rescueListener == null && WaterRescueManager.Instance != null)
        {
            Camera rescueCam = WaterRescueManager.Instance.WaterRescueCamera;
            if (rescueCam != null)
            {
                rescueListener = rescueCam.GetComponent<AudioListener>();
            }
        }
    }

    public void SetRole(PlayerRole role)
    {
        currentRole = role;
        DiscoverSceneListeners();

        if (isInRescueMode)
        {
            cachedGameplayListener = (role == PlayerRole.Saboteur) ? saboteurListener : runnerListener;
            return;
        }

        if (role == PlayerRole.Runner)
        {
            cachedGameplayListener = runnerListener;
            EnableOnly(runnerListener);
        }
        else if (role == PlayerRole.Saboteur)
        {
            cachedGameplayListener = saboteurListener;
            EnableOnly(saboteurListener);
        }
    }

    public void SetRescueMode(bool inRescue, Camera rescueCam)
    {
        isInRescueMode = inRescue;
        DiscoverSceneListeners();

        if (inRescue)
        {
            if (currentRole == PlayerRole.Saboteur && saboteurListener != null)
            {
                cachedGameplayListener = saboteurListener;
            }
            else if (runnerListener != null)
            {
                cachedGameplayListener = runnerListener;
            }

            if (rescueCam != null)
            {
                rescueListener = rescueCam.GetComponent<AudioListener>();
                if (rescueListener == null)
                {
                    rescueListener = rescueCam.gameObject.AddComponent<AudioListener>();
                }

                EnableOnly(rescueListener);
            }
        }
        else
        {
            if (rescueListener != null)
            {
                rescueListener.enabled = false;
            }

            AudioListener targetToRestore = cachedGameplayListener;
            if (targetToRestore == null)
            {
                targetToRestore = (currentRole == PlayerRole.Saboteur) ? saboteurListener : runnerListener;
            }

            if (targetToRestore != null)
            {
                EnableOnly(targetToRestore);
            }
            else
            {
                EnforceSingleActiveListener();
            }
        }
    }

    public void SyncSaboteurListener(Transform cctvTransform)
    {
        if (saboteurListener != null && cctvTransform != null)
        {
            saboteurListener.transform.position = cctvTransform.position;
            saboteurListener.transform.rotation = cctvTransform.rotation;
        }
    }

    public void ConfigureRescueSceneCamera(Camera rescueCam, bool isRescueCurrentlyActive)
    {
        if (rescueCam == null) return;

        AudioListener listener = rescueCam.GetComponent<AudioListener>();
        if (listener != null)
        {
            rescueListener = listener;
            listener.enabled = isRescueCurrentlyActive;
        }

        if (!isRescueCurrentlyActive)
        {
            EnforceSingleActiveListener();
        }
    }

    public void StripCCTVAudioListeners(Camera[] cctvCameras)
    {
        if (cctvCameras == null) return;

        for (int i = 0; i < cctvCameras.Length; i++)
        {
            Camera cam = cctvCameras[i];
            if (cam == null) continue;

            AudioListener listener = cam.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = false;
                if (Application.isPlaying)
                {
                    Destroy(listener);
                }
                else
                {
                    DestroyImmediate(listener);
                }
            }
        }
    }

    public void EnableOnly(AudioListener targetListener)
    {
        if (targetListener == null)
            return;

        AudioListener[] allListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allListeners.Length; i++)
        {
            AudioListener l = allListeners[i];
            if (l == null) continue;

            bool shouldEnable = (l == targetListener);
            if (l.enabled != shouldEnable)
            {
                l.enabled = shouldEnable;
            }
        }
    }

    public void EnforceSingleActiveListener()
    {
        AudioListener target = null;

        if (isInRescueMode && rescueListener != null)
        {
            target = rescueListener;
        }
        else if (currentRole == PlayerRole.Saboteur && saboteurListener != null)
        {
            target = saboteurListener;
        }
        else if (runnerListener != null)
        {
            target = runnerListener;
        }
        else if (saboteurListener != null && saboteurListener.gameObject.activeInHierarchy)
        {
            target = saboteurListener;
        }

        if (target != null)
        {
            EnableOnly(target);
        }
        else
        {
            AudioListener[] all = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (all.Length > 1)
            {
                for (int i = 1; i < all.Length; i++)
                {
                    all[i].enabled = false;
                }
            }
        }
    }
}
