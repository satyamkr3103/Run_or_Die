using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Seagull Drop Point")]
public class SeagullDropPoint : MonoBehaviour
{
    [Header("Drop Point Configuration")]
    [SerializeField] private string pointId = "SeagullDropPoint";
    [SerializeField] private float dropHeightOffset = 0.35f;
    [SerializeField] private float priority = 1.0f;

    [Header("Raycast Validation Settings")]
    [SerializeField] private float maxGroundRayDistance = 15.0f;
    [SerializeField] private float waterLevelThreshold = -0.5f;

    private static readonly List<SeagullDropPoint> registeredPoints = new List<SeagullDropPoint>();
    private static readonly RaycastHit[] groundHitResults = new RaycastHit[8];

    public static IReadOnlyList<SeagullDropPoint> AllDropPoints => registeredPoints;
    public string PointId => pointId;
    public float Priority => priority;

    private void Awake()
    {
        if (string.IsNullOrEmpty(pointId))
        {
            pointId = gameObject.name;
        }
        RegisterPoint();
    }

    private void OnEnable()
    {
        RegisterPoint();
    }

    private void OnDisable()
    {
        UnregisterPoint();
    }

    private void OnDestroy()
    {
        UnregisterPoint();
    }

    private void RegisterPoint()
    {
        if (!registeredPoints.Contains(this))
        {
            registeredPoints.Add(this);
        }
    }

    private void UnregisterPoint()
    {
        registeredPoints.Remove(this);
    }

    public bool ValidateGround(out Vector3 safeGroundPosition)
    {
        safeGroundPosition = transform.position;
        Vector3 rayStart = transform.position + Vector3.up * 1.5f;

        int hitCount = Physics.RaycastNonAlloc(
            rayStart,
            Vector3.down,
            groundHitResults,
            maxGroundRayDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        if (hitCount > 0)
        {
            float closestDistance = float.MaxValue;
            RaycastHit closestHit = default;
            bool foundValid = false;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = groundHitResults[i];
                if (hit.collider == null) continue;

                if (hit.collider.GetComponentInParent<WaterDeathTrigger>() != null ||
                    hit.collider.GetComponentInParent<WaterBubblePassThrough>() != null)
                {
                    continue;
                }

                if (hit.point.y <= waterLevelThreshold)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closestHit = hit;
                    foundValid = true;
                }
            }

            if (foundValid)
            {
                safeGroundPosition = closestHit.point + Vector3.up * dropHeightOffset;
                return true;
            }
        }

        if (transform.position.y > waterLevelThreshold)
        {
            safeGroundPosition = transform.position + Vector3.up * dropHeightOffset;
            return true;
        }

        return false;
    }

    public static bool TrySelectBestDropPoint(
        Vector3 runnerPosition,
        Vector3 runnerForward,
        float minDistance,
        float maxDistance,
        out Vector3 selectedPosition,
        out int selectedIndex)
    {
        selectedPosition = Vector3.zero;
        selectedIndex = -1;

        if (registeredPoints.Count == 0)
        {
            return false;
        }

        float bestScore = float.MinValue;
        int bestIdx = -1;
        Vector3 bestPos = Vector3.zero;

        for (int i = 0; i < registeredPoints.Count; i++)
        {
            SeagullDropPoint point = registeredPoints[i];
            if (point == null) continue;

            if (!point.ValidateGround(out Vector3 groundPos))
            {
                continue;
            }

            Vector3 toPoint = groundPos - runnerPosition;
            toPoint.y = 0f;
            float dist = toPoint.magnitude;

            if (dist < minDistance || dist > maxDistance)
            {
                continue;
            }

            Vector3 dirToPoint = dist > 0.001f ? toPoint / dist : Vector3.forward;
            float forwardAlignment = Vector3.Dot(runnerForward, dirToPoint);

            float distScore = 1f - Mathf.Abs(dist - 20f) / maxDistance;
            float score = (distScore * 40f) + (forwardAlignment * 30f) + (point.Priority * 10f);

            if (score > bestScore)
            {
                bestScore = score;
                bestIdx = i;
                bestPos = groundPos;
            }
        }

        if (bestIdx >= 0)
        {
            selectedPosition = bestPos;
            selectedIndex = bestIdx;
            return true;
        }

        float nearestDist = float.MaxValue;
        for (int i = 0; i < registeredPoints.Count; i++)
        {
            SeagullDropPoint point = registeredPoints[i];
            if (point == null) continue;

            if (point.ValidateGround(out Vector3 groundPos))
            {
                float dist = Vector3.Distance(runnerPosition, groundPos);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    bestIdx = i;
                    bestPos = groundPos;
                }
            }
        }

        if (bestIdx >= 0)
        {
            selectedPosition = bestPos;
            selectedIndex = bestIdx;
            return true;
        }

        return false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * dropHeightOffset, 0.45f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.5f);
    }
}
