using UnityEngine;
using Unity.Netcode;
using System.Collections;

public class DestroyablePair : MonoBehaviour
{
    [Header("Objects")]
    [SerializeField] private DestroyableObject objectA;
    [SerializeField] private DestroyableObject objectB;

    private IEnumerator Start()
    {
        yield return new WaitUntil(() =>
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening
        );

        if (!NetworkManager.Singleton.IsServer)
            yield break;

        ChooseRandomObject();
    }

    private void ChooseRandomObject()
    {
        if (objectA == null || objectB == null)
            return;

        bool destroyA = Random.value < 0.5f;

        objectA.SetDestroyable(destroyA);
        objectB.SetDestroyable(!destroyA);

        objectA.ResetObject();
        objectB.ResetObject();
    }

    public void ResetPair()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer)
        {
            return;
        }

        ChooseRandomObject();
    }
}