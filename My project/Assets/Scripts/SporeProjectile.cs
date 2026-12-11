using System.Collections.Generic;
using UnityEngine;

namespace Enemies
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class SporeProjectile : MonoBehaviour
    {
        [SerializeField, Min(1f)] float lifetime = 10f;

        Rigidbody body;
        SphereCollider sphere;
        Transform owner;

        LayerMask playerMask;
        LayerMask envMask;

        int damage;
        float damageRadius;

        bool launched;
        bool impacted;

        readonly HashSet<EnemyDamageHandler> damagedPlayers =
            new HashSet<EnemyDamageHandler>();

        public void Launch(
            Vector3 velocity,
            int amount,
            float blastRadius,
            float radius,
            LayerMask players,
            LayerMask environment,
            Transform source)
        {
            body = GetComponent<Rigidbody>();
            sphere = GetComponent<SphereCollider>();

            owner = source;
            damage = amount;
            damageRadius = blastRadius;

            playerMask = players;
            envMask = environment;

            transform.localScale = Vector3.one;

            sphere.center = Vector3.zero;
            sphere.radius = radius;
            sphere.isTrigger = false;
            sphere.enabled = true;

            body.isKinematic = false;
            body.useGravity = true;
            body.detectCollisions = true;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearDamping = 0f;
            body.linearVelocity = velocity;

            if (owner)
            {
                foreach (Collider sourceCollider in owner.GetComponentsInChildren<Collider>())
                {
                    Physics.IgnoreCollision(sphere, sourceCollider);
                }
            }

            launched = true;

            Destroy(gameObject, lifetime);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!launched || impacted ||
                (owner && collision.transform.IsChildOf(owner)))
            {
                return;
            }

            Impact();
        }

        void Impact()
        {
            impacted = true;

            Vector3 center = body.position;

            sphere.enabled = false;

            Collider[] hits = Physics.OverlapSphere(center, damageRadius, playerMask, QueryTriggerInteraction.Collide);

            foreach (Collider hit in hits)
            {
                EnemyDamageHandler target =
                    hit.GetComponentInParent<EnemyDamageHandler>();

                if (!target || !target.IsAlive || damagedPlayers.Contains(target))
                {
                    continue;
                }

                if (Physics.Linecast(
                    center,
                    hit.ClosestPoint(center),
                    envMask,
                    QueryTriggerInteraction.Ignore
                ))
                {
                    continue;
                }

                damagedPlayers.Add(target);

                target.TakeDamage(damage);
            }

            Destroy(gameObject);
        }
    }
}