using System.Collections.Generic;
using UnityEngine;

namespace ApexRider.World
{
    /// <summary>
    /// Mesh subdivision utility (midpoint triangle subdivision + Laplacian smoothing)
    /// used to smooth procedural cockpit fairings, tunnel arches, and terrain chunks.
    /// </summary>
    public static class MeshSubdivision
    {
        public static Mesh SubdivideAndSmooth(Mesh source, int iterations = 1, float smoothFactor = 0.42f)
        {
            if (source == null || iterations <= 0) return source;

            var verts = new List<Vector3>(source.vertices);
            var uvs = new List<Vector2>(source.uv);
            var tris = new List<int>(source.triangles);
            bool hasUv = uvs.Count == verts.Count;

            for (int it = 0; it < iterations; it++)
            {
                var edgeCache = new Dictionary<long, int>();
                var newTris = new List<int>(tris.Count * 4);

                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i];
                    int b = tris[i + 1];
                    int c = tris[i + 2];

                    int ab = GetOrCreateMidpoint(a, b, verts, uvs, hasUv, edgeCache);
                    int bc = GetOrCreateMidpoint(b, c, verts, uvs, hasUv, edgeCache);
                    int ca = GetOrCreateMidpoint(c, a, verts, uvs, hasUv, edgeCache);

                    newTris.Add(a);  newTris.Add(ab); newTris.Add(ca);
                    newTris.Add(b);  newTris.Add(bc); newTris.Add(ab);
                    newTris.Add(c);  newTris.Add(ca); newTris.Add(bc);
                    newTris.Add(ab); newTris.Add(bc); newTris.Add(ca);
                }

                tris = newTris;
                if (smoothFactor > 0f)
                {
                    ApplyLaplacianSmooth(verts, tris, smoothFactor);
                }
            }

            var result = new Mesh { name = source.name + "_Subdiv" };
            result.SetVertices(verts);
            if (hasUv) result.SetUVs(0, uvs);
            result.SetTriangles(tris, 0);
            result.RecalculateNormals();
            result.RecalculateBounds();
            return result;
        }

        private static int GetOrCreateMidpoint(
            int i0, int i1,
            List<Vector3> verts,
            List<Vector2> uvs,
            bool hasUv,
            Dictionary<long, int> cache)
        {
            long lo = i0 < i1 ? i0 : i1;
            long hi = i0 < i1 ? i1 : i0;
            long key = (lo << 32) | (hi & 0xffffffffL);

            if (cache.TryGetValue(key, out int existing)) return existing;

            int idx = verts.Count;
            verts.Add((verts[i0] + verts[i1]) * 0.5f);
            if (hasUv) uvs.Add((uvs[i0] + uvs[i1]) * 0.5f);
            cache[key] = idx;
            return idx;
        }

        private static void ApplyLaplacianSmooth(List<Vector3> verts, List<int> tris, float factor)
        {
            int n = verts.Count;
            var accum = new Vector3[n];
            var counts = new int[n];

            for (int i = 0; i < tris.Count; i += 3)
            {
                AccumulateEdge(tris[i], tris[i + 1], verts, accum, counts);
                AccumulateEdge(tris[i + 1], tris[i + 2], verts, accum, counts);
                AccumulateEdge(tris[i + 2], tris[i], verts, accum, counts);
            }

            for (int i = 0; i < n; i++)
            {
                if (counts[i] == 0) continue;
                Vector3 avg = accum[i] / counts[i];
                verts[i] = Vector3.Lerp(verts[i], avg, factor);
            }
        }

        private static void AccumulateEdge(int a, int b, List<Vector3> verts, Vector3[] accum, int[] counts)
        {
            accum[a] += verts[b]; counts[a]++;
            accum[b] += verts[a]; counts[b]++;
        }
    }
}
