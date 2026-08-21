using UnityEngine;

public class LuffyGrappleReticle : MonoBehaviour
{
    [Header("3D Surface Reticle")]
    [SerializeField] private float radius = 0.4f;
    [SerializeField] private float lineWidth = 0.04f;
    [SerializeField] private Color validColor = new Color(0.15f, 0.95f, 1f, 0.95f);
    [SerializeField] private Color lockedColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private int circleSegments = 32;

    [Header("Screen Crosshair (GUI)")]
    [SerializeField] private bool showScreenCrosshair = true;
    [SerializeField] private float crosshairSize = 16f;
    [SerializeField] private float crosshairThickness = 2f;
    [SerializeField] private float crosshairGap = 4f;
    [SerializeField] private float centerDotSize = 4f;
    [SerializeField] private Color defaultColor = new Color(1f, 1f, 1f, 0.9f);

    private LineRenderer ringRenderer;
    private GameObject centerDotObject;
    private bool isVisible;
    private bool isLockedTarget;
    private Material reticleMaterial;
    private Texture2D whiteTexture;
    private Texture2D blackTexture;
    private NetworkPlayerRole playerRole;

    private void Awake()
    {
        playerRole = GetComponentInParent<NetworkPlayerRole>();
        CreateReticleVisuals();
        CreateCrosshairTextures();
        Hide();
    }

    private bool IsLocalRunner()
    {
        if (playerRole == null)
        {
            playerRole = GetComponentInParent<NetworkPlayerRole>();
        }

        if (playerRole == null)
            return true;

        return playerRole.IsOwner && playerRole.IsRunner();
    }

    private void CreateCrosshairTextures()
    {
        whiteTexture = new Texture2D(1, 1);
        whiteTexture.SetPixel(0, 0, Color.white);
        whiteTexture.Apply();

        blackTexture = new Texture2D(1, 1);
        blackTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.75f));
        blackTexture.Apply();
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

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                             Shader.Find("Sprites/Default") ??
                             Shader.Find("Unlit/Color");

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
    }

    public void SetTarget(Vector3 point, Vector3 normal, bool isLocked = false)
    {
        if (!IsLocalRunner())
        {
            Hide();
            return;
        }

        isLockedTarget = isLocked;

        if (!isVisible)
        {
            Show();
        }

        transform.position = point + normal * 0.05f;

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
        if (!IsLocalRunner())
            return;

        isVisible = true;
        if (ringRenderer != null) ringRenderer.enabled = true;
        if (centerDotObject != null) centerDotObject.SetActive(true);
    }

    public void Hide()
    {
        isVisible = false;
        isLockedTarget = false;
        if (ringRenderer != null) ringRenderer.enabled = false;
        if (centerDotObject != null) centerDotObject.SetActive(false);
    }

    public bool IsVisible() => isVisible;

    private void OnGUI()
    {
        if (!showScreenCrosshair || whiteTexture == null || !IsLocalRunner())
            return;

        float centerX = Screen.width * 0.5f;
        float centerY = Screen.height * 0.5f;

        Color activeColor = isVisible ? (isLockedTarget ? lockedColor : validColor) : defaultColor;
        float currentGap = isVisible ? crosshairGap + 2f : crosshairGap;
        float tickLen = crosshairSize * 0.5f;

        DrawOutlineRect(new Rect(centerX - centerDotSize * 0.5f, centerY - centerDotSize * 0.5f, centerDotSize, centerDotSize), activeColor);

        DrawOutlineRect(new Rect(centerX - crosshairThickness * 0.5f, centerY - currentGap - tickLen, crosshairThickness, tickLen), activeColor);
        DrawOutlineRect(new Rect(centerX - crosshairThickness * 0.5f, centerY + currentGap, crosshairThickness, tickLen), activeColor);
        DrawOutlineRect(new Rect(centerX - currentGap - tickLen, centerY - crosshairThickness * 0.5f, tickLen, crosshairThickness), activeColor);
        DrawOutlineRect(new Rect(centerX + currentGap, centerY - crosshairThickness * 0.5f, tickLen, crosshairThickness), activeColor);
    }

    private void DrawOutlineRect(Rect rect, Color fill)
    {
        Rect outline = new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.DrawTexture(outline, blackTexture);

        GUI.color = fill;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
    }

    private void OnDestroy()
    {
        if (reticleMaterial != null) Destroy(reticleMaterial);
        if (whiteTexture != null) Destroy(whiteTexture);
        if (blackTexture != null) Destroy(blackTexture);
    }
}
