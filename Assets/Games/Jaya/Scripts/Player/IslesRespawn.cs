using System;
using UnityEngine;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class IslesRespawn : MonoBehaviour
    {
        // Checkpoint adalah titik awal. Fall Height menentukan batas Y yang memicu respawn.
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
            // Jalur awal dipakai hingga pemain mengaktifkan checkpoint yang punya komponen IslesCheckpoint.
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
            // Beri tahu rintangan dan sesi setelah bola sudah dipindahkan. Null berarti kembali ke titik awal.
            Respawned?.Invoke(activeCheckpoint);
        }
    }
}
