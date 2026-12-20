using System.Collections;
using UnityEngine;
using TMPro;

public enum SpikeState
{
    Underground,
    Warning,
    Emerging,
    Active,
    Retracting
}

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Mountain Spike")]
public class MountainSpike : MonoBehaviour
{
    [Header("Spike Configuration")]
    [SerializeField] private int spikeNumber = 1;
    [SerializeField] private float damage = 40f;
    [SerializeField] private float triggerRadius = 2.2f;

    [Header("Timing")]
    [SerializeField] private float warningDuration = 2.0f;
    [SerializeField] private float emergenceDuration = 0.25f;
    [SerializeField] private float activeDuration = 1.0f;
    [SerializeField] private float retractionDuration = 0.8f;

    [Header("Positions & Visuals")]
    [SerializeField] private Transform spikeVisual;
    [SerializeField] private float undergroundDepth = 3.5f;
    [SerializeField] private float emergenceHeight = 2.2f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip warningClip;

    [Header("Saboteur Marker")]
    [SerializeField] private float markerHeightOffset = 1.8f;

    private Vector3 surfacePosition;
    private Vector3 undergroundPosition;
    private Vector3 emergedPosition;

    private SpikeState currentState = SpikeState.Underground;
    private Coroutine activeSpikeRoutine;
    private bool hasDealtDamageInCycle;

    private GameObject saboteurMarkerObj;
    private TextMeshPro markerText;
    private MeshRenderer markerRenderer;

    public int SpikeNumber
    {
        get => spikeNumber;
        set
        {
            spikeNumber = value;
            UpdateMarkerText();
        }
    }

    public SpikeState CurrentState => currentState;
    public Vector3 SurfacePosition => surfacePosition;
    public float TriggerRadius => triggerRadius;
    public float WarningDuration
    {
        get => warningDuration;
        set => warningDuration = value;
    }

    private void Awake()
    {
        surfacePosition = transform.position;
        undergroundPosition = surfacePosition + Vector3.down * undergroundDepth;
        emergedPosition = surfacePosition + Vector3.up * emergenceHeight;

        SetupVisuals();
        SetupAudio();
        SetupSaboteurMarker();

        SetSpikeToUnderground();
    }

    private void Start()
    {
        UpdateMarkerVisibility();
    }

    private void SetupVisuals()
    {
        if (spikeVisual == null)
        {
            if (transform.childCount > 0)
            {
                spikeVisual = transform.GetChild(0);
            }
            else
            {
                spikeVisual = CreateProceduralSpikeMesh();
            }
        }
    }

    private Transform CreateProceduralSpikeMesh()
    {
        GameObject spikeObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spikeObj.name = "SpikeMesh";
        spikeObj.transform.SetParent(transform, false);
        spikeObj.transform.localScale = new Vector3(0.6f, emergenceHeight * 0.5f, 0.6f);
        spikeObj.transform.localPosition = new Vector3(0, emergenceHeight * 0.5f, 0);

        Collider col = spikeObj.GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                       Shader.Find("Standard") ??
                       Shader.Find("Sprites/Default");

        if (shader != null)
        {
            Material mat = new Material(shader);
            Color spikeColor = new Color(0.25f, 0.22f, 0.20f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", spikeColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", spikeColor);
            spikeObj.GetComponent<MeshRenderer>().material = mat;
        }

        return spikeObj.transform;
    }

    private void SetupAudio()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        audioSource.spatialBlend = 1.0f;
        audioSource.minDistance = 2.0f;
        audioSource.maxDistance = 35.0f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.dopplerLevel = 0f;
        audioSource.playOnAwake = false;
        audioSource.loop = false;

        if (warningClip == null)
        {
            warningClip = CreateProceduralRumbleClip();
        }
    }

    private AudioClip CreateProceduralRumbleClip()
    {
        int sampleRate = 44100;
        float duration = Mathf.Max(warningDuration, 1.2f);
        int sampleCount = Mathf.FloorToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;

            float freq = Mathf.Lerp(40f, 95f, progress);
            float baseWave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f;
            float subWave = Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t) * 0.4f;
            float noise = (Random.value * 2f - 1f) * (0.2f + 0.3f * progress);

            float crack = 0f;
            if (Random.value < 0.005f * (1f + progress * 2f))
            {
                crack = (Random.value * 2f - 1f) * 0.8f;
            }

            float envelope = Mathf.Clamp01(t / 0.15f) * Mathf.Lerp(0.5f, 1.0f, progress);
            samples[i] = Mathf.Clamp((baseWave + subWave + noise + crack) * envelope * 0.7f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("ProceduralSpikeRumble", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void SetupSaboteurMarker()
    {
        saboteurMarkerObj = new GameObject($"SaboteurMarker_#{spikeNumber}");
        saboteurMarkerObj.transform.SetParent(transform, false);
        saboteurMarkerObj.transform.position = surfacePosition + Vector3.up * markerHeightOffset;

        GameObject ringObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ringObj.name = "MarkerSphere";
        ringObj.transform.SetParent(saboteurMarkerObj.transform, false);
        ringObj.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
        Collider col = ringObj.GetComponent<Collider>();
        if (col != null) Destroy(col);

        markerRenderer = ringObj.GetComponent<MeshRenderer>();
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                             Shader.Find("Sprites/Default") ??
                             Shader.Find("Unlit/Color");

        if (unlitShader != null && markerRenderer != null)
        {
            markerMaterialInstance = new Material(unlitShader);
            Color idleColor = new Color(0.1f, 0.8f, 1.0f, 0.85f);
            if (markerMaterialInstance.HasProperty("_BaseColor")) markerMaterialInstance.SetColor("_BaseColor", idleColor);
            if (markerMaterialInstance.HasProperty("_Color")) markerMaterialInstance.SetColor("_Color", idleColor);
            markerRenderer.material = markerMaterialInstance;
        }

        GameObject textObj = new GameObject("MarkerText");
        textObj.transform.SetParent(saboteurMarkerObj.transform, false);
        textObj.transform.localPosition = new Vector3(0, 0.45f, 0);

        markerText = textObj.AddComponent<TextMeshPro>();
        markerText.alignment = TextAlignmentOptions.Center;
        markerText.fontSize = 4f;
        markerText.color = Color.white;
        markerText.outlineWidth = 0.2f;
        markerText.outlineColor = Color.black;

        UpdateMarkerText();

        saboteurMarkerObj.SetActive(false);
    }

    private SpikeState lastRenderedState = (SpikeState)(-1);
    private int lastRenderedNumber = -1;
    private Material markerMaterialInstance;
    private float nextVisibilityCheckTime = 0f;

    private static bool? cachedIsLocalSaboteur = null;
    private static float lastRoleCheckTime = -10f;
    private static Camera cachedBillboardCam = null;
    private static float lastCamCheckTime = -10f;

    private void Update()
    {
        if (Time.time >= nextVisibilityCheckTime)
        {
            nextVisibilityCheckTime = Time.time + 0.35f;
            UpdateMarkerVisibility();
        }

        if (saboteurMarkerObj != null && saboteurMarkerObj.activeSelf)
        {
            UpdateMarkerBillboard();
        }
    }

    public static bool CheckIsLocalSaboteur()
    {
        if (cachedIsLocalSaboteur.HasValue && Time.time - lastRoleCheckTime < 2.0f)
        {
            return cachedIsLocalSaboteur.Value;
        }

        if (Unity.Netcode.NetworkManager.Singleton != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient != null &&
            Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject != null)
        {
            NetworkPlayerRole role = Unity.Netcode.NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayerRole>();
            if (role != null && role.Role.Value != PlayerRole.Unknown)
            {
                cachedIsLocalSaboteur = role.IsSaboteur();
                lastRoleCheckTime = Time.time;
                return cachedIsLocalSaboteur.Value;
            }
        }

        if (NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient)
        {
            cachedIsLocalSaboteur = true;
            lastRoleCheckTime = Time.time;
            return true;
        }

        if (GameManager.Instance != null && GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloSaboteur)
        {
            cachedIsLocalSaboteur = true;
            lastRoleCheckTime = Time.time;
            return true;
        }

        if (Time.time - lastRoleCheckTime > 0.4f)
        {
            lastRoleCheckTime = Time.time;
            NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
            bool hasAssignedRoles = false;
            foreach (NetworkPlayerRole player in players)
            {
                if (player != null && player.Role.Value != PlayerRole.Unknown)
                {
                    hasAssignedRoles = true;
                    if (player.IsOwner && player.IsSaboteur())
                    {
                        cachedIsLocalSaboteur = true;
                        return true;
                    }
                }
            }

            if (hasAssignedRoles)
            {
                cachedIsLocalSaboteur = false;
            }
        }

        return cachedIsLocalSaboteur ?? false;
    }

    private static Camera GetActiveBillboardCamera()
    {
        if (cachedBillboardCam != null && cachedBillboardCam.gameObject.activeInHierarchy && cachedBillboardCam.enabled)
        {
            return cachedBillboardCam;
        }

        if (Time.time - lastCamCheckTime > 0.5f)
        {
            lastCamCheckTime = Time.time;
            SaboteurCameraSwitcher switcher = FindFirstObjectByType<SaboteurCameraSwitcher>();
            if (switcher != null && switcher.CurrentCamera != null)
            {
                cachedBillboardCam = switcher.CurrentCamera;
                return cachedBillboardCam;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.enabled)
            {
                cachedBillboardCam = mainCam;
                return cachedBillboardCam;
            }
        }

        return cachedBillboardCam;
    }

    private void UpdateMarkerText()
    {
        if (markerText == null)
            return;

        if (currentState == lastRenderedState && spikeNumber == lastRenderedNumber)
            return;

        lastRenderedState = currentState;
        lastRenderedNumber = spikeNumber;

        string stateStr = currentState switch
        {
            SpikeState.Underground => "READY",
            SpikeState.Warning => "<color=#FF9900>RUMBLE</color>",
            SpikeState.Emerging => "<color=#FF2200>EMERGE</color>",
            SpikeState.Active => "<color=#FF0000>ACTIVE</color>",
            SpikeState.Retracting => "<color=#888888>RETRACT</color>",
            _ => "READY"
        };

        markerText.text = $"<b>#{spikeNumber}</b>\n<size=70%>{stateStr}</size>";

        if (markerRenderer != null)
        {
            if (markerMaterialInstance == null)
            {
                markerMaterialInstance = markerRenderer.material;
            }

            if (markerMaterialInstance != null)
            {
                Color markerColor = currentState switch
                {
                    SpikeState.Underground => new Color(0.1f, 0.8f, 1.0f, 0.85f),
                    SpikeState.Warning => new Color(1.0f, 0.6f, 0.0f, 0.95f),
                    SpikeState.Emerging => new Color(1.0f, 0.1f, 0.0f, 1.0f),
                    SpikeState.Active => new Color(1.0f, 0.0f, 0.0f, 1.0f),
                    SpikeState.Retracting => new Color(0.5f, 0.5f, 0.5f, 0.7f),
                    _ => Color.cyan
                };

                if (markerMaterialInstance.HasProperty("_BaseColor"))
                    markerMaterialInstance.SetColor("_BaseColor", markerColor);
                if (markerMaterialInstance.HasProperty("_Color"))
                    markerMaterialInstance.SetColor("_Color", markerColor);
            }
        }
    }

    private void UpdateMarkerVisibility()
    {
        if (saboteurMarkerObj == null)
            return;

        bool isSaboteur = CheckIsLocalSaboteur();
        if (saboteurMarkerObj.activeSelf != isSaboteur)
        {
            saboteurMarkerObj.SetActive(isSaboteur);
        }
    }

    private void UpdateMarkerBillboard()
    {
        if (saboteurMarkerObj == null || !saboteurMarkerObj.activeSelf)
            return;

        Camera cam = GetActiveBillboardCamera();
        if (cam != null)
        {
            Vector3 toCamera = saboteurMarkerObj.transform.position - cam.transform.position;
            if (toCamera.sqrMagnitude > 0.001f)
            {
                saboteurMarkerObj.transform.rotation = Quaternion.LookRotation(toCamera);
            }
        }
    }

    private void SetSpikeToUnderground()
    {
        currentState = SpikeState.Underground;
        hasDealtDamageInCycle = false;

        if (spikeVisual != null)
        {
            spikeVisual.position = undergroundPosition;
        }

        UpdateMarkerText();
    }

    public void ExecuteSpikeSequence(bool isServer)
    {
        if (activeSpikeRoutine != null)
        {
            StopCoroutine(activeSpikeRoutine);
        }

        activeSpikeRoutine = StartCoroutine(SpikeSequenceRoutine(isServer));
    }

    private IEnumerator SpikeSequenceRoutine(bool isServer)
    {
        hasDealtDamageInCycle = false;

        currentState = SpikeState.Warning;
        UpdateMarkerText();
        GameAudio.PlaySpikeWarning(transform.position);

        if (audioSource != null && warningClip != null)
        {
            audioSource.clip = warningClip;
            audioSource.Play();
        }

        float timer = 0f;
        while (timer < warningDuration)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        currentState = SpikeState.Emerging;
        UpdateMarkerText();
        CameraShake.ShakeSpikes(surfacePosition);
        GameAudio.PlaySpikeEmergence(surfacePosition);

        float emergeTimer = 0f;
        while (emergeTimer < emergenceDuration)
        {
            emergeTimer += Time.deltaTime;
            float t = Mathf.Clamp01(emergeTimer / emergenceDuration);

            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            if (spikeVisual != null)
            {
                spikeVisual.position = Vector3.Lerp(undergroundPosition, emergedPosition, easedT);
            }

            if (isServer && !hasDealtDamageInCycle)
            {
                CheckAndApplyDamage();
            }

            yield return null;
        }

        if (spikeVisual != null)
        {
            spikeVisual.position = emergedPosition;
        }

        currentState = SpikeState.Active;
        UpdateMarkerText();

        float activeTimer = 0f;
        while (activeTimer < activeDuration)
        {
            activeTimer += Time.deltaTime;

            if (isServer && !hasDealtDamageInCycle)
            {
                CheckAndApplyDamage();
            }

            yield return null;
        }

        currentState = SpikeState.Retracting;
        UpdateMarkerText();

        float retractTimer = 0f;
        while (retractTimer < retractionDuration)
        {
            retractTimer += Time.deltaTime;
            float t = Mathf.Clamp01(retractTimer / retractionDuration);

            float smoothT = t * t * (3f - 2f * t);

            if (spikeVisual != null)
            {
                spikeVisual.position = Vector3.Lerp(emergedPosition, undergroundPosition, smoothT);
            }

            yield return null;
        }

        if (isServer && !hasDealtDamageInCycle && SeagullDeliveryManager.Instance != null)
        {
            NetworkPlayerRole runner = SeagullDeliveryManager.Instance.GetRunnerPlayer();
            if (runner != null)
            {
                float dist = Vector3.Distance(surfacePosition, runner.transform.position);
                if (dist <= 9.0f)
                {
                    SeagullDeliveryManager.Instance.RegisterSpikeDodge(surfacePosition);
                }
            }
        }

        SetSpikeToUnderground();
        activeSpikeRoutine = null;
    }

    private void CheckAndApplyDamage()
    {
        Collider[] hits = Physics.OverlapSphere(surfacePosition, triggerRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            if (!hit.CompareTag("Player"))
                continue;

            NetworkPlayerRole role = hit.GetComponentInParent<NetworkPlayerRole>();
            if (role != null && !role.IsRunner())
                continue;

            PlayerHealth health = hit.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(damage);
                hasDealtDamageInCycle = true;
                if (MatchScoreManager.Instance != null)
                {
                    MatchScoreManager.Instance.RegisterSpikeHit();
                }
                break;
            }
        }
    }

    public void ResetSpike()
    {
        if (activeSpikeRoutine != null)
        {
            StopCoroutine(activeSpikeRoutine);
            activeSpikeRoutine = null;
        }

        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }

        SetSpikeToUnderground();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, triggerRadius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position + Vector3.down * undergroundDepth, transform.position + Vector3.up * emergenceHeight);
    }
}
