using UnityEngine;

[AddComponentMenu("Gameplay/Cloud Float")]
public class CloudFloat : MonoBehaviour
{
    [Header("Vertical Motion (Up & Down)")]
    [Tooltip("Maximum vertical distance the cloud will float up and down from its start position.")]
    [SerializeField] private float height = 0.5f;

    [Tooltip("Speed of the floating animation (lower values mean slower motion).")]
    [SerializeField] private float speed = 0.5f;

    [Header("Optional Subtle Sway")]
    [Tooltip("Enable slight horizontal swaying motion.")]
    [SerializeField] private bool enableHorizontalSway = false;
    [SerializeField] private float swayAmount = 0.2f;
    [SerializeField] private float swaySpeed = 0.3f;

    [Header("Randomization")]
    [Tooltip("Adds a random time offset so multiple clouds don't bob in perfect sync.")]
    [SerializeField] private bool randomOffset = true;

    private Vector3 startPosition;
    private float timeOffset;

    private void Start()
    {
        startPosition = transform.position;
        if (randomOffset)
        {
            timeOffset = Random.Range(0f, 100f);
        }
    }

    private void Update()
    {
        float currentTime = Time.time * speed + timeOffset;

        float yOffset = Mathf.Sin(currentTime) * height;

        float xOffset = 0f;
        if (enableHorizontalSway)
        {
            xOffset = Mathf.Sin((Time.time * swaySpeed) + timeOffset) * swayAmount;
        }

        transform.position = startPosition + new Vector3(xOffset, yOffset, 0f);
    }
}
