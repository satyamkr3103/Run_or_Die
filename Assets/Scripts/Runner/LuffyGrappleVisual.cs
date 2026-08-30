using UnityEngine;

public class LuffyGrappleVisual : MonoBehaviour
{
    [Header("Line Renderer Visual")]
    [SerializeField] private float lineWidth = 0.08f;
    [SerializeField] private Color lineColor = new Color(0.96f, 0.82f, 0.68f, 1f);
    [SerializeField] private int linePositionCount = 24;
    [SerializeField] private Material customArmMaterial;

    [Header("Arm Bones")]
    [SerializeField] private Transform upperArmBone;
    [SerializeField] private Transform forearmBone;
    [SerializeField] private Transform shoulderPoint;

    [Header("Right Shoulder Origin")]
    [Tooltip("Target right shoulder transform for the grapple line renderer starting point.")]
    [SerializeField] private Transform rightShoulderPoint;
    [SerializeField] private Vector3 rightShoulderOffset = Vector3.zero;

    [Header("Stretch Deformation")]
    [SerializeField] private float maxBoneStretchScale = 3.5f;
    [SerializeField] private float boneStretchStartDistance = 1.5f;
    [SerializeField] private float boneStretchMaxDistance = 15f;

    [Header("Visual Curve & Elastic Sag")]
    [SerializeField] private AnimationCurve armSagCurve = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.25f, 0.8f),
        new Keyframe(0.75f, 0.5f),
        new Keyframe(1f, 0f)
    );

    [SerializeField] private float maxSagAmount = 0.35f;

    private LineRenderer lineRenderer;
    private Vector3 upperArmOriginalScale = Vector3.one;
    private Vector3 forearmOriginalScale = Vector3.one;
    private bool initialized;
    private bool lineActive;

    public void Initialize()
    {
        if (initialized) return;

        SetupLineRenderer();
        CacheOriginalBoneScales();
        FindRightShoulderIfNull();

        initialized = true;
    }

    private void FindRightShoulderIfNull()
    {
        if (rightShoulderPoint == null)
        {
            rightShoulderPoint = FindChildRecursive(transform, "Shoulder.R") ??
                                 FindChildRecursive(transform, "UpperArm.R") ??
                                 FindChildRecursive(transform, "RightShoulder") ??
                                 FindChildRecursive(transform, "RightArm");
        }
    }

    private Transform FindChildRecursive(Transform parent, string boneName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.Equals(boneName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform found = FindChildRecursive(child, boneName);
            if (found != null) return found;
        }
        return null;
    }

    private void SetupLineRenderer()
    {
        lineRenderer = gameObject.GetComponent<LineRenderer>();

        if (lineRenderer == null)
        {
            lineRenderer = gameObject.AddComponent<LineRenderer>();
        }

        lineRenderer.positionCount = linePositionCount;
        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth * 0.75f;
        lineRenderer.useWorldSpace = true;
        lineRenderer.enabled = false;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
        lineRenderer.numCapVertices = 6;
        lineRenderer.numCornerVertices = 6;

        if (customArmMaterial != null)
        {
            lineRenderer.material = customArmMaterial;
        }
        else
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");

            if (unlitShader != null)
            {
                Material mat = new Material(unlitShader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", lineColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", lineColor);
                lineRenderer.material = mat;
            }
        }

        lineRenderer.startColor = lineColor;
        lineRenderer.endColor = lineColor;
    }

    private void CacheOriginalBoneScales()
    {
        if (upperArmBone != null)
        {
            upperArmOriginalScale = upperArmBone.localScale;
        }

        if (forearmBone != null)
        {
            forearmOriginalScale = forearmBone.localScale;
        }
    }

    public void UpdateArmVisual(
        Vector3 handPosition,
        float stretchFraction)
    {
        if (!initialized) return;

        UpdateLineRenderer(handPosition);
        UpdateBoneStretching(handPosition, stretchFraction);
    }

    public void ShowLine()
    {
        if (lineRenderer != null)
        {
            lineRenderer.enabled = true;
            lineActive = true;
        }
    }

    public void HideLine()
    {
        if (lineRenderer != null)
        {
            lineRenderer.enabled = false;
            lineActive = false;
        }

        ResetBoneScales();
    }

    private void UpdateLineRenderer(Vector3 handPosition)
    {
        if (lineRenderer == null || !lineActive)
            return;

        Vector3 start = GetShoulderWorldPosition();
        Vector3 end = handPosition;
        Vector3 direction = end - start;
        float distance = direction.magnitude;

        Vector3 sagDirection = Vector3.down;
        float sagScale = Mathf.Clamp01(distance / 25f) * maxSagAmount;

        for (int i = 0; i < linePositionCount; i++)
        {
            float t = (float)i / (linePositionCount - 1);
            Vector3 pointOnLine = Vector3.Lerp(start, end, t);

            float sag = armSagCurve.Evaluate(t) * sagScale;
            pointOnLine += sagDirection * sag;

            lineRenderer.SetPosition(i, pointOnLine);
        }
    }

    private void UpdateBoneStretching(
        Vector3 handPosition,
        float stretchFraction)
    {
        Vector3 shoulder = GetShoulderWorldPosition();
        float distance = Vector3.Distance(shoulder, handPosition);

        float normalizedDistance = Mathf.InverseLerp(
            boneStretchStartDistance,
            boneStretchMaxDistance,
            distance
        );

        float stretchFactor = Mathf.Lerp(
            1f,
            maxBoneStretchScale,
            normalizedDistance * stretchFraction
        );

        if (upperArmBone != null)
        {
            upperArmBone.localScale = new Vector3(
                upperArmOriginalScale.x,
                upperArmOriginalScale.y * stretchFactor,
                upperArmOriginalScale.z
            );
        }

        if (forearmBone != null)
        {
            forearmBone.localScale = new Vector3(
                forearmOriginalScale.x,
                forearmOriginalScale.y * stretchFactor,
                forearmOriginalScale.z
            );
        }
    }

    public void ResetBoneScales()
    {
        if (upperArmBone != null)
        {
            upperArmBone.localScale = upperArmOriginalScale;
        }

        if (forearmBone != null)
        {
            forearmBone.localScale = forearmOriginalScale;
        }
    }

    private Vector3 GetShoulderWorldPosition()
    {
        if (rightShoulderPoint != null)
            return rightShoulderPoint.position + rightShoulderPoint.TransformDirection(rightShoulderOffset);

        FindRightShoulderIfNull();
        if (rightShoulderPoint != null)
            return rightShoulderPoint.position + rightShoulderPoint.TransformDirection(rightShoulderOffset);

        if (shoulderPoint != null && (shoulderPoint.name.Contains(".R") || shoulderPoint.name.ToLower().Contains("right")))
            return shoulderPoint.position;

        return transform.position + Vector3.up * 1.25f + transform.right * 0.3f + transform.forward * 0.1f;
    }

    private void OnDestroy()
    {
        ResetBoneScales();
    }
}
