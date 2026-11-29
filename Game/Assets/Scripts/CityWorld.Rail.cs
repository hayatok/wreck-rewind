using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RailMode = WreckRewind.RealCity.RailMode;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private const float RailBounds=438;
        private static readonly Color RailSteel=new Color32(147,161,164,255);
        private static readonly Color RailBed=new Color32(117,111,105,255);
        private readonly List<RailSpan> railSpans=new();
        private readonly List<RailService> railServices=new();
        private readonly List<RailCrossing> railCrossings=new();
        private readonly HashSet<Vector2Int> overheadSupports=new();

        private sealed class RailJunction
        {
            public Vector2 Position;
            public float Height, HeightSum;
            public readonly List<RailSpan> Spans=new();
            public Vector3 Top=>XYZ(Position,Height);
        }
        private sealed class RailSpan
        {
            public RailJunction A,B;
            public RealCity.Track Track;
            public float Length;
            public bool StreetRunning;
            public RailJunction Other(RailJunction node)=>node==A?B:A;
        }
        private sealed class RailService
        {
            public Vector3[] Path;
            public float[] Distances, Stops;
            public Transform[] Cars;
            public float Distance, Speed, Cruise, Dwell, Spacing, Margin;
            public int Direction=1;
            public float LastStop=-100;
            public float Length=>Distances[^1];

            public Vector3 At(float distance)
            {
                distance=Mathf.Clamp(distance,0,Length);
                int index=Array.BinarySearch(Distances,distance);
                if(index>=0)return Path[index];
                int upper=~index;
                return Vector3.Lerp(Path[upper-1],Path[upper],
                    Mathf.InverseLerp(Distances[upper-1],Distances[upper],distance));
            }
        }
        private sealed class RailCrossing
        {
            public Vector2 Position;
            public Vector2 RoadAxis;
            public GameObject LeftLamp,RightLamp;
            public bool On;
        }

        private void BuildRealRail(Vector2 spawn)
        {
            if(RealMap.Tracks.Count==0)return;
            var junctions=new Dictionary<(long,RailMode),RailJunction>();
            var drawn=new HashSet<(RailJunction,RailJunction)>();
            foreach(var track in RealMap.Tracks)
            {
                for(int i=1;i<track.Points.Length;i++)
                {
                    Vector2 first=track.Points[i-1],second=track.Points[i];
                    if(!ClipTrack(first,second,out Vector2 a,out Vector2 b))continue;
                    Vector2 diff=b-a;
                    float length=diff.magnitude;
                    if(length<.28f)continue;
                    RailJunction start=GetJunction(a,a==first?track.Nodes[i-1]:0,track.Mode);
                    RailJunction end=GetJunction(b,b==second?track.Nodes[i]:0,track.Mode);
                    if(drawn.Contains((end,start))||!drawn.Add((start,end)))continue;
                    var road=ClosestStreet((a+b)*.5f);
                    bool shared=(track.Mode==RailMode.Tram||track.Viaduct)&&road!=null&&
                        Mathf.Abs(Vector2.Dot(road.Axis,diff/length))>.78f&&
                        RoadDistance(road,(a+b)*.5f)<road.Width*.5f+.4f;
                    bool street=track.Mode==RailMode.Tram&&shared;
                    float height=track.Viaduct&&(!street||!road.Road.Bridge)?
                        4.8f+Mathf.Max(0,track.Layer-1)*2.5f:0;
                    if(street&&!track.Viaduct)height=0;
                    var span=new RailSpan{Track=track,A=start,B=end,Length=length,StreetRunning=street&&height==0};
                    start.Spans.Add(span);end.Spans.Add(span);
                    start.HeightSum+=height;end.HeightSum+=height;
                    railSpans.Add(span);
                }
            }
            if(railSpans.Count==0)return;
            // Shared nodes smooth the height change where map ways change bridge or layer tags.
            foreach(var span in railSpans)
            {
                span.A.Height=span.A.HeightSum/span.A.Spans.Count;
                span.B.Height=span.B.HeightSum/span.B.Spans.Count;
            }
            var rails=new Forms();var structures=new Forms();
            foreach(var span in railSpans)PaintRail(span,rails,structures);
            Attach("Mapped railway tracks",rails,Root.transform);
            CastStreetShadow(Attach("Railway bridges and supports",structures,Root.transform));
            BuildRailCrossings();
            BuildRailServices(spawn);

            RailJunction GetJunction(Vector2 point,long id,RailMode mode)
            {
                if(id==0)return new RailJunction{Position=point};
                var key=(id,mode);
                if(!junctions.TryGetValue(key,out var junction))junctions[key]=junction=new RailJunction{Position=point};
                return junction;
            }
        }

        private static bool ClipTrack(Vector2 a,Vector2 b,out Vector2 first,out Vector2 last)
        {
            float enter=0,exit=1;
            Vector2 d=b-a;
            bool inside=Axis(a.x,d.x)&&Axis(a.y,d.y);
            first=enter<=0?a:a+d*enter;
            last=exit>=1?b:a+d*exit;
            return inside;

            bool Axis(float start,float delta)
            {
                if(Mathf.Abs(delta)<.0001f)return Mathf.Abs(start)<=RailBounds;
                float low=(-RailBounds-start)/delta,high=(RailBounds-start)/delta;
                if(low>high)(low,high)=(high,low);
                enter=Mathf.Max(enter,low);exit=Mathf.Min(exit,high);
                return enter<exit;
            }
        }

        private static float RoadDistance(CitySegment road,Vector2 p)=>
            (p-road.A-road.Axis*Mathf.Clamp(Vector2.Dot(p-road.A,road.Axis),0,road.Length)).magnitude;

        private bool IsOnGroundTrack(Vector2 p)
        {
            foreach(var span in railSpans)
            {
                if(span.A.Height>1&&span.B.Height>1)continue;
                Vector2 a=span.A.Position,b=span.B.Position,d=b-a;
                float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/(span.Length*span.Length));
                if(Mathf.Lerp(span.A.Height,span.B.Height,t)<1&&(p-a-d*t).sqrMagnitude<2.55f)return true;
            }
            return false;
        }

        private void PaintRail(RailSpan span,Forms rails,Forms structures)
        {
            Vector3 a=span.A.Top,b=span.B.Top;
            Vector2 axis=(span.B.Position-span.A.Position)/span.Length;
            Vector3 side=XYZ(new Vector2(axis.y,-axis.x));
            Vector3 up=Vector3.up;
            bool mono=span.Track.Mode==RailMode.Monorail;
            bool lifted=Mathf.Max(a.y,b.y)>.8f;
            float half=span.Track.Gauge*.5f;
            if(lifted)
            {
                float width=mono?1.01f:span.Track.Mode==RailMode.Tram?2.12f:2.91f;
                Band(structures,a-up*.06f,b-up*.06f,width,new Color32(160,154,146,255),CityFinish.Concrete);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 p=a+side*(s*width*.5f),q=b+side*(s*width*.5f);
                    structures.Quad(q-up*.51f,q-up*.06f,p-up*.06f,p-up*.51f,RailBed*.89f,CityFinish.Concrete);
                    structures.Wire(p+up*.12f,q+up*.12f,.15f,RealMetal);
                }
                for(float distance=span.Length<20?span.Length*.56f:7.5f;
                    distance<span.Length-1.7f;distance+=18)
                {
                    Vector3 at=Vector3.Lerp(a,b,distance/span.Length);
                    Vector2 foot=XZ(at);
                    var road=ClosestStreet(foot);
                    if(at.y<2.6f||!IsRealRoadPassable(foot)||
                       road!=null&&RoadDistance(road,foot)<road.Width*.5f+1.08f)continue;
                    structures.Box(at.x,at.y*.50f-.19f,at.z,.84f,at.y-.38f,.84f,RealPaving*.76f,CityFinish.Concrete);
                    structures.Box(at.x,at.y-.49f,at.z,1.38f,.30f,1.37f,RealPaving*.91f);
                    structures.Box(at.x,.18f,at.z,1.28f,.36f,1.27f,RealPaving*.83f);
                }
            }
            if(mono)
            {
                Band(rails,a+up*.14f,b+up*.14f,.64f,RealPaving,CityFinish.Concrete);
                return;
            }
            if(span.Track.Overhead)PaintOverhead(span,rails,structures,a,b,side);
            if(!span.StreetRunning)
            {
                Band(rails,a+up*.074f,b+up*.074f,half*2+1.08f,RailBed,CityFinish.Gravel);
                int sleepers=Mathf.Max(1,Mathf.CeilToInt(span.Length/.74f));
                for(int i=0;i<sleepers;i++)
                {
                    Vector3 p=Vector3.Lerp(a,b,(i+.5f)/sleepers)+up*.100f;
                    Vector3 along=XYZ(axis*.093f),across=side*(half+.26f);
                    rails.Quad(p-across-along,p-across+along,p+across+along,p+across-along,
                        i%3==0?new Color32(135,119,102,255):new Color32(105,94,84,255));
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 begin=a+RailJointSide(span.A,axis)*(s*half),end=b+RailJointSide(span.B,axis)*(s*half);
                Band(rails,begin+up*.105f,end+up*.105f,span.StreetRunning?.185f:.147f,RealMetal*.81f,CityFinish.Plain);
                Band(rails,begin+up*.134f,end+up*.134f,span.StreetRunning?.082f:.104f,RailSteel,CityFinish.Plain);
            }
            void Band(Forms mesh,Vector3 start,Vector3 end,float width,Color color,CityFinish finish)
            {
                Vector3 offset=side*width*.5f;
                mesh.Quad(start-offset,end-offset,end+offset,start+offset,color,finish,XYZ(axis));
            }
        }

        private void PaintOverhead(RailSpan span,Forms rails,Forms structures,Vector3 a,Vector3 b,Vector3 side)
        {
            float height=span.Track.Mode==RailMode.Tram?3.92f:4.37f;
            Vector3 rise=Vector3.up*height;
            Color steel=RailSteel*.61f;
            rails.Wire(a+rise,b+rise,.046f,steel);
            for(float distance=span.Length<26?span.Length*.5f:8;distance<span.Length-3;distance+=26)
            {
                Vector3 basePoint=Vector3.Lerp(a,b,distance/span.Length);
                var nearest=ClosestStreet(XZ(basePoint));
                Vector3 mount=basePoint+side*1.7f;
                if(span.StreetRunning&&nearest!=null)
                {
                    Vector2 center=XZ(basePoint);
                    float offset=Vector2.Dot(center-nearest.A,nearest.Side);
                    mount=basePoint+XYZ(nearest.Side)*(nearest.Width*.50f+.69f-Mathf.Abs(offset))*
                        (offset<0?-1:1);
                }
                var cell=new Vector2Int(Mathf.RoundToInt(mount.x/4),Mathf.RoundToInt(mount.z/4));
                if(!overheadSupports.Add(cell))continue;
                structures.Drum(mount.x,mount.z,mount.y+.06f,height+.39f,.084f,.057f,steel,7);
                structures.Wire(mount+rise+Vector3.up*.29f,basePoint+rise+Vector3.up*.13f,.084f,steel);
                structures.Box(basePoint.x,basePoint.y+height+.076f,basePoint.z,.072f,.20f,.075f,RealMetal*.80f);
            }
        }

        private static Vector3 RailJointSide(RailJunction joint,Vector2 axis)
        {
            if(joint.Spans.Count!=2)return XYZ(new Vector2(axis.y,-axis.x));
            Vector2 next=(joint.Spans[0].Other(joint).Position-joint.Position).normalized;
            Vector2 prior=(joint.Spans[1].Other(joint).Position-joint.Position).normalized;
            Vector2 tangent=(next-prior).normalized;
            if(Vector2.Dot(tangent,axis)<0)tangent=-tangent;
            float alignment=Vector2.Dot(tangent,axis);
            return alignment>.44f?XYZ(new Vector2(tangent.y,-tangent.x))/Mathf.Max(.64f,alignment):
                XYZ(new Vector2(axis.y,-axis.x));
        }

        private void BuildRailServices(Vector2 spawn)
        {
            var occupied=new HashSet<RailSpan>();
            foreach(var candidate in railSpans.Where(span=>!span.Track.Service)
                .OrderBy(span=>((span.A.Position+span.B.Position)*.5f-spawn).sqrMagnitude-18*span.Length))
            {
                if(railServices.Count>=6)break;
                if(occupied.Contains(candidate))continue;
                var chosen=new HashSet<RailSpan>{candidate};
                var left=Follow(candidate.A,candidate.B,candidate.Track.Mode,chosen);
                var right=Follow(candidate.B,candidate.A,candidate.Track.Mode,chosen);
                left.Reverse();left.Add(candidate.A);left.Add(candidate.B);left.AddRange(right);
                foreach(var span in chosen)occupied.Add(span);
                bool tram=candidate.Track.Mode==RailMode.Tram;
                var path=left.Select(node=>node.Top).ToArray();
                var distances=new float[path.Length];
                for(int i=1;i<path.Length;i++)distances[i]=distances[i-1]+Vector3.Distance(path[i-1],path[i]);
                if(distances[^1]<(tram?32:59))continue;
                float spacing=tram?8.65f:13.6f;
                int count=distances[^1]>(tram?47:90)?2:1;
                if(!tram&&distances[^1]>116)count=3;
                float margin=spacing*count*.5f+1.35f;
                if(distances[^1]-2*margin<12)continue;
                var group=new GameObject(tram?"Moving tram":"Moving train").transform;
                group.SetParent(Root.transform,false);
                var service=new RailService{Path=path,Distances=distances,Cars=new Transform[count],Spacing=spacing,
                    Margin=margin,Cruise=tram?8.9f:14.6f,Direction=railServices.Count%2==0?1:-1};
                service.Stops=RailStopsOn(path,distances,margin);
                service.Distance=StartAlong(path,distances,spawn,margin,service.Direction);
                service.Speed=service.Cruise*.66f;
                for(int car=0;car<count;car++)
                    service.Cars[car]=CreateTrainCar(group,candidate.Track.Mode,spacing,candidate.Track.Gauge,
                        car==0,car==count-1,candidate.Track.Overhead,railServices.Count);
                railServices.Add(service);
                PositionTrain(service);
            }

            static List<RailJunction> Follow(RailJunction here,RailJunction last,RailMode mode,HashSet<RailSpan> chosen)
            {
                var path=new List<RailJunction>();
                while(path.Count<1000)
                {
                    Vector2 heading=(here.Position-last.Position).normalized;
                    RailSpan best=null;float rating=-.45f;
                    foreach(var span in here.Spans)
                    {
                        if(span.Track.Mode!=mode||chosen.Contains(span)||span.Track.Service)continue;
                        float score=Vector2.Dot(heading,(span.Other(here).Position-here.Position).normalized);
                        if(score<=rating)continue;
                        best=span;rating=score;
                    }
                    if(best==null)break;
                    chosen.Add(best);
                    last=here;here=best.Other(here);
                    path.Add(here);
                }
                return path;
            }
        }

        private float[] RailStopsOn(Vector3[] path,float[] distances,float margin)
        {
            var stops=new List<float>();
            foreach(var pin in RealMap.RailStops)
            {
                float closest=8*8,stop=-1;
                for(int i=1;i<path.Length;i++)
                {
                    Vector2 a=XZ(path[i-1]),v=XZ(path[i])-a;
                    float t=Mathf.Clamp01(Vector2.Dot(pin.At-a,v)/Mathf.Max(.001f,v.sqrMagnitude));
                    float d=(pin.At-a-v*t).sqrMagnitude;
                    if(d>=closest)continue;
                    closest=d;stop=Mathf.Lerp(distances[i-1],distances[i],t);
                }
                if(stop>margin+1&&stop<distances[^1]-margin-1&&!stops.Any(at=>Mathf.Abs(at-stop)<20))stops.Add(stop);
            }
            return stops.ToArray();
        }

        private static float StartAlong(Vector3[] path,float[] distance,Vector2 spawn,float margin,int direction)
        {
            float closest=float.PositiveInfinity,at=0;
            for(int i=1;i<path.Length;i++)
            {
                Vector2 a=XZ(path[i-1]),v=XZ(path[i])-a;
                float t=Mathf.Clamp01(Vector2.Dot(spawn-a,v)/Mathf.Max(.001f,v.sqrMagnitude));
                float d=(spawn-a-v*t).sqrMagnitude;
                if(d>=closest)continue;
                at=Mathf.Lerp(distance[i-1],distance[i],t);closest=d;
            }
            return Mathf.Clamp(at-direction*12,margin+1,distance[^1]-margin-1);
        }

        private void AdvanceRailLife(float dt)
        {
            foreach(var service in railServices)
            {
                if(service.Dwell>0){service.Dwell-=dt;continue;}
                float target=service.Direction>0?service.Length-service.Margin:service.Margin;
                foreach(float stop in service.Stops)
                {
                    float advance=(stop-service.Distance)*service.Direction;
                    if(advance>.03f&&advance<(target-service.Distance)*service.Direction&&Mathf.Abs(stop-service.LastStop)>.09f)
                        target=stop;
                }
                float gap=Mathf.Abs(target-service.Distance);
                service.Speed=Mathf.MoveTowards(service.Speed,Mathf.Min(service.Cruise,Mathf.Sqrt(gap*5.4f)+.27f),dt*4.4f);
                service.Distance=Mathf.MoveTowards(service.Distance,target,dt*service.Speed);
                if(Mathf.Abs(service.Distance-service.LastStop)>14)service.LastStop=-100;
                if(Mathf.Abs(service.Distance-target)<.037f)
                {
                    service.Speed=0;service.Dwell=2.2f;service.LastStop=target;
                    if(target<=service.Margin+.05f||target>=service.Length-service.Margin-.05f)service.Direction*=-1;
                }
                PositionTrain(service);
            }
            foreach(var crossing in railCrossings)
            {
                crossing.On=railServices.Any(service=>service.Cars.Any(car=>car.position.y<.9f&&
                    (XZ(car.position)-crossing.Position).sqrMagnitude<26*26));
                bool flash=Mathf.Repeat(realTime*1.6f,1)<.5f;
                crossing.LeftLamp.SetActive(crossing.On&&flash);
                crossing.RightLamp.SetActive(crossing.On&&!flash);
            }
        }

        private static void PositionTrain(RailService service)
        {
            for(int i=0;i<service.Cars.Length;i++)
            {
                float distance=service.Distance+(i-(service.Cars.Length-1)*.5f)*service.Spacing;
                Vector3 at=service.At(distance);
                Vector3 along=service.At(distance+service.Spacing*.35f)-service.At(distance-service.Spacing*.35f);
                service.Cars[i].SetPositionAndRotation(at+Vector3.up*.15f,
                    along.sqrMagnitude>.001f?Quaternion.LookRotation(along,Vector3.up):Quaternion.identity);
            }
        }

        private void BuildRailCrossings()
        {
            foreach(var pin in RealMap.RailCrossings)
            {
                if(RealCity.Get(pin.Tags,"railway")=="crossing")continue;
                var road=ClosestStreet(pin.At);
                if(road==null||road.Road.IsWalkway||RoadDistance(road,pin.At)>2.9f)continue;
                bool atGrade=railSpans.Any(span=>Mathf.Max(span.A.Height,span.B.Height)<.6f&&
                    ((span.A.Position+span.B.Position)*.5f-pin.At).sqrMagnitude<Mathf.Pow(span.Length*.52f+2,2));
                if(!atGrade)continue;
                Vector2 at=pin.At+road.Side*(road.Width*.5f+.62f)+road.Axis*1.2f;
                var marker=new Forms();
                Color yellow=new Color32(232,176,73,255);
                for(int stripe=0;stripe<6;stripe++)
                    marker.Box(0,.22f+stripe*.42f,0,.13f,.42f,.14f,stripe%2==0?yellow:StreetIron);
                marker.Box(0,2.69f,0,.94f,.19f,.21f,StreetIron);
                marker.Box(0,3.11f,0,.82f,.10f,.21f,yellow);
                var post=Attach("Rail crossing signal",marker,Root.transform).transform;
                post.SetPositionAndRotation(XYZ(at),Quaternion.LookRotation(XYZ(road.Axis)));
                railCrossings.Add(new RailCrossing{Position=pin.At,RoadAxis=road.Axis,LeftLamp=Lens(-.27f),RightLamp=Lens(.27f)});
                GameObject Lens(float x)
                {
                    var lens=new Forms();
                    lens.Box(x,2.69f,.10f,.174f,.143f,.05f,new Color(1.56f,.20f,.12f));
                    lens.Box(x,2.69f,-.10f,.174f,.143f,.05f,new Color(1.56f,.20f,.12f));
                    var signal=Attach("Rail warning lamp",lens,post);
                    signal.SetActive(false);
                    return signal;
                }
            }
        }

        private float RailStopDistance(Vector2 position,Vector2 heading)
        {
            float room=float.PositiveInfinity;
            foreach(var crossing in railCrossings)
            {
                if(!crossing.On||Mathf.Abs(Vector2.Dot(crossing.RoadAxis,heading))<.68f)continue;
                Vector2 d=crossing.Position-position;
                float along=Vector2.Dot(d,heading);
                if(along>2.15f&&along<16f&&(d-heading*along).sqrMagnitude<8)
                    room=Mathf.Min(room,Mathf.Max(0,along-4.05f));
            }
            return room;
        }

        private Transform CreateTrainCar(Transform parent,RailMode mode,float spacing,float gauge,bool endA,bool endB,
            bool overhead,int variant)
        {
            bool tram=mode==RailMode.Tram;
            float width=tram?2.29f:2.78f;
            float h=tram?3.14f:3.59f;
            float half=spacing*.48f;
            Color paint=RealMap.Japanese?new Color32(137,57,61,255):
                variant%3==1?new Color32(80,129,110,255):new Color32(72,121,168,255);
            Color cream=new Color32(230,220,190,255);
            Color glass=new Color32(65,90,107,255);
            var f=new Forms();
            f.Box(0,.57f,0,width*.87f,.54f,spacing*.91f,Rubber);
            for(int bogie=-1;bogie<=1;bogie+=2)
            {
                float z=half*.56f*bogie;
                f.Box(0,.41f,z,width*.72f,.25f,1.48f,RealMetal*.72f);
                if(mode!=RailMode.Monorail)
                    for(int wheel=-1;wheel<=1;wheel+=2)
                        for(int axle=-1;axle<=1;axle+=2)
                            f.Wheel(wheel*gauge*.51f,.265f,z+axle*.48f,.285f,.185f,Rubber,RealMetal*1.01f);
            }
            f.Box(0,.48f,0,.23f,.16f,spacing*.98f,Rubber);
            f.MoldedBox(0,1.85f,0,width,h-1.00f,half*1.91f,.19f,cream);
            f.MoldedBox(0,1.26f,0,width*1.017f,.50f,half*1.94f,.11f,paint);
            f.MoldedBox(0,h-.21f,0,width*1.011f,.29f,half*1.93f,.10f,RealMetal*1.40f);
            f.MoldedBox(0,h+.017f,0,width*.87f,.18f,half*1.83f,.057f,RealMetal*1.29f);
            for(int socket=-1;socket<=1;socket++)
                f.Peg(width*.21f,half*(.45f+.20f*socket),h+.109f,.155f,RealMetal*1.28f);
            for(int side=-1;side<=1;side+=2)
            {
                float x=width*.512f*side;
                int windows=tram?6:8;
                for(int i=0;i<windows;i++)
                {
                    float z=Mathf.Lerp(-half+.70f,half-.70f,(i+.5f)/windows);
                    float w=(half*2-1.40f)/windows*.78f;
                    bool door=i==1||i==windows-2;
                    if(door)f.Box(x,1.58f,z,.059f,1.72f,w*.94f,paint*.84f);
                    f.Box(x*1.024f,2.02f,z,.047f,door?.78f:.91f,w,glass,CityFinish.Glass);
                    f.Box(x*1.046f,2.02f,z,.026f,.88f,.069f,cream*.90f);
                    if(!door&&i%4==1)f.Box(x*1.047f,1.91f,z,.016f,.14f,w*.8f,RealLight*.79f);
                }
            }
            for(int end=-1;end<=1;end+=2)
            {
                float z=half*.967f*end;
                bool cab=end<0?endA:endB;
                f.Box(0,1.67f,z,width*.87f,cab?2.24f:1.96f,.14f,cab?paint:Rubber);
                if(!cab)continue;
                f.Box(0,2.33f,z+end*.086f,width*.72f,.74f,.05f,glass*1.17f,CityFinish.Glass);
                f.Box(0,2.33f,z+end*.113f,.074f,.76f,.018f,cream);
                f.Box(0,2.82f,z+end*.097f,width*.45f,.16f,.038f,StreetIron);
                f.Box(0,2.82f,z+end*.124f,width*.30f,.049f,.023f,RealLight);
                for(int side=-1;side<=1;side+=2)
                {
                    f.Box(side*width*.33f,1.24f,z+end*.104f,.28f,.16f,.058f,RealLight*1.21f);
                    f.Box(side*width*.26f,1.02f,z+end*.103f,.16f,.065f,.040f,new Color(1.30f,.24f,.18f));
                }
            }
            f.Box(0,h+.17f,-half*.27f,width*.62f,.21f,half*.56f,RealMetal*1.20f,CityFinish.Metal);
            if(overhead&&endA)
            {
                float peak=h+.62f;
                f.Wire(new Vector3(-.18f,h+.17f,.72f),new Vector3(-.18f,peak,.15f),.096f,StreetIron);
                f.Wire(new Vector3(.18f,peak,.15f),new Vector3(.18f,h+.17f,-.46f),.096f,StreetIron);
                f.Box(0,peak,.15f,.91f,.052f,.10f,StreetIron);
            }
            var vehicle=Attach(tram?"Tram car":"Train carriage",f,parent);
            CastStreetShadow(vehicle);
            return vehicle.transform;
        }
    }
}
