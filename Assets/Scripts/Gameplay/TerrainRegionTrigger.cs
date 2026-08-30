using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Terrain Region Trigger")]
[RequireComponent(typeof(Collider))]
public class TerrainRegionTrigger : MonoBehaviour
{
    public enum RegionType
    {
        Ground,
        Water,
        Lava,
        Ice,
        Wind,
        Checkpoint
    }

    [Tooltip("The type of terrain region this trigger volume represents.")]
    [SerializeField] private RegionType regionType = RegionType.Ground;

    public RegionType Region => regionType;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnValidate()
    {
        Collider col = GetComponent<Collider>();
        if (col != null && !col.isTrigger)
        {
            Debug.LogWarning(
                $"[TerrainRegionTrigger] Collider on '{gameObject.name}' must have Is Trigger enabled.",
                this);
        }
    }
}
