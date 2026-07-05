using UnityEngine;
using XaiCave.Pedestrian;
using XaiCave.Vehicle;

namespace XaiCave.EHMI
{
    // A ring on the ground at the pedestrian's feet whenever the car has them
    // detected: "the car sees you" (separate from whether it will stop).
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class EhmiPerceptionRing : EhmiComponent
    {
        [SerializeField, Tooltip("The pedestrian this ring follows.")]
        private PedestrianRig pedestrian;

        [SerializeField] private float radius = 0.6f;
        [SerializeField] private float width = 0.12f;
        [SerializeField, Tooltip("Lift above ground to avoid z-fighting.")]
        private float groundOffset = 0.03f;

        private MeshRenderer meshRenderer;
        private DetectionState pedestrianState = DetectionState.None;

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            GetComponent<MeshFilter>().sharedMesh = BuildRingMesh(radius, width, 48);
        }

        protected override void ResetVisuals()
        {
            pedestrianState = DetectionState.None;
            meshRenderer.enabled = false;
        }

        protected override void OnDetectionStateChanged(int pedestrianId, DetectionState state)
        {
            if (pedestrian != null && pedestrianId == pedestrian.PedestrianId)
            {
                pedestrianState = state;
            }
        }

        private void LateUpdate()
        {
            bool visible = Active && pedestrianState >= DetectionState.Detected;
            meshRenderer.enabled = visible;
            if (visible)
            {
                transform.position = pedestrian.Position + Vector3.up * groundOffset;
            }
        }

        // Builds a flat ring mesh in code (no art assets needed).
        private static Mesh BuildRingMesh(float outerRadius, float bandWidth, int segments)
        {
            var vertices = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            float inner = outerRadius - bandWidth;

            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                vertices[i * 2] = dir * inner;
                vertices[i * 2 + 1] = dir * outerRadius;

                int next = (i + 1) % segments;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = next * 2;
                triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2 + 1;
                triangles[t + 4] = next * 2;
                triangles[t + 5] = next * 2 + 1;
            }

            var mesh = new Mesh { name = "PerceptionRing", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
