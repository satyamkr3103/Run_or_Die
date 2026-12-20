using UnityEngine;
using Unity.Netcode;

public class NetworkPlayerSpawner : MonoBehaviour
{
    [Header("Player Prefabs")]
    [SerializeField] private GameObject runnerPrefab;
    [SerializeField] private GameObject saboteurPrefab;

    [Header("Spawn Points")]
    [SerializeField] private Transform runnerSpawnPoint;
    [SerializeField] private Transform saboteurSpawnPoint;

    private NetworkManager networkManager;

    private void Awake()
    {
        networkManager =
            GetComponent<NetworkManager>();

        if (networkManager == null)
            return;

        networkManager.OnClientConnectedCallback +=
            OnClientConnected;
    }

    private void OnDestroy()
    {
        if (networkManager == null)
            return;

        networkManager.OnClientConnectedCallback -=
            OnClientConnected;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (!networkManager.IsServer)
            return;

        if (clientId != NetworkManager.ServerClientId && networkManager.ConnectedClientsList.Count > 2)
        {

            networkManager.DisconnectClient(clientId);
            return;
        }

        bool hostIsSaboteur = NetworkSessionData.SelectedRole == NetworkRoleChoice.SaboteurClient;

        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloSaboteur)
            {
                hostIsSaboteur = true;
            }
            else if (GameManager.Instance.GetSoloTestMode() == GameManager.SoloTestMode.SoloRunner)
            {
                hostIsSaboteur = false;
            }
        }

        if (clientId == NetworkManager.ServerClientId)
        {
            if (hostIsSaboteur)
            {

                SpawnSaboteur(clientId);
            }
            else
            {

                SpawnRunner(clientId);
            }
        }
        else
        {
            if (hostIsSaboteur)
            {

                SpawnRunner(clientId);
            }
            else
            {

                SpawnSaboteur(clientId);
            }
        }
    }

    public Transform GetRunnerSpawnTransform()
    {
        if (runnerSpawnPoint != null)
            return runnerSpawnPoint;

        if (GameManager.Instance != null && GameManager.Instance.GetRunnerSpawnPoint() != null)
        {
            runnerSpawnPoint = GameManager.Instance.GetRunnerSpawnPoint();
            return runnerSpawnPoint;
        }

        GameObject directSp = GameObject.Find("RunnerSpawnPoint");
        if (directSp != null)
        {
            runnerSpawnPoint = directSp.transform;
            return runnerSpawnPoint;
        }

        FixedRespawnPoint fixedPt = FindFirstObjectByType<FixedRespawnPoint>();
        if (fixedPt != null)
        {
            runnerSpawnPoint = fixedPt.transform;
            return runnerSpawnPoint;
        }

        return null;
    }

    public Transform GetSaboteurSpawnTransform()
    {
        if (saboteurSpawnPoint != null)
            return saboteurSpawnPoint;

        if (GameManager.Instance != null && GameManager.Instance.GetSaboteurSpawnPoint() != null)
        {
            saboteurSpawnPoint = GameManager.Instance.GetSaboteurSpawnPoint();
            return saboteurSpawnPoint;
        }

        GameObject directSp = GameObject.Find("SaboteurSpawnPoint");
        if (directSp != null)
        {
            saboteurSpawnPoint = directSp.transform;
            return saboteurSpawnPoint;
        }

        return null;
    }

    private void SpawnRunner(ulong clientId)
    {
        if (runnerPrefab == null)
        {

            return;
        }

        Transform spawnPoint = GetRunnerSpawnTransform();
        SpawnPlayer(
            runnerPrefab,
            spawnPoint,
            clientId
        );
    }

    private void SpawnSaboteur(ulong clientId)
    {
        if (saboteurPrefab == null)
        {

            return;
        }

        Transform spawnPoint = GetSaboteurSpawnTransform();
        SpawnPlayer(
            saboteurPrefab,
            spawnPoint,
            clientId
        );
    }

    private void SpawnPlayer(
        GameObject prefab,
        Transform spawnPoint,
        ulong clientId)
    {
        Vector3 position;
        Quaternion rotation;

        if (spawnPoint != null)
        {
            position = spawnPoint.position;
            rotation = spawnPoint.rotation;
        }
        else
        {

            GroundSurface nearestGround = FindFirstObjectByType<GroundSurface>();
            if (nearestGround != null)
            {
                position = nearestGround.transform.position + Vector3.up * 2.0f;
                rotation = Quaternion.identity;
            }
            else
            {
                position = new Vector3(-6.2f, 1.42f, -155.3f);
                rotation = Quaternion.identity;
            }
        }

        if (Physics.Raycast(position + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 6.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = groundHit.point + Vector3.up * 0.15f;
        }
        else
        {
            position += Vector3.up * 0.25f;
        }

        GameObject playerObject =
            Instantiate(prefab, position, rotation);

        NetworkObject networkObject =
            playerObject.GetComponent<NetworkObject>();

        if (networkObject == null)
        {

            Destroy(playerObject);
            return;
        }

        Rigidbody rb =
            playerObject.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.position = position;
            rb.rotation = rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        networkObject.SpawnAsPlayerObject(clientId);

    }
}
