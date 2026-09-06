using UnityEngine;

/// <summary>
/// Configures Laboon's travel in the Water Rescue Scene between two custom Transform points.
/// Allows setting a start point, end point, and custom Laboon prefab.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Water Rescue Scene Laboon Path")]
public class WaterRescueSceneLaboonPath : MonoBehaviour
{
    public static WaterRescueSceneLaboonPath Instance { get; private set; }

    [Header("Laboon Prefab")]
    [Tooltip("Prefab for Laboon in the Water Rescue scene. If not assigned, falls back to the manager or procedural whale.")]
    [SerializeField] private GameObject laboonPrefab;

    [Header("Path Transforms")]
    [Tooltip("Starting transform where Laboon begins its travel in the rescue scene.")]
    [SerializeField] private Transform startPoint;

    [Tooltip("Ending transform where Laboon travels towards in the rescue scene.")]
    [SerializeField] private Transform endPoint;

    [Header("Travel Settings")]
    [Tooltip("Duration in seconds for Laboon to travel between the two points.")]
    [SerializeField] private float travelDuration = 2.5f;

    [Tooltip("Vertical Y offset applied to travel trajectory (negative values lower Laboon deeper into ocean).")]
    [SerializeField] private float verticalOffset = 0f;

    [Tooltip("Vertical arc height in meters added to the trajectory (0 for straight line).")]
    [SerializeField] private float arcHeight = 0f;

    [Tooltip("Whether Laboon automatically turns to face its travel direction.")]
    [SerializeField] private bool faceMovementDirection = true;

    [Header("Audio")]
    [Tooltip("Whether to play Laboon's whale call sound at the start of travel.")]
    [SerializeField] private bool playWhaleCall = true;

    public Transform StartPoint => startPoint;
    public Transform EndPoint => endPoint;
    public GameObject LaboonPrefab => laboonPrefab;
    public float TravelDuration => travelDuration;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        AutoFindPointsIfNull();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnValidate()
    {
        AutoFindPointsIfNull();
    }

    public void AutoFindPointsIfNull()
    {
        if (startPoint == null)
        {
            Transform sp = transform.Find("LaboonStartPoint") ?? transform.Find("LaboonStart");
            if (sp != null) startPoint = sp;
        }

        if (endPoint == null)
        {
            Transform ep = transform.Find("LaboonEndPoint") ?? transform.Find("LaboonEnd");
            if (ep != null) endPoint = ep;
        }
    }

    /// <summary>
    /// Spawns Laboon and plays its travel animation from startPoint to endPoint.
    /// </summary>
    public GameObject PlayTravel(float overrideDuration = -1f, GameObject overridePrefab = null)
    {
        AutoFindPointsIfNull();

        if (startPoint == null || endPoint == null)
        {
            CreateDefaultPoints();
        }

        if (startPoint == null || endPoint == null)
        {
            Debug.LogWarning("[WaterRescueSceneLaboonPath] Cannot play travel: Start or End transform could not be created!");
            return null;
        }

        float duration = overrideDuration > 0f ? overrideDuration : travelDuration;
        GameObject prefabToUse = laboonPrefab != null ? laboonPrefab : overridePrefab;

        Vector3 startPos = startPoint.position + Vector3.up * verticalOffset;
        Vector3 endPos = endPoint.position + Vector3.up * verticalOffset;

        return LaboonTravelVisual.SpawnAndTravel(
            prefabToUse,
            startPos,
            endPos,
            duration,
            arcHeight,
            faceMovementDirection,
            playWhaleCall
        );
    }

    [ContextMenu("Create Default Start and End Child Points")]
    public void CreateDefaultPoints()
    {
        if (startPoint == null)
        {
            GameObject sp = new GameObject("LaboonStartPoint");
            sp.transform.SetParent(transform, false);
            sp.transform.localPosition = new Vector3(-12f, -4f, 15f);
            startPoint = sp.transform;
        }

        if (endPoint == null)
        {
            GameObject ep = new GameObject("LaboonEndPoint");
            ep.transform.SetParent(transform, false);
            ep.transform.localPosition = new Vector3(12f, -8f, -5f);
            endPoint = ep.transform;
        }
    }

    private void OnDrawGizmos()
    {
        if (startPoint == null || endPoint == null)
            return;

        // Draw start point in green
        Gizmos.color = new Color(0.2f, 1.0f, 0.3f, 0.85f);
        Gizmos.DrawWireSphere(startPoint.position, 1.2f);
        Gizmos.DrawRay(startPoint.position, (endPoint.position - startPoint.position).normalized * 2.5f);

        // Draw end point in red
        Gizmos.color = new Color(1.0f, 0.3f, 0.3f, 0.85f);
        Gizmos.DrawWireSphere(endPoint.position, 1.2f);

        // Draw trajectory path in cyan
        Gizmos.color = Color.cyan;
        if (arcHeight > 0.01f)
        {
            Vector3 prev = startPoint.position;
            int segments = 24;
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 curr = Vector3.Lerp(startPoint.position, endPoint.position, t);
                curr.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                Gizmos.DrawLine(prev, curr);
                prev = curr;
            }
        }
        else
        {
            Gizmos.DrawLine(startPoint.position, endPoint.position);
        }
    }
}
