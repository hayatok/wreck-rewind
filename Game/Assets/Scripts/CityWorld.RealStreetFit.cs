using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private const float RoadFitCell=24;
        private readonly HashSet<RealCity.Shape> roadConflicts=new();
        private readonly Dictionary<Vector2Int,List<RealCity.Shape>> groundFootprints=new();
        private readonly Dictionary<Vector2Int,List<CitySegment>> streetCorridors=new();
        private readonly Dictionary<long,float> junctionClearance=new();

        private static Vector2Int RoadFitKey(Vector2 p)=>new(Mathf.FloorToInt(p.x/RoadFitCell),
            Mathf.FloorToInt(p.y/RoadFitCell));

        private IEnumerable<object> FitRealStreets()
        {
            int batch=0;
            foreach(var shape in RealMap.Buildings)
            {
                if(!RealCity.Near(shape.Center,55)||RealCity.Get(shape.Tags,"building")=="roof"||
                    RealCity.GroundClearance(shape.Tags)>=3.4f)continue;
                var bounds=RealBounds(shape.Rim);
                var first=RoadFitKey(new Vector2(bounds.min.x,bounds.min.z));
                var last=RoadFitKey(new Vector2(bounds.max.x,bounds.max.z));
                for(int x=Mathf.Max(-20,first.x);x<=Mathf.Min(20,last.x);x++)
                    for(int z=Mathf.Max(-20,first.y);z<=Mathf.Min(20,last.y);z++)
                    {
                        var cell=new Vector2Int(x,z);
                        if(!groundFootprints.TryGetValue(cell,out var list))groundFootprints[cell]=list=new();
                        list.Add(shape);
                    }
            }
            var shapes=new HashSet<RealCity.Shape>();
            foreach(var lane in realSegments)
            {
                if(++batch%128==0)yield return null;
                float range=lane.Road.Width*.5f+3.4f;
                Collect(lane.A,lane.B,range);
                if(!lane.Road.Bridge&&!lane.Road.Covered&&lane.Length>=4&&lane.Road.Type is
                    "motorway" or "trunk" or "primary" or "secondary" or "tertiary" or "residential" or "unclassified" or "living_street")
                    foreach(var shape in shapes)
                        if(shape.Landmark==null&&CrossesSolidCenter(lane,shape))roadConflicts.Add(shape);
                var first=RoadFitKey(Vector2.Min(lane.A,lane.B)-Vector2.one*range);
                var last=RoadFitKey(Vector2.Max(lane.A,lane.B)+Vector2.one*range);
                for(int x=Mathf.Max(-20,first.x);x<=Mathf.Min(20,last.x);x++)
                    for(int z=Mathf.Max(-20,first.y);z<=Mathf.Min(20,last.y);z++)
                    {
                        var cell=new Vector2Int(x,z);
                        if(!streetCorridors.TryGetValue(cell,out var list))streetCorridors[cell]=list=new();
                        list.Add(lane);
                    }
            }
            foreach(var lane in realSegments)
            {
                if(++batch%128==0)yield return null;
                if(lane.Road.Bridge||lane.Road.Covered)continue;
                float half=lane.Road.Width*.5f;
                Collect(lane.A,lane.B,half+3.4f);
                float left=float.PositiveInfinity,right=float.PositiveInfinity;
                foreach(var shape in shapes)
                {
                    if(roadConflicts.Contains(shape))continue;
                    var rim=shape.Rim;
                    float start=Mathf.Min(.38f,lane.Length*.12f),end=lane.Length-start;
                    for(int i=0,j=rim.Length-1;i<rim.Length;j=i++)
                    {
                        Vector2 a=rim[j]-lane.A,b=rim[i]-lane.A;
                        float u=Vector2.Dot(a,lane.Axis),v=Vector2.Dot(b,lane.Axis);
                        if(Mathf.Max(u,v)<start||Mathf.Min(u,v)>end)continue;
                        float oa=Vector2.Dot(a,lane.Side),ob=Vector2.Dot(b,lane.Side);
                        float du=v-u;
                        if(Mathf.Abs(du)>.0001f)
                        {
                            float clippedA=Mathf.LerpUnclamped(oa,ob,(Mathf.Clamp(u,start,end)-u)/du);
                            ob=Mathf.LerpUnclamped(oa,ob,(Mathf.Clamp(v,start,end)-u)/du);
                            oa=clippedA;
                        }
                        if(oa<-.03f&&ob<-.03f)left=Mathf.Min(left,-Mathf.Max(oa,ob));
                        else if(oa>.03f&&ob>.03f)right=Mathf.Min(right,Mathf.Min(oa,ob));
                    }
                }
                float minHalf=lane.Road.IsWalkway?.40f:lane.Road.MeasuredWidth?half*.78f:1.30f;
                lane.FittedWidth=2*Mathf.Clamp(Mathf.Min(left,right)-.12f,Mathf.Min(half,minHalf),half);
                lane.LeftClearance=left;
                lane.RightClearance=right;
            }
            foreach(var (node,legs) in realJunctions)
            {
                if(++batch%128==0)yield return null;
                if(legs.Count<2)continue;
                Vector2 at=legs[0].Start==node?legs[0].A:legs[0].B;
                float room=18;
                Collect(at,at,room);
                foreach(var shape in shapes)
                {
                    if(roadConflicts.Contains(shape))continue;
                    bool inside=RealCity.Inside(shape.Rim,at);
                    foreach(var hole in shape.Holes)
                        if(RealCity.Inside(hole,at))
                        {
                            inside=false;
                            LimitToRing(hole);
                        }
                    if(inside){room=0;break;}
                    LimitToRing(shape.Rim);

                    void LimitToRing(Vector2[] rim)
                    {
                        for(int i=0,j=rim.Length-1;i<rim.Length;j=i++)
                        {
                            Vector2 direction=rim[i]-rim[j];
                            if(direction.sqrMagnitude<.0001f)continue;
                            Vector2 edge=rim[j]+direction*Mathf.Clamp01(Vector2.Dot(at-rim[j],direction)/direction.sqrMagnitude);
                            room=Mathf.Min(room,(at-edge).magnitude);
                        }
                    }
                }
                junctionClearance[node]=Mathf.Max(0,room-.10f);
            }
            groundFootprints.Clear();

            void Collect(Vector2 a,Vector2 b,float range)
            {
                shapes.Clear();
                var first=RoadFitKey(Vector2.Min(a,b)-Vector2.one*range);
                var last=RoadFitKey(Vector2.Max(a,b)+Vector2.one*range);
                for(int x=Mathf.Max(-20,first.x);x<=Mathf.Min(20,last.x);x++)
                    for(int z=Mathf.Max(-20,first.y);z<=Mathf.Min(20,last.y);z++)
                        if(groundFootprints.TryGetValue(new Vector2Int(x,z),out var list))shapes.UnionWith(list);
            }
        }

        private static bool CrossesSolidCenter(CitySegment lane,RealCity.Shape shape)
        {
            var rim=shape.Rim;
            float span=0;
            int samples=Mathf.Clamp(Mathf.CeilToInt(lane.Length/.72f),4,360);
            float step=lane.Length/samples,core=Mathf.Min(.85f,lane.Road.Width*.21f);
            for(int i=0;i<samples;i++)
            {
                Vector2 at=lane.A+lane.Axis*((i+.5f)*step);
                if(!RealCity.Inside(rim,at)||!RealCity.Inside(rim,at+lane.Side*core)||
                    !RealCity.Inside(rim,at-lane.Side*core))
                {
                    span=0;
                    continue;
                }
                bool courtyard=false;
                foreach(var hole in shape.Holes)
                    if(RealCity.Inside(hole,at)){courtyard=true;break;}
                span=courtyard?0:span+step;
                if(span>=3.1f)return true;
            }
            return false;
        }

        private bool InsideStreetCorridor(Vector2 at,float clearance,bool mappedTree=false)
        {
            if(!streetCorridors.TryGetValue(RoadFitKey(at),out var roads))return false;
            foreach(var lane in roads)
            {
                if(mappedTree&&lane.Road.IsWalkway)continue;
                float along=Mathf.Clamp(Vector2.Dot(at-lane.A,lane.Axis),0,lane.Length);
                Vector2 offset=at-lane.A-lane.Axis*along;
                int side=Vector2.Dot(offset,lane.Side)<0?-1:1;
                float extra=mappedTree||lane.Road.IsWalkway?0:FittedWalkWidth(lane,side);
                float edge=Mathf.Max(.25f,lane.Width*.5f+extra+clearance);
                if(offset.sqrMagnitude<edge*edge)return true;
            }
            return false;
        }

        private float FittedWalkWidth(CitySegment lane,int side)
        {
            var road=lane.Road;
            var finish=Appearance.Road(road);
            bool builtUp=Appearance.Urban>.44f&&finish is not (CityFinish.Gravel or CityFinish.Soil or CityFinish.Sand);
            if(!road.HasSidewalk(side,builtUp))return 0;
            float room=(side<0?lane.LeftClearance:lane.RightClearance)-lane.Width*.5f-.15f;
            float width=Mathf.Min(Mathf.Clamp(road.SidewalkWidth(side),.45f,4f),room);
            return width>=.43f?width:0;
        }
    }
}
