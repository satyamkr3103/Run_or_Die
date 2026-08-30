using UnityEngine;
using Unity.Netcode;

public class BoulderDamage : MonoBehaviour
{
    [SerializeField] private float damage = 30f;
    [SerializeField] private float knockbackForce = 10f;
    [SerializeField] private float upwardForce = 3f;
    [SerializeField] private float knockbackDuration = 0.5f;

    private bool hasHitPlayer;

    private NetworkObject networkObject;

    private void Awake()
    {
        networkObject =
            GetComponent<NetworkObject>();
    }

    private void OnCollisionEnter(
        Collision collision)
    {
        if (hasHitPlayer)
            return;

        PlayerHealth playerHealth =
            collision.gameObject.GetComponent<PlayerHealth>();

        if (playerHealth == null)
            return;

        RunnerShield shield =
            collision.gameObject.GetComponent<RunnerShield>();

        if (shield != null && shield.IsShieldActive())
        {
            Vector3 shieldContact = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            GameAudio.PlayShieldImpact(shieldContact);
            DespawnBoulder();
            return;
        }

        hasHitPlayer = true;

        Vector3 impactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        CameraShake.ShakeBoulder(impactPoint);
        GameAudio.PlayBoulderImpact(impactPoint);

        playerHealth.TakeDamage(damage);

        Rigidbody targetRb =
            collision.gameObject.GetComponent<Rigidbody>();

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

            Vector3 force =
                hitDirection * knockbackForce +
                Vector3.up * upwardForce;

            targetRb.AddForce(force, ForceMode.Impulse);
        }

        RunnerMovement runnerMovement =
            collision.gameObject.GetComponent<RunnerMovement>();

        if (runnerMovement != null)
        {
            runnerMovement.ApplyKnockback(knockbackDuration);
        }

        RunnerAnimationController animController =
            collision.gameObject.GetComponent<RunnerAnimationController>();

        if (animController != null)
        {
            animController.PlayHitReaction();
        }

        DespawnBoulder();
    }

    private void DespawnBoulder()
    {
        if (networkObject != null &&
            networkObject.IsSpawned)
        {
            networkObject.Despawn();
        }
    }
}
