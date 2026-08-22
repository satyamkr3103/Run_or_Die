using UnityEngine;

public class EmissionMapAnimator : MonoBehaviour
{
    [Header("Emission Frames")]
    [Tooltip("Drag your emission map images here in order.")]
    [SerializeField] private Texture2D[] emissionFrames;

    [Header("Playback")]
    [SerializeField] private float framesPerSecond = 12f;
    [SerializeField] private bool loop = true;

    [Header("Emission Settings")]
    [Tooltip("Emission color multiplier.")]
    [SerializeField] private Color emissionColor = Color.white;

    [Tooltip("Emission intensity multiplier.")]
    [SerializeField] private float emissionIntensity = 1f;

    private Material material;
    private float timer;
    private int currentFrame;
    private bool isPlaying = true;

    private static readonly int EmissionMap =
        Shader.PropertyToID("_EmissionMap");

    private static readonly int EmissionColor =
        Shader.PropertyToID("_EmissionColor");

    private void Start()
    {
        Renderer renderer = GetComponent<Renderer>();

        if (renderer == null)
            return;

        // Use material instance so we don't modify the
        // shared asset
        material = renderer.material;

        if (emissionFrames.Length == 0)
            return;

        // Make sure emission is enabled on the material
        material.EnableKeyword("_EMISSION");

        ApplyFrame(0);
    }

    private void Update()
    {
        if (!isPlaying ||
            material == null ||
            emissionFrames.Length == 0)
        {
            return;
        }

        timer += Time.deltaTime;

        float frameDuration = 1f / framesPerSecond;

        if (timer < frameDuration)
            return;

        timer -= frameDuration;

        currentFrame++;

        if (currentFrame >= emissionFrames.Length)
        {
            if (loop)
            {
                currentFrame = 0;
            }
            else
            {
                currentFrame = emissionFrames.Length - 1;
                isPlaying = false;
                return;
            }
        }

        ApplyFrame(currentFrame);
    }

    private void ApplyFrame(int frameIndex)
    {
        if (frameIndex < 0 ||
            frameIndex >= emissionFrames.Length)
        {
            return;
        }

        Texture2D frame = emissionFrames[frameIndex];

        material.SetTexture(EmissionMap, frame);

        Color finalColor =
            emissionColor * emissionIntensity;

        material.SetColor(EmissionColor, finalColor);
    }

    /// <summary>
    /// Call this to restart the animation from the beginning.
    /// </summary>
    public void Restart()
    {
        currentFrame = 0;
        timer = 0f;
        isPlaying = true;

        ApplyFrame(0);
    }

    /// <summary>
    /// Call this to stop the animation.
    /// </summary>
    public void Stop()
    {
        isPlaying = false;
    }

    private void OnDestroy()
    {
        if (material != null)
        {
            Destroy(material);
        }
    }
}
