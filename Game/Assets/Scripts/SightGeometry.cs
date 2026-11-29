using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed class SightGeometry
    {
        private const int LeafSize=18;
        private readonly Vector3[] vertices;
        private readonly int[] triangles;
        private readonly Node[] hierarchy;

        private struct Face
        {
            public int Corner;
            public Bounds Bounds;
        }

        private struct Node
        {
            public Bounds Bounds;
            public int Start,Count,Left,Right;
        }

        public SightGeometry(Mesh mesh)
        {
            vertices=mesh.vertices;
            triangles=mesh.GetIndices(0);
            var faces=new Face[triangles.Length/3];
            if(faces.Length==0)
            {
                hierarchy=Array.Empty<Node>();
                return;
            }
            for(int i=0;i<faces.Length;i++)
            {
                int corner=i*3;
                var bounds=new Bounds(vertices[triangles[corner]],Vector3.zero);
                bounds.Encapsulate(vertices[triangles[corner+1]]);
                bounds.Encapsulate(vertices[triangles[corner+2]]);
                faces[i]=new Face{Corner=corner,Bounds=bounds};
            }
            var nodes=new List<Node>();
            Split(0,faces.Length,0);
            hierarchy=nodes.ToArray();
            var ordered=new int[triangles.Length];
            for(int i=0;i<faces.Length;i++)Array.Copy(triangles,faces[i].Corner,ordered,i*3,3);
            triangles=ordered;

            int Split(int start,int count,int depth)
            {
                var bounds=faces[start].Bounds;
                var centers=new Bounds(bounds.center,Vector3.zero);
                for(int i=start+1;i<start+count;i++)
                {
                    bounds.Encapsulate(faces[i].Bounds);
                    centers.Encapsulate(faces[i].Bounds.center);
                }
                int index=nodes.Count;
                nodes.Add(default);
                if(count<=LeafSize||depth>=23)
                {
                    nodes[index]=new Node{Bounds=bounds,Start=start*3,Count=count};
                    return index;
                }
                Vector3 span=centers.size;
                int axis=span.x>=span.y&&span.x>=span.z?0:span.y>=span.z?1:2;
                float pivot=centers.center[axis];
                int split=start;
                for(int i=start;i<start+count;i++)
                {
                    if(faces[i].Bounds.center[axis]>=pivot)continue;
                    (faces[split],faces[i])=(faces[i],faces[split]);
                    split++;
                }
                if(split==start||split==start+count)split=start+count/2;
                int left=Split(start,split-start,depth+1);
                int right=Split(split,count-(split-start),depth+1);
                nodes[index]=new Node{Bounds=bounds,Left=left,Right=right};
                return index;
            }
        }

        public bool Hides(Ray worldRay,float distance,Matrix4x4 worldToLocal)
        {
            if(hierarchy.Length==0)return false;
            Vector3 direction=worldToLocal.MultiplyVector(worldRay.direction);
            float scale=direction.magnitude;
            return Intersects(0,new Ray(worldToLocal.MultiplyPoint3x4(worldRay.origin),direction),distance*scale);
        }

        private bool Intersects(int index,Ray ray,float distance)
        {
            ref readonly Node node=ref hierarchy[index];
            if(!node.Bounds.IntersectRay(ray,out float near)||near>distance)return false;
            if(node.Count==0)return Intersects(node.Left,ray,distance)||Intersects(node.Right,ray,distance);
            Vector3 direction=ray.direction,origin=ray.origin;
            int end=node.Start+node.Count*3;
            for(int i=node.Start;i<end;i+=3)
            {
                Vector3 a=vertices[triangles[i]], ab=vertices[triangles[i+1]]-a, ac=vertices[triangles[i+2]]-a;
                Vector3 cross=Vector3.Cross(direction,ac);
                float determinant=Vector3.Dot(ab,cross);
                if(Mathf.Abs(determinant)<.00001f)continue;
                float inverse=1f/determinant;
                Vector3 delta=origin-a;
                float u=Vector3.Dot(delta,cross)*inverse;
                if(u<0||u>1)continue;
                Vector3 right=Vector3.Cross(delta,ab);
                float v=Vector3.Dot(direction,right)*inverse;
                if(v<0||u+v>1)continue;
                float intersection=Vector3.Dot(ac,right)*inverse;
                if(intersection>.025f&&intersection<distance)return true;
            }
            return false;
        }
    }
}
