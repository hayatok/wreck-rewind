using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed class BuildingOutline
    {
        private const float Epsilon = .00001f;

        private readonly struct Edge
        {
            public readonly Vector2 A, B, Axis, Normal;
            public readonly float Length;

            public Edge(Vector2 a, Vector2 b, float winding)
            {
                A = a;
                B = b;
                Length = (b - a).magnitude;
                Axis = (b - a) / Length;
                Normal = new Vector2(Axis.y, -Axis.x) * winding;
            }
        }

        public readonly Vector2[] Vertices;
        public readonly Vector2[][] Holes;
        private readonly Edge[] edges;
        private readonly int[] roof;

        private BuildingOutline(Vector2[] vertices, float winding, int[] roof,Vector2[][] holes)
        {
            Vertices = vertices;
            Holes=holes;
            this.roof = roof;
            var walls=new List<Edge>(vertices.Length);
            for (int i = 0; i < vertices.Length; i++)
                walls.Add(new Edge(vertices[i],vertices[(i+1)%vertices.Length],winding));
            foreach(var ring in holes)
            {
                float inward=-Mathf.Sign(RealCity.Area(ring));
                for(int i=0;i<ring.Length;i++)
                    if((ring[i]-ring[(i+1)%ring.Length]).sqrMagnitude>Epsilon)
                        walls.Add(new Edge(ring[i],ring[(i+1)%ring.Length],inward));
            }
            edges=walls.ToArray();
        }

        public static BuildingOutline Create(Vector2[] source,Vector2[][] holes=null)
        {
            var vertices = new List<Vector2>(source.Length);
            foreach (Vector2 point in source)
                if (vertices.Count == 0 || (point - vertices[^1]).sqrMagnitude > Epsilon)
                    vertices.Add(point);
            if (vertices.Count > 1 && (vertices[0] - vertices[^1]).sqrMagnitude <= Epsilon)
                vertices.RemoveAt(vertices.Count - 1);
            for (int i = vertices.Count - 1; i >= 0 && vertices.Count > 3; i--)
            {
                Vector2 a = vertices[(i + vertices.Count - 1) % vertices.Count];
                Vector2 b = vertices[i];
                Vector2 c = vertices[(i + 1) % vertices.Count];
                if (Mathf.Abs(Cross(b - a, c - b)) <= Epsilon && Vector2.Dot(b - a, c - b) >= 0)
                    vertices.RemoveAt(i);
            }
            if (vertices.Count < 3) return null;

            float area = 0;
            Vector2 origin = vertices[0];
            for (int i = 1; i < vertices.Count - 1; i++)
                area += Cross(vertices[i] - origin, vertices[i + 1] - origin);
            if (Mathf.Abs(area) <= Epsilon) return null;
            float winding = Mathf.Sign(area);
            int[] roof = Triangulate(vertices, winding);
            return roof == null ? null : new BuildingOutline(vertices.ToArray(),winding,roof,holes??Array.Empty<Vector2[]>());
        }

        public bool Contains(Vector2 p)
        {
            if(!RealCity.Inside(Vertices,p))return false;
            foreach(var ring in Holes)if(RealCity.Inside(ring,p))return false;
            return true;
        }

        private static int[] Triangulate(List<Vector2> vertices, float winding)
        {
            var rim = new List<int>(vertices.Count);
            var triangles = new List<int>((vertices.Count - 2) * 3);
            for (int i = 0; i < vertices.Count; i++) rim.Add(i);

            while (rim.Count > 3)
            {
                int ear = -1;
                for (int i = 0; i < rim.Count; i++)
                {
                    int previous = (i + rim.Count - 1) % rim.Count;
                    int next = (i + 1) % rim.Count;
                    Vector2 a = vertices[rim[previous]], b = vertices[rim[i]], c = vertices[rim[next]];
                    if (Cross(b - a, c - a) * winding <= Epsilon) continue;
                    bool containsVertex = false;
                    for (int j = 0; j < rim.Count && !containsVertex; j++)
                    {
                        if (j == previous || j == i || j == next) continue;
                        Vector2 p = vertices[rim[j]];
                        containsVertex = Cross(b - a, p - a) * winding >= -Epsilon &&
                                         Cross(c - b, p - b) * winding >= -Epsilon &&
                                         Cross(a - c, p - c) * winding >= -Epsilon;
                    }
                    if (containsVertex) continue;
                    AddRoofTriangle(rim[previous], rim[i], rim[next]);
                    ear = i;
                    break;
                }
                if (ear < 0) return null;
                rim.RemoveAt(ear);
            }
            AddRoofTriangle(rim[0], rim[1], rim[2]);
            return triangles.ToArray();

            void AddRoofTriangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(winding > 0 ? c : b);
                triangles.Add(winding > 0 ? b : c);
            }
        }

        public void Roof(Forms forms, Vector2 center, float height, Color color,
            CityFinish finish=CityFinish.Plain,Vector3 axis=default)
        {
            for (int i = 0; i < roof.Length; i += 3)
                forms.Triangle(CityWorld.XYZ(Vertices[roof[i]] - center, height),
                    CityWorld.XYZ(Vertices[roof[i + 1]] - center, height),
                    CityWorld.XYZ(Vertices[roof[i + 2]] - center, height), color,finish,axis);
        }

        public void Roof(Forms forms,Vector2 center,Func<Vector2,float> height,Color color,
            CityFinish finish=CityFinish.Plain,Vector3 axis=default)
        {
            for(int i=0;i<roof.Length;i+=3)
            {
                Vector3 Point(int at)
                {
                    Vector2 p=Vertices[roof[at]];
                    return CityWorld.XYZ(p-center,height(p));
                }
                forms.Triangle(Point(i),Point(i+1),Point(i+2),color,finish,axis);
            }
        }

        public bool Sweep(Vector2 origin, Vector2 direction, float distance, float radius,
            out float at, out Vector2 normal)
        {
            at = distance;
            normal = Vector2.zero;
            float radiusSquared = radius * radius;
            float nearestDistance = float.PositiveInfinity;
            Vector2 nearestOffset = default, nearestNormal = default;
            bool inside = false;

            // The swept disc enters through an offset wall or a rounded corner.
            foreach (Edge edge in edges)
            {
                Vector2 fromVertex = origin - edge.A;
                float along = Vector2.Dot(fromVertex, edge.Axis);
                Vector2 offset = fromVertex - edge.Axis * Mathf.Clamp(along, 0, edge.Length);
                float offsetSquared = offset.sqrMagnitude;
                if (offsetSquared < nearestDistance)
                {
                    nearestDistance = offsetSquared;
                    nearestOffset = offset;
                    nearestNormal = edge.Normal;
                }
                if ((edge.A.y > origin.y) != (edge.B.y > origin.y))
                {
                    float crossing = edge.A.x + (origin.y - edge.A.y) * edge.Axis.x / edge.Axis.y;
                    if (origin.x < crossing) inside = !inside;
                }

                float normalSpeed = Vector2.Dot(direction, edge.Normal);
                if (normalSpeed < -Epsilon)
                {
                    float entry = (radius - Vector2.Dot(fromVertex, edge.Normal)) / normalSpeed;
                    float wallPoint = along + Vector2.Dot(direction, edge.Axis) * entry;
                    if (entry >= 0 && entry <= at && wallPoint >= 0 && wallPoint <= edge.Length)
                    {
                        at = entry;
                        normal = edge.Normal;
                    }
                }

                float towardVertex = Vector2.Dot(fromVertex, direction);
                float discriminant = towardVertex * towardVertex - (fromVertex.sqrMagnitude - radiusSquared);
                if (towardVertex >= 0 || discriminant < 0) continue;
                float cornerEntry = -towardVertex - Mathf.Sqrt(discriminant);
                if (cornerEntry < 0 || cornerEntry > at) continue;
                at = cornerEntry;
                normal = (fromVertex + direction * cornerEntry).normalized;
            }

            if (inside || nearestDistance < radiusSquared - Epsilon)
            {
                // A vehicle already overlapping a wall can back out along the escape normal.
                Vector2 escape = nearestDistance <= Epsilon ? nearestNormal :
                    (inside ? -nearestOffset : nearestOffset).normalized;
                if (Vector2.Dot(direction, escape) > .001f) return false;
                at = 0;
                normal = escape;
            }
            return normal != Vector2.zero;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
