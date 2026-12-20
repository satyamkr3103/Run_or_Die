using UnityEngine;
using UnityEngine.Rendering;

public class UnderwaterDepth : MonoBehaviour
{
    [Header("Depth Parameters")]
    [SerializeField] private Transform mainCamera;
    [SerializeField] private float depth = 0f;

    [Header("Post Processing Volumes (Weight Blend)")]
    [Tooltip("Volume for normal above-water/surface visuals.")]
    [SerializeField] private Volume surfaceVolume;
    [Tooltip("Volume for underwater visuals.")]
    [SerializeField] private Volume underwaterVolume;

    [Header("Single Volume Profile Swap Mode (Optional Fallback)")]
    [SerializeField] private Volume postProcessingVolume;
    [SerializeField] private VolumeProfile surfacePostProcessing;
    [SerializeField] private VolumeProfile underwaterPostProcessing;

    [Header("Transition Settings")]
    [SerializeField] private float transitionSpeed = 5f;

    private bool isUnderwater = false;

    private void Awake()
    {
        FindCamera();
        FindVolumes();
    }

    private void Start()
    {
        FindCamera();
        FindVolumes();
        UpdateState(true);
    }

    private float nextCameraSearchTime = 0f;

    private void Update()
    {
        if (mainCamera == null)
        {
            if (Time.time >= nextCameraSearchTime)
            {
                nextCameraSearchTime = Time.time + 1.0f;
                FindCamera();
            }
            if (mainCamera == null)
                return;
        }

        UpdateState(false);
    }

    private void FindCamera()
    {
        if (mainCamera != null)
            return;

        if (Camera.main != null)
        {
            mainCamera = Camera.main.transform;
        }
        else
        {
            Camera cam = FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                mainCamera = cam.transform;
            }
        }
    }

    private void FindVolumes()
    {
        if (surfaceVolume == null && underwaterVolume == null && postProcessingVolume == null)
        {
            Volume[] volumes = GetComponents<Volume>();
            if (volumes.Length >= 2)
            {
                surfaceVolume = volumes[0];
                underwaterVolume = volumes[1];
            }
            else if (volumes.Length == 1)
            {
                postProcessingVolume = volumes[0];
            }
        }
    }

    private void UpdateState(bool instant)
    {
        if (mainCamera == null)
            return;

        bool shouldBeUnderwater = mainCamera.position.y < depth;

        if (surfaceVolume != null || underwaterVolume != null)
        {
            float targetUnderwater = shouldBeUnderwater ? 1f : 0f;
            float targetSurface = shouldBeUnderwater ? 0f : 1f;

            if (instant)
            {
                if (underwaterVolume != null) underwaterVolume.weight = targetUnderwater;
                if (surfaceVolume != null) surfaceVolume.weight = targetSurface;
            }
            else
            {
                if (underwaterVolume != null)
                {
                    underwaterVolume.weight = Mathf.MoveTowards(
                        underwaterVolume.weight,
                        targetUnderwater,
                        Time.deltaTime * transitionSpeed
                    );
                }

                if (surfaceVolume != null)
                {
                    surfaceVolume.weight = Mathf.MoveTowards(
                        surfaceVolume.weight,
                        targetSurface,
                        Time.deltaTime * transitionSpeed
                    );
                }
            }
        }

        if (postProcessingVolume != null)
        {
            if (isUnderwater != shouldBeUnderwater || instant)
            {
                isUnderwater = shouldBeUnderwater;
                if (isUnderwater)
                {
                    if (underwaterPostProcessing != null)
                    {
                        postProcessingVolume.profile = underwaterPostProcessing;
                    }
                }
                else
                {
                    if (surfacePostProcessing != null)
                    {
                        postProcessingVolume.profile = surfacePostProcessing;
                    }
                }
            }
        }
    }
}
