#if UNITY_EDITOR
using MultiverseArcade.Nexus.Hub;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MultiverseArcade.EditorTools
{
    /// <summary>
    /// Memberi tulang pada model chibi pose T yang tidak punya rig. Bobot dihitung dari posisi vertex;
    /// semua batas di bawah relatif terhadap tinggi model dan diukur dari render ChibiWanderer.fbx.
    /// </summary>
    public static class ChibiRigBuilder
    {
        public const string MODEL = "Assets/_Project/Nexus/Art/Chibi/ChibiWanderer.fbx";
        private const string TEXTURE = "Assets/_Project/Nexus/Art/Chibi/T_ChibiWanderer.png";
        private const string MESH = "Assets/_Project/Nexus/Art/Chibi/ChibiWanderer_Rigged.asset";
        private const string MATERIAL = "Assets/_Project/Nexus/Art/Chibi/M_ChibiWanderer.mat";

        private enum Bone { Hips, Spine, Head, ArmL, ArmR, LegL, LegR }

        private static readonly Vector3[] Pivots =
        {
            new Vector3(0f, 0.19f, 0f), new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.475f, 0f),
            new Vector3(0.15f, 0.425f, 0f), new Vector3(-0.15f, 0.425f, 0f),
            new Vector3(0.085f, 0.17f, 0f), new Vector3(-0.085f, 0.17f, 0f),
        };

        public static ChibiRig Build(Transform parent, float height, out SkinnedMeshRenderer renderer)
        {
            var root = new GameObject("Chibi").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * height;

            var bones = new Transform[Pivots.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                Transform p = i == 0 ? root : i == (int)Bone.Spine || i >= (int)Bone.LegL ? bones[0] : bones[(int)Bone.Spine];
                bones[i].SetParent(p, false);
                bones[i].localPosition = Pivots[i] - (i == 0 ? Vector3.zero : p == bones[0] ? Pivots[0] : Pivots[(int)Bone.Spine]);
            }

            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            renderer = body.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = EnsureMesh();
            renderer.bones = bones;
            renderer.rootBone = bones[0];
            renderer.sharedMaterial = EnsureMaterial();
            renderer.localBounds = new Bounds(new Vector3(0f, 0.31f, 0f), new Vector3(1.2f, 1.3f, 1.2f));
            renderer.shadowCastingMode = ShadowCastingMode.On;

            // Hanya untuk tampilan Editor sebelum Play; runtime menghitung pose lengan sendiri.
            bones[(int)Bone.ArmL].localRotation = Quaternion.Euler(0f, 0f, -58f);
            bones[(int)Bone.ArmR].localRotation = Quaternion.Euler(0f, 0f, 58f);

            var rig = root.gameObject.AddComponent<ChibiRig>();
            rig.Configure(bones[0], bones[1], bones[2], bones[3], bones[4], bones[5], bones[6]);
            return rig;
        }

        private static Mesh EnsureMesh()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(MODEL);
            if (!importer.isReadable || importer.animationType != ModelImporterAnimationType.None)
            {
                importer.isReadable = true;
                importer.animationType = ModelImporterAnimationType.None;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MODEL);
            var filter = prefab.GetComponentInChildren<MeshFilter>();
            var src = filter.sharedMesh;
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;

            // Normalisasi: telapak di y = 0, tinggi = 1, tengah di x/z = 0.
            var verts = src.vertices;
            var normals = src.normals;
            var b = new Bounds(toRoot.MultiplyPoint3x4(verts[0]), Vector3.zero);
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = toRoot.MultiplyPoint3x4(verts[i]);
                normals[i] = toRoot.MultiplyVector(normals[i]).normalized;
                b.Encapsulate(verts[i]);
            }
            var origin = new Vector3(b.center.x, b.min.y, b.center.z);
            var weights = new BoneWeight[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = (verts[i] - origin) / b.size.y;
                weights[i] = Weigh(verts[i]);
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "ChibiWanderer_Rigged";
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = src.uv;
            mesh.triangles = src.triangles;
            mesh.boneWeights = weights;
            var bind = new Matrix4x4[Pivots.Length];
            for (int i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-Pivots[i]);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, MESH);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static BoneWeight Weigh(Vector3 v)
        {
            float x = Mathf.Abs(v.x);
            float head = Smooth(0.455f, 0.49f, v.y);
            // Lengan hanya di pita bahu; tanpa batas bawah, ujung jaket yang lebar ikut terangkat.
            float arm = Smooth(0.135f, 0.195f, x) * Smooth(0.33f, 0.365f, v.y) * (1f - head);
            float leg = (1f - Smooth(0.12f, 0.165f, v.y)) * (1f - arm);
            float hips = (1f - Smooth(0.17f, 0.28f, v.y)) * (1f - leg) * (1f - arm);
            float spine = Mathf.Max(0f, 1f - head - arm - leg - hips);

            var w = new BoneWeight();
            int n = 0;
            void Add(Bone bone, float value)
            {
                if (value < 0.001f || n > 3) return;
                switch (n++)
                {
                    case 0: w.boneIndex0 = (int)bone; w.weight0 = value; break;
                    case 1: w.boneIndex1 = (int)bone; w.weight1 = value; break;
                    case 2: w.boneIndex2 = (int)bone; w.weight2 = value; break;
                    default: w.boneIndex3 = (int)bone; w.weight3 = value; break;
                }
            }
            // Unity mengharapkan bobot terbesar di urutan awal hanya untuk kualitas skin rendah; urutan ini cukup.
            Add(Bone.Head, head);
            Add(v.x >= 0f ? Bone.ArmL : Bone.ArmR, arm);
            Add(v.x >= 0f ? Bone.LegL : Bone.LegR, leg);
            Add(Bone.Spine, spine);
            Add(Bone.Hips, hips);
            float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
            w.weight0 /= sum; w.weight1 /= sum; w.weight2 /= sum; w.weight3 /= sum;
            return w;
        }

        private static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Material EnsureMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MATERIAL);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TEXTURE);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
