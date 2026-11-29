using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WreckRewind
{
    internal enum CityFinish { Plain, Brick, Setts, Slabs, RoofTile, Water, Asphalt, Soil, Glass,
        Stone, Timber, Metal, Plaster, Concrete, Gravel, Sand, Molded, BasePlate, Foliage }

    internal sealed class Forms
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector3> normals = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        private List<Vector3> finishCoordinates;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color,
            CityFinish finish=CityFinish.Plain,Vector3 axis=default)
        {
            int start = vertices.Count;
            Vector3 n = Vector3.Cross(b-a,c-a).normalized;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            Color linear=color.linear;
            for (int i=0;i<4;i++) { normals.Add(n); colors.Add(linear); }
            triangles.Add(start); triangles.Add(start+1); triangles.Add(start+2);
            triangles.Add(start); triangles.Add(start+2); triangles.Add(start+3);
            if(finish!=CityFinish.Plain||finishCoordinates!=null)Finish(start,n,finish,axis,a,b,c,d);
        }
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color,
            CityFinish finish=CityFinish.Plain,Vector3 axis=default)
        {
            int start=vertices.Count;
            Vector3 n = Vector3.Cross(b-a,c-a).normalized;
            triangles.Add(vertices.Count); triangles.Add(vertices.Count+1); triangles.Add(vertices.Count+2);
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            Color linear=color.linear;
            for (int i=0;i<3;i++) { normals.Add(n); colors.Add(linear); }
            if(finish!=CityFinish.Plain||finishCoordinates!=null)Finish(start,n,finish,axis,a,b,c,count:3);
        }

        private void Finish(int start,Vector3 normal,CityFinish finish,Vector3 axis,
            Vector3 a,Vector3 b,Vector3 c,Vector3 d=default,int count=4)
        {
            finishCoordinates??=new List<Vector3>(vertices.Count);
            while(finishCoordinates.Count<start)finishCoordinates.Add(default);
            bool upright=Mathf.Abs(normal.y)<.48f;
            if(axis==Vector3.zero)axis=upright?Vector3.Cross(Vector3.up,normal).normalized:Vector3.right;
            Vector3 cross=upright?Vector3.up:Vector3.Cross(axis,Vector3.up).normalized;
            finishCoordinates.Add(Project(a));
            finishCoordinates.Add(Project(b));
            finishCoordinates.Add(Project(c));
            if(count==4)finishCoordinates.Add(Project(d));

            Vector3 Project(Vector3 p)=>finish==CityFinish.Plain?default:new(Vector3.Dot(p,axis),Vector3.Dot(p,cross),(int)finish);
        }
        public void TriangleFade(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            Triangle(a,b,c,color);
            var edge=color.linear;edge.a=0;
            colors[colors.Count-1]=edge;
            colors[colors.Count-2]=edge;
        }
        public void Box(float x,float y,float z,float w,float h,float d,Color c,CityFinish finish=CityFinish.Plain)
        {
            float l=x-w/2, r=x+w/2, n=z+d/2, s=z-d/2, bottom=y-h/2, top=y+h/2;
            Vector3 a=new(l,bottom,s),b=new(r,bottom,s), e=new(l,top,s), f=new(r,top,s);
            Vector3 i=new(l,bottom,n),j=new(r,bottom,n), k=new(l,top,n), m=new(r,top,n);
            Quad(e,k,m,f,c,finish); Quad(a,e,f,b,c,finish); Quad(i,j,m,k,c,finish);
            Quad(a,i,k,e,c,finish); Quad(b,f,m,j,c,finish); Quad(a,b,j,i,c,finish);
        }

        public void MoldedBox(float x,float y,float z,float width,float height,float depth,float bevel,Color color,
            CityFinish finish=CityFinish.Molded)
        {
            float edge=Mathf.Min(bevel,Mathf.Min(width,Mathf.Min(height,depth))*.32f);
            float hx=width*.5f,hz=depth*.5f,low=y-height*.5f,high=y+height*.5f;
            for(int i=0;i<8;i++)
            {
                int next=(i+1)%8;
                Vector3 a=Point(i,low,edge),b=Point(next,low,edge);
                Vector3 c=Point(i,low+edge,0),d=Point(next,low+edge,0);
                Vector3 e=Point(i,high-edge,0),f=Point(next,high-edge,0);
                Vector3 g=Point(i,high,edge),h=Point(next,high,edge);
                Quad(a,b,d,c,color*.87f,finish);
                Quad(c,d,f,e,color,finish);
                Quad(e,f,h,g,color*1.025f,finish);
                Triangle(new Vector3(x,high,z),g,h,color,finish);
                Triangle(new Vector3(x,low,z),b,a,color*.81f,finish);
            }

            Vector3 Point(int i,float level,float inset)
            {
                float w=hx-inset,d=hz-inset,corner=edge-inset*.60f;
                return i switch {
                    0=>new(x-w+corner,level,z-d),1=>new(x-w,level,z-d+corner),
                    2=>new(x-w,level,z+d-corner),3=>new(x-w+corner,level,z+d),
                    4=>new(x+w-corner,level,z+d),5=>new(x+w,level,z+d-corner),
                    6=>new(x+w,level,z-d+corner),_=>new(x+w-corner,level,z-d)};
            }
        }

        public void Peg(float x,float z,float baseY,float radius,Color color)
        {
            Drum(x,z,baseY,radius*.15f,radius*1.04f,radius,color*.82f,8);
            Drum(x,z,baseY+radius*.14f,radius*.39f,radius,radius*.83f,color,8);
        }
        public void Wire(Vector3 a,Vector3 b,float width,Color c)
        {
            Vector3 n = Vector3.Cross(Vector3.up,b-a).normalized * width/2;
            Quad(a+n,b+n,b-n,a-n,c);
        }
        public void Roof(float w,float y,float d,float rise,Color c,CityFinish finish=CityFinish.Plain)
        {
            Vector3 a=new(-w/2,y,-d/2),b=new(w/2,y,-d/2),e=new(-w/2,y,d/2),f=new(w/2,y,d/2);
            Vector3 r=new(0,y+rise,-d/2), s=new(0,y+rise,d/2);
            Quad(a,e,s,r,c,finish); Quad(r,s,f,b,c,finish);
            Triangle(a,r,b,c*.86f); Triangle(e,f,s,c*.86f);
            if(finish!=CityFinish.Plain)return;
            for (float z=-d/2+.28f; z<d/2; z+=.32f)
            {
                var border = c * .77f;
                Wire(new Vector3(-w/2,y+.018f,z),new Vector3(0,y+rise+.018f,z),.014f,border);
                Wire(new Vector3(0,y+rise+.018f,z),new Vector3(w/2,y+.018f,z),.014f,border);
            }
        }
        public void Wheel(float x,float y,float z,float radius,float width,Color tire,Color hub)
        {
            const int sides=10;
            for (int i=0;i<sides;i++)
            {
                float t=(i+.0f)*Mathf.PI*2/sides, t2=(i+1f)*Mathf.PI*2/sides;
                Vector3 a=new(x-width*.5f,y+Mathf.Cos(t)*radius,z+Mathf.Sin(t)*radius);
                Vector3 b=new(x-width*.5f,y+Mathf.Cos(t2)*radius,z+Mathf.Sin(t2)*radius);
                Vector3 c=b+Vector3.right*width,d=a+Vector3.right*width;
                Quad(a,b,c,d,tire*(i%2==0?1.06f:.94f));
                Triangle(new Vector3(x-width*.5f,y,z),b,a,tire);
                Triangle(new Vector3(x+width*.5f,y,z),d,c,tire);
                Vector3 p=new(x+Mathf.Sign(x)*(width*.5f+.018f),y,z);
                Vector3 e=p+new Vector3(0,Mathf.Cos(t),Mathf.Sin(t))*radius*.58f;
                Vector3 f=p+new Vector3(0,Mathf.Cos(t2),Mathf.Sin(t2))*radius*.58f;
                Triangle(p,e,f,hub);
            }
        }
        public void Drum(float x,float z,float bottom,float height,float lowerRadius,float upperRadius,Color color,int sides=12)
        {
            for (int i=0;i<sides;i++)
            {
                float angle=i*Mathf.PI*2/sides;
                float next=(i+1)*Mathf.PI*2/sides;
                var a=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var b=new Vector3(Mathf.Cos(next),0,Mathf.Sin(next));
                var basePoint=new Vector3(x,bottom,z);
                var topPoint=basePoint+Vector3.up*height;
                Quad(basePoint+a*lowerRadius,topPoint+a*upperRadius,
                     topPoint+b*upperRadius,basePoint+b*lowerRadius,color);
                Triangle(topPoint,topPoint+b*upperRadius,topPoint+a*upperRadius,color);
            }
        }
        public Mesh Bake(string name,bool writeFinishes=false)
        {
            var mesh=new Mesh {name=name};
            WriteTo(mesh,writeFinishes);
            return mesh;
        }

        public void WriteTo(Mesh mesh,bool writeFinishes)
        {
            mesh.Clear();
            if(vertices.Count>65000) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            if(finishCoordinates!=null)mesh.SetUVs(0,finishCoordinates);
            else if(writeFinishes)mesh.SetUVs(0,new Vector3[vertices.Count]);
        }
    }
}
