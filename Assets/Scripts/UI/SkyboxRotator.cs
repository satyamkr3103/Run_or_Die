using UnityEngine;

public class SkyboxRotator : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 0.2f;

    private static readonly int RotationProperty = Shader.PropertyToID("_Rotation");
    private Material cachedSkyboxMat;
    private float nextGIUpdateTime = 0f;
    private const float GI_UPDATE_INTERVAL = 2.0f;

    private void Start()
    {
        cachedSkyboxMat = RenderSettings.skybox;
    }

    private void Update()
    {
        if (cachedSkyboxMat == null)
        {
            cachedSkyboxMat = RenderSettings.skybox;
            if (cachedSkyboxMat == null) return;
        }

        if (cachedSkyboxMat.HasProperty(RotationProperty))
        {
            float currentRot = cachedSkyboxMat.GetFloat(RotationProperty);
            cachedSkyboxMat.SetFloat(RotationProperty, currentRot + rotationSpeed * Time.deltaTime);

            if (Time.time >= nextGIUpdateTime)
            {
                nextGIUpdateTime = Time.time + GI_UPDATE_INTERVAL;
                DynamicGI.UpdateEnvironment();
            }
        }
    }
}
