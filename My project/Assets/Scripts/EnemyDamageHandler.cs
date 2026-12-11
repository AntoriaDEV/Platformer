using UnityEngine;
using UnityEngine.Events;

namespace Enemies
{
    public class EnemyDamageHandler : MonoBehaviour
    {
        [SerializeField, Min(1)]
        private int maxHealth = 100;

        private CharacterHandler character;
        private int currentHealth;

        public int CurrentHealth => currentHealth;

        public bool IsAlive => currentHealth > 0 && character != null && !character.IsDead;

        private void Awake()
        {
            character = GetComponent<CharacterHandler>();
            currentHealth = Mathf.Max(1, maxHealth);
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive || amount <= 0)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - amount);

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

