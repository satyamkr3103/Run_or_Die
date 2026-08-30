using UnityEngine;
using Unity.Netcode;

public class PlayerDeath : NetworkBehaviour
{
    [SerializeField] private float deathHeight = -10f;

    private bool isDead;

    private Rigidbody rb;
    private PlayerHealth health;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        health = GetComponent<PlayerHealth>();
    }

    private void Update()
    {
        if (!IsServer || isDead)
            return;

        if (GameManager.Instance != null &&
            !GameManager.Instance.IsPlaying())
        {
            return;
        }

        if (WaterRescueManager.Instance != null && WaterRescueManager.Instance.IsRescueActive)
        {
            return;
        }

        if (transform.position.y <= deathHeight)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;

        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }

        if (health != null)
        {
            health.KillRunner();
        }
        else if (GameManager.Instance != null)
        {
            GameManager.Instance.RunnerLoses();
        }
    }

    public void ResetDeath()
    {
        if (!IsServer)
            return;

        isDead = false;
    }
}
