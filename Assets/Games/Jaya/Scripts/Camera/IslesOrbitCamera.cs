using UnityEngine;

namespace MultiverseArcade.Jaya
{
    public sealed class IslesOrbitCamera : MonoBehaviour
    {
        // Target diisi dengan bola. Distance dan Height mengatur jarak horizontal dan tinggi kamera.
        // Sensitivity yang lebih besar membuat putaran mouse lebih cepat tanpa mengubah kecepatan bola.
        [SerializeField] private Transform target;
        [SerializeField, Min(0.1f)] private float distance = 4.5f;
        [SerializeField, Min(0f)] private float height = 1.2f;
        [SerializeField, Min(0f)] private float sensitivity = 3f;

        private float yaw;
        private bool cursorCaptured;

        private void Awake()
        {
            yaw = transform.eulerAngles.y;
        }

        // Ikuti posisi bola setelah pembaruan frame; menu jeda dan kehilangan fokus melepas kursor.
        private void LateUpdate()
        {
            bool canCaptureCursor = target != null && Application.isFocused && Time.timeScale > 0f;
            UpdateCursorCapture(canCaptureCursor);

            if (target == null)
            {
                return;
            }

            if (canCaptureCursor && Cursor.lockState == CursorLockMode.Locked)
            {
                // Mouse X sudah berupa perubahan posisi per frame, jadi tidak dikalikan deltaTime.
                yaw = Mathf.Repeat(yaw + Input.GetAxisRaw("Mouse X") * sensitivity, 360f);
            }

            // Gunakan posisi bola tanpa rotasinya agar kamera tidak ikut terguling.
            Quaternion orbit = Quaternion.Euler(0f, yaw, 0f);
            Vector3 offset = orbit * new Vector3(0f, height, -distance);
            transform.SetPositionAndRotation(
                target.position + offset, Quaternion.LookRotation(-offset, Vector3.up));
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ReleaseCursor();
            }
        }

        private void OnDisable()
        {
            ReleaseCursor();
        }

        private void UpdateCursorCapture(bool canCapture)
        {
            if (!canCapture)
            {
                ReleaseCursor();
                return;
            }

            // Editor bisa melepas kunci saat Escape; klik tab Game untuk mengambilnya kembali.
            bool recapture = Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0);
            if (!cursorCaptured || recapture)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                cursorCaptured = true;
            }
        }

        private void ReleaseCursor()
        {
            if (!cursorCaptured)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursorCaptured = false;
        }
    }
}
