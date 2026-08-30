using UnityEngine;
using Unity.Netcode;

public class DestroyableObject : NetworkBehaviour
{
    private NetworkVariable<bool> isDestroyable =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> isDisabled =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private Renderer[] renderers;
    private Collider[] colliders;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);

        isDisabled.OnValueChanged += OnDisabledChanged;

        ApplyState(isDisabled.Value);
    }

    public override void OnNetworkDespawn()
    {
        isDisabled.OnValueChanged -= OnDisabledChanged;

        base.OnNetworkDespawn();
    }

    public void SetDestroyable(bool value)
    {
        if (!IsServer)
            return;

        isDestroyable.Value = value;
    }

    public void DestroyObject()
    {
        if (!IsServer)
            return;

        if (isDisabled.Value)
            return;

        isDisabled.Value = true;
    }

    private void OnDisabledChanged(
        bool previousValue,
        bool newValue)
    {
        if (newValue)
        {
            GameAudio.PlayDestruction(transform.position);
        }
        ApplyState(newValue);
    }

    private void ApplyState(bool disabled)
    {
        if (renderers != null)
        {
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                    renderer.enabled = !disabled;
            }
        }

        if (colliders != null)
        {
            foreach (Collider collider in colliders)
            {
                if (collider != null)
                    collider.enabled = !disabled;
            }
        }
    }

    public void ResetObject()
    {
        if (!IsServer)
            return;

        isDisabled.Value = false;
    }

    public bool IsDestroyable()
    {
        return isDestroyable.Value;
    }
}
