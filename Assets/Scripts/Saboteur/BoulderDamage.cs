using UnityEngine;
using Unity.Netcode;

public class BoulderDamage : NetworkBehaviour
{
    [Header("Damage & Knockback")]
    [SerializeField] private float damage = 20f;
    [SerializeField] private float knockbackForce = 7f;
    [SerializeField] private float upwardForce = 3f;
    [SerializeField] private float knockbackDuration = 0.5f;

    [Header("Lifetime")]
    [SerializeField] private float lifetime = 12f;

    private float currentLifetime = 0f;
    private bool hasHitPlayer = false;
    private bool isDespawning = false;
    private float minDistanceToRunner = float.MaxValue;
    private const float BOULDER_DODGE_DISTANCE = 16.0f;

    private NetworkObject networkObject;

    private void Awake()
    {
        networkObject = GetComponent<NetworkObject>();
    }

    public void SetLifetime(float newLifetime)
    {
        if (newLifetime > 0.1f)
        {
            lifetime = newLifetime;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        currentLifetime = 0f;
        isDespawning = false;
        hasHitPlayer = false;
        minDistanceToRunner = float.MaxValue;
    }

    private void Update()
    {
        if (isDespawning) return;

        currentLifetime += Time.deltaTime;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (IsServer)
            {
                if (!hasHitPlayer && SeagullDeliveryManager.Instance != null)
                {
                    NetworkPlayerRole runner = SeagullDeliveryManager.Instance.GetRunnerPlayer();
                    if (runner != null)
                    {
                        float dist = Vector3.Distance(transform.position, runner.transform.position);
                        if (dist < minDistanceToRunner)
                        {
                            minDistanceToRunner = dist;
                        }
                    }
                }

                if (currentLifetime >= lifetime)
                {
                    DespawnBoulder();
                }
            }
            else
            {

                if (currentLifetime >= lifetime + 3.0f)
                {
                    DespawnBoulder();
                }
            }
        }
        else
        {

            if (!hasHitPlayer && SeagullDeliveryManager.Instance != null)
            {
                NetworkPlayerRole runner = SeagullDeliveryManager.Instance.GetRunnerPlayer();
                if (runner != null)
                {
                    float dist = Vector3.Distance(transform.position, runner.transform.position);
                    if (dist < minDistanceToRunner)
                    {
                        minDistanceToRunner = dist;
                    }
                }
            }

            if (currentLifetime >= lifetime)
            {
                DespawnBoulder();
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasHitPlayer || isDespawning)
            return;

        PlayerHealth playerHealth = collision.gameObject.GetComponent<PlayerHealth>() ??
                                    collision.gameObject.GetComponentInParent<PlayerHealth>();

        if (playerHealth == null)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !IsServer)
        {
            return;
        }

        RunnerShield shield = collision.gameObject.GetComponent<RunnerShield>() ??
                              collision.gameObject.GetComponentInParent<RunnerShield>();

        if (shield != null && shield.IsShieldActive())
        {
            Vector3 shieldContact = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            GameAudio.PlayShieldImpact(shieldContact);

            if (SeagullDeliveryManager.Instance != null && (IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening))
            {
                SeagullDeliveryManager.Instance.RegisterBoulderDodge(transform.position);
            }

            DespawnBoulder();
            return;
        }

        hasHitPlayer = true;

        Vector3 impactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        CameraShake.ShakeBoulder(impactPoint);
        GameAudio.PlayBoulderImpact(impactPoint);

        playerHealth.TakeDamage(damage);

        if (MatchScoreManager.Instance != null)
        {
            MatchScoreManager.Instance.RegisterBoulderHit();
        }

        Rigidbody targetRb = collision.gameObject.GetComponent<Rigidbody>() ??
                             collision.gameObject.GetComponentInParent<Rigidbody>();

        if (targetRb != null)
        {
            Rigidbody boulderRb = GetComponent<Rigidbody>();
            Vector3 hitDirection = boulderRb != null
                ? boulderRb.linearVelocity.normalized
                : (collision.transform.position - transform.position).normalized;

            hitDirection.y = 0f;
            if (hitDirection.sqrMagnitude < 0.01f)
                hitDirection = Vector3.forward;
            else
                hitDirection.Normalize();

            Vector3 force = hitDirection * knockbackForce + Vector3.up * upwardForce;
            targetRb.AddForce(force, ForceMode.Impulse);
        }

        RunnerMovement runnerMovement = collision.gameObject.GetComponent<RunnerMovement>() ??
                                        collision.gameObject.GetComponentInParent<RunnerMovement>();

        if (runnerMovement != null)
        {
            runnerMovement.ApplyKnockback(knockbackDuration);
        }

        RunnerAnimationController animController = collision.gameObject.GetComponent<RunnerAnimationController>() ??
                                                   collision.gameObject.GetComponentInParent<RunnerAnimationController>();

        if (animController != null)
        {
            animController.PlayHitReaction();
        }

        DespawnBoulder();
    }

    private void DespawnBoulder()
    {
        if (isDespawning) return;
        isDespawning = true;

        if (!hasHitPlayer && minDistanceToRunner <= BOULDER_DODGE_DISTANCE)
        {
            if (SeagullDeliveryManager.Instance != null && (IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening))
            {
                SeagullDeliveryManager.Instance.RegisterBoulderDodge(transform.position);
            }
        }

        if (networkObject == null)
        {
            networkObject = GetComponent<NetworkObject>();
        }

        if (networkObject != null && networkObject.IsSpawned)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                networkObject.Despawn(true);
                return;
            }
        }

        Destroy(gameObject);
    }
}
