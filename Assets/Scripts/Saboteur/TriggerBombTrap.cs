using UnityEngine;
using Unity.Netcode;

public class TriggerBombTrap : MonoBehaviour
{
    [SerializeField] private float damage = 45f;
    [SerializeField] private float blastRadius = 5f;
    [SerializeField] private GameObject explosionPrefab;

    private DestroyableObject boundDestroyable;
    private GameObject activeMarker;
    private Material runtimeMarkerMat;
    private bool isArmed = false;
    private bool hasDetonated = false;

    public bool IsArmed => isArmed && !hasDetonated;
    public DestroyableObject BoundDestroyable => boundDestroyable;

    public void Initialize(DestroyableObject destroyable, float bombDamage, float radius, GameObject vfxPrefab, GameObject markerPrefab = null)
    {
        boundDestroyable = destroyable;
        damage = bombDamage;
        blastRadius = radius;
        explosionPrefab = vfxPrefab;
        isArmed = true;
        hasDetonated = false;

        SetupTriggerCollider();
        CreateSaboteurMarker(markerPrefab);
    }

    private void SetupTriggerCollider()
    {
        Collider existingCollider = GetComponent<Collider>();
        if (existingCollider == null || !existingCollider.isTrigger)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;

            if (boundDestroyable != null)
            {
                Collider objCol = boundDestroyable.GetComponentInChildren<Collider>();
                if (objCol != null)
                {
                    Bounds bounds = objCol.bounds;
                    Vector3 localCenter = transform.InverseTransformPoint(bounds.center);
                    Vector3 localSize = transform.InverseTransformVector(bounds.size);
                    box.center = new Vector3(localCenter.x, localCenter.y + 0.6f, localCenter.z);
                    box.size = new Vector3(Mathf.Abs(localSize.x) * 1.1f, Mathf.Max(Mathf.Abs(localSize.y) + 1.5f, 2f), Mathf.Abs(localSize.z) * 1.1f);
                }
                else
                {
                    box.size = new Vector3(4f, 2.5f, 4f);
                    box.center = Vector3.up * 1f;
                }
            }
            else
            {
                box.size = new Vector3(3.5f, 2.5f, 3.5f);
                box.center = Vector3.up * 1f;
            }
        }
    }

    private void CreateSaboteurMarker(GameObject markerPrefab)
    {
        if (activeMarker != null)
        {
            Destroy(activeMarker);
            activeMarker = null;
        }

        if (runtimeMarkerMat != null)
        {
            Destroy(runtimeMarkerMat);
            runtimeMarkerMat = null;
        }

        Vector3 markerPos = transform.position + Vector3.up * 1.5f;

        if (markerPrefab != null)
        {
            activeMarker = Instantiate(markerPrefab, markerPos, Quaternion.identity);
            activeMarker.transform.SetParent(transform);
        }
        else
        {
            activeMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            activeMarker.name = "SaboteurTrapMarker";
            activeMarker.transform.position = markerPos;
            activeMarker.transform.localScale = Vector3.one * 0.5f;
            activeMarker.transform.SetParent(transform);

            Collider col = activeMarker.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ??
                                 Shader.Find("Sprites/Default") ??
                                 Shader.Find("Unlit/Color");

            if (unlitShader != null)
            {
                runtimeMarkerMat = new Material(unlitShader);
                Color bombColor = new Color(1f, 0.15f, 0.1f, 0.95f);
                if (runtimeMarkerMat.HasProperty("_BaseColor")) runtimeMarkerMat.SetColor("_BaseColor", bombColor);
                if (runtimeMarkerMat.HasProperty("_Color")) runtimeMarkerMat.SetColor("_Color", bombColor);
                activeMarker.GetComponent<MeshRenderer>().material = runtimeMarkerMat;
            }
        }

        UpdateMarkerVisibility();
    }

    private void Update()
    {
        if (activeMarker != null)
        {
            activeMarker.transform.Rotate(Vector3.up, 100f * Time.deltaTime, Space.World);
            float bob = Mathf.Sin(Time.time * 4.5f) * 0.18f;
            activeMarker.transform.localPosition = new Vector3(
                activeMarker.transform.localPosition.x,
                1.5f + bob,
                activeMarker.transform.localPosition.z
            );

            UpdateMarkerVisibility();
        }
    }

    private float nextVisibilityCheckTime = 0f;

    private void UpdateMarkerVisibility()
    {
        if (activeMarker == null) return;

        if (Time.time < nextVisibilityCheckTime) return;
        nextVisibilityCheckTime = Time.time + 0.4f;

        bool isSaboteur = MountainSpike.CheckIsLocalSaboteur();
        if (activeMarker.activeSelf != isSaboteur)
        {
            activeMarker.SetActive(isSaboteur);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isArmed || hasDetonated)
            return;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsServer)
            return;

        NetworkPlayerRole playerRole = other.GetComponentInParent<NetworkPlayerRole>();
        if (playerRole != null && !playerRole.IsRunner())
            return;

        if (other.CompareTag("Player") || playerRole != null)
        {
            Detonate();
        }
    }

    public void Detonate()
    {
        if (hasDetonated) return;
        hasDetonated = true;
        isArmed = false;

        Vector3 blastPos = transform.position;
        GameAudio.PlayTriggerBomb(blastPos);

        if (boundDestroyable != null)
        {
            boundDestroyable.DestroyObject();
        }

        Collider[] hits = Physics.OverlapSphere(blastPos, blastRadius);
        bool runnerDamaged = false;
        bool runnerShielded = false;

        foreach (Collider hit in hits)
        {
            PlayerHealth health = hit.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                RunnerShield shield = hit.GetComponentInParent<RunnerShield>();
                if (shield != null && shield.IsShieldActive())
                {
                    runnerShielded = true;
                    continue;
                }

                runnerDamaged = true;
                health.TakeDamage(damage);
                if (MatchScoreManager.Instance != null)
                {
                    MatchScoreManager.Instance.RegisterBombHit();
                }
            }

            DestroyableObject destroyable = hit.GetComponentInParent<DestroyableObject>();
            if (destroyable != null && destroyable != boundDestroyable)
            {
                destroyable.DestroyObject();
            }
        }

        if (!runnerDamaged && SeagullDeliveryManager.Instance != null)
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.IsServer)
            {
                NetworkPlayerRole runner = SeagullDeliveryManager.Instance.GetRunnerPlayer();
                if (runner != null)
                {
                    float dist = Vector3.Distance(blastPos, runner.transform.position);
                    if (dist <= blastRadius * 1.6f || runnerShielded)
                    {
                        SeagullDeliveryManager.Instance.RegisterBombDodge(blastPos);
                    }
                }
            }
        }

        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, blastPos, Quaternion.identity);
            Destroy(explosion, 3f);
        }

        TriggerBombAbility ability = FindFirstObjectByType<TriggerBombAbility>();
        if (ability != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
        {
            ability.BroadcastDetonate(blastPos);
        }

        CleanupLocalTrap();
    }

    public void CleanupLocalTrap()
    {
        if (activeMarker != null)
        {
            Destroy(activeMarker);
            activeMarker = null;
        }

        if (runtimeMarkerMat != null)
        {
            Destroy(runtimeMarkerMat);
            runtimeMarkerMat = null;
        }

        if (boundDestroyable == null)
        {
            Destroy(gameObject, 0.1f);
        }
        else
        {
            Destroy(this, 0.1f);
        }
    }

    private void OnDestroy()
    {
        if (runtimeMarkerMat != null)
        {
            Destroy(runtimeMarkerMat);
            runtimeMarkerMat = null;
        }
    }
}
