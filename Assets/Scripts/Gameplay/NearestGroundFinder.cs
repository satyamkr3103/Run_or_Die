using UnityEngine;

[AddComponentMenu("Gameplay/Nearest Ground Finder")]
public class NearestGroundFinder : MonoBehaviour
{
    public static NearestGroundFinder Instance { get; private set; }

    [Header("Search Radius & Rings (Mountain Platforms)")]
    [Tooltip("Maximum radius around the fall position to search for safe mountain platforms.")]
    [SerializeField] private float searchRadius = 50f;

    [Tooltip("Number of concentric search rings.")]
    [SerializeField] private int ringCount = 10;

    [Tooltip("Number of radial samples per ring.")]
    [SerializeField] private int samplesPerRing = 16;

    [Header("Raycast & Clearance")]
    [Tooltip("Height above fall position to cast raycasts downward.")]
    [SerializeField] private float raycastHeight = 100f;

    [Tooltip("Total downward raycast length.")]
    [SerializeField] private float raycastDistance = 150f;

    [Tooltip("Minimum slope (dot with up vector) required to be walkable (0.55 ~ mountain plateau / terrace).")]
    [SerializeField] private float minWalkableNormalY = 0.55f;

    [Tooltip("Runner capsule radius for clearance check.")]
    [SerializeField] private float clearanceRadius = 0.45f;

    [Tooltip("Runner capsule height for clearance check.")]
    [SerializeField] private float clearanceHeight = 1.8f;

    [Header("Layer Masks")]
    [SerializeField] private LayerMask groundLayerMask = ~0;
    [SerializeField] private LayerMask obstacleLayerMask = ~0;

    [Header("Optional Predefined Rescue Waypoints")]
    [Tooltip("Designated rescue landing points placed in the level.")]
    [SerializeField] private Transform[] predefinedRescuePoints;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public Vector3 FindNearestSafeGround(Vector3 fallPosition, float waterLevelY = float.MinValue, Transform fallbackPoint = null)
    {
        if (waterLevelY == float.MinValue)
        {
            waterLevelY = fallPosition.y;
        }

        if (predefinedRescuePoints != null && predefinedRescuePoints.Length > 0)
        {
            Transform bestPredefined = null;
            float bestPredefinedDistSqr = float.MaxValue;

            foreach (Transform pt in predefinedRescuePoints)
            {
                if (pt == null) continue;

                float distSqr = (pt.position - fallPosition).sqrMagnitude;
                if (distSqr < bestPredefinedDistSqr && HasCharacterClearance(pt.position))
                {
                    bestPredefinedDistSqr = distSqr;
                    bestPredefined = pt;
                }
            }

            if (bestPredefined != null && bestPredefinedDistSqr <= (searchRadius * searchRadius * 2.5f))
            {
                return bestPredefined.position;
            }
        }

        float bestDistSqr = float.MaxValue;
        Vector3 bestPlatformPoint = Vector3.zero;
        bool foundPlatform = false;

        GroundSurface[] groundSurfaces = FindObjectsByType<GroundSurface>(FindObjectsSortMode.None);
        foreach (GroundSurface gs in groundSurfaces)
        {
            if (gs == null) continue;
            if (gs.GetComponent<Terrain>() != null) continue;

            Collider[] colliders = gs.GetComponentsInChildren<Collider>();
            foreach (Collider col in colliders)
            {
                if (col == null || col.isTrigger) continue;

                Vector3 closest = GetSafeClosestPoint(col, fallPosition);
                if (closest.y <= waterLevelY + 1.5f) continue;

                float castY = Mathf.Max(closest.y + 10f, col.bounds.max.y + 5f);
                Vector3 rayStart = new Vector3(closest.x, castY, closest.z);
                float rayDist = castY - (waterLevelY - 1f);

                if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, rayDist, groundLayerMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.point.y > waterLevelY + 1.5f &&
                        (hit.normal.y >= minWalkableNormalY || hit.collider.GetComponentInParent<GroundSurface>() != null))
                    {
                        if (HasCharacterClearance(hit.point))
                        {
                            float horizDistSqr = (hit.point.x - fallPosition.x) * (hit.point.x - fallPosition.x) +
                                                 (hit.point.z - fallPosition.z) * (hit.point.z - fallPosition.z);

                            if (horizDistSqr <= searchRadius * searchRadius && horizDistSqr < bestDistSqr)
                            {
                                bestDistSqr = horizDistSqr;
                                bestPlatformPoint = hit.point;
                                foundPlatform = true;
                            }
                        }
                    }
                }
            }
        }

        if (foundPlatform)
        {
            return bestPlatformPoint;
        }

        Terrain terrain = Terrain.activeTerrain ?? FindFirstObjectByType<Terrain>();
        Vector3 terrainPos = terrain != null ? terrain.transform.position : Vector3.zero;
        Vector3 terrainSize = terrain != null ? terrain.terrainData.size : new Vector3(500f, 150f, 500f);
        float castStartY = terrain != null ? (terrainPos.y + terrainSize.y + 10f) : (fallPosition.y + raycastHeight);
        float totalCastDistance = Mathf.Max(castStartY - (waterLevelY - 2.0f), raycastDistance);

        for (int ring = 1; ring <= ringCount; ring++)
        {
            float currentRadius = (searchRadius / ringCount) * ring;

            for (int sample = 0; sample < samplesPerRing; sample++)
            {
                float angle = (360f / samplesPerRing) * sample * Mathf.Deg2Rad;
                float sampleX = fallPosition.x + Mathf.Cos(angle) * currentRadius;
                float sampleZ = fallPosition.z + Mathf.Sin(angle) * currentRadius;

                if (terrain != null &&
                    sampleX >= terrainPos.x && sampleX <= terrainPos.x + terrainSize.x &&
                    sampleZ >= terrainPos.z && sampleZ <= terrainPos.z + terrainSize.z)
                {
                    float terrainHeight = terrain.SampleHeight(new Vector3(sampleX, 0f, sampleZ)) + terrainPos.y;

                    if (terrainHeight > waterLevelY + 1.5f)
                    {
                        float normX = (sampleX - terrainPos.x) / terrainSize.x;
                        float normZ = (sampleZ - terrainPos.z) / terrainSize.z;
                        Vector3 normal = terrain.terrainData.GetInterpolatedNormal(normX, normZ);

                        if (normal.y >= minWalkableNormalY)
                        {
                            Vector3 candidatePoint = new Vector3(sampleX, terrainHeight, sampleZ);
                            if (HasCharacterClearance(candidatePoint))
                            {
                                return candidatePoint;
                            }
                        }
                    }
                }

                Vector3 rayOrigin = new Vector3(sampleX, castStartY, sampleZ);
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, totalCastDistance, groundLayerMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.point.y > waterLevelY + 1.5f)
                    {
                        bool isWalkable = hit.normal.y >= minWalkableNormalY || hit.collider.GetComponentInParent<GroundSurface>() != null;
                        if (isWalkable && HasCharacterClearance(hit.point))
                        {
                            return hit.point;
                        }
                    }
                }
            }
        }

        if (fallbackPoint != null)
        {
            return fallbackPoint.position;
        }

        if (GameManager.Instance != null && GameManager.Instance.GetRunnerSpawnPoint() != null)
        {
            return GameManager.Instance.GetRunnerSpawnPoint().position;
        }

        return fallPosition + Vector3.up * 5.0f;
    }

    private bool HasCharacterClearance(Vector3 groundPoint)
    {
        Vector3 bottom = groundPoint + Vector3.up * clearanceRadius;
        Vector3 top = groundPoint + Vector3.up * (clearanceHeight - clearanceRadius);

        Collider[] colliders = Physics.OverlapCapsule(bottom, top, clearanceRadius * 0.9f, obstacleLayerMask, QueryTriggerInteraction.Ignore);

        foreach (Collider col in colliders)
        {
            if (col.GetComponentInParent<GroundSurface>() != null)
                continue;

            return false;
        }

        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, searchRadius);

        if (predefinedRescuePoints != null)
        {
            Gizmos.color = Color.cyan;
            foreach (Transform pt in predefinedRescuePoints)
            {
                if (pt != null)
                {
                    Gizmos.DrawSphere(pt.position, 0.5f);
                    Gizmos.DrawLine(pt.position, pt.position + Vector3.up * 2f);
                }
            }
        }
    }

    private static Vector3 GetSafeClosestPoint(Collider col, Vector3 point)
    {
        if (col == null) return point;

        if (col is MeshCollider mc && !mc.convex)
        {
            return col.bounds.ClosestPoint(point);
        }

        if (col is TerrainCollider)
        {
            return col.bounds.ClosestPoint(point);
        }

        return col.ClosestPoint(point);
    }
}
