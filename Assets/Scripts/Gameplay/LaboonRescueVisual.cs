using System.Collections;
using UnityEngine;

[AddComponentMenu("Gameplay/Laboon Rescue Visual")]
public class LaboonRescueVisual : MonoBehaviour
{
    [Header("Movement & Arch Settings")]
    [SerializeField] private float travelDuration = 2.4f;
    [SerializeField] private float startDistance = 16f;
    [SerializeField] private float surfacePeakHeight = 2.5f;
    [SerializeField] private float diveDepth = 8f;

    [Header("Audio")]
    [SerializeField] private AudioClip whaleCallClip;
    [SerializeField] private AudioClip waterSplashClip;

    private Vector3 targetFallPos;
    private AudioSource audioSource;

    public static LaboonRescueVisual PlayRescueAnimation(Vector3 fallPosition, GameObject prefab = null, Transform spawnTransform = null)
    {
        GameObject laboonObj;

        if (prefab != null)
        {
            laboonObj = Instantiate(prefab);
        }
        else
        {
            laboonObj = CreateProceduralLaboon();
        }

        LaboonRescueVisual visual = laboonObj.GetComponent<LaboonRescueVisual>() ?? laboonObj.AddComponent<LaboonRescueVisual>();
        visual.targetFallPos = fallPosition;

        Vector3 startPos;
        if (spawnTransform != null)
        {
            startPos = spawnTransform.position;
        }
        else
        {
            startPos = fallPosition + new Vector3(0f, -1.5f, -visual.startDistance);
        }

        laboonObj.transform.position = startPos;
        visual.StartCoroutine(visual.AnimateRescueRoutine(startPos, fallPosition));

        return visual;
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.spatialBlend = 0.5f;
        audioSource.playOnAwake = false;

        if (whaleCallClip == null)
        {
            whaleCallClip = GenerateProceduralWhaleCall();
        }

        if (waterSplashClip == null)
        {
            waterSplashClip = GenerateProceduralSplash();
        }
    }

    private IEnumerator AnimateRescueRoutine(Vector3 startPos, Vector3 endPos)
    {
        CameraShake.ShakeRescue();
        GameAudio.PlayLaboonCall(startPos);

        if (audioSource != null && whaleCallClip != null)
        {
            audioSource.PlayOneShot(whaleCallClip, 0.85f);
        }

        float elapsed = 0f;
        Vector3 forwardDir = (endPos - startPos).normalized;
        forwardDir.y = 0f;
        if (forwardDir.sqrMagnitude < 0.01f) forwardDir = Vector3.forward;

        Quaternion baseRotation = Quaternion.LookRotation(forwardDir);
        transform.rotation = baseRotation;

        float waterY = endPos.y;

        while (elapsed < travelDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / travelDuration);

            Vector3 currentHoriz = Vector3.Lerp(startPos, endPos, t);

            float currentY;
            float pitchAngle;

            if (t < 0.35f)
            {
                float subT = t / 0.35f;
                currentY = Mathf.Lerp(startPos.y, waterY + surfacePeakHeight, Mathf.Sin(subT * Mathf.PI * 0.5f));
                pitchAngle = Mathf.Lerp(-18f, 2f, subT);
            }
            else if (t < 0.65f)
            {
                float subT = (t - 0.35f) / 0.3f;
                currentY = Mathf.Lerp(waterY + surfacePeakHeight, waterY + 0.5f, subT);
                pitchAngle = Mathf.Lerp(2f, 10f, subT);
            }
            else
            {
                float subT = (t - 0.65f) / 0.35f;
                currentY = Mathf.Lerp(waterY + 0.5f, waterY - diveDepth, subT * subT);
                pitchAngle = Mathf.Lerp(10f, 48f, subT);

                if (subT > 0.1f && subT < 0.2f && audioSource != null && waterSplashClip != null && !audioSource.isPlaying)
                {
                    audioSource.PlayOneShot(waterSplashClip, 0.9f);
                    CameraShake.Shake(duration: 0.38f, amplitude: 0.55f, frequency: 1.15f);
                    GameAudio.PlayLaboonSplash(transform.position);
                }
            }

            transform.position = new Vector3(currentHoriz.x, currentY, currentHoriz.z);
            transform.rotation = baseRotation * Quaternion.Euler(pitchAngle, 0f, 0f);

            yield return null;
        }

        Destroy(gameObject);
    }

    private static GameObject CreateProceduralLaboon()
    {
        GameObject root = new GameObject("Laboon_ProceduralVisual");

        Color darkNavyWhale = new Color(0.06f, 0.12f, 0.22f);
        Color underbellyColor = new Color(0.25f, 0.32f, 0.42f);
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse");
        Material whaleMat = new Material(litShader);
        whaleMat.color = darkNavyWhale;
        if (whaleMat.HasProperty("_BaseColor")) whaleMat.SetColor("_BaseColor", darkNavyWhale);
        if (whaleMat.HasProperty("_Glossiness")) whaleMat.SetFloat("_Glossiness", 0.6f);

        Material bellyMat = new Material(litShader);
        bellyMat.color = underbellyColor;
        if (bellyMat.HasProperty("_BaseColor")) bellyMat.SetColor("_BaseColor", underbellyColor);

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "LaboonHead";
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, 0.4f, 1.8f);
        head.transform.localScale = new Vector3(3.4f, 3.0f, 4.0f);
        head.GetComponent<Renderer>().material = whaleMat;
        Destroy(head.GetComponent<Collider>());

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "LaboonBody";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.transform.localScale = new Vector3(3.0f, 4.5f, 2.5f);
        body.GetComponent<Renderer>().material = whaleMat;
        Destroy(body.GetComponent<Collider>());

        GameObject leftFin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leftFin.name = "LeftFin";
        leftFin.transform.SetParent(root.transform, false);
        leftFin.transform.localPosition = new Vector3(-2.2f, -0.4f, 0.2f);
        leftFin.transform.localRotation = Quaternion.Euler(15f, -30f, -25f);
        leftFin.transform.localScale = new Vector3(2.4f, 0.25f, 1.2f);
        leftFin.GetComponent<Renderer>().material = whaleMat;
        Destroy(leftFin.GetComponent<Collider>());

        GameObject rightFin = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rightFin.name = "RightFin";
        rightFin.transform.SetParent(root.transform, false);
        rightFin.transform.localPosition = new Vector3(2.2f, -0.4f, 0.2f);
        rightFin.transform.localRotation = Quaternion.Euler(15f, 30f, 25f);
        rightFin.transform.localScale = new Vector3(2.4f, 0.25f, 1.2f);
        rightFin.GetComponent<Renderer>().material = whaleMat;
        Destroy(rightFin.GetComponent<Collider>());

        GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tail.name = "TailFluke";
        tail.transform.SetParent(root.transform, false);
        tail.transform.localPosition = new Vector3(0f, 0.2f, -5.2f);
        tail.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
        tail.transform.localScale = new Vector3(4.2f, 0.25f, 1.5f);
        tail.GetComponent<Renderer>().material = whaleMat;
        Destroy(tail.GetComponent<Collider>());

        CreateEye(root.transform, new Vector3(-1.6f, 0.6f, 2.4f), whaleMat, litShader);
        CreateEye(root.transform, new Vector3(1.6f, 0.6f, 2.4f), whaleMat, litShader);

        return root;
    }

    private static void CreateEye(Transform parent, Vector3 localPos, Material mat, Shader shader)
    {
        GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        eye.transform.SetParent(parent, false);
        eye.transform.localPosition = localPos;
        eye.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
        Material eyeMat = new Material(shader ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        eyeMat.color = Color.white;
        if (eyeMat.HasProperty("_BaseColor")) eyeMat.SetColor("_BaseColor", Color.white);
        eye.GetComponent<Renderer>().material = eyeMat;
        Destroy(eye.GetComponent<Collider>());
    }

    private AudioClip GenerateProceduralWhaleCall()
    {
        int sampleRate = 44100;
        float duration = 2.2f;
        int sampleCount = Mathf.FloorToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;

            float freq = Mathf.Sin(progress * Mathf.PI) * 65f + 95f;
            float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f;
            float harmonic = Mathf.Sin(4f * Mathf.PI * freq * t) * 0.25f;

            float envelope = Mathf.Sin(progress * Mathf.PI);
            samples[i] = Mathf.Clamp((wave + harmonic) * envelope * 0.7f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("WhaleCall_Procedural", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip GenerateProceduralSplash()
    {
        int sampleRate = 44100;
        float duration = 1.0f;
        int sampleCount = Mathf.FloorToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleRate;
            float progress = t / duration;

            float noise = (Random.value * 2f - 1f) * 0.75f;
            float lowRumble = Mathf.Sin(2f * Mathf.PI * 45f * t) * 0.35f;

            float decay = Mathf.Exp(-progress * 4.5f);
            samples[i] = Mathf.Clamp((noise + lowRumble) * decay * 0.8f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Splash_Procedural", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
