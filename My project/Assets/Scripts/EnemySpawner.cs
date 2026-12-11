using UnityEngine;
using UnityEngine.AI;

namespace Enemies
{
    public class EnemySpawner : MonoBehaviour
    {
        [SerializeField] EnemyHandler enemyPrefab;
        [SerializeField] Transform player;
        [SerializeField, Min(0.1f)] float navMeshSearchRadius = 2f;

        private void Start()
        {
            Spawn();
        }
        public void Spawn()
        {
            SpawnPrefab(enemyPrefab);
        }

        public EnemyHandler SpawnPrefab(EnemyHandler enemyPrefab)
        {
            if (!enemyPrefab)
            {
                return null;
            }

            NavMeshAgent prefab = enemyPrefab.GetComponent<NavMeshAgent>();

            if (!prefab || !prefab.enabled)
            {
                return null;
            }

            var filter = new NavMeshQueryFilter
            {
                agentTypeID = prefab.agentTypeID,
                areaMask = prefab.areaMask
            };

            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, navMeshSearchRadius, filter))
            {
                return null;
            }

            EnemyHandler enemy = Instantiate(enemyPrefab, hit.position, transform.rotation);

            if (player)
            {
                enemy.SetTarget(player);
            }

            enemy.gameObject.SetActive(true);

            return enemy;
        }
    }
}