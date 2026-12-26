using UnityEngine;

namespace PelVR.Rooms
{
    public class CharacterIdle : MonoBehaviour
    {
        [SerializeField, Range(5f, 40f)] float breathsPerMinute = 14f;
        [SerializeField, Range(0f, 1f)] float breathDepth = 0.8f;
        [SerializeField] Vector2 blinkInterval = new Vector2(2.5f, 6f);
        [SerializeField] float blinkSeconds = 0.16f;
        [SerializeField, Range(0f, 5f)] float headSwayDegrees = 1.2f;

        struct Shape
        {
            public SkinnedMeshRenderer Mesh;
            public int Blink;
            public int Breathe;
        }

        Shape[] shapes;
        Transform head;
        Quaternion headRest;
        float nextBlink;
        float blinkStart = -10f;
        float breathPhase;
        float seed;

        void Awake()
        {
            var meshes = GetComponentsInChildren<SkinnedMeshRenderer>();
            shapes = new Shape[meshes.Length];
            for (int i = 0; i < meshes.Length; i++)
                shapes[i] = new Shape { Mesh = meshes[i], Blink = Find(meshes[i], "Blink"), Breathe = Find(meshes[i], "Breathe") };

            foreach (var child in GetComponentsInChildren<Transform>())
            {
                if (child.name != "Head") continue;
                head = child;
                headRest = child.localRotation;
                break;
            }

            seed = Random.value * 100f;
            nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        }

        static int Find(SkinnedMeshRenderer renderer, string shape)
        {
            var mesh = renderer.sharedMesh;
            for (int i = 0; mesh != null && i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i).EndsWith(shape)) return i;
            return -1;
        }

        void LateUpdate()
        {
            float now = Time.time;
            if (now >= nextBlink)
            {
                blinkStart = now;
                nextBlink = now + blinkSeconds + Random.Range(blinkInterval.x, blinkInterval.y);
            }
            float progress = (now - blinkStart) / Mathf.Max(0.01f, blinkSeconds);
            float blink = progress < 1f ? Mathf.Sin(progress * Mathf.PI) * 100f : 0f;

            breathPhase += Time.deltaTime * breathsPerMinute / 60f * Mathf.PI * 2f;
            float breath = (0.5f - 0.5f * Mathf.Cos(breathPhase)) * breathDepth * 100f;

            foreach (var shape in shapes)
            {
                if (shape.Blink >= 0) shape.Mesh.SetBlendShapeWeight(shape.Blink, blink);
                if (shape.Breathe >= 0) shape.Mesh.SetBlendShapeWeight(shape.Breathe, breath);
            }

            if (head == null) return;
            float pitch = (Mathf.PerlinNoise(seed, now * 0.25f) - 0.5f) * 2f * headSwayDegrees;
            float yaw = (Mathf.PerlinNoise(seed + 7f, now * 0.2f) - 0.5f) * 2f * headSwayDegrees;
            head.localRotation = headRest * Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
