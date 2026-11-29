using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private sealed class Signal
        {
            public const float Period=26f;
            public readonly List<SignalHead> Heads=new(4);
            public Vector2 Axis;
            public float Offset,WalkSeconds;
            public float Cycle(float time)=>Mathf.Repeat(time+Offset,Period);
            public int Aspect(Vector2 heading,float time)
            {
                float cycle=Cycle(time);
                bool main=Mathf.Abs(Vector2.Dot(heading,Axis))>.70f;
                return main?(cycle<7.8f?2:cycle<9f?1:0):
                    cycle>=10f&&cycle<16.7f?2:cycle>=16.7f&&cycle<18f?1:0;
            }
            public bool WalkAllowed(float time)=>Cycle(time)>=19f&&Cycle(time)<19f+WalkSeconds;
        }
        private sealed class SignalHead
        {
            public GameObject Green,Amber,Red,Walk,Wait;
            public Vector2 Heading;
            public int DriverAspect=-1,FootAspect=-1;
        }
        private sealed class StreetActor
        {
            public Transform Root,Leg0,Leg1,Arm0,Arm1;
            public GameObject BrakeLights,LeftSignal,RightSignal;
            public CitySegment Segment,Next;
            public Target Traffic;
            public float Distance,Speed,Phase,ReturnAt,CurrentSpeed,WaitSince,Extra,Gait,FollowAfter;
            public float KnockedAt=-1;
            public Vector2 KnockStart,KnockVelocity;
            public Quaternion KnockFacing;
            public StreetTurn Turn;
            public float TurnTravel;
            public bool Turning,Planned;
            public int Direction,NextDirection,WalkSide,NextWalkSide;
            public bool Walker=>Leg0!=null;
        }
        private sealed class Billboard
        {
            public TextMesh Text;
            public GameObject[] Slides;
            public int Phase,Index=-1;
        }
        private readonly List<StreetActor> realActors=new();
        private readonly List<Billboard> realBillboards=new();
        private readonly List<CitySegment> trafficLanes=new(),walkLanes=new();
        private readonly List<CitySegment> trafficSpawn=new(),walkSpawn=new();
        private readonly HashSet<long> markedCrossings=new();
        private readonly Dictionary<long,Signal> realSignals=new();
        private readonly List<Signal> realSignalViews=new();
        private float realTime,relocation;
        private System.Random streetRandom=new(7849);
        private bool LeftTraffic=>RealMap?.Japanese??true;
        private static readonly string[] JapaneseSlides={"夜の街へ","珈琲 24H","街路案内"};
        private static readonly string[] LatinSlides={"NIGHT LINE","CAFÉ 24H","CITY GUIDE"};

        private void BuildShiomiLife()
        {
            // The grid uses the same lane and traffic controller as imported roads.
            for(int x=0;x<TownStreetsX.Length;x++)
                for(int z=0;z<TownStreetsZ.Length;z++)
                {
                    if(x+1<TownStreetsX.Length)AddLane(x,z,x+1,z,TownStreetsZ[z] is -302 or 42?12:8);
                    if(z+1<TownStreetsZ.Length)AddLane(x,z,x,z+1,TownRoadWidth(TownStreetsX[x]));
                }
            foreach(var pair in realJunctions.Where(pair=>pair.Value.Count>=3)
                .OrderBy(pair=>(JunctionPoint(pair.Key,pair.Value[0])-Start).sqrMagnitude).Take(19))
            {
                var road=pair.Value.OrderByDescending(segment=>segment.Width).First();
                CreateSignal(pair.Key,JunctionPoint(pair.Key,road),road);
            }
            for(int i=0;i<45;i++)MakeTraffic(i);
            for(int i=0;i<56;i++)MakePedestrian(i);

            void AddLane(int x,int z,int nextX,int nextZ,float width)
            {
                // The two authored demolition avenues are filled with props and buildings.
                if(x==nextX&&TownStreetsX[x]==0&&TownStreetsZ[z]<184)return;
                if(z==nextZ&&TownStreetsZ[z]==42&&TownStreetsX[x] is >=0 and <190)return;
                Vector2 a=new(TownStreetsX[x],TownStreetsZ[z]),b=new(TownStreetsX[nextX],TownStreetsZ[nextZ]);
                Vector2 axis=(b-a).normalized;
                var road=new RealCity.Road{Width=width,Type="residential",
                    Nodes=new[]{1L+x+z*TownStreetsX.Length,1L+nextX+nextZ*TownStreetsX.Length}};
                var segment=new CitySegment{Road=road,A=a,B=b,Axis=axis,Side=new Vector2(axis.y,-axis.x),Length=(b-a).magnitude};
                trafficLanes.Add(segment);
                walkLanes.Add(segment);
                Register(segment.Start,segment);
                Register(segment.End,segment);
            }
        }

        private void BuildRealLife()
        {
            foreach(var segment in realSegments)
            {
                if(segment.Length>=3&&RealCity.Near((segment.A+segment.B)*.5f,-8))
                {
                    if(IsDriveLane(segment))trafficLanes.Add(segment);
                    if(segment.Road.Type is not ("motorway" or "trunk" or "motorway_link"))walkLanes.Add(segment);
                }
            }
            var used=new HashSet<Vector2Int>();
            foreach(var pin in RealMap.Signals)
            {
                if(!realJunctions.TryGetValue(pin.Id,out var attached))continue;
                long node=pin.Id;
                Vector2 at=pin.At;
                if(attached.Count(IsDriveLane)<3)
                {
                    // Many maps tag the signal on the approach just before the shared junction.
                    foreach(var lane in attached.Where(IsDriveLane).OrderBy(lane=>lane.Length))
                    {
                        if(lane.Length>15f)break;
                        long junction=lane.Start==pin.Id?lane.End:lane.Start;
                        if(!realJunctions.TryGetValue(junction,out var connected)||connected.Count(IsDriveLane)<3)continue;
                        node=junction;at=JunctionPoint(junction,lane);attached=connected;
                        break;
                    }
                }
                var best=attached.Where(IsDriveLane).OrderByDescending(s=>s.Width).FirstOrDefault();
                if(best==null)continue;
                var cell=new Vector2Int(Mathf.RoundToInt(at.x/10),Mathf.RoundToInt(at.y/10));
                if(used.Add(cell))CreateSignal(node,at,best);
            }
            if(realSignalViews.Count==0)
            {
                foreach(var pair in realJunctions.Where(pair=>pair.Value.Count>=3&&pair.Value.Count(s=>!s.Road.IsWalkway)>=3)
                    .OrderBy(pair=>pair.Value[0].A.sqrMagnitude).Take(8))
                {
                    var segment=pair.Value.OrderByDescending(s=>s.Width).First();
                    Vector2 at=segment.Start==pair.Key?segment.A:segment.B;
                    CreateSignal(pair.Key,at,segment);
                }
            }
            foreach(var pin in RealMap.Crossings.Take(120))
                if(realJunctions.TryGetValue(pin.Id,out var attached))
                {
                    var best=attached.Where(IsDriveLane).OrderByDescending(s=>s.Width).FirstOrDefault();
                    if(best==null)continue;
                    markedCrossings.Add(pin.Id);
                    if(!realSignals.ContainsKey(pin.Id))PaintCrossing(pin.At,best,.91f);
                }
            for(int i=0;i<Mathf.Clamp(trafficLanes.Count/2,Mathf.Min(8,trafficLanes.Count*3),48);i++)MakeTraffic(i);
            for(int i=0;i<Mathf.Clamp(walkLanes.Count/2,Mathf.Min(12,walkLanes.Count*3),64);i++)MakePedestrian(i);
        }

        private void CreateSignal(long id,Vector2 at,CitySegment segment)
        {
            if(!RealCity.Near(at,3)||!realJunctions.TryGetValue(id,out var attached))return;
            var signal=new Signal{Axis=segment.Axis,Offset=Mathf.Abs(at.x*.93f+at.y*.62f)%Signal.Period,
                WalkSeconds=6f};
            realSignals[id]=signal;
            realSignalViews.Add(signal);
            markedCrossings.Add(id);
            foreach(var approach in attached.Where(IsDriveLane).OrderByDescending(lane=>lane.Width))
            {
                Vector2 incoming=approach.Axis*(approach.End==id?1:-1);
                if(signal.Heads.Any(head=>Vector2.Dot(head.Heading,incoming)>.84f))continue;
                if(signal.Heads.Count==4)break;
                signal.Heads.Add(BuildHead(approach,incoming));
                float setback=CrossingInset(id,approach);
                if(setback<1.4f)continue;
                PaintCrossing(at-incoming*setback,approach,.96f);
                Vector2 bar=at-incoming*(setback+1.38f);
                Vector2 curb=new(incoming.y,-incoming.x);
                Vector2 side=curb*(LeftTraffic?-1f:1f);
                Strip(ground,bar+side*.35f,bar+side*approach.Width*.44f,.16f,.074f,RealWhite*.92f);
            }
            UpdateSignalHeads();

            SignalHead BuildHead(CitySegment approach,Vector2 incoming)
            {
                Vector2 side=new(incoming.y,-incoming.x);
                Vector2 baseAt=at+side*((approach.Width*.5f+1.05f)*(LeftTraffic?-1f:1f))-
                    incoming*Mathf.Max(1.4f,CrossingInset(id,approach)+.87f);
                var housing=new Forms();
                housing.MoldedBox(0,.115f,0,.45f,.23f,.47f,.055f,RealMetal);
                housing.Drum(0,0,0,4.66f,.107f,.071f,RealMetal*1.05f,8);
                bool horizontal=LeftTraffic;
                housing.MoldedBox(0,4.28f,0,horizontal?1.54f:.52f,horizontal?.48f:1.52f,.29f,.062f,ToyPalette.Navy);
                housing.MoldedBox(0,2.08f,0,.37f,.46f,.25f,.045f,ToyPalette.Navy);
                var root=Attach("Road and pedestrian signal",housing,Root.transform).transform;
                root.SetPositionAndRotation(XYZ(baseAt),Quaternion.LookRotation(XYZ(incoming)));
                return new SignalHead{Heading=incoming,
                    Red=Lamp(1,new Color(1.75f,.22f,.16f)),Amber=Lamp(0,new Color(1.70f,.94f,.22f)),
                    Green=Lamp(-1,new Color(.25f,1.44f,.72f)),
                    Walk=WalkLamp(new Color(.42f,1.54f,.78f)),Wait=WalkLamp(new Color(1.59f,.26f,.16f))};

                GameObject Lamp(int order,Color color)
                {
                    var lens=new Forms();
                    float x=horizontal?order*.43f:0;
                    float y=4.28f+(horizontal?0:order*.43f);
                    Vector3 at=new(x,y,-.162f);
                    for(int i=0;i<10;i++)
                    {
                        float a=i*Mathf.PI*.20f,b=(i+1)*Mathf.PI*.20f;
                        lens.Triangle(at,at+new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*.157f,
                            at+new Vector3(Mathf.Sin(b),Mathf.Cos(b),0)*.157f,color);
                    }
                    return Attach("Traffic signal lens",lens,root);
                }
                GameObject WalkLamp(Color color)
                {
                    var lamp=new Forms();
                    lamp.Box(0,2.08f,-.143f,.18f,.22f,.055f,color);
                    return Attach("Pedestrian signal lens",lamp,root);
                }
            }
        }

        private void PaintCrossing(Vector2 at,CitySegment segment,float scale)
        {
            float half=segment.Width*.46f;
            for(float i=-half+.22f;i<half-.22f;i+=.69f)
            {
                Vector2 center=at+segment.Side*i;
                Strip(ground,center-segment.Axis*1.12f,center+segment.Axis*1.12f,.35f,.070f,RealWhite*scale);
            }
        }

        private void MakeTraffic(int style)
        {
            Color[] colors={new Color32(187,69,72,255),new Color32(83,130,142,255),new Color32(219,203,170,255),
                new Color32(207,161,73,255),new Color32(117,99,135,255),new Color32(111,143,106,255)};
            Color color=colors[(style+style/colors.Length)%colors.Length];
            TrafficBody body=(style%12) switch
            {
                0=>TrafficBody.Courier, 1 or 5 or 9=>TrafficBody.Hatchback, 2 or 8=>TrafficBody.Wagon,
                4 or 10=>TrafficBody.Taxi, 6=>TrafficBody.Service, _=>TrafficBody.Saloon
            };
            bool van=body is TrafficBody.Courier or TrafficBody.Service;
            if(body==TrafficBody.Taxi)color=ToyPalette.Orange;
            var f=new Forms();
            ToyTrafficBody(f,Color.Lerp(color,ToyPalette.Cream,.14f),body);
            var model=Attach(body.ToString(),f,Root.transform);
            CastStreetShadow(model);
            model.SetActive(false);
            var target=new Target
            {
                Id=nextId++,Kind=van?Kind.TrafficVan:Kind.TrafficCar,Tier=van?2:1,
                Half=new Vector2(.86f,1.87f),Height=body switch
                {TrafficBody.Service=>2.02f,TrafficBody.Courier or TrafficBody.Taxi=>1.75f,
                    TrafficBody.Wagon or TrafficBody.Hatchback=>1.57f,_=>1.39f},
                Model=model,Tint=color,ScoreValue=van?420:160
            };
            Targets.Add(target);
            var brake=new Forms();
            for(int side=-1;side<=1;side+=2)
                brake.Box(side*.62f,.666f,-1.866f,.254f,.122f,.033f,new Color(1.84f,.29f,.16f));
            var brakes=Attach("Brake lights",brake,model.transform);
            brakes.SetActive(false);
            realActors.Add(new StreetActor{Root=model.transform,Traffic=target,Phase=style*1.61f,Speed=5.8f+style%6*.68f,
                BrakeLights=brakes,LeftSignal=Indicator(-1),RightSignal=Indicator(1)});

            GameObject Indicator(int side)
            {
                var part=new Forms();
                var amber=new Color(1.78f,.92f,.19f);
                part.Box(side*.79f,.705f,-1.86f,.153f,.101f,.051f,amber);
                part.Box(side*.76f,.687f,1.863f,.163f,.104f,.050f,amber);
                var lamp=Attach("Turn indicator",part,model.transform);
                lamp.SetActive(false);
                return lamp;
            }
        }

        private void ResetStreetLife()
        {
            foreach(var actor in realActors)
            {
                if(actor.Traffic!=null)
                {
                    actor.Traffic.TrafficActive=false;
                    actor.Traffic.TrafficVelocity=Vector2.zero;
                }
                actor.Root.gameObject.SetActive(false);
                actor.Segment=null;
                actor.ReturnAt=0f;
                actor.KnockedAt=-1;
                actor.WaitSince=-1;
                actor.FollowAfter=-1;
                actor.Planned=actor.Turning=false;
            }
            streetRandom=new System.Random(7849);
            realTime=relocation=0f;
        }

        private void MakePedestrian(int style)
        {
            Color cloth=Color.Lerp(ShopColors[style%5],style%2==0?ToyPalette.Teal:ToyPalette.Orange,.39f);
            Color pants=new Color32(62,68,88,255),skin=Color.Lerp(new Color32(168,115,89,255),new Color32(239,189,147,255),style%7/6f);
            var body=new Forms();
            body.MoldedBox(0,1.073f,0,.50f,.61f,.33f,.069f,cloth);
            body.Box(0,.89f,.173f,.39f,.063f,.025f,cloth*.63f);
            body.Box(0,1.24f,.17f,.15f,.073f,.023f,RealWhite*.95f);
            body.MoldedBox(0,1.521f,0,.34f,.312f,.31f,.051f,skin);
            body.MoldedBox(0,1.676f,-.014f,.384f,.143f,.347f,.051f,
                style%3==0?ToyPalette.Chassis:pants*.86f);
            if(style%3==0)body.Box(0,1.655f,.16f,.326f,.060f,.174f,ToyPalette.Chassis);
            for(int side=-1;side<=1;side+=2)body.Box(side*.068f,1.542f,.160f,.036f,.041f,.019f,pants*.65f);
            if(style%4==0)body.MoldedBox(0,1.10f,-.21f,.34f,.42f,.18f,.034f,RealWhite*.75f);
            var root=Attach("Pedestrian",body,Root.transform).transform;
            root.gameObject.SetActive(false);
            root.localScale=Vector3.one*(.92f+style%7*.028f);
            realActors.Add(new StreetActor{Root=root,Phase=style*1.83f,Speed=1.12f+style%5*.10f,
                Leg0=Limb(-.13f,.83f,.64f,.087f,pants),Leg1=Limb(.13f,.83f,.64f,.087f,pants),
                Arm0=Limb(-.27f,1.26f,.44f,.072f,cloth),Arm1=Limb(.27f,1.26f,.44f,.072f,cloth)});

            Transform Limb(float x,float y,float length,float radius,Color color)
            {
                var f=new Forms();
                f.MoldedBox(0,-length*.46f,0,radius*1.58f,length*.92f,radius*1.60f,.025f,color);
                f.MoldedBox(0,-length,kneeForward(length),radius*1.85f,.115f,length>.5f?.25f:.17f,.024f,
                    length>.5f?ToyPalette.Rubber:skin);
                var limb=Attach("Walking joint",f,root).transform;
                limb.localPosition=new Vector3(x,y,0);
                return limb;
            }
            static float kneeForward(float length)=>length>.5f?.057f:0;
        }

        private void AddBillboard(Transform parent,float width,float y,int style)
        {
            Color[] colors={new Color32(64,153,167,255),new Color32(179,89,109,255),new Color32(158,116,58,255)};
            var support=new Forms();
            support.Box(0,0,0,width*.87f,1.42f,.23f,RealMetal*.66f);
            var board=Attach("Digital street display",support,parent).transform;
            board.localPosition=new Vector3(0,Mathf.Min(2.7f,6.7f-y),-.22f);
            var slides=new GameObject[3];
            for(int i=0;i<slides.Length;i++)
            {
                var image=new Forms();
                Color color=colors[i];
                image.Box(0,0,-.14f,width*.82f,1.23f,.08f,color*1.14f);
                image.Box(-width*.326f,0,-.197f,width*.137f,1.13f,.024f,color*.70f);
                for(int row=0;row<7;row++)
                    image.Box(0,-.50f+.169f*row,-.185f,width*.813f,.014f,.013f,color*1.40f);
                slides[i]=Attach("Sign slide",image,board);
                slides[i].SetActive(false);
            }
            Letter(board,"",new Vector3(width*.045f,0,-.213f),Quaternion.identity,.117f,RealWhite);
            realBillboards.Add(new Billboard{Text=board.GetComponentInChildren<TextMesh>(),Slides=slides,Phase=style});
        }

        internal void AdvanceRealLife(Vector2 player,float dt,Vector2 playerVelocity=default)
        {
            if(RealMap==null&&realActors.Count==0)return;
            realTime+=dt;
            if(RealMap!=null)AdvanceRailLife(dt);
            relocation-=dt;
            bool reseed=relocation<=0;
            if(reseed){relocation=.64f;RefreshStreetSpawn(player);}
            UpdateSignalHeads();
            foreach(var actor in realActors)
                if(PrepareStreetActor(actor,player,reseed))
                    PlanStreetTurn(actor);
            foreach(var actor in realActors)
                if(actor.Segment!=null)
                {
                    if(actor.Walker)AdvanceWalker(actor,player,playerVelocity,dt);
                    else AdvanceTraffic(actor,player,playerVelocity,dt);
                }
            foreach(var board in realBillboards)
            {
                if(!board.Text.gameObject.activeInHierarchy)continue;
                int i=(Mathf.FloorToInt(realTime/3.6f)+board.Phase)%board.Slides.Length;
                if(i==board.Index)continue;
                if(board.Index>=0)board.Slides[board.Index].SetActive(false);
                board.Index=i;
                board.Slides[i].SetActive(true);
                board.Text.text=(RealMap.Japanese?JapaneseSlides:LatinSlides)[i];
            }
        }

        internal bool BumpWalkers(Driving run,Vector2 before,out Vector2 contact)
        {
            contact=default;
            if(run.Speed<5f||before==run.Position)return false;
            bool hit=false;
            Vector2 offset=run.Direction*1.30f;
            foreach(var actor in realActors)
            {
                if(!actor.Walker||actor.KnockedAt>=0||actor.Segment==null)continue;
                Vector2 at=XZ(actor.Root.position);
                if(Driving.SegmentDistanceSquared(at,before+offset,run.Position+offset)>1.26f*1.26f)continue;
                actor.KnockStart=at;
                actor.KnockFacing=actor.Root.rotation;
                actor.KnockedAt=realTime;
                actor.ReturnAt=realTime+21f;
                actor.Segment=null;
                Vector2 side=Driving.Rotate(run.Direction,90f);
                float sign=Vector2.Dot(at-run.Position,side)>=0?1:-1;
                actor.KnockVelocity=(run.Direction+side*sign*.70f).normalized*(run.Power?10f:6f);
                contact=at;
                hit=true;
            }
            return hit;
        }

        private static Vector2 XZ(Vector3 v)=>new(v.x,v.z);
    }
}
