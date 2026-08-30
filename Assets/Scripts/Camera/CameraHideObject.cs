using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Netcode;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraHideObject : MonoBehaviour
{
    [Header("Objects to Hide")]
    [Tooltip("GameObjects that will not be rendered when viewed through this camera.")]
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
        targetCamera = GetComponent<Camera>();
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
        if (cam != targetCamera)
            return;

        if (!IsSaboteurView())
            return;

        HideVisuals();
    }

    private void OnEndCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (cam != targetCamera)
            return;

        RestoreVisuals();
    }

    private void OnPreCull()
    {
        if (targetCamera == null || !IsSaboteurView())
            return;

        HideVisuals();
    }

    private void OnPostRender()
    {
        if (targetCamera == null)
            return;

        RestoreVisuals();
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

        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        for (int i = 0; i < allRoles.Length; i++)
        {
            if (allRoles[i] != null && allRoles[i].IsOwner)
            {
                cachedPlayerRole = allRoles[i];
                return cachedPlayerRole.IsSaboteur();
            }
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
            return true;

        SaboteurCameraSwitcher switcher = GetComponentInParent<SaboteurCameraSwitcher>();
        if (switcher != null)
            return true;

        return false;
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
