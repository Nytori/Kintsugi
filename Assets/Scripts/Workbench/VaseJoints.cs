using System.Collections.Generic;
using UnityEngine;

// Compare the two lips of each break in the assembled pose. VaseTest has no
// separate cut material, and the two lips are separated by a small kerf.
internal sealed class VaseJoints
{
    internal readonly struct Edge
    {
        public readonly Vector3 A, B, Normal;
        public Edge(Vector3 a, Vector3 b, Vector3 normal) => (A, B, Normal) = (a, b, normal);
    }

    private readonly struct Lip
    {
        public readonly Edge edge;
        public readonly Vector3 cut;
        public Lip(Edge edge, Vector3 cut) => (this.edge, this.cut) = (edge, cut);
    }

    private readonly Dictionary<Piece, Dictionary<Piece, List<Edge>>> joints = new();
    public readonly Bounds SolvedBounds;
    public float Height => SolvedBounds.size.y;
    public Vector3 Center => SolvedBounds.center;

    public VaseJoints(Transform root)
    {
        var lips = new Dictionary<Piece, List<Lip>>();
        Bounds bounds = default;
        foreach (Transform child in root)
        {
            if (!child.TryGetComponent(out Piece piece) || !piece.isActiveAndEnabled ||
                !child.TryGetComponent<MeshRenderer>(out _) ||
                !child.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;

            Mesh mesh = filter.sharedMesh;
            if (!mesh.isReadable)
            {
                Debug.LogWarning($"Enable Read/Write on {mesh.name} to trace gold joints.", piece);
                continue;
            }

            // Work in the vase's frame. The root in the scene is scaled differently from the prefab.
            var pose = Matrix4x4.TRS(piece.TargetLocalPosition, piece.TargetLocalRotation, child.localScale);
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = pose.MultiplyPoint3x4(vertices[i]);
                if (lips.Count == 0 && i == 0)
                    bounds = new Bounds(vertices[i], Vector3.zero);
                else
                    bounds.Encapsulate(vertices[i]);
            }
            lips.Add(piece, FindLips(mesh, vertices));
        }

        SolvedBounds = new Bounds(root.TransformPoint(bounds.center), Vector3.Scale(bounds.size, root.lossyScale));
        float tolerance = bounds.size.y * 0.0007f;
        foreach (var (piece, candidates) in lips)
        {
            var neighbours = new Dictionary<Piece, List<Edge>>();
            joints.Add(piece, neighbours);
            foreach (Lip lip in candidates)
            {
                Edge edge = lip.edge;
                Vector3 middle = (edge.A + edge.B) * 0.5f;
                Vector3 radial = Vector3.ProjectOnPlane(middle - bounds.center, Vector3.up).normalized;
                if (Vector3.Dot(edge.Normal, radial) < 0.4f)
                    continue;

                Piece other = null;
                float closest = tolerance * tolerance;
                foreach (var (candidate, others) in lips)
                {
                    if (candidate == piece)
                        continue;
                    foreach (Lip opposite in others)
                    {
                        // The glaze continues across the seam, the fracture faces oppose each other.
                        if (Vector3.Dot(lip.cut, opposite.cut) > -0.93f ||
                            Vector3.Dot(edge.Normal, opposite.edge.Normal) < 0.94f ||
                            Vector3.Dot(opposite.edge.Normal, radial) < 0.4f)
                            continue;

                        Vector3 ab = opposite.edge.B - opposite.edge.A;
                        Vector3 ap = middle - opposite.edge.A;
                        float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude);
                        float distance = (ap - ab * t).sqrMagnitude;
                        if (distance >= closest)
                            continue;
                        closest = distance;
                        other = candidate;
                    }
                }

                if (other == null)
                    continue;
                if (!neighbours.TryGetValue(other, out var edges))
                    neighbours.Add(other, edges = new List<Edge>());
                edges.Add(new Edge(root.TransformPoint(edge.A), root.TransformPoint(edge.B),
                    root.TransformDirection(edge.Normal)));
            }
        }
    }

    private static List<Lip> FindLips(Mesh mesh, Vector3[] v)
    {
        // Imported hard normals and UV splits duplicate vertices. Weld by position
        // only for adjacency; no modification to UVs or to the imported mesh.
        var faces = new Dictionary<(Vector3, Vector3), (Vector3 normal, int subMesh)>();
        int subMeshCount = mesh.subMeshCount;
        var lips = new List<Lip>();
        for (int sub = 0; sub < subMeshCount; sub++)
        {
            int[] indices = mesh.GetTriangles(sub);
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = v[indices[i]], b = v[indices[i + 1]], c = v[indices[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                Add(a, b, normal, sub);
                Add(b, c, normal, sub);
                Add(c, a, normal, sub);
            }
        }
        return lips;

        void Add(Vector3 a, Vector3 b, Vector3 n, int sub)
        {
            if (!faces.TryGetValue((b, a), out var adjacent))
            {
                faces[(a, b)] = (n, sub);
                return;
            }

            if (subMeshCount > 1)
            {
                // For authored fractures use the actual boundary of exterior (slot zero) and cut.
                if (sub == 0 && adjacent.subMesh != 0)
                    lips.Add(new Lip(new Edge(a, b, n), adjacent.normal));
                else if (sub != 0 && adjacent.subMesh == 0)
                    lips.Add(new Lip(new Edge(b, a, adjacent.normal), n));
            }
            else if (Vector3.Dot(n, adjacent.normal) < 0.995f)
            {
                lips.Add(new Lip(new Edge(a, b, n), adjacent.normal));
                lips.Add(new Lip(new Edge(b, a, adjacent.normal), n));
            }
        }
    }

    public List<Edge> Take(Piece piece)
    {
        var result = new List<Edge>();
        if (!joints.TryGetValue(piece, out var neighbours))
            return result;

        foreach (var (other, edges) in neighbours)
        {
            if (!other.IsSnapped)
                continue;
            result.AddRange(edges);
            joints[other].Remove(piece);
        }

        // The neck may be fitted before it has any neighbours. Prime one cut
        // on its exposed rim now, then skip that same joint when its mate arrives.
        if (result.Count == 0)
        {
            Piece longest = null;
            float best = 0;
            foreach (var (other, edges) in neighbours)
            {
                float length = 0;
                foreach (Edge edge in edges)
                    length += Vector3.Distance(edge.A, edge.B);
                if (length <= best)
                    continue;
                longest = other;
                best = length;
            }
            if (longest != null)
            {
                result.AddRange(neighbours[longest]);
                joints[longest].Remove(piece);
            }
        }
        return result;
    }
}
