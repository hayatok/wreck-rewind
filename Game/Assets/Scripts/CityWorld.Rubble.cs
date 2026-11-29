using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private sealed class RubbleYard
        {
            public readonly Mesh Mesh;
            public readonly GameObject View;
            public Forms Ground=new();

            public RubbleYard(GameObject view)
            {
                View=view;
                Mesh=view.GetComponent<MeshFilter>().sharedMesh;
                Mesh.MarkDynamic();
            }
        }

        private readonly Dictionary<Vector2Int,RubbleYard> rubbleYards=new();
        private readonly HashSet<RubbleYard> changedRubble=new();

        public void LeaveRubble(Target target)
        {
            if(!target.Building)return;
            Vector2 center=target.Position;
            var cell=new Vector2Int(Mathf.FloorToInt(center.x/64),Mathf.FloorToInt(center.y/64));
            if(!rubbleYards.TryGetValue(cell,out var yard))
                rubbleYards[cell]=yard=new RubbleYard(Attach("Demolition remains",new Forms(),Root.transform));
            var ground=yard.Ground;
            var outline=target.Outline;
            Color patio=Color.Lerp(ToyPalette.Pavement,target.Tint,.27f)*.79f;
            if(outline!=null)
            {
                if(outline.Holes.Length==0)outline.Roof(ground,Vector2.zero,.087f,patio,CityFinish.Gravel);
                else FlatArea(ground,outline.Vertices,outline.Holes,.087f,patio,CityFinish.Gravel);
            }
            else
            {
                Vector2 along=Driving.Rotate(Vector2.up,target.Angle)*target.Half.y*.91f;
                Vector2 side=Driving.Rotate(Vector2.right,target.Angle)*target.Half.x*.91f;
                ground.Quad(XYZ(center-along-side,.087f),XYZ(center+along-side,.087f),
                    XYZ(center+along+side,.087f),XYZ(center-along+side,.087f),patio,CityFinish.Gravel);
            }
            int clusters=Mathf.Clamp((int)(target.Half.magnitude*1.48f),4,19);
            var random=new System.Random(unchecked(target.Id*827+401));
            for(int i=0,left=clusters;i<clusters*2&&left>0;i++)
            {
                float x=((float)random.NextDouble()*2-1)*target.Half.x*.78f;
                float z=((float)random.NextDouble()*2-1)*target.Half.y*.78f;
                Vector2 at=center+Driving.Rotate(new Vector2(x,z),target.Angle);
                if(outline!=null&&!outline.Contains(at))continue;
                float size=.23f+(float)random.NextDouble()*.83f;
                float high=size*(i%5==0?.78f:.36f);
                Color color=Color.Lerp(patio,i%5==1?ToyPalette.Navy:target.Tint,.33f+(i%7)*.07f);
                ground.MoldedBox(at.x,.09f+high*.48f,at.y,size*1.32f,high,size*.75f,Mathf.Min(.085f,high*.19f),color,
                    i%4==0?CityFinish.Brick:CityFinish.Molded);
                left--;
            }
            changedRubble.Add(yard);
        }

        public void ShowRubble()
        {
            foreach(var yard in changedRubble)
            {
                yard.Ground.WriteTo(yard.Mesh,DetailedStreets);
                yard.View.SetActive(true);
            }
            changedRubble.Clear();
        }

        private void ClearRubble()
        {
            foreach(var yard in rubbleYards.Values)
            {
                if(!yard.View.activeSelf&&!changedRubble.Contains(yard))continue;
                yard.View.SetActive(false);
                yard.Ground=new Forms();
            }
            changedRubble.Clear();
        }
    }
}
