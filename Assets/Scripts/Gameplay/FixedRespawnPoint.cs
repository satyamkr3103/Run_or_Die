using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Gameplay/Fixed Respawn Point")]
public class FixedRespawnPoint : MonoBehaviour
{
    [Tooltip("Optional name or description for this respawn point (e.g. 'Beach Platform', 'Mountain Summit').")]
    public string pointName = "Respawn Point";

    [Header("Saboteur Camera Association")]
    [Tooltip("The 0-based CCTV camera index (0 to 21, e.g. 0 for Cam 0, 4 for Cam 4). Set to -1 if using cctvCameraNumber.")]
    public int cctvCameraIndex = -1;

    [Tooltip("The CCTV camera number (1 to 22, matching HUD CAM # like CAM 1 = 1, CAM 16 = 16) directly overlooking this spawn point. Set to 0 to auto-detect.")]
    public int cctvCameraNumber = 0;

    [Tooltip("Direct reference to the CCTV camera overlooking this spawn point (optional alternative).")]
    public Camera assignedCamera;

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.1f, 0.85f, 0.95f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, 1.0f);
        Gizmos.DrawRay(transform.position, transform.forward * 2.0f);
        Gizmos.DrawRay(transform.position, Vector3.up * 4.0f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(transform.position, 0.5f);
        Gizmos.DrawWireSphere(transform.position, 1.5f);
    }
}
