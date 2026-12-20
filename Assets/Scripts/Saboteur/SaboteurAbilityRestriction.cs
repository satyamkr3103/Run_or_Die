using UnityEngine;
using Unity.Netcode;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public class SaboteurAbilityRestriction : NetworkBehaviour
{
    [Header("Ability Denial Radius")]
    [Tooltip("Radius around the Runner where Saboteur abilities are blocked.")]
    [SerializeField] private float abilityDisableRadius = 10f;

    [Tooltip("World-space visual for the denial radius (DecalProjector or Mesh). Can be a Scene object or a Prefab asset. Only rendered for the Saboteur.")]
    [SerializeField] private Transform abilityDisableRadiusVisual;

    [Header("3D VFX Settings (Optional / Combined)")]
    [Tooltip("Optional 3D VFX prefab (e.g. Aura Yellow VFX) to instantiate alongside or as part of the restriction visual.")]
    [SerializeField] private GameObject restrictionVFXPrefab;

    [Tooltip("Vertical height offset for the 3D VFX above the ground.")]
    [SerializeField] private float vfxHeightOffset = 0.05f;

    [Tooltip("Scale multiplier for the 3D VFX to fit inside the restriction zone.")]
    [SerializeField] private float vfxScaleMultiplier = 1.0f;

    [Tooltip("Base diameter of the 3D VFX at scale 1 (used to scale VFX with radius).")]
    [SerializeField] private float baseVFXDiameter = 20f;

    [Header("Decal Projector Settings (Auto-Detected)")]
    [Tooltip("Vertical offset above the ground surface under the Runner to place the Decal Projector.")]
    [SerializeField] private float decalHeightOffset = 0.15f;

    [Tooltip("Projection depth of the Decal Projector downward.")]
    [SerializeField] private float projectionDepth = 1.5f;

    [Header("Visual Scale Settings")]
    [Tooltip("Visual size multiplier for the Decal Projector (or mesh). Adjust this in the Inspector to scale the projected circle independently from the gameplay restriction radius.")]
    [SerializeField] private float radiusVisualScaleMultiplier = 1f;

    [Tooltip("Base diameter of the underlying visual mesh at scale 1 (Fallback for 3D meshes).")]
    [SerializeField] private float baseMeshDiameter = 10f;

    [Header("Restriction Visual Display Settings")]
    [Tooltip("Whether to hide the restriction visual during Water Rescue.")]
    [SerializeField] private bool disableDuringWaterRescue = true;

    [Tooltip("Whether to hide the restriction visual when the Runner is dead/eliminated.")]
    [SerializeField] private bool disableWhenDead = true;

    [Tooltip("Whether to hide the restriction visual when the match is not in Playing state (e.g. countdown, lobby, result screen).")]
    [SerializeField] private bool disableWhenGameNotPlaying = true;

    [Tooltip("Whether to hide the restriction visual when no valid ground is beneath the Runner.")]
    [SerializeField] private bool disableWhenNoGround = true;

    [Tooltip("Whether to hide the restriction visual when the Runner is over a water surface.")]
    [SerializeField] private bool disableWhenOverWater = true;

    [Tooltip("Whether to hide the restriction visual when the Runner is airborne beyond maxAirborneGroundDistance (e.g. jumping high, mid-air knockback, grappling).")]
    [SerializeField] private bool disableWhenAirborne = true;

    [Tooltip("Maximum allowed vertical distance between the Runner and the ground before hiding the visual.")]
    [SerializeField] private float maxAirborneGroundDistance = 2.8f;

    [Tooltip("Layer mask for valid ground surfaces under the Runner. Excludes triggers and non-ground layers.")]
    [SerializeField] private LayerMask groundLayerMask = ~0;

    private Transform cachedRunnerTransform;
    private NetworkPlayerRole playerRole;
    private PlayerHealth cachedPlayerHealth;
    private DecalProjector cachedDecalProjector;
    private GameObject spawnedVisualInstance;
    private GameObject spawnedVFXInstance;
    private Transform cachedChildVFXTransform;

    public float AbilityDisableRadius
    {
        get => abilityDisableRadius;
        set
        {
            abilityDisableRadius = value;
            UpdateVisualScale();
        }
    }

    public Transform AbilityDisableRadiusVisual
    {
        get => abilityDisableRadiusVisual;
        set
        {
            if (spawnedVisualInstance != null)
            {
                Destroy(spawnedVisualInstance);
                spawnedVisualInstance = null;
            }
            abilityDisableRadiusVisual = value;
            cachedDecalProjector = null;
            cachedChildVFXTransform = null;
            CacheDecalProjector();
            UpdateVisualScale();
        }
    }

    public GameObject RestrictionVFXPrefab
    {
        get => restrictionVFXPrefab;
        set
        {
            if (spawnedVFXInstance != null)
            {
                Destroy(spawnedVFXInstance);
                spawnedVFXInstance = null;
            }
            restrictionVFXPrefab = value;
            cachedChildVFXTransform = null;
            UpdateVisualScale();
        }
    }

    public float RadiusVisualScaleMultiplier
    {
        get => radiusVisualScaleMultiplier;
        set
        {
            radiusVisualScaleMultiplier = value;
            UpdateVisualScale();
        }
    }

    private void Awake()
    {
        playerRole = GetComponent<NetworkPlayerRole>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged += OnRoleChanged;
        }

        UpdateVisualVisibility();
    }

    public override void OnNetworkDespawn()
    {
        if (playerRole != null)
        {
            playerRole.Role.OnValueChanged -= OnRoleChanged;
        }

        HideVisual();
        base.OnNetworkDespawn();
    }

    private void OnDisable()
    {
        HideVisual();
    }

    public override void OnDestroy()
    {
        if (spawnedVisualInstance != null)
        {
            Destroy(spawnedVisualInstance);
            spawnedVisualInstance = null;
        }

        if (spawnedVFXInstance != null)
        {
            Destroy(spawnedVFXInstance);
            spawnedVFXInstance = null;
        }

        base.OnDestroy();
    }

    private void OnRoleChanged(PlayerRole oldRole, PlayerRole newRole)
    {
        UpdateVisualVisibility();
    }

    private void Update()
    {
        UpdateVisual();
    }

    private Transform GetActiveVisualTransform()
    {
        if (abilityDisableRadiusVisual == null)
            return null;

        if (!abilityDisableRadiusVisual.gameObject.scene.IsValid())
        {
            if (spawnedVisualInstance == null)
            {
                spawnedVisualInstance = Instantiate(abilityDisableRadiusVisual.gameObject);
                spawnedVisualInstance.name = "RestrictionVisual_Instance";
                cachedDecalProjector = null;
                cachedChildVFXTransform = null;
            }
            return spawnedVisualInstance.transform;
        }

        return abilityDisableRadiusVisual;
    }

    private Transform GetActiveVFXTransform()
    {

        if (restrictionVFXPrefab != null)
        {
            if (!restrictionVFXPrefab.scene.IsValid())
            {
                if (spawnedVFXInstance == null)
                {
                    spawnedVFXInstance = Instantiate(restrictionVFXPrefab);
                    spawnedVFXInstance.name = "RestrictionVFX_Instance";
                }
                return spawnedVFXInstance.transform;
            }
            return restrictionVFXPrefab.transform;
        }

        if (cachedChildVFXTransform != null)
        {
            return cachedChildVFXTransform;
        }

        Transform activeVisual = GetActiveVisualTransform();
        if (activeVisual != null)
        {
            var ve = activeVisual.GetComponentInChildren<UnityEngine.VFX.VisualEffect>(true);
            if (ve != null)
            {
                cachedChildVFXTransform = ve.transform;
                return cachedChildVFXTransform;
            }

            var ps = activeVisual.GetComponentInChildren<ParticleSystem>(true);
            if (ps != null)
            {
                cachedChildVFXTransform = ps.transform;
                return cachedChildVFXTransform;
            }
        }

        return null;
    }

    private void CacheDecalProjector()
    {
        Transform activeVisual = GetActiveVisualTransform();
        if (activeVisual != null)
        {
            cachedDecalProjector = activeVisual.GetComponent<DecalProjector>();
            if (cachedDecalProjector == null)
            {
                cachedDecalProjector = activeVisual.GetComponentInChildren<DecalProjector>(true);
            }
        }
        else
        {
            cachedDecalProjector = null;
        }
    }

    public bool IsTargetInsideDenialRadius(Vector3 targetPosition)
    {
        Transform runner = GetRunnerTransform();
        if (runner == null)
            return false;

        Vector3 runnerPos = runner.position;
        float dx = targetPosition.x - runnerPos.x;
        float dz = targetPosition.z - runnerPos.z;
        float sqrDist = dx * dx + dz * dz;

        return sqrDist <= (abilityDisableRadius * abilityDisableRadius);
    }

    public bool IsSaboteurInsideDenialRadius()
    {
        return IsTargetInsideDenialRadius(transform.position);
    }

    private float lastRunnerSearchTime = 0f;

    public Transform GetRunnerTransform()
    {
        if (cachedRunnerTransform != null && cachedRunnerTransform.gameObject.activeInHierarchy)
        {
            return cachedRunnerTransform;
        }

        if (Time.time - lastRunnerSearchTime < 0.25f)
        {
            return cachedRunnerTransform;
        }

        lastRunnerSearchTime = Time.time;
        NetworkPlayerRole[] allRoles = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        for (int i = 0; i < allRoles.Length; i++)
        {
            if (allRoles[i] != null && allRoles[i].IsRunner())
            {
                cachedRunnerTransform = allRoles[i].transform;
                return cachedRunnerTransform;
            }
        }

        return null;
    }

    private const uint DEFAULT_LIGHTING_LAYER = 1u << 0;
    private const uint DECAL_RECEIVER_LAYER = 1u << 1;

    private static readonly Collider[] environmentOverlapBuffer = new Collider[64];
    private float lastEnvironmentLayerCheck = -10f;
    private Transform lastProcessedRunner = null;

    private static readonly RaycastHit[] groundRaycastHits = new RaycastHit[16];

    public bool ShouldShowRestrictionVisual(out Vector3 groundPosition)
    {
        groundPosition = Vector3.zero;

        if (!IsLocalSaboteur())
        {
            return false;
        }

        Transform runner = GetRunnerTransform();
        if (runner == null || !runner.gameObject.activeInHierarchy)
        {
            return false;
        }

        if (disableWhenGameNotPlaying && GameManager.Instance != null && !GameManager.Instance.IsPlaying())
        {
            return false;
        }

        if (disableDuringWaterRescue && WaterRescueManager.Instance != null &&
            (WaterRescueManager.Instance.IsRescueActive || WaterRescueManager.Instance.CurrentState != WaterRescueState.None))
        {
            return false;
        }

        if (disableWhenDead)
        {
            if (cachedPlayerHealth == null || cachedPlayerHealth.transform != runner)
            {
                cachedPlayerHealth = runner.GetComponent<PlayerHealth>() ?? runner.GetComponentInParent<PlayerHealth>();
            }

            if (cachedPlayerHealth != null && cachedPlayerHealth.GetCurrentHealth() <= 0f)
            {
                return false;
            }
        }

        if (disableWhenNoGround || disableWhenOverWater || disableWhenAirborne)
        {
            if (!TryFindValidGround(runner, out groundPosition))
            {
                return false;
            }
        }
        else
        {
            groundPosition = runner.position;
        }

        return true;
    }

    private bool TryFindValidGround(Transform runner, out Vector3 groundPosition)
    {
        groundPosition = Vector3.zero;
        if (runner == null)
            return false;

        Vector3 runnerPos = runner.position;
        Vector3 rayStart = runnerPos + Vector3.up * 0.5f;
        float maxCastDist = (disableWhenAirborne ? maxAirborneGroundDistance : 10f) + 0.5f;

        int waterLayer = LayerMask.NameToLayer("Water");

        int hitCount = Physics.RaycastNonAlloc(
            rayStart,
            Vector3.down,
            groundRaycastHits,
            maxCastDist,
            groundLayerMask,
            QueryTriggerInteraction.Ignore
        );

        if (hitCount == 0)
        {
            return false;
        }

        float closestDist = float.MaxValue;
        RaycastHit closestHit = default;
        bool foundValid = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = groundRaycastHits[i];
            Collider col = hit.collider;
            if (col == null) continue;

            if (col.transform.IsChildOf(runner) || col.transform == runner)
                continue;

            if (col.isTrigger)
                continue;

            if (disableWhenOverWater)
            {
                if ((waterLayer != -1 && col.gameObject.layer == waterLayer) ||
                    col.CompareTag("Water") ||
                    col.GetComponentInParent<WaterDeathTrigger>() != null)
                {
                    continue;
                }
            }

            if (hit.distance < closestDist)
            {
                closestDist = hit.distance;
                closestHit = hit;
                foundValid = true;
            }
        }

        if (!foundValid)
        {
            return false;
        }

        float heightAboveGround = runnerPos.y - closestHit.point.y;
        if (disableWhenAirborne && (heightAboveGround > maxAirborneGroundDistance || heightAboveGround < -0.5f))
        {
            return false;
        }

        groundPosition = closestHit.point;
        return true;
    }

    private void UpdateVisual()
    {
        if (abilityDisableRadiusVisual == null && restrictionVFXPrefab == null)
            return;

        if (!ShouldShowRestrictionVisual(out Vector3 groundPosition))
        {
            HideVisual();
            return;
        }

        Transform runner = GetRunnerTransform();
        if (runner == null)
        {
            HideVisual();
            return;
        }

        Transform activeVisual = GetActiveVisualTransform();
        Transform activeVFX = GetActiveVFXTransform();

        if (activeVisual != null && !activeVisual.gameObject.activeSelf)
        {
            activeVisual.gameObject.SetActive(true);
        }

        if (activeVFX != null && !activeVFX.gameObject.activeSelf)
        {
            activeVFX.gameObject.SetActive(true);
        }

        if (cachedDecalProjector == null)
        {
            CacheDecalProjector();
        }

        Vector3 runnerPos = runner.position;
        float groundY = groundPosition.y;

        PreserveRunnerLightingAndExcludeDecal(runner);

        EnableDecalReceiverOnEnvironment(runner);

        if (activeVisual != null)
        {
            if (cachedDecalProjector != null)
            {
                cachedDecalProjector.renderingLayerMask = DECAL_RECEIVER_LAYER;

                if (cachedDecalProjector.transform != activeVisual)
                {
                    activeVisual.position = new Vector3(runnerPos.x, groundY, runnerPos.z);
                    activeVisual.rotation = Quaternion.identity;
                    cachedDecalProjector.transform.localPosition = new Vector3(0f, decalHeightOffset, 0f);
                    cachedDecalProjector.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
                else
                {
                    activeVisual.position = new Vector3(runnerPos.x, groundY + decalHeightOffset, runnerPos.z);
                    activeVisual.rotation = Quaternion.Euler(90f, 0f, 0f);
                }
            }
            else
            {

                activeVisual.position = new Vector3(runnerPos.x, groundY + 0.15f, runnerPos.z);
                activeVisual.rotation = Quaternion.identity;
            }
        }

        if (activeVFX != null && activeVFX != activeVisual)
        {
            if (activeVFX.parent == activeVisual)
            {
                activeVFX.localPosition = new Vector3(0f, vfxHeightOffset, 0f);
                activeVFX.localRotation = Quaternion.identity;
            }
            else
            {
                activeVFX.position = new Vector3(runnerPos.x, groundY + vfxHeightOffset, runnerPos.z);
                activeVFX.rotation = Quaternion.identity;
            }
        }

        UpdateVisualScale();
    }

    private void PreserveRunnerLightingAndExcludeDecal(Transform runner)
    {
        if (runner == null)
            return;

        if (lastProcessedRunner == runner && Time.frameCount % 60 != 0)
            return;

        lastProcessedRunner = runner;
        Renderer[] renderers = runner.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {

                renderers[i].renderingLayerMask = (renderers[i].renderingLayerMask | DEFAULT_LIGHTING_LAYER) & ~DECAL_RECEIVER_LAYER;
            }
        }
    }

    private void EnableDecalReceiverOnEnvironment(Transform runner)
    {
        if (runner == null)
            return;

        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains != null)
        {
            for (int t = 0; t < terrains.Length; t++)
            {
                if (terrains[t] != null && (terrains[t].renderingLayerMask & DECAL_RECEIVER_LAYER) == 0)
                {
                    terrains[t].renderingLayerMask |= DECAL_RECEIVER_LAYER;
                }
            }
        }

        if (Time.time - lastEnvironmentLayerCheck >= 0.5f)
        {
            lastEnvironmentLayerCheck = Time.time;
            int count = Physics.OverlapSphereNonAlloc(
                runner.position,
                abilityDisableRadius + 5f,
                environmentOverlapBuffer,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < count; i++)
            {
                Collider col = environmentOverlapBuffer[i];
                if (col == null) continue;

                if (col.transform.IsChildOf(runner) || col.transform == runner)
                    continue;

                Renderer r = col.GetComponent<Renderer>();
                if (r != null && (r.renderingLayerMask & DECAL_RECEIVER_LAYER) == 0)
                {
                    r.renderingLayerMask |= DECAL_RECEIVER_LAYER;
                }
            }
        }
    }

    private void UpdateVisualScale()
    {
        Transform activeVisual = GetActiveVisualTransform();
        Transform activeVFX = GetActiveVFXTransform();

        float targetDiameter = abilityDisableRadius * 2f * Mathf.Max(radiusVisualScaleMultiplier, 0.01f);

        if (cachedDecalProjector == null)
        {
            CacheDecalProjector();
        }

        if (cachedDecalProjector != null)
        {
            float depth = projectionDepth > 0.1f ? projectionDepth : 1.5f;
            cachedDecalProjector.size = new Vector3(targetDiameter, targetDiameter, depth);
        }
        else if (activeVisual != null)
        {

            float baseDiameter = baseMeshDiameter > 0.001f ? baseMeshDiameter : 1f;
            float finalScale = (targetDiameter / baseDiameter);
            activeVisual.localScale = new Vector3(finalScale, 1f, finalScale);
        }

        if (activeVFX != null)
        {
            float baseVFX = baseVFXDiameter > 0.001f ? baseVFXDiameter : 20f;
            float vfxScale = (targetDiameter / baseVFX) * vfxScaleMultiplier;
            activeVFX.localScale = new Vector3(vfxScale, vfxScale, vfxScale);
        }
    }

    private void UpdateVisualVisibility()
    {
        if (abilityDisableRadiusVisual == null && restrictionVFXPrefab == null)
            return;

        if (ShouldShowRestrictionVisual(out Vector3 groundPosition))
        {
            Transform activeVisual = GetActiveVisualTransform();
            if (activeVisual != null)
            {
                activeVisual.gameObject.SetActive(true);
            }

            Transform activeVFX = GetActiveVFXTransform();
            if (activeVFX != null)
            {
                activeVFX.gameObject.SetActive(true);
            }

            UpdateVisualScale();
        }
        else
        {
            HideVisual();
        }
    }

    private void HideVisual()
    {
        if (spawnedVisualInstance != null && spawnedVisualInstance.activeSelf)
        {
            spawnedVisualInstance.SetActive(false);
        }

        if (spawnedVFXInstance != null && spawnedVFXInstance.activeSelf)
        {
            spawnedVFXInstance.SetActive(false);
        }

        if (abilityDisableRadiusVisual != null && abilityDisableRadiusVisual.gameObject.scene.IsValid() && abilityDisableRadiusVisual.gameObject.activeSelf)
        {
            abilityDisableRadiusVisual.gameObject.SetActive(false);
        }
    }

    private bool IsLocalSaboteur()
    {
        if (playerRole == null)
        {
            playerRole = GetComponent<NetworkPlayerRole>();
        }

        if (!IsSpawned)
        {
            return playerRole != null && playerRole.IsSaboteur();
        }

        if (!IsOwner)
            return false;

        return playerRole != null && playerRole.IsSaboteur();
    }
}
