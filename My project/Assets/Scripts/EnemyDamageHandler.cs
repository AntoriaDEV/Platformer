using UnityEngine;
using System;

namespace Enemies
{
    public class EnemyDamageHandler : MonoBehaviour
    {
        [SerializeField, Min(1)] int maxHealth = 100;

        CharacterHandler character;

        int currentHealth;

        public event Action HealthChanged;

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth => currentHealth;

        public bool IsAlive => currentHealth > 0 && character != null && !character.IsDead;

        void Awake()
        {
            character = GetComponent<CharacterHandler>();

            currentHealth = MaxHealth;

            HealthChanged?.Invoke();
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive || amount <= 0)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);

            HealthChanged?.Invoke();

            if (currentHealth == 0)
            {
                character.Die();
            }
            else
            {
                character.TakeHit();
            }
        }
    }
}