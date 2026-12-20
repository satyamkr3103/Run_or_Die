using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class PushBlastAbility : NetworkBehaviour
{
    [Header("Push Blast")]
    [SerializeField] private float blastRadius = 4f;
    [SerializeField] private float pushForce = 15f;
    [SerializeField] private float upwardForce = 2f;
    [SerializeField] private float knockbackDuration = 0.5f;

    [Header("Warning")]
    [SerializeField] private float warningDuration = 1f;
    [SerializeField] private GameObject warningPrefab;

    [Header("Visual")]
    [SerializeField] private GameObject blastPrefab;

    [Header("Energy")]
    [SerializeField] private float energyCost = 20f;

    [Header("Ability Status")]
    [SerializeField] private bool isAbilityEnabled = false;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    public float EnergyCost => energyCost;
    public bool IsAbilityEnabled => isAbilityEnabled;

    private int activeBlastCount = 0;

    public void Activate(Vector3 position)
    {
        if (!isAbilityEnabled)
            return;
        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (!IsServer || energy == null)
        {
            return;
        }

        SaboteurAbilityRestriction restriction = GetComponent<SaboteurAbilityRestriction>();
        if (restriction != null && restriction.IsTargetInsideDenialRadius(position))
        {
            return;
        }

        if (!energy.TryUseEnergy(energyCost))
            return;

        StartCoroutine(BlastSequence(position));
    }

    private IEnumerator BlastSequence(Vector3 position)
    {
        activeBlastCount++;

        ShowWarningRpc(position);

        yield return new WaitForSeconds(warningDuration);

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            activeBlastCount = Mathf.Max(0, activeBlastCount - 1);
            yield break;
        }

        PerformBlast(position);

        activeBlastCount = Mathf.Max(0, activeBlastCount - 1);
    }

    [Rpc(SendTo.Everyone)]
    private void ShowWarningRpc(Vector3 position)
    {
        if (warningPrefab == null)
            return;

        GameObject warning = Instantiate(
            warningPrefab,
            position,
            Quaternion.identity
        );

        warning.transform.localScale =
            Vector3.one * blastRadius;

        Destroy(warning, warningDuration);
    }

    private void PerformBlast(Vector3 position)
    {
        if (!IsServer)
            return;

        ShowBlastRpc(position);

        Collider[] objectsHit =
            Physics.OverlapSphere(
                position,
                blastRadius
            );

        foreach (Collider objectHit in objectsHit)
        {
            bool isPlayer = objectHit.CompareTag("Player") ||
                            (objectHit.transform.root != null && objectHit.transform.root.CompareTag("Player")) ||
                            objectHit.GetComponentInParent<PlayerHealth>() != null;

            if (!isPlayer)
                continue;

            RunnerShield shield =
                objectHit.GetComponentInParent<RunnerShield>();

            if (shield != null &&
                shield.IsShieldActive())
            {
                continue;
            }

            Rigidbody targetRigidbody =
                objectHit.GetComponentInParent<Rigidbody>();

            if (targetRigidbody == null)
                continue;

            Vector3 direction =
                targetRigidbody.position - position;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
            {
                direction = Vector3.forward;
            }
            else
            {
                direction.Normalize();
            }

            Vector3 force =
                direction * pushForce +
                Vector3.up * upwardForce;

            NetworkObject netObj =
                objectHit.GetComponentInParent<NetworkObject>();

            if (netObj != null)
            {
                if (MatchScoreManager.Instance != null)
                {
                    MatchScoreManager.Instance.RegisterPushBlastHit();
                }

                ApplyPushBlastRpc(
                    netObj.NetworkObjectId,
                    force,
                    knockbackDuration
                );
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ApplyPushBlastRpc(
        ulong targetNetworkId,
        Vector3 force,
        float duration)
    {
        if (!NetworkManager.Singleton.SpawnManager
            .SpawnedObjects.TryGetValue(
                targetNetworkId,
                out NetworkObject netObj))
        {
            return;
        }

        Rigidbody targetRigidbody =
            netObj.GetComponent<Rigidbody>();

        if (targetRigidbody != null)
        {
            targetRigidbody.AddForce(
                force,
                ForceMode.Impulse
            );
        }

        RunnerMovement runnerMovement =
            netObj.GetComponent<RunnerMovement>();

        if (runnerMovement != null)
        {
            runnerMovement.ApplyKnockback(duration);
        }

        RunnerAnimationController animController =
            netObj.GetComponent<RunnerAnimationController>();

        if (animController != null)
        {
            animController.PlayHitReaction();
        }

        if (netObj.IsOwner)
        {
            CameraShake.Shake(0.34f, 0.75f, 1.35f);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ShowBlastRpc(Vector3 position)
    {
        CameraShake.ShakePushBlast(position);
        GameAudio.PlayPushBlast(position);

        if (blastPrefab == null)
            return;

        GameObject blast = Instantiate(
            blastPrefab,
            position,
            Quaternion.identity
        );

        Destroy(blast, 3f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        Gizmos.DrawWireSphere(
            transform.position,
            blastRadius
        );
    }
}
