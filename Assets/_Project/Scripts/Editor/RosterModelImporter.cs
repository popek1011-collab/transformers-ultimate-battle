using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TransformersUltimateBattle.Editor
{
    /// <summary>
    /// Bakes smoothed normals into the fourth UV channel of every roster model as it is imported. The outline of the cel
    /// shader needs them, because these models have hard edges. The FBX files themselves never change.
    /// </summary>
    sealed class RosterModelImporter : AssetPostprocessor
    {
        internal const string ModelFolder = "Assets/_Project/Art/Models/";
        const int SmoothNormalChannel = 3;
        const float Precision = 10000f;

        public override uint GetVersion()
        {
            return 1;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(ModelFolder))
            {
                return;
            }

            MeshFilter[] filters = model.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null)
                {
                    BakeSmoothNormals(filters[i].sharedMesh);
                }
            }
        }

        static void BakeSmoothNormals(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            if (normals.Length != vertices.Length)
            {
                return;
            }

            // Each direction counts once per corner, so a face split into many triangles does not pull the outline over.
            var directions = new Dictionary<Vector3Int, List<Vector3>>();
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3Int key = Key(vertices[i]);
                if (!directions.TryGetValue(key, out List<Vector3> found))
                {
                    found = new List<Vector3>();
                    directions[key] = found;
                }

                Vector3 normal = normals[i];
                if (!found.Exists(other => Vector3.Dot(other, normal) > 0.999f))
                {
                    found.Add(normal);
                }
            }

            var smooth = new List<Vector3>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 sum = Vector3.zero;
                List<Vector3> found = directions[Key(vertices[i])];
                for (int k = 0; k < found.Count; k++)
                {
                    sum += found[k];
                }

                smooth.Add(sum.sqrMagnitude > 0.0001f ? sum.normalized : normals[i]);
            }

            mesh.SetUVs(SmoothNormalChannel, smooth);
        }

        static Vector3Int Key(Vector3 position)
        {
            return Vector3Int.RoundToInt(position * Precision);
        }
    }
}
