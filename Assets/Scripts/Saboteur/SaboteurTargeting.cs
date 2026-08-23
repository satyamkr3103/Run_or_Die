using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class SaboteurTargeting : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject targetPrefab;

    [Header("Saboteur Cursor Style")]
    [SerializeField] private Color cursorColor = new Color(1f, 0.25f, 0.2f, 0.9f);
    [SerializeField] private float cursorSize = 24f;
    [SerializeField] private float groundMarkerRadius = 1.2f;

    private SaboteurCameraSwitcher cameraSwitcher;
    private NetworkPlayerRole playerRole;

    private GameObject targetMarker;
    private LineRenderer markerLineRenderer;
    private Vector3 currentTargetPosition;
    private bool hasValidTarget;
    private bool initialized;
    private Texture2D cursorTexture;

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

    private void OnRoleChanged(PlayerRole oldRole, PlayerRole newRole)
    {
        ApplyRole(newRole);
    }

    private void ApplyRole(PlayerRole role)
    {
        if (role == PlayerRole.Saboteur)
        {
            Initialize();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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

        cameraSwitcher = FindFirstObjectByType<SaboteurCameraSwitcher>();

        if (cameraSwitcher == null)
        {
            enabled = false;
            return;
        }

        CreateTargetMarker();
        CreateCursorTexture();

        initialized = true;
    }

    private void CreateTargetMarker()
    {
        if (targetPrefab != null)
        {
            targetMarker = Instantiate(targetPrefab);
            targetMarker.SetActive(false);
            return;
        }

        targetMarker = new GameObject("SaboteurTargetMarker");
        markerLineRenderer = targetMarker.AddComponent<LineRenderer>();
        markerLineRenderer.positionCount = 33;
        markerLineRenderer.useWorldSpace = false;
        markerLineRenderer.startWidth = 0.08f;
        markerLineRenderer.endWidth = 0.08f;
        markerLineRenderer.loop = true;
        markerLineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        markerLineRenderer.receiveShadows = false;

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                             Shader.Find("Sprites/Default") ??
                             Shader.Find("Unlit/Color");

        if (unlitShader != null)
        {
            Material mat = new Material(unlitShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cursorColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", cursorColor);
            markerLineRenderer.material = mat;
        }

        markerLineRenderer.startColor = cursorColor;
        markerLineRenderer.endColor = cursorColor;

        float angleStep = 360f / 32;
        for (int i = 0; i <= 32; i++)
        {
            float rad = Mathf.Deg2Rad * (i * angleStep);
            float x = Mathf.Cos(rad) * groundMarkerRadius;
            float z = Mathf.Sin(rad) * groundMarkerRadius;
            markerLineRenderer.SetPosition(i, new Vector3(x, 0.05f, z));
        }

        targetMarker.SetActive(false);
    }

    private void CreateCursorTexture()
    {
        int size = 32;
        cursorTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                cursorTexture.SetPixel(x, y, clear);
            }
        }

        int mid = size / 2;
        for (int i = 2; i < size - 2; i++)
        {
            if (Mathf.Abs(i - mid) > 3)
            {
                cursorTexture.SetPixel(mid, i, cursorColor);
                cursorTexture.SetPixel(i, mid, cursorColor);
            }
        }

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                cursorTexture.SetPixel(mid + x, mid + y, cursorColor);
            }
        }

        int bSize = 6;
        for (int i = 0; i < bSize; i++)
        {
            cursorTexture.SetPixel(4 + i, 4, cursorColor);
            cursorTexture.SetPixel(4, 4 + i, cursorColor);

            cursorTexture.SetPixel(size - 5 - i, 4, cursorColor);
            cursorTexture.SetPixel(size - 5, 4 + i, cursorColor);

            cursorTexture.SetPixel(4 + i, size - 5, cursorColor);
            cursorTexture.SetPixel(4, size - 5 - i, cursorColor);

            cursorTexture.SetPixel(size - 5 - i, size - 5, cursorColor);
            cursorTexture.SetPixel(size - 5, size - 5 - i, cursorColor);
        }

        cursorTexture.Apply();
    }

    private void Update()
    {
        if (!initialized)
            return;

        UpdateTarget();
    }

    private void UpdateTarget()
    {
        Camera currentCamera = cameraSwitcher != null ? cameraSwitcher.CurrentCamera : null;

        if (currentCamera == null || Mouse.current == null)
        {
            HideTargetMarker();
            hasValidTarget = false;
            return;
        }

        Ray ray = currentCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];

                // Validate using SaboteurTargetSurface marker component
                if (hit.collider.GetComponentInParent<SaboteurTargetSurface>() == null)
                    continue;

                currentTargetPosition = hit.point;
                hasValidTarget = true;
                found = true;

                if (targetMarker != null)
                {
                    targetMarker.SetActive(true);
                    targetMarker.transform.position = hit.point;

                    float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.05f;
                    targetMarker.transform.localScale = Vector3.one * pulse;
                }
                break;
            }

            if (!found)
            {
                HideTargetMarker();
                hasValidTarget = false;
            }
        }
        else
        {
            HideTargetMarker();
            hasValidTarget = false;
        }
    }

    private void OnGUI()
    {
        if (!initialized || !IsOwner || Mouse.current == null || cursorTexture == null)
            return;

        if (playerRole != null && !playerRole.IsSaboteur())
            return;

        Vector2 mousePos = Mouse.current.position.ReadValue();
        float guiY = Screen.height - mousePos.y;

        Rect cursorRect = new Rect(
            mousePos.x - cursorSize * 0.5f,
            guiY - cursorSize * 0.5f,
            cursorSize,
            cursorSize
        );

        Color oldColor = GUI.color;
        GUI.color = hasValidTarget ? cursorColor : new Color(cursorColor.r, cursorColor.g, cursorColor.b, 0.4f);
        GUI.DrawTexture(cursorRect, cursorTexture);
        GUI.color = oldColor;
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
        if (targetMarker != null)
        {
            Destroy(targetMarker);
            targetMarker = null;
        }

        if (cursorTexture != null)
        {
            Destroy(cursorTexture);
            cursorTexture = null;
        }
    }

    public Vector3 GetTargetPosition()
    {
        return currentTargetPosition;
    }
}