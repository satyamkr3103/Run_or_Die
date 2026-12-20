using System.Collections;
using UnityEngine;
using Unity.Netcode;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Seagull Delivery Visuals")]
public class SeagullDeliveryVisuals : MonoBehaviour
{
    [Header("Manager Reference")]
    [SerializeField] private SeagullDeliveryManager deliveryManager;

    [Header("Prefab Overrides (Optional)")]
    [SerializeField] private GameObject seagullModelPrefab;
    [SerializeField] private GameObject sackModelPrefab;

    [Header("Visual Tuning")]
    [SerializeField] private float sackFloatHeight = 0.45f;
    [SerializeField] private float sackBobSpeed = 2.5f;
    [SerializeField] private float sackBobAmplitude = 0.12f;
    [SerializeField] private float sackRotateSpeed = 45.0f;

    private GameObject activeSeagullInstance;
    private GameObject activeSackInstance;
    private Coroutine flightCoroutine;
    private Coroutine sackFallCoroutine;
    private Coroutine sackIdleCoroutine;

    private void Awake()
    {
        if (deliveryManager == null)
        {
            deliveryManager = GetComponent<SeagullDeliveryManager>() ?? FindFirstObjectByType<SeagullDeliveryManager>();
        }
    }

    private void Start()
    {
        if (deliveryManager != null)
        {
            deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
            deliveryManager.OnDeliveryStateChanged += HandleStateChanged;
            HandleStateChanged(deliveryManager.DeliveryState);
        }
    }

    private void OnDestroy()
    {
        if (deliveryManager != null)
        {
            deliveryManager.OnDeliveryStateChanged -= HandleStateChanged;
        }

        CleanupAllVisuals();
    }

    private void HandleStateChanged(SeagullDeliveryState state)
    {
        switch (state)
        {
            case SeagullDeliveryState.InFlight:
                StartFlightPresentation();
                break;

            case SeagullDeliveryState.SackDropped:
                StartSackDropPresentation();
                break;

            case SeagullDeliveryState.SackLanded:
                StartSackLandedIdle();
                break;

            case SeagullDeliveryState.Completed:
            case SeagullDeliveryState.Idle:
            case SeagullDeliveryState.Ready:
                CleanupAllVisuals();
                break;
        }
    }

    private void StartFlightPresentation()
    {
        CleanupAllVisuals();

        if (deliveryManager == null) return;

        Vector3 spawnPos = deliveryManager.ActiveSeagullSpawnPos;
        Vector3 dropPos = deliveryManager.ActiveDropPosition;
        Vector3 flyoverPos = dropPos + Vector3.up * deliveryManager.DropFlyoverHeight;

        if (spawnPos == Vector3.zero || dropPos == Vector3.zero)
            return;

        activeSeagullInstance = CreateSeagullObject(spawnPos);

        activeSackInstance = CreateSackObject(spawnPos);
        if (activeSackInstance != null && activeSeagullInstance != null)
        {
            activeSackInstance.transform.SetParent(activeSeagullInstance.transform, false);
            activeSackInstance.transform.localPosition = new Vector3(0f, -0.4f, 0f);
        }

        GameAudio.PlaySeagullCall(spawnPos);

        if (flightCoroutine != null) StopCoroutine(flightCoroutine);
        flightCoroutine = StartCoroutine(SeagullFlightRoutine(spawnPos, flyoverPos, deliveryManager.ActiveSeagullExitPos, deliveryManager.SeagullFlightDuration));
    }

    private IEnumerator SeagullFlightRoutine(Vector3 startPos, Vector3 dropFlyoverPos, Vector3 exitPos, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration && activeSeagullInstance != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float easedT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 midControl = Vector3.Lerp(startPos, dropFlyoverPos, 0.5f) + Vector3.up * 4.0f;
            Vector3 currentPos = CalculateQuadraticBezierPoint(easedT, startPos, midControl, dropFlyoverPos);

            Vector3 nextPos = CalculateQuadraticBezierPoint(Mathf.Min(1f, easedT + 0.02f), startPos, midControl, dropFlyoverPos);
            Vector3 lookDir = nextPos - currentPos;

            activeSeagullInstance.transform.position = currentPos;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                activeSeagullInstance.transform.rotation = Quaternion.LookRotation(lookDir);
            }

            float wingFlap = Mathf.Sin(Time.time * 12.0f) * 4.0f;
            activeSeagullInstance.transform.Rotate(Vector3.forward, wingFlap, Space.Self);

            yield return null;
        }

        if (activeSeagullInstance != null)
        {
            StartCoroutine(SeagullExitRoutine(dropFlyoverPos, exitPos, 3.5f));
        }
    }

    private IEnumerator SeagullExitRoutine(Vector3 fromPos, Vector3 exitPos, float exitDuration)
    {
        float elapsed = 0f;
        while (elapsed < exitDuration && activeSeagullInstance != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / exitDuration);

            Vector3 currentPos = Vector3.Lerp(fromPos, exitPos, t);
            Vector3 lookDir = exitPos - fromPos;

            activeSeagullInstance.transform.position = currentPos;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                activeSeagullInstance.transform.rotation = Quaternion.LookRotation(lookDir);
            }

            float wingFlap = Mathf.Sin(Time.time * 12.0f) * 4.0f;
            activeSeagullInstance.transform.Rotate(Vector3.forward, wingFlap, Space.Self);

            yield return null;
        }

        if (activeSeagullInstance != null)
        {
            Destroy(activeSeagullInstance);
            activeSeagullInstance = null;
        }
    }

    private void StartSackDropPresentation()
    {
        if (activeSackInstance == null || deliveryManager == null)
            return;

        activeSackInstance.transform.SetParent(null, true);

        Vector3 dropStartPos = activeSackInstance.transform.position;
        Vector3 groundTargetPos = deliveryManager.ActiveDropPosition;

        if (sackFallCoroutine != null) StopCoroutine(sackFallCoroutine);
        sackFallCoroutine = StartCoroutine(SackFallRoutine(dropStartPos, groundTargetPos, deliveryManager.SackFallDuration));
    }

    private IEnumerator SackFallRoutine(Vector3 startPos, Vector3 targetGroundPos, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration && activeSackInstance != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            float fallEased = t * t;
            Vector3 currentPos = Vector3.Lerp(startPos, targetGroundPos, fallEased);

            activeSackInstance.transform.position = currentPos;
            activeSackInstance.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);

            yield return null;
        }

        if (activeSackInstance != null)
        {
            activeSackInstance.transform.position = targetGroundPos;
            GameAudio.PlaySackLand(targetGroundPos);
        }
    }

    private void StartSackLandedIdle()
    {
        if (deliveryManager == null) return;

        Vector3 groundPos = deliveryManager.ActiveDropPosition;
        if (activeSackInstance == null)
        {
            activeSackInstance = CreateSackObject(groundPos);
        }

        if (activeSackInstance != null)
        {
            activeSackInstance.transform.position = groundPos;
            if (sackIdleCoroutine != null) StopCoroutine(sackIdleCoroutine);
            sackIdleCoroutine = StartCoroutine(SackIdleAndCollectionRoutine(groundPos));
        }
    }

    private IEnumerator SackIdleAndCollectionRoutine(Vector3 baseGroundPos)
    {
        float floatBaseY = baseGroundPos.y + sackFloatHeight;

        while (activeSackInstance != null && deliveryManager != null && deliveryManager.DeliveryState == SeagullDeliveryState.SackLanded)
        {
            float bob = Mathf.Sin(Time.time * sackBobSpeed) * sackBobAmplitude;
            activeSackInstance.transform.position = new Vector3(baseGroundPos.x, floatBaseY + bob, baseGroundPos.z);
            activeSackInstance.transform.Rotate(Vector3.up, sackRotateSpeed * Time.deltaTime, Space.World);

            CheckRunnerProximityCollection(baseGroundPos);

            yield return null;
        }
    }

    private void CheckRunnerProximityCollection(Vector3 sackPos)
    {
        if (deliveryManager == null || deliveryManager.DeliveryState != SeagullDeliveryState.SackLanded)
            return;

        NetworkPlayerRole runner = deliveryManager.GetRunnerPlayer();
        if (runner == null)
            return;

        if (runner.IsOwner || (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer))
        {
            float dist = Vector3.Distance(runner.transform.position, sackPos);
            if (dist <= deliveryManager.CollectionRadius)
            {
                deliveryManager.RequestCollectSackRpc();
            }
        }
    }

    public void CleanupAllVisuals()
    {
        if (flightCoroutine != null)
        {
            StopCoroutine(flightCoroutine);
            flightCoroutine = null;
        }

        if (sackFallCoroutine != null)
        {
            StopCoroutine(sackFallCoroutine);
            sackFallCoroutine = null;
        }

        if (sackIdleCoroutine != null)
        {
            StopCoroutine(sackIdleCoroutine);
            sackIdleCoroutine = null;
        }

        if (activeSeagullInstance != null)
        {
            Destroy(activeSeagullInstance);
            activeSeagullInstance = null;
        }

        if (activeSackInstance != null)
        {
            Destroy(activeSackInstance);
            activeSackInstance = null;
        }
    }

    #region Procedural & Prefab Instantiation

    private GameObject CreateSeagullObject(Vector3 position)
    {
        GameObject prefab = seagullModelPrefab ?? deliveryManager?.SeagullPrefab;

        if (prefab != null)
        {
            GameObject instance = Instantiate(prefab, position, Quaternion.identity);
            instance.name = "Seagull_DeliveryActor";
            return instance;
        }

        GameObject seagull = new GameObject("Seagull_DeliveryActor");
        seagull.transform.position = position;

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(seagull.transform, false);
        body.transform.localScale = new Vector3(0.45f, 0.7f, 0.45f);
        body.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
        Collider col = body.GetComponent<Collider>();
        if (col != null) Destroy(col);

        GameObject leftWing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leftWing.name = "LeftWing";
        leftWing.transform.SetParent(seagull.transform, false);
        leftWing.transform.localScale = new Vector3(1.3f, 0.06f, 0.55f);
        leftWing.transform.localPosition = new Vector3(-0.75f, 0.1f, 0f);
        Collider colL = leftWing.GetComponent<Collider>();
        if (colL != null) Destroy(colL);

        GameObject rightWing = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rightWing.name = "RightWing";
        rightWing.transform.SetParent(seagull.transform, false);
        rightWing.transform.localScale = new Vector3(1.3f, 0.06f, 0.55f);
        rightWing.transform.localPosition = new Vector3(0.75f, 0.1f, 0f);
        Collider colR = rightWing.GetComponent<Collider>();
        if (colR != null) Destroy(colR);

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (litShader != null)
        {
            Material birdMat = new Material(litShader);
            Color whiteFeather = new Color(0.95f, 0.95f, 0.95f, 1f);
            if (birdMat.HasProperty("_BaseColor")) birdMat.SetColor("_BaseColor", whiteFeather);
            if (birdMat.HasProperty("_Color")) birdMat.SetColor("_Color", whiteFeather);

            body.GetComponent<MeshRenderer>().material = birdMat;
            leftWing.GetComponent<MeshRenderer>().material = birdMat;
            rightWing.GetComponent<MeshRenderer>().material = birdMat;
        }

        return seagull;
    }

    private GameObject CreateSackObject(Vector3 position)
    {
        GameObject prefab = sackModelPrefab ?? deliveryManager?.SackPrefab;

        if (prefab != null)
        {
            GameObject instance = Instantiate(prefab, position, Quaternion.identity);
            instance.name = "FoodSack_DeliveryPickup";
            return instance;
        }

        GameObject sack = new GameObject("FoodSack_DeliveryPickup");
        sack.transform.position = position;

        GameObject sackBody = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sackBody.name = "SackMesh";
        sackBody.transform.SetParent(sack.transform, false);
        sackBody.transform.localScale = new Vector3(0.65f, 0.75f, 0.65f);
        Collider col = sackBody.GetComponent<Collider>();
        if (col != null) Destroy(col);

        GameObject ropeTie = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ropeTie.name = "RopeTie";
        ropeTie.transform.SetParent(sack.transform, false);
        ropeTie.transform.localScale = new Vector3(0.4f, 0.08f, 0.4f);
        ropeTie.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        Collider colRope = ropeTie.GetComponent<Collider>();
        if (colRope != null) Destroy(colRope);

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (litShader != null)
        {
            Material sackMat = new Material(litShader);
            Color burlapColor = new Color(0.76f, 0.55f, 0.32f, 1f);
            if (sackMat.HasProperty("_BaseColor")) sackMat.SetColor("_BaseColor", burlapColor);
            if (sackMat.HasProperty("_Color")) sackMat.SetColor("_Color", burlapColor);
            sackBody.GetComponent<MeshRenderer>().material = sackMat;

            Material goldMat = new Material(litShader);
            Color goldColor = new Color(1.0f, 0.82f, 0.15f, 1f);
            if (goldMat.HasProperty("_BaseColor")) goldMat.SetColor("_BaseColor", goldColor);
            if (goldMat.HasProperty("_Color")) goldMat.SetColor("_Color", goldColor);
            ropeTie.GetComponent<MeshRenderer>().material = goldMat;
        }

        GameObject lightObj = new GameObject("SackGlowLight");
        lightObj.transform.SetParent(sack.transform, false);
        Light beaconLight = lightObj.AddComponent<Light>();
        beaconLight.type = LightType.Point;
        beaconLight.color = new Color(0.2f, 1.0f, 0.5f, 1f);
        beaconLight.range = 3.5f;
        beaconLight.intensity = 1.8f;

        return sack;
    }

    private static Vector3 CalculateQuadraticBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        return (uu * p0) + (2f * u * t * p1) + (tt * p2);
    }

    #endregion
}
