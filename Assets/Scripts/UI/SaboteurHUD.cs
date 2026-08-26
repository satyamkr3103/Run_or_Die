using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SaboteurHUD : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Slider energyBar;
    [SerializeField] private TMP_Text energyText;

    private SaboteurEnergy localEnergy;

    private void OnEnable()
    {
        FindLocalSaboteur();
        UpdateUI();
    }

    private void Start()
    {
        FindLocalSaboteur();
        UpdateUI();
    }

    private void Update()
    {
        if (localEnergy == null)
        {
            FindLocalSaboteur();
        }

        UpdateUI();
    }

    private void FindLocalSaboteur()
    {
        NetworkPlayerRole[] players =
            FindObjectsByType<NetworkPlayerRole>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerRole player in players)
        {
            if (!player.IsOwner || !player.IsSaboteur())
            {
                continue;
            }

            localEnergy = player.GetComponent<SaboteurEnergy>();
            if (localEnergy != null && energyBar != null)
            {
                energyBar.maxValue = localEnergy.GetMaxEnergy();
            }
            return;
        }

        // Fallback: In singleplayer or before role replication completes, find any active SaboteurEnergy
        if (localEnergy == null)
        {
            SaboteurEnergy[] energies = FindObjectsByType<SaboteurEnergy>(FindObjectsSortMode.None);
            foreach (SaboteurEnergy energy in energies)
            {
                if (!energy.IsSpawned || energy.IsOwner)
                {
                    localEnergy = energy;
                    if (energyBar != null)
                    {
                        energyBar.maxValue = localEnergy.GetMaxEnergy();
                    }
                    return;
                }
            }
        }
    }

    private void UpdateUI()
    {
        if (localEnergy == null)
            return;

        float current = localEnergy.GetCurrentEnergy();
        float max = localEnergy.GetMaxEnergy();

        if (energyBar != null)
        {
            if (energyBar.maxValue != max)
            {
                energyBar.maxValue = max;
            }
            energyBar.value = current;
        }

        if (energyText != null)
        {
            energyText.text = $"{Mathf.FloorToInt(current)} / {Mathf.FloorToInt(max)}";
        }
    }
}