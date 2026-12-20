using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

[DisallowMultipleComponent]
public class CameraHideObject : MonoBehaviour
{
    [Header("Objects to Hide")]
    [Tooltip("GameObjects that will not be rendered when viewed through this camera or in Saboteur view.")]
    [SerializeField] private List<GameObject> hiddenObjects = new List<GameObject>();

    [Header("Settings")]
    [Tooltip("If true, only hides the objects when viewed by the Saboteur. If false, always hides them for this camera.")]
    [SerializeField] private bool onlyInSaboteurView = true;

    [Tooltip("If true, all child Renderers and World-Space Canvases will also be hidden.")]
    [SerializeField] private bool includeChildren = true;

    private Camera targetCamera;
    private NetworkPlayerRole cachedPlayerRole;
    private readonly List<Renderer> tempRenderers = new List<Renderer>();
    private readonly List<Renderer> disabledRenderers = new List<Renderer>();
    private readonly List<Canvas> tempCanvases = new List<Canvas>();
    private readonly List<Canvas> disabledCanvases = new List<Canvas>();

    private void Awake()
    {
        targetCamera = GetComponent<Camera>() ?? GetComponentInParent<Camera>() ?? GetComponentInChildren<Camera>();
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        RestoreVisuals();
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (!IsCameraRelevant(cam))
            return;

        if (onlyInSaboteurView && !IsSaboteurView())
            return;

        HideVisuals();
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (disabledRenderers.Count > 0 || disabledCanvases.Count > 0)
        {
            RestoreVisuals();
        }
    }

    private bool IsCameraRelevant(Camera cam)
    {
        if (cam == null) return false;

        if (targetCamera == null)
        {
            targetCamera = GetComponent<Camera>() ?? GetComponentInParent<Camera>() ?? GetComponentInChildren<Camera>();
        }

        if (targetCamera != null && cam == targetCamera)
            return true;

        if (SaboteurCameraSwitcher.Instance != null)
        {
            Camera activeCam = SaboteurCameraSwitcher.Instance.CurrentCamera;
            if (cam == activeCam || cam.name == "[SaboteurActiveCamera]")
            {
                int curIdx = SaboteurCameraSwitcher.Instance.CurrentCameraIndex;
                Camera[] allCams = SaboteurCameraSwitcher.Instance.AllCameras;
                if (allCams != null && curIdx >= 0 && curIdx < allCams.Length)
                {
                    Camera currentCCTVMount = allCams[curIdx];
                    if (currentCCTVMount != null)
                    {
                        if (targetCamera != null && currentCCTVMount == targetCamera)
                            return true;

                        if (currentCCTVMount.gameObject == gameObject ||
                            currentCCTVMount.transform == transform ||
                            currentCCTVMount.transform.IsChildOf(transform) ||
                            transform.IsChildOf(currentCCTVMount.transform))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private void HideVisuals()
    {
        disabledRenderers.Clear();
        disabledCanvases.Clear();

        if (hiddenObjects == null || hiddenObjects.Count == 0)
            return;

        for (int i = 0; i < hiddenObjects.Count; i++)
        {
            GameObject obj = hiddenObjects[i];
            if (obj == null)
                continue;

            if (obj.CompareTag("Player") || obj.GetComponentInParent<RunnerMovement>() != null)
                continue;

            if (includeChildren)
            {
                tempRenderers.Clear();
                obj.GetComponentsInChildren<Renderer>(false, tempRenderers);
                for (int r = 0; r < tempRenderers.Count; r++)
                {
                    Renderer rend = tempRenderers[r];
                    if (rend != null && rend.enabled)
                    {
                        rend.enabled = false;
                        disabledRenderers.Add(rend);
                    }
                }

                tempCanvases.Clear();
                obj.GetComponentsInChildren<Canvas>(false, tempCanvases);
                for (int c = 0; c < tempCanvases.Count; c++)
                {
                    Canvas canvas = tempCanvases[c];
                    if (canvas != null && canvas.enabled)
                    {
                        canvas.enabled = false;
                        disabledCanvases.Add(canvas);
                    }
                }
            }
            else
            {
                Renderer rend = obj.GetComponent<Renderer>();
                if (rend != null && rend.enabled)
                {
                    rend.enabled = false;
                    disabledRenderers.Add(rend);
                }

                Canvas canvas = obj.GetComponent<Canvas>();
                if (canvas != null && canvas.enabled)
                {
                    canvas.enabled = false;
                    disabledCanvases.Add(canvas);
                }
            }
        }
    }

    private void RestoreVisuals()
    {
        for (int i = 0; i < disabledRenderers.Count; i++)
        {
            Renderer rend = disabledRenderers[i];
            if (rend != null)
            {
                rend.enabled = true;
            }
        }
        disabledRenderers.Clear();

        for (int i = 0; i < disabledCanvases.Count; i++)
        {
            Canvas canvas = disabledCanvases[i];
            if (canvas != null)
            {
                canvas.enabled = true;
            }
        }
        disabledCanvases.Clear();
    }

    public bool IsSaboteurView()
    {
        if (!onlyInSaboteurView)
            return true;

        if (cachedPlayerRole != null)
        {
            return cachedPlayerRole.IsSaboteur();
        }

        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.LocalClient != null &&
            NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            cachedPlayerRole = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (cachedPlayerRole != null)
            {
                return cachedPlayerRole.IsSaboteur();
            }
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
            return true;

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.RunnerHost)
            return false;

        return MountainSpike.CheckIsLocalSaboteur();
    }

    public void AddHiddenObject(GameObject obj)
    {
        if (obj != null && !hiddenObjects.Contains(obj))
        {
            hiddenObjects.Add(obj);
        }
    }

    public void RemoveHiddenObject(GameObject obj)
    {
        if (obj != null)
        {
            hiddenObjects.Remove(obj);
        }
    }

    public void ClearHiddenObjects()
    {
        hiddenObjects.Clear();
    }
}
