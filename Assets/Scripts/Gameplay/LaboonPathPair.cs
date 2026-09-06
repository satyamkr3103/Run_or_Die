using System;
using UnityEngine;

/// <summary>
/// A pair of start and end Transform points defining a travel path for Laboon in the Prototype scene.
/// </summary>
[Serializable]
public class LaboonPathPair
{
    [Tooltip("Descriptive label for this path (e.g. 'Beach Shore', 'Cliff Path', 'Bridge Crossing').")]
    public string pathName = "Path";

    [Tooltip("Starting transform point where Laboon appears.")]
    public Transform startPoint;

    [Tooltip("Ending transform point where Laboon travels towards.")]
    public Transform endPoint;

    [Tooltip("Optional custom travel duration in seconds. If 0 or negative, uses the default duration from WaterRescueManager.")]
    public float customDuration = 0f;

    [Tooltip("Optional custom vertical arc height in meters. If negative, uses the default arc from WaterRescueManager.")]
    public float customArcHeight = -1f;
}
