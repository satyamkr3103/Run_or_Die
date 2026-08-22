using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class DestroyablePair : MonoBehaviour
{
    [Header("Objects")]
    [SerializeField] private DestroyableObject objectA;
    [SerializeField] private DestroyableObject objectB;

    [Header("Trigger Zones (Optional - Auto generated if empty)")]
    [SerializeField] private Collider triggerZoneA;
    [SerializeField] private Collider triggerZoneB;

    [Header("Saboteur Trap Visuals")]
    [SerializeField] private GameObject saboteurMarkerPrefab;

    private int trappedBridgeIndex = -1;
    private bool hasTriggered;
    private GameObject activeMarker;

    public DestroyableObject ObjectA => objectA;
    public DestroyableObject ObjectB => objectB;
    public int TrappedBridgeIndex => trappedBridgeIndex;

    private IEnumerator Start()
    {
        SetupTriggerZones();

        yield return new WaitUntil(() =>
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening
        );

        if (!NetworkManager.Singleton.IsServer)
            yield break;

        trappedBridgeIndex = -1;
        hasTriggered = false;
    }

    private void SetupTriggerZones()
    {
        if (triggerZoneA == null && objectA != null)
        {
            triggerZoneA = CreateTriggerForObject(objectA, 0);
        }
        else if (triggerZoneA != null)
        {
            BridgeTriggerZone zone = triggerZoneA.GetComponent<BridgeTriggerZone>() ?? triggerZoneA.gameObject.AddComponent<BridgeTriggerZone>();
            zone.Initialize(this, 0);
        }

        if (triggerZoneB == null && objectB != null)
        {
            triggerZoneB = CreateTriggerForObject(objectB, 1);
        }
        else if (triggerZoneB != null)
        {
            BridgeTriggerZone zone = triggerZoneB.GetComponent<BridgeTriggerZone>() ?? triggerZoneB.gameObject.AddComponent<BridgeTriggerZone>();
            zone.Initialize(this, 1);
        }
    }

    private Collider CreateTriggerForObject(DestroyableObject targetObj, int index)
    {
        Collider objCollider = targetObj.GetComponentInChildren<Collider>();
        Bounds bounds = objCollider != null ? objCollider.bounds : new Bounds(targetObj.transform.position, new Vector3(3f, 1f, 6f));

        GameObject triggerObj = new GameObject($"EntranceTrigger_{index}");
        triggerObj.transform.SetParent(targetObj.transform, false);

        Vector3 localCenter = targetObj.transform.InverseTransformPoint(bounds.center);
        Vector3 localSize = targetObj.transform.InverseTransformVector(bounds.size);
        localSize = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));

        BoxCollider box = triggerObj.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(localCenter.x, localCenter.y + 0.5f, localCenter.z - (localSize.z * 0.4f));
        box.size = new Vector3(Mathf.Max(localSize.x, 2f), Mathf.Max(localSize.y + 1f, 2f), Mathf.Max(localSize.z * 0.35f, 1.5f));

        BridgeTriggerZone zone = triggerObj.AddComponent<BridgeTriggerZone>();
        zone.Initialize(this, index);

        return box;
    }

    public void ArmTriggerBomb(int bridgeIndex)
    {
        trappedBridgeIndex = Mathf.Clamp(bridgeIndex, 0, 1);
        UpdateSaboteurMarker();
    }

    private void UpdateSaboteurMarker()
    {
        if (activeMarker != null)
        {
            Destroy(activeMarker);
            activeMarker = null;
        }

        if (trappedBridgeIndex < 0)
            return;

        DestroyableObject targetBridge = trappedBridgeIndex == 0 ? objectA : objectB;
        if (targetBridge == null)
            return;

        Vector3 markerPos = targetBridge.transform.position + Vector3.up * 1.5f;

        if (saboteurMarkerPrefab != null)
        {
            activeMarker = Instantiate(saboteurMarkerPrefab, markerPos, Quaternion.identity);
            activeMarker.transform.SetParent(targetBridge.transform);
        }
        else
        {
            activeMarker = CreateProceduralMarker(targetBridge.transform, markerPos);
        }

        UpdateMarkerVisibility();
    }

    private GameObject CreateProceduralMarker(Transform parent, Vector3 worldPos)
    {
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "SaboteurTrapMarker";
        marker.transform.position = worldPos;
        marker.transform.localScale = Vector3.one * 0.45f;
        marker.transform.SetParent(parent);

        Collider col = marker.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                             Shader.Find("Sprites/Default") ??
                             Shader.Find("Unlit/Color");

        if (unlitShader != null)
        {
            Material mat = new Material(unlitShader);
            Color bombColor = new Color(1f, 0.2f, 0.1f, 0.9f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", bombColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", bombColor);
            marker.GetComponent<MeshRenderer>().material = mat;
        }

        return marker;
    }

    private void Update()
    {
        if (activeMarker != null)
        {
            activeMarker.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
            float bob = Mathf.Sin(Time.time * 4f) * 0.15f;
            activeMarker.transform.localPosition = new Vector3(
                activeMarker.transform.localPosition.x,
                1.5f + bob,
                activeMarker.transform.localPosition.z
            );

            UpdateMarkerVisibility();
        }
    }

    private void UpdateMarkerVisibility()
    {
        if (activeMarker == null)
            return;

        bool isSaboteur = IsLocalPlayerSaboteur();
        if (activeMarker.activeSelf != isSaboteur)
        {
            activeMarker.SetActive(isSaboteur);
        }
    }

    private bool IsLocalPlayerSaboteur()
    {
        NetworkPlayerRole[] players = FindObjectsByType<NetworkPlayerRole>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRole player in players)
        {
            if (player.IsOwner && player.IsSaboteur())
                return true;
        }
        return false;
    }

    public void OnRunnerEnteredBridge(int enteredBridgeIndex)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer)
            return;

        if (hasTriggered)
            return;

        if (trappedBridgeIndex < 0)
            return;

        hasTriggered = true;

        if (trappedBridgeIndex == 0)
        {
            if (objectA != null)
            {
                objectA.DestroyObject();
            }
        }
        else if (trappedBridgeIndex == 1)
        {
            if (objectB != null)
            {
                objectB.DestroyObject();
            }
        }

        if (activeMarker != null)
        {
            Destroy(activeMarker);
            activeMarker = null;
        }
    }

    public void ResetPair()
    {
        trappedBridgeIndex = -1;
        hasTriggered = false;

        if (objectA != null)
        {
            objectA.ResetObject();
        }

        if (objectB != null)
        {
            objectB.ResetObject();
        }

        if (activeMarker != null)
        {
            Destroy(activeMarker);
            activeMarker = null;
        }
    }
}