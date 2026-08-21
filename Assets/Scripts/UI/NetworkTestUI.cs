using UnityEngine;

public class NetworkTestUI : MonoBehaviour
{
    private void OnGUI()
    {
        if (GUI.Button(
            new Rect(20, 20, 150, 40),
            "Start Host"))
        {
            Unity.Netcode.NetworkManager.Singleton
                .StartHost();
        }

        if (GUI.Button(
            new Rect(20, 70, 150, 40),
            "Start Client"))
        {
            Unity.Netcode.NetworkManager.Singleton
                .StartClient();
        }

        if (GUI.Button(
            new Rect(20, 120, 150, 40),
            "Rematch"))
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.RequestRematch();
            }
        }
    }
}