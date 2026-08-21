using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SaboteurHUD : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Slider energyBar;
    [SerializeField] private TMP_Text energyText;

    private SaboteurEnergy localEnergy;

    private void Start()
    {
        FindLocalSaboteur();

        if (localEnergy != null &&
            energyBar != null)
        {
            energyBar.maxValue =
                localEnergy.GetMaxEnergy();
        }
    }

    private void Update()
    {
        if (localEnergy == null)
            return;

        UpdateEnergy();
    }

    private void FindLocalSaboteur()
    {
        NetworkPlayerRole[] players =
            FindObjectsByType<NetworkPlayerRole>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerRole player in players)
        {
            if (!player.IsOwner ||
                !player.IsSaboteur())
            {
                continue;
            }

            localEnergy =
                player.GetComponent<SaboteurEnergy>();

            return;
        }
    }

    private void UpdateEnergy()
    {
        float current =
            localEnergy.GetCurrentEnergy();

        if (energyBar != null)
        {
            energyBar.value = current;
        }

        if (energyText != null)
        {
            float max =
                localEnergy.GetMaxEnergy();

            energyText.text =
                $"{current:F0} / {max:F0}";
        }
    }
}