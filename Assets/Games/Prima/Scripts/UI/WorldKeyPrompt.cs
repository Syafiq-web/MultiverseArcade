using UnityEngine;
using TMPro;

namespace MultiverseArcade.Prima
{
    /// <summary>
    /// Menampilkan teks tombol petunjuk (misal [Q], [1], [E], [F])
    /// yang melayang di atas objek dengan latar gelap kontras dan selalu menghadap kamera.
    /// </summary>
    public class WorldKeyPrompt : MonoBehaviour
    {
        private TextMeshPro _tmp;
        private Camera _mainCamera;
        private Vector3 _baseLocalPos;
        private float _bobTimer;
        private Transform _bgPlate;

        public static WorldKeyPrompt Attach(Transform parent, Vector3 localOffset, float fontSize = 3.2f)
        {
            GameObject go = new GameObject("WorldKeyPrompt");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;

            WorldKeyPrompt prompt = go.AddComponent<WorldKeyPrompt>();
            prompt.Init(localOffset, fontSize);
            return prompt;
        }

        private void Init(Vector3 offset, float fontSize)
        {
            _baseLocalPos = offset;
            _mainCamera = Camera.main;

            // Latar gelap di belakang teks agar kontras di atas warna cream dan cokelat
            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "PromptBG";
            bg.transform.SetParent(transform, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            Destroy(bg.GetComponent<Collider>());

            Renderer r = bg.GetComponent<Renderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");
            Material bgMat = new Material(unlit);
            bgMat.color = new Color(0.10f, 0.08f, 0.12f, 1f);
            r.sharedMaterial = bgMat;
            _bgPlate = bg.transform;

            _tmp = gameObject.AddComponent<TextMeshPro>();
            _tmp.fontSize = Mathf.Clamp(fontSize, 2.8f, 3.6f);
            _tmp.fontStyle = FontStyles.Bold;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.enableWordWrapping = false;
            _tmp.color = Color.yellow;

            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 15;

            RectTransform rt = GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(6f, 1.2f);
        }

        private void Update()
        {
            if (_tmp == null || !gameObject.activeSelf) return;

            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera != null)
            {
                transform.rotation = _mainCamera.transform.rotation;
            }

            // Gerak naik-turun halus agar mudah terlihat
            _bobTimer += Time.deltaTime * 3.2f;
            transform.localPosition = _baseLocalPos + Vector3.up * (Mathf.Sin(_bobTimer) * 0.04f);
        }

        public void Show(string text, Color color)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (_tmp != null)
            {
                _tmp.text = text;
                _tmp.color = color;
            }
            if (_bgPlate != null)
            {
                float width = Mathf.Max(1.0f, text.Length * 0.20f + 0.35f);
                _bgPlate.localScale = new Vector3(width, 0.52f, 1f);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }
    }
}
