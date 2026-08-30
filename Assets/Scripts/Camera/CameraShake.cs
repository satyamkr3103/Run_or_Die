using System;
using UnityEngine;

[DefaultExecutionOrder(1000)]
public class CameraShake : MonoBehaviour
{
    private static CameraShake instance;

    public static CameraShake Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<CameraShake>();
                if (instance == null)
                {
                    GameObject go = new GameObject("[CameraShake]");
                    instance = go.AddComponent<CameraShake>();
                }
            }
            return instance;
        }
    }

    [Header("Base Displacement Limits (Meters & Degrees)")]
    [Tooltip("Maximum translational offset applied to the camera at amplitude 1.0.")]
    [SerializeField] private Vector3 maxPositionOffset = new Vector3(0.10f, 0.12f, 0.06f);

    [Tooltip("Maximum rotational offset (pitch, yaw, roll) applied to the camera at amplitude 1.0.")]
    [SerializeField] private Vector3 maxRotationOffset = new Vector3(1.5f, 1.5f, 2.2f);

    [Header("Global Settings")]
    [Tooltip("Master slider to scale all camera shakes project-wide.")]
    [SerializeField, Range(0f, 2f)] private float globalMultiplier = 1.0f;

    [Tooltip("If enabled, camera shake is completely disabled in accessibility mode.")]
    [SerializeField] private bool disableShake = false;

    private float trauma = 0f;
    private float currentDuration = 0.35f;
    private float currentAmplitude = 1.0f;
    private float currentFrequency = 1.0f;
    private float noiseTime = 0f;

    private float seedX;
    private float seedY;
    private float seedZ;
    private float seedPitch;
    private float seedYaw;
    private float seedRoll;

    private Camera currentActiveCamera;
    private Vector3 lastAppliedPosOffset = Vector3.zero;
    private Quaternion lastAppliedRotOffset = Quaternion.identity;

    private SaboteurCameraSwitcher saboteurCameraSwitcher;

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

        seedX = UnityEngine.Random.Range(0f, 100f);
        seedY = UnityEngine.Random.Range(100f, 200f);
        seedZ = UnityEngine.Random.Range(200f, 300f);
        seedPitch = UnityEngine.Random.Range(300f, 400f);
        seedYaw = UnityEngine.Random.Range(400f, 500f);
        seedRoll = UnityEngine.Random.Range(500f, 600f);
    }

    private void Update()
    {
        RestoreOffset();
    }

    private void LateUpdate()
    {
        if (disableShake || globalMultiplier <= 0.001f)
        {
            trauma = 0f;
            return;
        }

        if (trauma <= 0.0001f)
        {
            trauma = 0f;
            return;
        }

        Camera targetCam = GetActiveLocalCamera();
        if (targetCam == null)
            return;

        currentActiveCamera = targetCam;

        float decayRate = currentDuration > 0.01f ? (1f / currentDuration) : 10f;
        trauma = Mathf.MoveTowards(trauma, 0f, decayRate * Time.deltaTime);

        float intensity = trauma * trauma * currentAmplitude * globalMultiplier;

        if (intensity <= 0.0001f)
            return;

        noiseTime += Time.deltaTime * currentFrequency * 28f;

        float nX = (Mathf.PerlinNoise(seedX, noiseTime) * 2f - 1f);
        float nY = (Mathf.PerlinNoise(seedY, noiseTime) * 2f - 1f);
        float nZ = (Mathf.PerlinNoise(seedZ, noiseTime) * 2f - 1f);

        float nPitch = (Mathf.PerlinNoise(seedPitch, noiseTime) * 2f - 1f);
        float nYaw = (Mathf.PerlinNoise(seedYaw, noiseTime) * 2f - 1f);
        float nRoll = (Mathf.PerlinNoise(seedRoll, noiseTime) * 2f - 1f);

        Vector3 posOffset = new Vector3(
            nX * maxPositionOffset.x,
            nY * maxPositionOffset.y,
            nZ * maxPositionOffset.z
        ) * intensity;

        Vector3 rotEuler = new Vector3(
            nPitch * maxRotationOffset.x,
            nYaw * maxRotationOffset.y,
            nRoll * maxRotationOffset.z
        ) * intensity;

        Quaternion rotOffset = Quaternion.Euler(rotEuler);

        targetCam.transform.position += targetCam.transform.rotation * posOffset;
        targetCam.transform.rotation = targetCam.transform.rotation * rotOffset;

        lastAppliedPosOffset = posOffset;
        lastAppliedRotOffset = rotOffset;
    }

    private void RestoreOffset()
    {
        if (currentActiveCamera != null && (lastAppliedPosOffset != Vector3.zero || lastAppliedRotOffset != Quaternion.identity))
        {
            currentActiveCamera.transform.rotation = currentActiveCamera.transform.rotation * Quaternion.Inverse(lastAppliedRotOffset);
            currentActiveCamera.transform.position -= currentActiveCamera.transform.rotation * lastAppliedPosOffset;
        }

        lastAppliedPosOffset = Vector3.zero;
        lastAppliedRotOffset = Quaternion.identity;
    }

    public Camera GetActiveLocalCamera()
    {
        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
        {
            Camera rescueCam = WaterRescueManager.Instance.GetRescueCamera();
            if (rescueCam != null && rescueCam.gameObject.activeInHierarchy && rescueCam.enabled)
            {
                return rescueCam;
            }
        }

        if (saboteurCameraSwitcher == null)
        {
            saboteurCameraSwitcher = FindFirstObjectByType<SaboteurCameraSwitcher>();
        }
        if (saboteurCameraSwitcher != null && saboteurCameraSwitcher.gameObject.activeInHierarchy)
        {
            Camera cctv = saboteurCameraSwitcher.CurrentCamera;
            if (cctv != null && cctv.gameObject.activeInHierarchy && cctv.enabled)
            {
                return cctv;
            }
        }

        Camera main = Camera.main;
        if (main != null && main.gameObject.activeInHierarchy && main.enabled)
        {
            return main;
        }

        return null;
    }

    public static void Shake(float duration, float amplitude = 1f, float frequency = 1f)
    {
        Instance.TriggerShakeInternal(duration, amplitude, frequency);
    }

    public static void ShakeAtPosition(Vector3 sourcePosition, float maxDistance, float duration, float amplitude = 1f, float frequency = 1f)
    {
        Camera cam = Instance.GetActiveLocalCamera();
        if (cam == null) return;

        float distance = Vector3.Distance(cam.transform.position, sourcePosition);
        if (distance >= maxDistance) return;

        float distanceRatio = Mathf.Clamp01(1f - (distance / maxDistance));
        float falloff = distanceRatio * distanceRatio;

        Instance.TriggerShakeInternal(duration, amplitude * falloff, frequency);
    }

    public static void StopShake()
    {
        Instance.RestoreOffset();
        Instance.trauma = 0f;
    }

    public static void ShakeLanding(float multiplier = 1f)
    {
        Shake(duration: 0.38f, amplitude: 0.70f * multiplier, frequency: 1.15f);
    }

    public static void ShakeBoulder(Vector3 impactPosition)
    {
        ShakeAtPosition(impactPosition, maxDistance: 32f, duration: 0.32f, amplitude: 0.75f, frequency: 1.30f);
    }

    public static void ShakeExplosion(Vector3 explosionPosition)
    {
        ShakeAtPosition(explosionPosition, maxDistance: 48f, duration: 0.50f, amplitude: 1.20f, frequency: 1.45f);
    }

    public static void ShakePushBlast(Vector3 blastPosition)
    {
        ShakeAtPosition(blastPosition, maxDistance: 36f, duration: 0.34f, amplitude: 0.65f, frequency: 1.40f);
    }

    public static void ShakeSpikes(Vector3 spikePosition)
    {
        ShakeAtPosition(spikePosition, maxDistance: 26f, duration: 0.28f, amplitude: 0.55f, frequency: 1.60f);
    }

    public static void ShakeRescue()
    {
        Shake(duration: 0.65f, amplitude: 0.70f, frequency: 0.95f);
    }

    private void TriggerShakeInternal(float duration, float amplitude, float frequency)
    {
        if (disableShake || globalMultiplier <= 0.001f || amplitude <= 0.001f)
            return;

        currentDuration = Mathf.Max(0.05f, duration);
        currentAmplitude = amplitude;
        currentFrequency = Mathf.Max(0.1f, frequency);

        trauma = Mathf.Clamp01(trauma + 0.8f);
    }
}
