using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each brush sample controls one cross section of a raised bead. The shader
// reads the coverage directly from this submesh of the snapped piece.
internal sealed class GoldInlay
{
    internal sealed class Sample
    {
        public Vector3 point, normal;
        public float weight;
        public bool visible, painted;
    }

    private const int Profile = 9;
    private static readonly int Glow = Shader.PropertyToID("_Glow");
    private static readonly int WaveRadius = Shader.PropertyToID("_WaveRadius");
    public readonly List<Sample> Samples = new();
    public readonly Mesh Mesh;
    private readonly MeshRenderer renderer;
    private readonly MaterialPropertyBlock lighting = new();
    private readonly int goldSlot;
    private readonly Color32[] colors;
    private readonly int first;
    public float Length { get; private set; }

    public GoldInlay(Piece piece, List<VaseJoints.Edge> edges, float height, Material gold)
    {
        float radius = height * 0.0038f;
        var offsets = ArcLengths(edges);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        Transform t = piece.transform;
        var toLocalNormal = t.localToWorldMatrix.transpose;
        for (int e = 0; e < edges.Count; e++)
        {
            var edge = edges[e];
            Vector3 delta = edge.B - edge.A;
            Vector3 along = delta.normalized;
            Vector3 side = Vector3.Cross(edge.Normal, along).normalized;
            float length = delta.magnitude;
            Length += length;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / radius));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 p = edge.A + delta * ((float)i / steps);
                bool end = i == 0 || i == steps;
                Samples.Add(new Sample
                {
                    point = p, normal = edge.Normal,
                    weight = length / steps * (end ? 0.5f : 1f)
                });

                // Overlap the rounded ends across changes in face normal.
                float width = radius * (0.8f + 0.4f * Mathf.PerlinNoise(
                    (p.x + p.z) / (radius * 4f), p.y / (radius * 4f)));
                if (end)
                    p += along * (i == 0 ? -0.55f : 0.55f) * width;

                float distance = (offsets[e] + length * i / steps) / height;
                for (int k = 0; k < Profile; k++)
                {
                    float angle = (k / (Profile - 1f) - 0.5f) * Mathf.PI;
                    float x = Mathf.Sin(angle), y = Mathf.Cos(angle);
                    Vector3 position = p + width * (side * x + edge.Normal * (0.55f * y - 0.07f));
                    Vector3 normal = side * (0.55f * x) + edge.Normal * y;
                    vertices.Add(t.InverseTransformPoint(position));
                    normals.Add(toLocalNormal.MultiplyVector(normal).normalized);
                    uv.Add(new Vector2(x, distance));
                    if (i == 0 || k == 0)
                        continue;

                    int v = vertices.Count - 1;
                    triangles.Add(v - Profile - 1);
                    triangles.Add(v - 1);
                    triangles.Add(v);
                    triangles.Add(v - Profile - 1);
                    triangles.Add(v);
                    triangles.Add(v - Profile);
                }
            }
        }

        Mesh bead = new() { name = "Wet lacquer" };
        if (vertices.Count > ushort.MaxValue)
            bead.indexFormat = IndexFormat.UInt32;
        bead.SetVertices(vertices);
        bead.SetNormals(normals);
        bead.SetUVs(0, uv);
        bead.SetTriangles(triangles, 0);

        MeshFilter filter = piece.GetComponent<MeshFilter>();
        renderer = piece.GetComponent<MeshRenderer>();
        Mesh source = filter.sharedMesh;
        goldSlot = source.subMeshCount;
        var parts = new CombineInstance[source.subMeshCount + 1];
        for (int i = 0; i < source.subMeshCount; i++)
            parts[i] = new CombineInstance { mesh = source, subMeshIndex = i };
        parts[^1] = new CombineInstance { mesh = bead };

        Mesh = new Mesh { name = source.name + " + Kintsugi" };
        if (source.vertexCount * source.subMeshCount + vertices.Count > ushort.MaxValue)
            Mesh.indexFormat = IndexFormat.UInt32;
        Mesh.CombineMeshes(parts, false, false);
        Object.Destroy(bead);

        first = Mesh.vertexCount - vertices.Count;
        colors = Mesh.colors32;
        if (colors.Length == 0)
        {
            colors = new Color32[Mesh.vertexCount];
            System.Array.Fill(colors, (Color32)Color.white, 0, first);
        }
        Apply();
        var materials = new List<Material>(renderer.sharedMaterials);
        while (materials.Count < goldSlot)
            materials.Add(renderer.sharedMaterial);
        if (materials.Count > goldSlot)
            materials.RemoveRange(goldSlot, materials.Count - goldSlot);
        materials.Add(gold);
        filter.sharedMesh = Mesh;
        renderer.SetSharedMaterials(materials);
        SetGlow(default, 0f);
    }

    // The lip inherits the exterior triangles' winding, but the edges arrive
    // in mesh order. Follow each run so the scrolling highlight bridges joins.
    private static float[] ArcLengths(List<VaseJoints.Edge> edges)
    {
        var next = new Dictionary<Vector3, int>();
        var ends = new HashSet<Vector3>();
        float[] offsets = new float[edges.Count];
        for (int i = 0; i < edges.Count; i++)
        {
            next.TryAdd(edges[i].A, i);
            ends.Add(edges[i].B);
            offsets[i] = -1f;
        }

        for (int i = 0; i < edges.Count; i++)
            if (!ends.Contains(edges[i].A))
                Walk(i);
        // Closed perimeters have no free starting point.
        for (int i = 0; i < edges.Count; i++)
            if (offsets[i] < 0f)
                Walk(i);
        return offsets;

        void Walk(int index)
        {
            float distance = 0f;
            while (offsets[index] < 0f)
            {
                var edge = edges[index];
                offsets[index] = distance;
                distance += Vector3.Distance(edge.A, edge.B);
                if (!next.TryGetValue(edge.B, out index))
                    break;
            }
        }
    }

    // A negative radius selects the brush. The newly added gold slot is
    // independent of material overrides on the ceramic and cut faces.
    public void SetGlow(Vector3 point, float width, float waveRadius = -1f)
    {
        lighting.SetVector(Glow, new Vector4(point.x, point.y, point.z, width > 0f ? 1f / width : 0f));
        lighting.SetFloat(WaveRadius, waveRadius);
        renderer.SetPropertyBlock(lighting, goldSlot);
    }

    public void ClearGlow()
    {
        if (renderer != null)
            renderer.SetPropertyBlock(null, goldSlot);
    }

    public void Apply()
    {
        int index = first;
        foreach (Sample sample in Samples)
        {
            var color = new Color32(sample.painted ? (byte)255 : (byte)0,
                sample.visible || sample.painted ? (byte)255 : (byte)0, 0, 255);
            for (int k = 0; k < Profile; k++)
                colors[index++] = color;
        }
        Mesh.colors32 = colors;
    }
}
