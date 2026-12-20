using System.Collections;
using UnityEngine;
using Unity.Netcode;

public class ExplosionAbility : NetworkBehaviour
{
    [Header("Explosion")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float explosionRadius = 5f;
    [SerializeField] private float runnerDamage = 50f;

    [Header("Knockback")]
    [SerializeField] private float knockbackForce = 12f;
    [SerializeField] private float upwardForce = 4f;
    [SerializeField] private float knockbackDuration = 0.5f;

    [Header("Warning")]
    [SerializeField] private float warningDuration = 0.8f;
    [SerializeField] private GameObject warningPrefab;

    [Header("Energy")]
    [SerializeField] private float energyCost = 25f;

    [Header("References")]
    [SerializeField] private SaboteurEnergy energy;

    public float EnergyCost => energyCost;

    private int activeExplosionCount = 0;

    private void Awake()
    {
        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>() ?? GetComponentInParent<SaboteurEnergy>();
        }
    }

    public void Activate(Vector3 position)
    {
        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (IsServer)
        {
            StartExplosion(position);
        }
        else
        {
            RequestExplosionRpc(position);
        }
    }

    [Rpc(
        SendTo.Server,
        InvokePermission = RpcInvokePermission.Everyone
    )]
    private void RequestExplosionRpc(Vector3 position)
    {
        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        StartExplosion(position);
    }

    private void StartExplosion(Vector3 position)
    {
        if (!IsServer)
        {
            return;
        }

        if (energy == null)
        {
            energy = GetComponent<SaboteurEnergy>() ?? GetComponentInParent<SaboteurEnergy>();
        }

        if (energy == null)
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

        StartCoroutine(ExplosionSequence(position));
    }

    private IEnumerator ExplosionSequence(Vector3 position)
    {
        activeExplosionCount++;

        ShowWarningRpc(position);

        yield return new WaitForSeconds(warningDuration);

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            activeExplosionCount = Mathf.Max(0, activeExplosionCount - 1);
            yield break;
        }

        Explode(position);

        activeExplosionCount = Mathf.Max(0, activeExplosionCount - 1);
    }

    [Rpc(SendTo.Everyone)]
    private void ShowWarningRpc(Vector3 position)
    {
        if (warningPrefab == null)
            return;

        GameObject warning = Instantiate(
            warningPrefab,
            position + Vector3.up * 0.08f,
            Quaternion.identity
        );

        Destroy(warning, warningDuration);
    }

    private void Explode(Vector3 position)
    {
        if (!IsServer)
            return;

        ShowExplosionRpc(position);

        Collider[] objectsHit =
            Physics.OverlapSphere(
                position,
                explosionRadius
            );

        bool runnerHit = false;
        bool runnerInThreatProximity = false;

        foreach (Collider objectHit in objectsHit)
        {
            PlayerHealth playerHealth =
                objectHit.GetComponentInParent<PlayerHealth>();

            if (playerHealth == null)
                continue;

            RunnerShield shield =
                objectHit.GetComponentInParent<RunnerShield>();

            if (shield != null && shield.IsShieldActive())
            {

                runnerInThreatProximity = true;
                continue;
            }

            runnerHit = true;
            playerHealth.TakeDamage(runnerDamage);

            if (MatchScoreManager.Instance != null)
            {
                MatchScoreManager.Instance.RegisterBombHit();
            }

            NetworkObject netObj =
                objectHit.GetComponentInParent<NetworkObject>();

            if (netObj == null)
                continue;

            Rigidbody targetRb =
                objectHit.GetComponentInParent<Rigidbody>();

            if (targetRb == null)
                continue;

            Vector3 direction =
                targetRb.position - position;

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.01f)
                direction = Vector3.forward;
            else
                direction.Normalize();

            Vector3 force =
                direction * knockbackForce +
                Vector3.up * upwardForce;

            ApplyExplosionKnockbackRpc(
                netObj.NetworkObjectId,
                force,
                knockbackDuration
            );
        }

        if (!runnerHit && SeagullDeliveryManager.Instance != null)
        {
            NetworkPlayerRole runner = SeagullDeliveryManager.Instance.GetRunnerPlayer();
            if (runner != null)
            {
                float dist = Vector3.Distance(position, runner.transform.position);
                if (dist <= explosionRadius * 1.6f || runnerInThreatProximity)
                {
                    SeagullDeliveryManager.Instance.RegisterExplosionDodge(position);
                }
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void ApplyExplosionKnockbackRpc(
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

        Rigidbody targetRb =
            netObj.GetComponent<Rigidbody>();

        if (targetRb != null)
        {
            targetRb.AddForce(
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
    }

    [Rpc(SendTo.Everyone)]
    private void ShowExplosionRpc(Vector3 position)
    {
        CameraShake.ShakeExplosion(position);
        GameAudio.PlayExplosion(position);

        if (explosionPrefab == null)
            return;

        GameObject explosion = Instantiate(
            explosionPrefab,
            position,
            Quaternion.identity
        );

        Destroy(explosion, 3f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            transform.position,
            explosionRadius
        );
    }
}
