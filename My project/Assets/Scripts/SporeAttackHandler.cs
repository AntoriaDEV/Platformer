using System.Collections.Generic;
using UnityEngine;

namespace Enemies
{
    [RequireComponent(typeof(LineRenderer))]
    public class SporeAttackHandler : MonoBehaviour
    {
        [SerializeField] Transform muzzle;
        [SerializeField] SporeProjectile projectile;
        [SerializeField] Transform landingMarkerPrefab;

        [SerializeField] LayerMask envMask;
        [SerializeField] LayerMask playerMask;

        [SerializeField, Min(0.1f)] float flightTime = 1.5f;
        [SerializeField, Min(0.1f)] float previewTime = 0.8f;
        [SerializeField, Min(0.005f)] float sampleRate = 0.02f;
        [SerializeField, Min(0.001f)] float projectileRadius = 0.1f;
        [SerializeField, Min(0.1f)] float damageRadius = 1.5f;
        [SerializeField, Min(0.1f)] float groundSearchHeight = 2f;
        [SerializeField, Min(1f)] float groundSearchDepth = 30f;

        LineRenderer line;
        Transform landingMarker;

        Vector3 launchPosition;
        Vector3 launchVelocity;

        bool prepared;

        readonly List<Vector3> points = new List<Vector3>();

        public float PreviewTime => previewTime;

        public bool CanFire =>
            isActiveAndEnabled &&
            muzzle &&
            projectile &&
            landingMarkerPrefab;

        void Awake()
        {
            line = GetComponent<LineRenderer>();

            line.useWorldSpace = true;
            line.loop = false;
            line.positionCount = 0;
        }

        void OnDisable()
        {
            CancelPreview();
        }

        public bool BeginPreview(Transform target)
        {
            CancelPreview();

            if (!CanFire || !target)
            {
                Debug.LogWarning(
                    "Assign the spore muzzle, projectile and landing marker prefab.",
                    this
                );

                return false;
            }

            Vector3 origin = target.position + Vector3.up * groundSearchHeight;

            if (!Physics.Raycast(
                origin,
                Vector3.down,
                out RaycastHit ground,
                groundSearchHeight + groundSearchDepth,
                envMask,
                QueryTriggerInteraction.Ignore
            ))
            {
                return false;
            }

            launchPosition = muzzle.position;

            Vector3 destination = ground.point + ground.normal * projectileRadius;

            float time = Mathf.Max(0.1f, flightTime);

            launchVelocity =
                (destination - launchPosition - 0.5f * Physics.gravity * time * time) / time;

            Vector3 markerPosition = ground.point;
            Vector3 markerNormal = ground.normal;
            Vector3 previous = launchPosition;

            points.Clear();
            points.Add(previous);

            int sampleCount = Mathf.Clamp(
                Mathf.CeilToInt(time / Mathf.Max(0.005f, sampleRate)),
                1,
                2048
            );

            for (int i = 1; i <= sampleCount; i++)
            {
                float sampleTime = time * i / sampleCount;

                Vector3 next = CalculatePosition(
                    launchPosition,
                    launchVelocity,
                    sampleTime
                );

                Vector3 segment = next - previous;
                float distance = segment.magnitude;

                if (distance > 0.0001f && Physics.SphereCast(
                    previous,
                    projectileRadius,
                    segment / distance,
                    out RaycastHit hit,
                    distance,
                    envMask,
                    QueryTriggerInteraction.Ignore
                ))
                {
                    points.Add(previous + segment.normalized * hit.distance);

                    markerPosition = hit.point;
                    markerNormal = hit.normal;

                    break;
                }

                points.Add(next);
                previous = next;
            }

            line.positionCount = points.Count;
            line.enabled = true;
            line.SetPositions(points.ToArray());

            landingMarker = Instantiate(
                landingMarkerPrefab,
                markerPosition + markerNormal * 0.02f,
                Quaternion.FromToRotation(Vector3.up, markerNormal)
            );

            landingMarker.localScale = new Vector3(
                damageRadius * 2f,
                1f,
                damageRadius * 2f
            );

            landingMarker.gameObject.SetActive(true);

            prepared = true;

            return true;
        }

        Vector3 CalculatePosition(Vector3 start, Vector3 initialVelocity, float time)
        {
            return start + initialVelocity * time + 0.5f * Physics.gravity * time * time;
        }

        public void Fire(int damage, Transform owner)
        {
            if (!prepared || !CanFire)
            {
                CancelPreview();
                return;
            }

            SporeProjectile shot = Instantiate(
                projectile,
                launchPosition,
                Quaternion.identity
            );

            shot.gameObject.SetActive(true);

            shot.Launch(
                launchVelocity,
                damage,
                damageRadius,
                projectileRadius,
                playerMask,
                envMask,
                owner
            );

            CancelPreview();
        }

        public void CancelPreview()
        {
            prepared = false;

            if (line)
            {
                line.positionCount = 0;
            }

            if (landingMarker)
            {
                landingMarker.gameObject.SetActive(false);

                Destroy(landingMarker.gameObject);

                landingMarker = null;
            }
        }
    }
}