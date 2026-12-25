using System;
using UnityEngine;

namespace CandleFlame.Interactions
{
    public sealed class ThrownBottle : MonoBehaviour
    {
        const float MassKg = .4f;
        const float LaunchSpeed = 7f;
        const float GravityScale = .6f;
        const float StunSeconds = 3f;
        static PhysicMaterial glass;
        Rigidbody rb;
        float unitsPerMeter;
        bool spent;
        public Action<Vector3, GameObject> impact;

        public void Launch(Transform eye, Collider player, float unit)
        {
            unitsPerMeter = unit;
            if (!glass)
                glass = new PhysicMaterial("Bottle glass")
                {
                    bounciness = .18f,
                    bounceCombine = PhysicMaterialCombine.Maximum,
                    dynamicFriction = .45f,
                    staticFriction = .55f
                };

            // The detached bottle keeps the hand's scene scale.
            var shape = gameObject.AddComponent<CapsuleCollider>();
            shape.radius = .044f;
            shape.height = .33f;
            shape.sharedMaterial = glass;
            rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = MassKg;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            Physics.IgnoreCollision(shape, player);

            // The hand animation can reach through a nearby wall.
            var reach = transform.position - eye.position;
            rb.position = eye.position;
            if (rb.SweepTest(reach.normalized, out var hit, reach.magnitude, QueryTriggerInteraction.Ignore))
                reach = reach.normalized * Mathf.Max(0, hit.distance - .01f * unit);
            rb.position = eye.position + reach;

            // Capture the camera's world direction once at release, including pitch.
            rb.AddForce(eye.forward * (rb.mass * LaunchSpeed * unit), ForceMode.Impulse);
            Destroy(gameObject, 3f); // Fallback if the bottle falls out of the level.
        }

        void FixedUpdate()
        {
            if (!rb.IsSleeping())
                rb.AddForce(Physics.gravity * (GravityScale * unitsPerMeter), ForceMode.Acceleration);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (spent) return;
            var enemy = collision.collider.GetComponentInParent<Enemy_>();
            if (enemy)
            {
                enemy.Stun(StunSeconds);
                spent = true;
            }
            else
            {
                // Side contacts can rebound. A supporting surface ends the throw.
                for (int i = 0; i < collision.contactCount; i++)
                {
                    if (collision.GetContact(i).normal.y < .65f) continue;
                    spent = true;
                    break;
                }
            }
            if (spent) Destroy(gameObject);

            var notify = impact;
            impact = null;
            notify?.Invoke(collision.GetContact(0).point, collision.gameObject);
        }
    }
}
