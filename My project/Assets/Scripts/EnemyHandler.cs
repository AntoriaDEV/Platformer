using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Enemies
{
    [Serializable]
    public class EnemyStats
    {
        [Min(1)] public int health = 100;
        [Min(0.1f)] public float walkSpeed = 1.8f, runSpeed = 4f;
        [Min(1)] public float detectionRange = 15f, loseRange = 22f;
        [Min(0.1f)] public float headHitRange = 2f, sporeHitRange = 6f;
        [Min(0)] public int headHitDamage = 15, sporeHitDamage = 10;
        [Min(0.1f)] public float attackCooldown = 2f;
        [Range(0, 1)] public float sporesChance = 0.35f;
    }

    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyHandler : MonoBehaviour
    {
        [SerializeField] EnemyStats stats = new EnemyStats();

        [SerializeField] Animator animator;
        [SerializeField] SporeAttackHandler sporeAttackHandler;

        [SerializeField] Transform player;
        [SerializeField] string playerTag = "Player";

        [Tooltip("Environment mask. Exclude player and enemy layers.")]
        [SerializeField] LayerMask obstructionMask;

        [SerializeField] float sightHeight = 1f;
        [SerializeField, Min(0.05f)] float repathInterval = 0.2f;
        [SerializeField, Min(0)] float undergroundDelay = 0.5f;
        [SerializeField, Min(0)] float corpseLifetime = 5f;

        [SerializeField] string underground = "Base Layer.Underground";
        [SerializeField] string spawn = "Base Layer.Spawn";
        [SerializeField] string walk = "Base Layer.Walk Forward In Place";
        [SerializeField] string run = "Base Layer.Run Forward In Place";
        [SerializeField] string headAttack = "Base Layer.Head Attack";
        [SerializeField] string sporesAttack = "Base Layer.Spores Attack";
        [SerializeField] string takeDamage = "Base Layer.Take Damage";
        [SerializeField] string die = "Base Layer.Die";

        [SerializeField]
        string[] idles =
        {
            "Base Layer.Idle",
            "Base Layer.Idle 0",
            "Base Layer.Idle 1",
            "Base Layer.Idle 2",
            "Base Layer.Idle 3"
        };

        [SerializeField, Range(0.01f, 0.99f)] float headHitTime = 0.45f;
        [SerializeField, Range(0.01f, 0.99f)] float sporesHitTime = 0.5f;
        [SerializeField, Range(1, 180)] float headHalfAngle = 65f;
        [SerializeField, Min(1)] float animationTimeout = 30f;

        NavMeshAgent agent;
        EnemyDamageHandler enemyDamageHandler;

        int health;
        int currentAnimation;

        bool busy;
        bool dead;
        bool tracking;
        bool ready;

        float nextAttack;
        float nextRepath;
        float nextSearch;
        float nextIdle;

        public int CurrentHealth => health;

        bool CanNavigate => agent && agent.enabled && agent.isOnNavMesh;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();

            if (!animator)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        void OnEnable()
        {
            ready = false;
            StartCoroutine(Initialize());
        }

        void OnDisable()
        {
            StopAllCoroutines();

            if (sporeAttackHandler)
            {
                sporeAttackHandler.CancelPreview();
            }

            StopMoving();
            ready = false;
        }

        public void SetTarget(Transform target)
        {
            player = target;

            enemyDamageHandler = player ? player.GetComponentInParent<EnemyDamageHandler>() : null;

            tracking = false;
        }

        IEnumerator Initialize()
        {
            yield return null;

            if (stats == null || !animator || !animator.runtimeAnimatorController)
            {
                Debug.LogError("Assign enemy stats and an Animator Controller on the prefab.", this);

                enabled = false;
                yield break;
            }

            health = Mathf.Max(1, stats.health);
            dead = tracking = false;
            busy = true;

            currentAnimation = 0;
            nextAttack = nextRepath = nextSearch = nextIdle = 0;

            agent.stoppingDistance = Mathf.Max(0.05f, stats.headHitRange * 0.8f);

            SetTarget(player);
            StopMoving();

            Play(underground);
            yield return new WaitForSeconds(undergroundDelay);

            yield return ActionAnimation(spawn);

            ready = true;
            busy = false;

            Idle();
        }

        void Update()
        {
            if (!ready || dead || busy)
            {
                return;
            }

            if (!player && Time.time >= nextSearch)
            {
                nextSearch = Time.time + 1f;

                GameObject found = GameObject.FindGameObjectWithTag(playerTag);

                if (found)
                {
                    SetTarget(found.transform);
                }
            }

            if (!player || !player.gameObject.activeInHierarchy ||
                (enemyDamageHandler && !enemyDamageHandler.IsAlive))
            {
                tracking = false;
                StopMoving();
                Idle();
                return;
            }

            float distance = Vector3.Distance(transform.position, player.position);

            if (!tracking && distance <= stats.detectionRange && CanSeePlayer())
            {
                tracking = true;
            }

            if (tracking && distance > Mathf.Max(stats.detectionRange, stats.loseRange))
            {
                tracking = false;
            }

            if (!tracking)
            {
                StopMoving();
                Idle();
                return;
            }

            bool visible = CanSeePlayer();

            if (Time.time >= nextAttack && visible)
            {
                if (distance <= stats.headHitRange)
                {
                    bool useSpores =
                        distance <= stats.sporeHitRange &&
                        sporeAttackHandler &&
                        sporeAttackHandler.CanFire &&
                        UnityEngine.Random.value < stats.sporesChance;

                    StartCoroutine(Attack(useSpores));
                    return;
                }

                if (distance <= stats.sporeHitRange &&
                    stats.sporesChance > 0 &&
                    sporeAttackHandler &&
                    sporeAttackHandler.CanFire)
                {
                    StartCoroutine(Attack(true));
                    return;
                }
            }

            if (distance <= stats.headHitRange * 0.9f && visible)
            {
                StopMoving();
                FacePlayer();
                Idle();
                return;
            }

            if (!CanNavigate)
            {
                Idle();
                return;
            }

            agent.isStopped = false;

            agent.speed = distance > stats.headHitRange * 2.5f ? stats.runSpeed : stats.walkSpeed;

            if (Time.time >= nextRepath)
            {
                nextRepath = Time.time + repathInterval;
                agent.SetDestination(player.position);
            }

            if (agent.velocity.sqrMagnitude > 0.01f)
            {
                Play(distance > stats.headHitRange * 2.5f ? run : walk);
            }
            else
            {
                Idle();
            }
        }

        void StopMoving()
        {
            if (!CanNavigate)
            {
                return;
            }

            agent.isStopped = true;
            agent.ResetPath();
        }

        bool CanSeePlayer()
        {
            return player && !Physics.Linecast(
                transform.position + Vector3.up * sightHeight,
                player.position + Vector3.up * sightHeight,
                obstructionMask,
                QueryTriggerInteraction.Ignore
            );
        }

        void FacePlayer()
        {
            if (!player)
            {
                return;
            }

            Vector3 direction = player.position - transform.position;
            direction.y = 0;

            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        IEnumerator Attack(bool spores)
        {
            busy = true;

            StopMoving();
            FacePlayer();

            if (spores)
            {
                Idle();

                if (sporeAttackHandler && sporeAttackHandler.BeginPreview(player))
                {
                    yield return new WaitForSeconds(sporeAttackHandler.PreviewTime);

                    if (player && player.gameObject.activeInHierarchy &&
                        (!enemyDamageHandler || enemyDamageHandler.IsAlive))
                    {
                        yield return ActionAnimation(
                            sporesAttack,
                            sporesHitTime,
                            () => sporeAttackHandler.Fire(stats.sporeHitDamage, transform)
                        );
                    }

                    sporeAttackHandler.CancelPreview();
                }
            }
            else
            {
                yield return ActionAnimation(headAttack, headHitTime, HitPlayer);
            }

            nextAttack = Time.time + stats.attackCooldown;
            busy = false;

            Idle();
        }

        void HitPlayer()
        {
            if (!player || !player.gameObject.activeInHierarchy || !CanSeePlayer())
            {
                return;
            }

            if (Vector3.Distance(transform.position, player.position) > stats.headHitRange)
            {
                return;
            }

            Vector3 direction = player.position - transform.position;
            direction.y = 0;

            if (Vector3.Angle(transform.forward, direction) > headHalfAngle)
            {
                return;
            }

            if (!enemyDamageHandler)
            {
                enemyDamageHandler = player.GetComponentInParent<EnemyDamageHandler>();
            }

            if (enemyDamageHandler && enemyDamageHandler.IsAlive)
            {
                enemyDamageHandler.TakeDamage(stats.headHitDamage);
            }
        }

        public void TakeDamage(int amount)
        {
            if (!ready || dead || amount <= 0)
            {
                return;
            }

            health = Mathf.Max(0, health - amount);

            StopAllCoroutines();

            if (sporeAttackHandler)
            {
                sporeAttackHandler.CancelPreview();
            }

            StopMoving();

            busy = true;

            if (health == 0)
            {
                dead = true;
                StartCoroutine(Death());
            }
            else
            {
                StartCoroutine(Hurt());
            }
        }

        IEnumerator Hurt()
        {
            yield return ActionAnimation(takeDamage);

            nextAttack = Time.time + stats.attackCooldown;
            busy = false;

            Idle();
        }

        IEnumerator Death()
        {
            foreach (Collider body in GetComponentsInChildren<Collider>())
            {
                body.enabled = false;
            }

            if (agent)
            {
                agent.enabled = false;
            }

            yield return ActionAnimation(die);
            yield return new WaitForSeconds(corpseLifetime);

            Destroy(gameObject);
        }

        bool Play(string state, bool restart = false)
        {
            int hash = Animator.StringToHash(state);

            if (!restart && currentAnimation == hash)
            {
                return true;
            }

            if (!animator.HasState(0, hash))
            {
                Debug.LogError("Missing Animator state: " + state, this);
                return false;
            }

            currentAnimation = hash;
            animator.CrossFadeInFixedTime(hash, 0.1f, 0, 0f);

            return true;
        }

        IEnumerator ActionAnimation(string state, float contact = 1f, Action hit = null)
        {
            if (!Play(state, true))
            {
                yield break;
            }

            int hash = Animator.StringToHash(state);
            float deadline = Time.time + animationTimeout;

            bool entered = false;
            bool applied = false;

            while (Time.time < deadline)
            {
                yield return null;

                AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

                if (info.fullPathHash != hash)
                {
                    if (entered)
                    {
                        break;
                    }
                    else
                    {
                        continue;
                    }
                }

                entered = true;

                if (!applied && info.normalizedTime >= contact)
                {
                    applied = true;
                    hit?.Invoke();
                }

                if (info.normalizedTime >= 1f)
                {
                    yield break;
                }
            }
        }

        void Idle()
        {
            if (idles == null || idles.Length == 0)
            {
                return;
            }

            bool alreadyIdle = Array.Exists(idles, s => Animator.StringToHash(s) == currentAnimation);

            if (alreadyIdle && Time.time < nextIdle)
            {
                return;
            }

            nextIdle = Time.time + UnityEngine.Random.Range(3f, 6f);

            Play(idles[UnityEngine.Random.Range(0, idles.Length)]);
        }
    }
}