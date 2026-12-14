using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace MultiverseArcade.Jaya
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class ElementFormController : MonoBehaviour
    {
        internal enum Form { Fire = 0, Ice = 1, Normal = 2 }

        [FormerlySerializedAs("fireDiameter")]
        [SerializeField, Min(0.01f)] private float elementalDiameter = 1.2f;
        [SerializeField] private Material fireMaterial;
        [SerializeField] private Material iceMaterial;

        private Rigidbody body;
        private SphereCollider ballCollider;
        private MeshRenderer ballRenderer;
        private Material normalMaterial;
        private Vector3 normalScale;
        private Form currentForm = Form.Normal;
        private bool hasPrism;

        internal bool IsIce => currentForm == Form.Ice;
        internal bool HasPrism => hasPrism;
        internal Form CurrentForm => currentForm;
        internal event Action TransformationBlocked;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            ballCollider = GetComponent<SphereCollider>();
            ballRenderer = GetComponent<MeshRenderer>();
            normalScale = transform.localScale;

            if (ballRenderer != null)
            {
                normalMaterial = ballRenderer.sharedMaterial;
            }
        }

        private void Update()
        {
            if (!hasPrism || Time.timeScale <= 0f)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                TrySelectForm(Form.Normal);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                TrySelectForm(Form.Fire);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                TrySelectForm(Form.Ice);
            }
        }

        internal void AcquirePrism()
        {
            hasPrism = true;
        }

        internal void TrySelectForm(Form nextForm)
        {
            if (currentForm == nextForm)
            {
                return;
            }

            if (nextForm == Form.Normal)
            {
                ResetToNormal();
                return;
            }

            if (currentForm == Form.Normal && !TryGrow())
            {
                return;
            }

            currentForm = nextForm;
            if (ballRenderer != null)
            {
                Material material = nextForm == Form.Fire ? fireMaterial : iceMaterial;
                ballRenderer.sharedMaterial = material != null ? material : normalMaterial;
            }
        }

        private bool TryGrow()
        {
            Vector3 worldScale = transform.lossyScale;
            float largestAxis = Mathf.Max(
                Mathf.Abs(worldScale.x), Mathf.Max(Mathf.Abs(worldScale.y), Mathf.Abs(worldScale.z)));
            float normalRadius = ballCollider.radius * largestAxis;
            float elementalRadius = elementalDiameter * 0.5f;
            if (normalRadius <= 0f || elementalRadius <= normalRadius)
            {
                return false;
            }

            float scaleMultiplier = elementalRadius / normalRadius;
            Vector3 currentCenter = transform.TransformPoint(ballCollider.center);
            // Naikkan pusat sesuai selisih radius supaya bagian bawah bola tetap di permukaan yang sama.
            Vector3 centerLift = Vector3.up * (elementalRadius - normalRadius);
            Vector3 targetCenter = currentCenter + centerLift;
            foreach (Collider obstacle in Physics.OverlapSphere(
                targetCenter, elementalRadius - 0.005f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (obstacle.attachedRigidbody != body)
                {
                    TransformationBlocked?.Invoke();
                    return false;
                }
            }

            ResizeBall(normalScale * scaleMultiplier, centerLift, scaleMultiplier);
            return true;
        }

        private void ResizeBall(Vector3 scale, Vector3 centerLift, float scaleMultiplier)
        {
            Vector3 currentCenter = transform.TransformPoint(ballCollider.center);
            Vector3 centerOffset = currentCenter - transform.position;
            transform.localScale = scale;
            body.position += centerLift + centerOffset * (1f - scaleMultiplier);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (currentForm != Form.Fire)
            {
                return;
            }

            Collider contact = collision.collider;
            BurnableRoot root = contact.GetComponentInParent<BurnableRoot>();
            if (root != null)
            {
                root.TryBurn(contact);
            }
        }

        public void ResetToNormal()
        {
            if (currentForm == Form.Normal)
            {
                return;
            }

            float currentRadius = ballCollider.bounds.extents.y;
            float scaleMultiplier = normalScale.x / transform.localScale.x;
            Vector3 centerDrop = Vector3.up * (currentRadius * (scaleMultiplier - 1f));
            ResizeBall(normalScale, centerDrop, scaleMultiplier);
            currentForm = Form.Normal;
            if (ballRenderer != null)
            {
                ballRenderer.sharedMaterial = normalMaterial;
            }
        }
    }
}
