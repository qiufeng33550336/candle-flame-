using System;
using UnityEngine;

namespace CandleFlame.Interactions
{
    public sealed class ThrownBottle : MonoBehaviour
    {
        public Action<Vector3, GameObject> impact;
        void OnCollisionEnter(Collision collision)
        {
            var notify = impact;
            impact = null;
            notify?.Invoke(collision.GetContact(0).point, collision.gameObject);
            Destroy(gameObject);
        }
    }
}
