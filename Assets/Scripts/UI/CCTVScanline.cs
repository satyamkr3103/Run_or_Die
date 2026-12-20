using UnityEngine;

public class ScanlineWobble : MonoBehaviour
{
    [Header("Wobble Settings")]
    [SerializeField] private float wobbleAmount = 3f;
    [SerializeField] private float wobbleSpeed = 0.5f;

    private Vector3 startPosition;

    private void Awake()
    {
        startPosition = transform.localPosition;
    }

    private void Update()
    {
        float offsetY = Mathf.Sin(Time.time * wobbleSpeed) * wobbleAmount;

        transform.localPosition = startPosition + new Vector3(0f, offsetY, 0f);
    }
}
