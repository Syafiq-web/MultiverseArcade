using System;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class IslesRespawn : MonoBehaviour
    {
        [SerializeField] private Transform checkpoint;
        [SerializeField] private float fallHeight = -5f;

        private Rigidbody body;
        private ElementFormController formController;
        private IslesCheckpoint activeCheckpoint;

        internal event Action<IslesCheckpoint> Respawned;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            formController = GetComponent<ElementFormController>();
        }

        internal void ActivateCheckpoint(IslesCheckpoint nextCheckpoint)
        {
            activeCheckpoint = nextCheckpoint;
        }

        private void FixedUpdate()
        {
            Transform spawnPoint = activeCheckpoint != null ? activeCheckpoint.transform : checkpoint;
            if (spawnPoint == null || body.position.y >= fallHeight)
            {
                return;
            }

            if (formController != null)
            {
                formController.ResetToNormal();
            }

            // Pindahkan langsung agar bola tidak meluncur kembali dari bawah arena.
            body.position = spawnPoint.position;
            body.rotation = spawnPoint.rotation;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Respawned?.Invoke(activeCheckpoint);
        }
    }
}
