using UnityEngine;

public class SimpleShipFloat : MonoBehaviour
{
    [Header("Floating")]
    public float floatHeight = 0.15f;
    public float floatSpeed = 0.8f;

    [Header("Rotation")]
    public float rotationAmount = 2f;
    public float rotationSpeed = 0.6f;

    private Vector3 startPosition;
    private Quaternion startRotation;

    void Start()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    void Update()
    {
        float yOffset = Mathf.Sin(Time.time * floatSpeed) * floatHeight;

        transform.position = startPosition + new Vector3(0f, yOffset, 0f);

        float pitch = Mathf.Sin(Time.time * rotationSpeed) * rotationAmount;
        float roll = Mathf.Sin(Time.time * rotationSpeed * 0.7f) * rotationAmount;

        transform.rotation = startRotation * Quaternion.Euler(pitch, 0f, roll);
    }
}
