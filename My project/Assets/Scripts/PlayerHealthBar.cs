using Enemies;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] EnemyDamageHandler playerHealth;

    Slider slider;

    void Awake()
    {
        slider = GetComponent<Slider>();

        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        slider.wholeNumbers = true;
        slider.minValue = 0;
    }

    void OnEnable()
    {
        if (!playerHealth)
        {
            return;
        }

        playerHealth.HealthChanged += Refresh;

        Refresh();
    }

    void OnDisable()
    {
        if (playerHealth)
        {
            playerHealth.HealthChanged -= Refresh;
        }
    }

    void Refresh()
    {
        slider.maxValue = playerHealth.MaxHealth;
        slider.SetValueWithoutNotify(playerHealth.CurrentHealth);
    }
}