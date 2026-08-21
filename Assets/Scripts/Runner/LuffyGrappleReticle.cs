using UnityEngine;

public class LuffyGrappleReticle : MonoBehaviour
{
    [Header("Reticle Style")]
    [SerializeField] private float radius = 0.4f;
    [SerializeField] private float lineWidth = 0.04f;
    [SerializeField] private Color validColor = new Color(0.15f, 0.95f, 1f, 0.95f);
    [SerializeField] private Color lockedColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private int circleSegments = 32;

    [Header("Screen Crosshair (GUI)")]
    [SerializeField] private bool showScreenCenterDot = true;
    [SerializeField] private float centerDotSize = 4f;
    [SerializeField] private Color centerDotColor = new Color(1f, 1f, 1f, 0.65f);

    private LineRenderer ringRenderer;
    private GameObject centerDotObject;
    private bool isVisible;
    private Material reticleMaterial;
    private Texture2D dotTexture;

    private void Awake()
    {
        CreateReticleVisuals();
        Hide();
    }

    private void CreateReticleVisuals()
    {
        ringRenderer = gameObject.GetComponent<LineRenderer>();
        if (ringRenderer == null)
        {
            ringRenderer = gameObject.AddComponent<LineRenderer>();
        }

        ringRenderer.positionCount = circleSegments + 1;
        ringRenderer.useWorldSpace = false;
        ringRenderer.startWidth = lineWidth;
        ringRenderer.endWidth = lineWidth;
        ringRenderer.loop = true;
        ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringRenderer.numCapVertices = 4;
        ringRenderer.numCornerVertices = 4;

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");

        if (unlitShader != null)
        {
            reticleMaterial = new Material(unlitShader);
            if (reticleMaterial.HasProperty("_BaseColor")) reticleMaterial.SetColor("_BaseColor", validColor);
            if (reticleMaterial.HasProperty("_Color")) reticleMaterial.SetColor("_Color", validColor);
            ringRenderer.material = reticleMaterial;
        }

        ringRenderer.startColor = validColor;
        ringRenderer.endColor = validColor;

        float angleStep = 360f / circleSegments;
        for (int i = 0; i <= circleSegments; i++)
        {
            float rad = Mathf.Deg2Rad * (i * angleStep);
            float x = Mathf.Cos(rad) * radius;
            float y = Mathf.Sin(rad) * radius;
            ringRenderer.SetPosition(i, new Vector3(x, y, 0f));
        }

        centerDotObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(centerDotObject.GetComponent<Collider>());
        centerDotObject.transform.SetParent(transform, false);
        centerDotObject.transform.localPosition = Vector3.zero;
        centerDotObject.transform.localRotation = Quaternion.identity;
        centerDotObject.transform.localScale = Vector3.one * (radius * 0.35f);

        MeshRenderer dotRenderer = centerDotObject.GetComponent<MeshRenderer>();
        if (dotRenderer != null && reticleMaterial != null)
        {
            dotRenderer.material = reticleMaterial;
            dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dotRenderer.receiveShadows = false;
        }

        dotTexture = new Texture2D(1, 1);
        dotTexture.SetPixel(0, 0, Color.white);
        dotTexture.Apply();
    }

    public void SetTarget(Vector3 point, Vector3 normal, bool isLocked = false)
    {
        if (!isVisible)
        {
            Show();
        }

        transform.position = point + normal * 0.04f;

        if (normal.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(normal);
        }

        float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.08f;
        transform.localScale = Vector3.one * (isLocked ? 1.2f : pulse);

        Color targetColor = isLocked ? lockedColor : validColor;
        if (ringRenderer != null)
        {
            ringRenderer.startColor = targetColor;
            ringRenderer.endColor = targetColor;
        }
    }

    public void Show()
    {
        isVisible = true;
        if (ringRenderer != null) ringRenderer.enabled = true;
        if (centerDotObject != null) centerDotObject.SetActive(true);
    }

    public void Hide()
    {
        isVisible = false;
        if (ringRenderer != null) ringRenderer.enabled = false;
        if (centerDotObject != null) centerDotObject.SetActive(false);
    }

    public bool IsVisible() => isVisible;

    private void OnGUI()
    {
        if (!showScreenCenterDot || dotTexture == null)
            return;

        float screenX = Screen.width * 0.5f - centerDotSize * 0.5f;
        float screenY = Screen.height * 0.5f - centerDotSize * 0.5f;

        Color oldColor = GUI.color;
        GUI.color = centerDotColor;
        GUI.DrawTexture(new Rect(screenX, screenY, centerDotSize, centerDotSize), dotTexture);
        GUI.color = oldColor;
    }

    private void OnDestroy()
    {
        if (reticleMaterial != null) Destroy(reticleMaterial);
        if (dotTexture != null) Destroy(dotTexture);
    }
}
