using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Handles smooth point-to-point travel animation for Laboon between two Transform points,
/// supporting custom prefabs, height arcs, direction alignment, and audio cues.
/// </summary>
public class LaboonTravelVisual : MonoBehaviour
{
    private Vector3 startPosition;
    private Vector3 endPosition;
    private float travelDuration = 2.5f;
    private float arcHeight = 0f;
    private bool faceDirection = true;
    private Action onCompleteCallback;

    /// <summary>
    /// Spawns a Laboon instance (from prefab, or procedural fallback if null) and animates it from startPos to endPos.
    /// </summary>
    public static GameObject SpawnAndTravel(
        GameObject prefab,
        Vector3 startPos,
        Vector3 endPos,
        float duration,
        float arcHeight = 0f,
        bool faceDirection = true,
        bool playWhaleCall = true,
        Action onComplete = null)
    {
        // 1. If prefab is null, try falling back to WaterRescueManager's prefab
        if (prefab == null && WaterRescueManager.Instance != null)
        {
            prefab = WaterRescueManager.Instance.GetLaboonPrefab();
        }

        GameObject laboonObj;

        if (prefab != null)
        {
            laboonObj = Instantiate(prefab);
            laboonObj.SetActive(true);
        }
        else
        {
            // Fallback to procedural Laboon visual so development/testing works immediately
            laboonObj = CreateProceduralLaboon();
            laboonObj.SetActive(true);
        }

        if (laboonObj.transform.localScale.sqrMagnitude < 0.001f)
        {
            laboonObj.transform.localScale = Vector3.one;
        }

        // Center visual mesh if children have local position offset (e.g. 35101.prefab offset)
        CenterChildRenderers(laboonObj);

        laboonObj.transform.position = startPos;

        Vector3 initialDirection = (endPos - startPos);
        initialDirection.y = 0f;
        if (initialDirection.sqrMagnitude > 0.001f)
        {
            laboonObj.transform.rotation = Quaternion.LookRotation(initialDirection.normalized);
        }

        if (playWhaleCall)
        {
            GameAudio.PlayLaboonCall(startPos);
        }

        LaboonTravelVisual visual = laboonObj.GetComponent<LaboonTravelVisual>() ?? laboonObj.AddComponent<LaboonTravelVisual>();
        visual.startPosition = startPos;
        visual.endPosition = endPos;
        visual.travelDuration = Mathf.Max(duration, 0.1f);
        visual.arcHeight = arcHeight;
        visual.faceDirection = faceDirection;
        visual.onCompleteCallback = onComplete;

        visual.StartCoroutine(visual.TravelRoutine());

        return laboonObj;
    }

    /// <summary>
    /// Calculates local bounds of child renderers and centers child transforms so the visual mesh origin matches root transform.
    /// Fixes prefab models saved with offset root pivots (e.g. 35101.prefab's 85m offset).
    /// </summary>
    private static void CenterChildRenderers(GameObject rootObj)
    {
        Renderer[] renderers = rootObj.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        Bounds localBounds = new Bounds();
        bool first = true;

        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            Bounds b = r.bounds;
            Vector3 localCenter = rootObj.transform.InverseTransformPoint(b.center);

            if (first)
            {
                localBounds = new Bounds(localCenter, Vector3.zero);
                first = false;
            }
            else
            {
                localBounds.Encapsulate(localCenter);
            }
        }

        if (!first)
        {
            Vector3 offset = localBounds.center;
            if (offset.sqrMagnitude > 0.09f)
            {
                for (int i = 0; i < rootObj.transform.childCount; i++)
                {
                    Transform child = rootObj.transform.GetChild(i);
                    child.localPosition -= offset;
                }
                Debug.Log($"[LaboonTravelVisual] Centered visual mesh for '{rootObj.name}' by shifting child transforms by {-offset}");
            }
        }
    }

    private IEnumerator TravelRoutine()
    {
        float elapsed = 0f;
        Vector3 travelVector = endPosition - startPosition;
        float totalDist = travelVector.magnitude;

        while (elapsed < travelDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / travelDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            // Interpolate base position
            Vector3 currentPos = Vector3.Lerp(startPosition, endPosition, smoothT);

            // Add vertical arc if requested
            if (arcHeight > 0.001f)
            {
                currentPos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
            }

            transform.position = currentPos;

            // Align rotation with trajectory direction
            if (faceDirection)
            {
                float nextT = Mathf.Clamp01((elapsed + 0.04f) / travelDuration);
                Vector3 nextPos = Vector3.Lerp(startPosition, endPosition, Mathf.SmoothStep(0f, 1f, nextT));
                if (arcHeight > 0.001f)
                {
                    nextPos.y += Mathf.Sin(nextT * Mathf.PI) * arcHeight;
                }

                Vector3 tangent = nextPos - currentPos;
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(tangent.normalized);
                }
            }

            yield return null;
        }

        transform.position = endPosition;

        onCompleteCallback?.Invoke();

        Destroy(gameObject);
    }

    public static GameObject CreateProceduralLaboon()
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
}
