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

    [Header("Restriction Zone Target Colors")]
    [Tooltip("Color when targeting inside restriction zone (Blocked for Saboteur / Safe for Runner).")]
    [SerializeField] private Color insideRestrictionColor = new Color(1f, 0.2f, 0.2f, 0.95f);

    [Tooltip("Color when targeting outside restriction zone (Attackable for Saboteur / Threat for Runner).")]
    [SerializeField] private Color outsideRestrictionColor = new Color(0.2f, 1f, 0.35f, 0.95f);

    [Header("Target Visual Floating / Bobbing")]
    [Tooltip("Base height offset for target visual above the ground.")]
    [SerializeField] private float baseHeightOffset = 0.15f;

    [Tooltip("Vertical bobbing amplitude (up and down distance).")]
    [SerializeField] private float bobHeight = 0.18f;

    [Tooltip("Speed of the floating / bobbing oscillation.")]
    [SerializeField] private float bobSpeed = 3.5f;

    [Header("Network Synchronization")]
    [Tooltip("Minimum distance change in meters required to trigger network synchronization of the target position.")]
    [SerializeField] private float targetPositionSyncThreshold = 0.25f;

    [Tooltip("Minimum time interval in seconds between target position network updates.")]
    [SerializeField] private float targetSyncInterval = 0.055f;

    [Tooltip("Interpolation speed for the target marker smoothly following network updates on remote clients.")]
    [SerializeField] private float markerFollowSpeed = 18f;

    private static readonly System.Collections.Generic.Dictionary<int, bool> surfaceLookupCache = new System.Collections.Generic.Dictionary<int, bool>(64);

    private readonly NetworkVariable<Vector3> netTargetPosition =
        new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );

    private readonly NetworkVariable<bool> netHasValidTarget =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner
        );

    private SaboteurCameraSwitcher cameraSwitcher;
    private NetworkPlayerRole playerRole;
    private SaboteurAbilityRestriction cachedRestriction;

    private GameObject targetMarker;
    private LineRenderer markerLineRenderer;
    private Renderer[] cachedMarkerRenderers;
    private MaterialPropertyBlock targetPropBlock;
    private Color lastAppliedColor = Color.clear;
    private Color currentActiveCursorColor = new Color(1f, 0.25f, 0.2f, 0.9f);

    private Vector3 currentTargetPosition;
    private bool hasValidTarget;
    private bool initialized;
    private Texture2D cursorTexture;

    private static readonly RaycastHit[] raycastHitBuffer = new RaycastHit[16];
    private Vector3 lastSyncedTargetPosition = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
    private bool lastSyncedHasValidTarget = false;
    private float lastTargetSyncTime = 0f;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        playerRole = GetComponent<NetworkPlayerRole>();

        if (IsOwner)
        {
            if (playerRole == null)
            {
                enabled = false;
                return;
            }

            playerRole.Role.OnValueChanged += OnRoleChanged;
            ApplyRole(playerRole.Role.Value);
        }
        else
        {

            CreateTargetMarker();
        }
    }

    public override void OnNetworkDespawn()
    {
        if (IsOwner && playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        surfaceLookupCache.Clear();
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
        if (targetMarker != null)
            return;

        if (targetPrefab != null)
        {
            targetMarker = Instantiate(targetPrefab);
            cachedMarkerRenderers = targetMarker.GetComponentsInChildren<Renderer>(true);
            lastAppliedColor = Color.clear;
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
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", outsideRestrictionColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", outsideRestrictionColor);
            markerLineRenderer.material = mat;
        }

        markerLineRenderer.startColor = outsideRestrictionColor;
        markerLineRenderer.endColor = outsideRestrictionColor;

        float angleStep = 360f / 32;
        for (int i = 0; i <= 32; i++)
        {
            float rad = Mathf.Deg2Rad * (i * angleStep);
            float x = Mathf.Cos(rad) * groundMarkerRadius;
            float z = Mathf.Sin(rad) * groundMarkerRadius;
            markerLineRenderer.SetPosition(i, new Vector3(x, 0.05f, z));
        }

        cachedMarkerRenderers = targetMarker.GetComponentsInChildren<Renderer>(true);
        lastAppliedColor = Color.clear;
        targetMarker.SetActive(false);
    }

    private void CreateCursorTexture()
    {
        int size = 32;
        cursorTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color clear = new Color(0, 0, 0, 0);
        Color fill = Color.white;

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
                cursorTexture.SetPixel(mid, i, fill);
                cursorTexture.SetPixel(i, mid, fill);
            }
        }

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                cursorTexture.SetPixel(mid + x, mid + y, fill);
            }
        }

        int bSize = 6;
        for (int i = 0; i < bSize; i++)
        {
            cursorTexture.SetPixel(4 + i, 4, fill);
            cursorTexture.SetPixel(4, 4 + i, fill);

            cursorTexture.SetPixel(size - 5 - i, 4, fill);
            cursorTexture.SetPixel(size - 5, 4 + i, fill);

            cursorTexture.SetPixel(4 + i, size - 5, fill);
            cursorTexture.SetPixel(4, size - 5 - i, fill);

            cursorTexture.SetPixel(size - 5 - i, size - 5, fill);
            cursorTexture.SetPixel(size - 5, size - 5 - i, fill);
        }

        cursorTexture.Apply();
    }

    private bool IsTargetInRestrictionZone(Vector3 targetPos)
    {
        if (cachedRestriction == null)
        {
            cachedRestriction = GetComponent<SaboteurAbilityRestriction>() ?? FindFirstObjectByType<SaboteurAbilityRestriction>();
        }

        if (cachedRestriction != null)
        {
            return cachedRestriction.IsTargetInsideDenialRadius(targetPos);
        }

        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        for (int i = 0; i < allRoles.Length; i++)
        {
            if (allRoles[i] != null && allRoles[i].IsRunner())
            {
                Vector3 runnerPos = allRoles[i].transform.position;
                float dx = targetPos.x - runnerPos.x;
                float dz = targetPos.z - runnerPos.z;
                return (dx * dx + dz * dz) <= (10f * 10f);
            }
        }

        return false;
    }

    private void ApplyTargetColor(Color color)
    {
        if (targetMarker == null) return;

        if (color == lastAppliedColor) return;
        lastAppliedColor = color;

        if (targetPropBlock == null) targetPropBlock = new MaterialPropertyBlock();

        if (cachedMarkerRenderers == null || cachedMarkerRenderers.Length == 0)
        {
            cachedMarkerRenderers = targetMarker.GetComponentsInChildren<Renderer>(true);
        }

        for (int i = 0; i < cachedMarkerRenderers.Length; i++)
        {
            Renderer r = cachedMarkerRenderers[i];
            if (r == null) continue;

            if (r is LineRenderer lr)
            {
                lr.startColor = color;
                lr.endColor = color;
            }

            r.GetPropertyBlock(targetPropBlock);
            targetPropBlock.SetColor("_BaseColor", color);
            targetPropBlock.SetColor("_Color", color);
            targetPropBlock.SetColor("_EmissionColor", color * 1.5f);
            r.SetPropertyBlock(targetPropBlock);

            if (r.materials != null)
            {
                for (int m = 0; m < r.materials.Length; m++)
                {
                    Material mat = r.materials[m];
                    if (mat != null)
                    {
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 1.5f);
                    }
                }
            }
        }
    }

    private void Update()
    {
        if (IsOwner)
        {
            if (!initialized)
                return;

            if (playerRole != null && playerRole.IsSaboteur())
            {
                if (Cursor.lockState != CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.None;
                }
                if (!Cursor.visible)
                {
                    Cursor.visible = true;
                }
            }

            UpdateOwnerTarget();
        }
        else
        {
            UpdateNonOwnerTargetVisual();
        }
    }

    private void UpdateOwnerTarget()
    {
        if (cameraSwitcher == null)
        {
            cameraSwitcher = FindFirstObjectByType<SaboteurCameraSwitcher>();
        }

        Camera currentCamera = cameraSwitcher != null ? cameraSwitcher.CurrentCamera : null;

        if (currentCamera == null || Mouse.current == null)
        {
            HideTargetMarker();
            hasValidTarget = false;
            SyncTargetNetworkState(Vector3.zero, false);
            return;
        }

        Ray ray = currentCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        int hitCount = Physics.RaycastNonAlloc(ray, raycastHitBuffer, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (hitCount > 0)
        {
            float closestDistance = float.MaxValue;
            RaycastHit closestHit = default;
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = raycastHitBuffer[i];
                Collider col = hit.collider;
                if (col == null) continue;

                int colId = col.GetInstanceID();
                if (!surfaceLookupCache.TryGetValue(colId, out bool isTargetSurface))
                {
                    isTargetSurface = col.GetComponentInParent<SaboteurTargetSurface>() != null;
                    surfaceLookupCache[colId] = isTargetSurface;
                }

                if (!isTargetSurface)
                    continue;

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closestHit = hit;
                    found = true;
                }
            }

            if (found)
            {
                currentTargetPosition = closestHit.point;
                hasValidTarget = true;

                bool isInside = IsTargetInRestrictionZone(currentTargetPosition);

                Color currentColor = isInside ? insideRestrictionColor : outsideRestrictionColor;
                currentActiveCursorColor = currentColor;

                if (targetMarker != null)
                {
                    if (!targetMarker.activeSelf)
                    {
                        targetMarker.SetActive(true);
                    }

                    float bob = baseHeightOffset + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
                    targetMarker.transform.position = closestHit.point + Vector3.up * bob;

                    float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.05f;
                    targetMarker.transform.localScale = Vector3.one * pulse;

                    ApplyTargetColor(currentColor);
                }

                SyncTargetNetworkState(currentTargetPosition, true);
            }
            else
            {
                HideTargetMarker();
                hasValidTarget = false;
                SyncTargetNetworkState(Vector3.zero, false);
            }
        }
        else
        {
            HideTargetMarker();
            hasValidTarget = false;
            SyncTargetNetworkState(Vector3.zero, false);
        }
    }

    private void SyncTargetNetworkState(Vector3 targetPos, bool isValid)
    {
        if (!IsSpawned || !IsOwner)
            return;

        bool stateChanged = (isValid != lastSyncedHasValidTarget);
        bool timeElapsed = (Time.time - lastTargetSyncTime) >= targetSyncInterval;
        bool posChanged = isValid && timeElapsed && Vector3.Distance(targetPos, lastSyncedTargetPosition) >= targetPositionSyncThreshold;

        if (stateChanged || posChanged)
        {
            netTargetPosition.Value = targetPos;
            netHasValidTarget.Value = isValid;

            lastSyncedTargetPosition = targetPos;
            lastSyncedHasValidTarget = isValid;
            lastTargetSyncTime = Time.time;
        }
    }

    private void UpdateNonOwnerTargetVisual()
    {
        if (targetMarker == null)
        {
            CreateTargetMarker();
            if (targetMarker == null)
                return;
        }

        bool valid = netHasValidTarget.Value;
        if (valid)
        {
            Vector3 targetPos = netTargetPosition.Value;
            bool isInside = IsTargetInRestrictionZone(targetPos);

            Color runnerColor = isInside ? outsideRestrictionColor : insideRestrictionColor;

            float bob = baseHeightOffset + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            Vector3 targetBobPos = targetPos + Vector3.up * bob;

            if (!targetMarker.activeSelf)
            {
                targetMarker.SetActive(true);
                targetMarker.transform.position = targetBobPos;
            }
            else
            {
                targetMarker.transform.position = Vector3.Lerp(
                    targetMarker.transform.position,
                    targetBobPos,
                    Time.deltaTime * markerFollowSpeed
                );
            }

            float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.05f;
            targetMarker.transform.localScale = Vector3.one * pulse;

            ApplyTargetColor(runnerColor);
        }
        else
        {
            if (targetMarker.activeSelf)
            {
                targetMarker.SetActive(false);
            }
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
        GUI.color = hasValidTarget ? currentActiveCursorColor : new Color(currentActiveCursorColor.r, currentActiveCursorColor.g, currentActiveCursorColor.b, 0.4f);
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

        cachedMarkerRenderers = null;
        lastAppliedColor = Color.clear;
    }

    public Vector3 GetTargetPosition()
    {
        return IsOwner ? currentTargetPosition : netTargetPosition.Value;
    }
}
