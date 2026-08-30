using UnityEngine;

public class SkyboxRotator : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 0.2f;

    private void Update()
    {
        RenderSettings.skybox.SetFloat(
            "_Rotation",
            RenderSettings.skybox.GetFloat("_Rotation") + rotationSpeed * Time.deltaTime
        );

        DynamicGI.UpdateEnvironment();
    }
}
