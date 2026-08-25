using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Mountain Hazard Area")]
public class MountainHazardArea : MonoBehaviour
{
    [Header("Mountain Settings")]
    [Tooltip("The mountain terrain/geometry objects where grappling should be disabled.")]
    [SerializeField] private GameObject[] mountainGeometryObjects;

    [Header("Control Station")]
    [SerializeField] private SpikeControlStation controlStation;

    [Header("Editor Gizmos")]
    [SerializeField] private bool showGizmos = true;
    [SerializeField] private Color spikeGizmoColor = new Color(1f, 0.3f, 0.1f, 0.7f);
    [SerializeField] private Color radiusGizmoColor = new Color(1f, 0.8f, 0.2f, 0.3f);

    private void Awake()
    {
        EnsureNonGrappleable();
    }

    private void OnValidate()
    {
        EnsureNonGrappleable();
    }

    private void EnsureNonGrappleable()
    {
        if (mountainGeometryObjects != null)
        {
            foreach (GameObject obj in mountainGeometryObjects)
            {
                if (obj != null && obj.GetComponent<NonGrappleableSurface>() == null)
                {
                    obj.AddComponent<NonGrappleableSurface>();
                }
            }
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!showGizmos)
            return;

        MountainSpike[] spikes = GetComponentsInChildren<MountainSpike>();
        if (spikes == null || spikes.Length == 0)
            return;

        for (int i = 0; i < spikes.Length; i++)
        {
            MountainSpike spike = spikes[i];
            if (spike == null) continue;

            Vector3 pos = spike.transform.position;

            // Draw Spike Position Pin
            Gizmos.color = spikeGizmoColor;
            Gizmos.DrawSphere(pos, 0.4f);

            // Draw Trigger Radius
            Gizmos.color = radiusGizmoColor;
            Gizmos.DrawWireSphere(pos, spike.TriggerRadius);

            // Connect Spikes in Path
            if (i > 0 && spikes[i - 1] != null)
            {
                Gizmos.color = new Color(0.2f, 0.8f, 1.0f, 0.5f);
                Gizmos.DrawLine(spikes[i - 1].transform.position, pos);
            }
        }
    }
#endif
}
