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

        if (clientId > 1)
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

    private void SpawnRunner(ulong clientId)
    {
        if (runnerPrefab == null)
            return;

        SpawnPlayer(
            runnerPrefab,
            runnerSpawnPoint,
            clientId
        );
    }

    private void SpawnSaboteur(ulong clientId)
    {
        if (saboteurPrefab == null)
            return;

        SpawnPlayer(
            saboteurPrefab,
            saboteurSpawnPoint,
            clientId
        );
    }

    private void SpawnPlayer(
        GameObject prefab,
        Transform spawnPoint,
        ulong clientId)
    {
        Vector3 position =
            spawnPoint != null
                ? spawnPoint.position
                : Vector3.zero;

        Quaternion rotation =
            spawnPoint != null
                ? spawnPoint.rotation
                : Quaternion.identity;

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
        }

        networkObject.SpawnAsPlayerObject(clientId);
    }
}
