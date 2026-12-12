using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace Enemies
{
    public class EnemySpawner : MonoBehaviour
    {
        [SerializeField] List<Transform> spawnPoints = new List<Transform>();
        [SerializeField] EnemyHandler[] enemyPrefabs;
        [SerializeField] Transform player;

        [SerializeField] bool spawnOnStart = true;

        [FormerlySerializedAs("startingEnemyCount")]
        [SerializeField, Min(1)] int enemiesPerSpawnPoint = 3;

        [SerializeField, Min(0.1f)] float spawnRadius = 10f;
        [SerializeField, Min(0.1f)] float navMeshSearchRadius = 2f;
        [SerializeField, Min(0.1f)] float maxHeightDifference = 3f;
        [SerializeField, Min(1)] int spawnAttempts = 20;

        void Start()
        {
            if (!spawnOnStart)
            {
                return;
            }

            if (spawnPoints == null || spawnPoints.Count == 0)
            {
                return;
            }

            foreach (Transform spawnPoint in spawnPoints)
            {
                if (!spawnPoint)
                {
                    continue;
                }

                for (int i = 0; i < enemiesPerSpawnPoint; i++)
                {
                    SpawnRandom(spawnPoint);
                }
            }
        }

        public void Spawn()
        {
            SpawnRandom(null);
        }

        void SpawnRandom(Transform spawnPoint)
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0)
            {
                return;
            }

            int index = Random.Range(0, enemyPrefabs.Length);

            SpawnAt(enemyPrefabs[index], spawnPoint);
        }

        public EnemyHandler SpawnPrefab(EnemyHandler enemyPrefab)
        {
            return SpawnAt(enemyPrefab, null);
        }

        EnemyHandler SpawnAt(EnemyHandler enemyPrefab, Transform spawnPoint)
        {
            if (!enemyPrefab)
            {
                return null;
            }

            if (spawnPoints == null || spawnPoints.Count == 0)
            {
                return null;
            }

            NavMeshAgent prefab = enemyPrefab.GetComponent<NavMeshAgent>();

            if (!prefab || !prefab.enabled)
            {
                return null;
            }

            if (!FindSpawnPosition(prefab, spawnPoint, out Vector3 position))
            { 
                return null;
            }

            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            EnemyHandler enemy = Instantiate(enemyPrefab, position, rotation);

            if (player)
            {
                enemy.SetTarget(player);
            }

            enemy.gameObject.SetActive(true);

            return enemy;
        }

        bool FindSpawnPosition(NavMeshAgent prefab, Transform fixedPoint, out Vector3 position)
        {
            var filter = new NavMeshQueryFilter
            {
                agentTypeID = prefab.agentTypeID,
                areaMask = prefab.areaMask
            };

            for (int i = 0; i < spawnAttempts; i++)
            {
                Transform spawnPoint = fixedPoint ? fixedPoint : spawnPoints[Random.Range(0, spawnPoints.Count)];

                if (!spawnPoint)
                {
                    continue;
                }

                Vector2 offset = Random.insideUnitCircle * spawnRadius;

                Vector3 candidate = spawnPoint.position + new Vector3(offset.x, 0f, offset.y);

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, navMeshSearchRadius, filter))
                {
                    continue;
                }

                Vector3 difference = hit.position - spawnPoint.position;

                if (Mathf.Abs(difference.y) > maxHeightDifference)
                {
                    continue;
                }

                difference.y = 0f;

                if (difference.sqrMagnitude > spawnRadius * spawnRadius)
                {
                    continue;
                }

                position = hit.position;
                return true;
            }

            position = default;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            if (spawnPoints == null)
            {
                return;
            }

            Gizmos.color = Color.yellow;

            const int segments = 64;

            foreach (Transform spawnPoint in spawnPoints)
            {
                if (!spawnPoint)
                {
                    continue;
                }

                Vector3 center = spawnPoint.position;
                Vector3 previous = center + Vector3.right * spawnRadius;

                Gizmos.DrawWireSphere(center, 0.2f);

                for (int i = 1; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;

                    Vector3 next = center + new Vector3(Mathf.Cos(angle) * spawnRadius, 0f, Mathf.Sin(angle) * spawnRadius);

                    Gizmos.DrawLine(previous, next);
                    previous = next;
                }
            }
        }
    }
}