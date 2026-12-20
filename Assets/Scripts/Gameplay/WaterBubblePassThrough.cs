using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Water Bubble Pass Through")]
public class WaterBubblePassThrough : MonoBehaviour
{
    private static readonly List<Transform> registeredPlayers = new List<Transform>();

    [Header("Bubble Geometry")]
    [Tooltip("Radius of the giant water bubble sphere in world units. If 0, auto-calculates from Mesh/Collider/Transform.")]
    [SerializeField] private float bubbleRadius = 0f;

    [Tooltip("Center offset relative to this GameObject's transform.")]
    [SerializeField] private Vector3 centerOffset = Vector3.zero;

    [Header("Splash & Droplet Particles")]
    [Tooltip("Particle system prefab spawned when crossing the bubble surface.")]
    [SerializeField] private GameObject splashPrefab;

    [Tooltip("Scale multiplier for the spawned splash instance.")]
    [SerializeField] private float splashScale = 1.0f;

    [Tooltip("Seconds before the spawned splash instance is destroyed.")]
    [SerializeField] private float splashLifetime = 2.5f;

    [Header("Audio Feedback")]
    [Tooltip("Optional custom splash clip. If null, falls back to GameAudio.PlayWaterSplash().")]
    [SerializeField] private AudioClip splashAudioClip;

    [Range(0f, 1f)]
    [SerializeField] private float audioVolume = 0.95f;

    [Header("Debounce & Safety")]
    [Tooltip("Minimum seconds between consecutive splashes for the same player.")]
    [SerializeField] private float triggerCooldown = 0.3f;

    [Header("Auto Trigger Controller & Runner Abilities")]
    [Tooltip("If true, automatically opens the Spike Control UI / Trigger Controller panel when a runner enters the sphere, and closes it on exit.")]
    [SerializeField] private bool autoControlTriggerPanel = true;

    [Tooltip("Optional direct reference to SpikeControlUI. If null, auto-finds instance.")]
    [SerializeField] private SpikeControlUI targetTriggerUI;

    [Tooltip("If true, disables the Runner's grappling hook / right-click ability while inside the sphere, and re-enables it on exit.")]
    [SerializeField] private bool disableGrappleInSphere = true;

    [Header("UI Alert on Pass-Through (Optional)")]
    [Tooltip("If true, triggers an on-screen UI text alert when a player crosses the water bubble membrane.")]
    [SerializeField] private bool sendUIAlert = false;

    [Tooltip("Alert message displayed when entering the bubble.")]
    [SerializeField] private string bubbleEnterAlert = "TACTICAL: RUNNER ENTERED WATER BUBBLE!";

    [Tooltip("Alert message displayed when exiting the bubble.")]
    [SerializeField] private string bubbleExitAlert = "TACTICAL: RUNNER EXITED WATER BUBBLE!";

    [Tooltip("Which player's screen receives this alert.")]
    [SerializeField] private UIAlertTargetRole alertTarget = UIAlertTargetRole.SaboteurOnly;

    private class TrackedPlayer
    {
        public Transform transform;
        public Vector3 lastPosition;
        public bool wasInside;
        public bool isInitialized;
        public float lastSplashTime;
    }

    private readonly List<TrackedPlayer> trackedPlayers = new List<TrackedPlayer>();

    public Vector3 WorldCenter => transform.position + transform.TransformVector(centerOffset);

    public Vector3 EffectiveRadii
    {
        get
        {
            Vector3 lossy = transform.lossyScale;
            float absX = Mathf.Abs(lossy.x);
            float absY = Mathf.Abs(lossy.y);
            float absZ = Mathf.Abs(lossy.z);

            if (bubbleRadius > 0.01f)
            {
                return new Vector3(bubbleRadius, bubbleRadius, bubbleRadius);
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Vector3 extents = mf.sharedMesh.bounds.extents;
                return new Vector3(extents.x * absX, extents.y * absY, extents.z * absZ);
            }

            float maxScale = Mathf.Max(absX, absY, absZ) * 0.5f;
            return new Vector3(maxScale, maxScale, maxScale);
        }
    }

    public static void RegisterPlayer(Transform playerTransform)
    {
        if (playerTransform != null && !registeredPlayers.Contains(playerTransform))
        {
            registeredPlayers.Add(playerTransform);
        }
    }

    public static void UnregisterPlayer(Transform playerTransform)
    {
        if (playerTransform != null)
        {
            registeredPlayers.Remove(playerTransform);
        }
    }

    private void Awake()
    {
        EnsureTriggerCollider();
        AutoRegisterExistingPlayers();
    }

    private void OnEnable()
    {
        AutoRegisterExistingPlayers();
    }

    private void EnsureTriggerCollider()
    {
        SphereCollider sc = GetComponent<SphereCollider>();
        if (sc == null)
        {
            sc = gameObject.AddComponent<SphereCollider>();
        }

        sc.isTrigger = true;
        sc.center = centerOffset;

        if (bubbleRadius > 0.01f)
        {
            float maxScale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y), Mathf.Abs(transform.lossyScale.z), 0.001f);
            sc.radius = bubbleRadius / maxScale;
        }
        else
        {
            sc.radius = 0.5f;
        }
    }

    private void AutoRegisterExistingPlayers()
    {
        for (int i = 0; i < registeredPlayers.Count; i++)
        {
            TrackTransform(registeredPlayers[i]);
        }

        if (Camera.main != null)
        {
            TrackTransform(Camera.main.transform.root);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;
        Transform root = other.transform.root;
        if (IsPlayerCandidate(other, root))
        {
            TrackTransform(root);
        }
    }

    private bool IsPlayerCandidate(Collider col, Transform root)
    {
        if (col.CompareTag("Player") || root.CompareTag("Player"))
            return true;

        if (root.GetComponentInChildren<NetworkPlayerRole>() != null)
            return true;

        if (root.GetComponentInChildren<RunnerMovement>() != null)
            return true;

        return false;
    }

    private TrackedPlayer TrackTransform(Transform t)
    {
        if (t == null) return null;

        for (int i = 0; i < trackedPlayers.Count; i++)
        {
            if (trackedPlayers[i].transform == t)
                return trackedPlayers[i];
        }

        Vector3 currentPos = t.position;
        Vector3 center = WorldCenter;
        Vector3 radii = EffectiveRadii;

        bool inside = IsPointInsideEllipsoid(currentPos, center, radii);

        TrackedPlayer tp = new TrackedPlayer
        {
            transform = t,
            lastPosition = currentPos,
            wasInside = inside,
            isInitialized = true,
            lastSplashTime = -10f
        };

        trackedPlayers.Add(tp);
        return tp;
    }

    private void OnDisable()
    {
        if (disableGrappleInSphere)
        {
            for (int i = 0; i < trackedPlayers.Count; i++)
            {
                if (trackedPlayers[i].transform != null && trackedPlayers[i].wasInside)
                {
                    LuffyGrapple grapple = trackedPlayers[i].transform.GetComponentInChildren<LuffyGrapple>();
                    if (grapple != null)
                    {
                        grapple.SetGrappleBlocked(false);
                    }
                }
            }
        }

        if (autoControlTriggerPanel)
        {
            SpikeControlUI ui = targetTriggerUI != null ? targetTriggerUI : SpikeControlUI.Instance;
            if (ui == null)
            {
                ui = FindFirstObjectByType<SpikeControlUI>(FindObjectsInactive.Include);
            }

            if (ui != null)
            {
                ui.SetPanelVisible(false);
            }
        }
    }

    private void OnPlayerBubbleStateChanged(Transform playerTransform, bool isInside)
    {
        if (playerTransform == null) return;

        if (disableGrappleInSphere)
        {
            LuffyGrapple grapple = playerTransform.GetComponentInChildren<LuffyGrapple>();
            if (grapple != null)
            {
                grapple.SetGrappleBlocked(isInside);
            }
        }

        if (autoControlTriggerPanel)
        {
            SpikeControlUI ui = targetTriggerUI != null ? targetTriggerUI : SpikeControlUI.Instance;
            if (ui == null)
            {
                ui = FindFirstObjectByType<SpikeControlUI>(FindObjectsInactive.Include);
            }

            if (ui != null)
            {
                ui.SetPanelVisible(isInside);
            }
        }
    }

    private void Update()
    {
        if (trackedPlayers.Count == 0)
        {
            AutoRegisterExistingPlayers();
            if (trackedPlayers.Count == 0) return;
        }

        Vector3 center = WorldCenter;
        Vector3 radii = EffectiveRadii;

        for (int i = trackedPlayers.Count - 1; i >= 0; i--)
        {
            TrackedPlayer player = trackedPlayers[i];
            if (player.transform == null)
            {
                trackedPlayers.RemoveAt(i);
                continue;
            }

            Vector3 currentPos = player.transform.position;
            Vector3 prevPos = player.lastPosition;

            bool isInside = IsPointInsideEllipsoid(currentPos, center, radii);

            if (player.isInitialized && (isInside != player.wasInside))
            {
                OnPlayerBubbleStateChanged(player.transform, isInside);

                if (Time.time - player.lastSplashTime >= triggerCooldown)
                {
                    player.lastSplashTime = Time.time;
                    HandleMembraneCross(prevPos, currentPos, center, radii, isInside);
                }

                player.wasInside = isInside;
            }

            player.lastPosition = currentPos;
        }
    }

    private static bool IsPointInsideEllipsoid(Vector3 point, Vector3 center, Vector3 radii)
    {
        float rx = Mathf.Max(radii.x, 0.01f);
        float ry = Mathf.Max(radii.y, 0.01f);
        float rz = Mathf.Max(radii.z, 0.01f);

        float dx = (point.x - center.x) / rx;
        float dy = (point.y - center.y) / ry;
        float dz = (point.z - center.z) / rz;

        return (dx * dx + dy * dy + dz * dz) < 1.0f;
    }

    private void HandleMembraneCross(Vector3 prevPos, Vector3 currentPos, Vector3 center, Vector3 radii, bool entered)
    {
        Vector3 contactPoint = CalculateCrossingPoint(prevPos, currentPos, center, radii);
        Vector3 surfaceNormal = CalculateSurfaceNormal(contactPoint, center, radii);

        SpawnSplash(contactPoint, surfaceNormal);
        PlaySplashAudio(contactPoint);

        if (sendUIAlert)
        {
            string alertMsg = entered ? bubbleEnterAlert : bubbleExitAlert;
            if (!string.IsNullOrEmpty(alertMsg))
            {
                UITextAlertDisplay.Trigger(alertMsg, alertTarget);
            }
        }
    }

    private static Vector3 CalculateCrossingPoint(Vector3 prevPos, Vector3 currentPos, Vector3 center, Vector3 radii)
    {
        float rx = Mathf.Max(radii.x, 0.01f);
        float ry = Mathf.Max(radii.y, 0.01f);
        float rz = Mathf.Max(radii.z, 0.01f);

        Vector3 normPrev = new Vector3((prevPos.x - center.x) / rx, (prevPos.y - center.y) / ry, (prevPos.z - center.z) / rz);
        Vector3 normCurr = new Vector3((currentPos.x - center.x) / rx, (currentPos.y - center.y) / ry, (currentPos.z - center.z) / rz);

        float dPrev = normPrev.magnitude;
        float dCurr = normCurr.magnitude;

        float t = 0.5f;
        float diff = dCurr - dPrev;
        if (Mathf.Abs(diff) > 0.0001f)
        {
            t = Mathf.Clamp01((1.0f - dPrev) / diff);
        }

        Vector3 interp = Vector3.Lerp(prevPos, currentPos, t);
        Vector3 dirFromCenter = interp - center;

        Vector3 unitDir = new Vector3(
            dirFromCenter.x / rx,
            dirFromCenter.y / ry,
            dirFromCenter.z / rz
        ).normalized;

        return center + new Vector3(unitDir.x * rx, unitDir.y * ry, unitDir.z * rz);
    }

    private static Vector3 CalculateSurfaceNormal(Vector3 contactPoint, Vector3 center, Vector3 radii)
    {
        float rx = Mathf.Max(radii.x, 0.01f);
        float ry = Mathf.Max(radii.y, 0.01f);
        float rz = Mathf.Max(radii.z, 0.01f);

        Vector3 normal = new Vector3(
            (contactPoint.x - center.x) / (rx * rx),
            (contactPoint.y - center.y) / (ry * ry),
            (contactPoint.z - center.z) / (rz * rz)
        );

        if (normal.sqrMagnitude < 0.0001f)
            return Vector3.up;

        return normal.normalized;
    }

    private void SpawnSplash(Vector3 position, Vector3 normal)
    {
        if (splashPrefab == null) return;

        Quaternion rotation = Quaternion.LookRotation(normal, Vector3.up);
        GameObject instance = Instantiate(splashPrefab, position, rotation);

        if (Mathf.Abs(splashScale - 1.0f) > 0.01f)
        {
            instance.transform.localScale *= splashScale;
        }

        ParticleSystem ps = instance.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            ps.Play(true);
        }

        Destroy(instance, splashLifetime);
    }

    private void PlaySplashAudio(Vector3 position)
    {
        if (splashAudioClip != null)
        {
            AudioSource.PlayClipAtPoint(splashAudioClip, position, audioVolume);
        }
        else
        {
            GameAudio.PlayWaterSplash(position);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.45f);
        Vector3 center = WorldCenter;
        Vector3 radii = EffectiveRadii;

        Matrix4x4 oldMatrix = Gizmos.matrix;
        Gizmos.matrix = Matrix4x4.TRS(center, transform.rotation, radii);
        Gizmos.DrawWireSphere(Vector3.zero, 1.0f);
        Gizmos.matrix = oldMatrix;
    }
}
