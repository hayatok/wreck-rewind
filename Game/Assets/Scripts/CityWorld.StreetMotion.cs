using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private readonly struct StreetTurn
        {
            public readonly long Node;
            public readonly Vector2 Start,ControlA,ControlB,End;
            public readonly float Entry,Exit,Length;
            public readonly bool Junction,Crossing;

            public StreetTurn(long node,Vector2 start,Vector2 end,Vector2 enterHeading,Vector2 exitHeading,
                float entry,float exit,bool junction,bool crossing)
            {
                Node=node;Start=start;End=end;Entry=entry;Exit=exit;Junction=junction;Crossing=crossing;
                float tangent=Mathf.Clamp(Vector2.Distance(start,end)*.49f,.30f,5.3f);
                ControlA=start+enterHeading*tangent;
                ControlB=end-exitHeading*tangent;
                float length=0;
                Vector2 last=start;
                for(int i=1;i<=8;i++)
                {
                    Vector2 to=Cubic(start,ControlA,ControlB,end,i*.125f);
                    length+=Vector2.Distance(last,to);last=to;
                }
                Length=Mathf.Max(.12f,length);
            }

            private static Vector2 Cubic(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float t)
            {
                float s=1-t;
                return a*(s*s*s)+b*(3*s*s*t)+c*(3*s*t*t)+d*(t*t*t);
            }
            public Vector2 Point(float travel)=>Cubic(Start,ControlA,ControlB,End,Mathf.Clamp01(travel/Length));
            public Vector2 Heading(float travel)
            {
                float t=Mathf.Clamp01(travel/Length),s=1-t;
                var derivative=(ControlA-Start)*(s*s)+(ControlB-ControlA)*(2*s*t)+(End-ControlB)*(t*t);
                return derivative.sqrMagnitude>.0001f?derivative.normalized:(ControlA-Start).normalized;
            }
        }

        private static bool IsDriveLane(CitySegment road)=>!road.Road.IsWalkway&&road.Width>3.4f&&road.Length>=1.1f;
        private static Vector2 JunctionPoint(long id,CitySegment road)=>road.Start==id?road.A:road.B;
        private static float TurnInset(CitySegment road)=>Mathf.Min(road.Length*.39f,Mathf.Clamp(road.Width*.53f,1.8f,7.1f));
        private float StreetRoll(float lower,float upper)=>Mathf.Lerp(lower,upper,(float)streetRandom.NextDouble());

        private float CrossingInset(long node,CitySegment approach)
        {
            float sideWidth=0;
            if(realJunctions.TryGetValue(node,out var branches))
                foreach(var branch in branches)
                    if(IsDriveLane(branch)&&Mathf.Abs(Vector2.Dot(branch.Axis,approach.Axis))<.79f)
                        sideWidth=Mathf.Max(sideWidth,branch.Width);
            return Mathf.Min(approach.Length*.38f,Mathf.Max(TurnInset(approach),sideWidth*.50f+1.40f));
        }

        private bool KeepJunctionClear(long node,CitySegment approach,float distance)=>
            distance<10f&&realJunctions.TryGetValue(node,out var connected)&&
            connected.Count>=3&&distance<CrossingInset(node,approach)+2.75f;

        private void RefreshStreetSpawn(Vector2 player)
        {
            Refresh(trafficSpawn,trafficLanes);
            Refresh(walkSpawn,walkLanes);

            void Refresh(System.Collections.Generic.List<CitySegment> result,System.Collections.Generic.List<CitySegment> lanes)
            {
                result.Clear();
                foreach(var lane in lanes)
                    if(Driving.SegmentDistanceSquared(player,lane.A,lane.B)<108*108)result.Add(lane);
            }
        }

        private void UpdateSignalHeads()
        {
            foreach(var signal in realSignalViews)
            {
                float cycle=signal.Cycle(realTime);
                int foot=signal.WalkAllowed(realTime)&&(cycle<24.1f||Mathf.FloorToInt(realTime*5)%2==0)?1:0;
                foreach(var head in signal.Heads)
                {
                    int aspect=signal.Aspect(head.Heading,realTime);
                    if(aspect!=head.DriverAspect)
                    {
                        head.DriverAspect=aspect;
                        head.Green.SetActive(aspect==2);head.Amber.SetActive(aspect==1);head.Red.SetActive(aspect==0);
                    }
                    if(foot==head.FootAspect)continue;
                    head.FootAspect=foot;
                    head.Walk.SetActive(foot==1);head.Wait.SetActive(foot==0);
                }
            }
        }

        private bool PrepareStreetActor(StreetActor actor,Vector2 player,bool reseed)
        {
            if(actor.KnockedAt>=0)
            {
                float age=realTime-actor.KnockedAt;
                if(age<.56f)
                {
                    actor.Root.SetPositionAndRotation(XYZ(actor.KnockStart+actor.KnockVelocity*(age-age*age*.74f),
                        Mathf.Sin(age*Mathf.PI/.56f)*1.26f),actor.KnockFacing*Quaternion.Euler(age*440f,0,age*190f));
                    return false;
                }
                actor.Root.gameObject.SetActive(false);
                if(reseed&&realTime>=actor.ReturnAt)Locate(actor,player,true);
                return actor.Segment!=null;
            }
            if(actor.Traffic is {Broken:true} traffic)
            {
                if(traffic.TrafficActive)
                {
                    traffic.TrafficActive=false;traffic.TrafficVelocity=Vector2.zero;
                    actor.Segment=null;
                    actor.ReturnAt=realTime+18f+actor.Phase%5f;
                }
                if(reseed&&realTime>=actor.ReturnAt)Locate(actor,player,true);
                return actor.Segment!=null;
            }
            if(reseed&&(actor.Segment==null||(XZ(actor.Root.position)-player).sqrMagnitude>148*148))
            {
                if(actor.Segment!=null)
                {
                    actor.Segment=null;
                    actor.Root.gameObject.SetActive(false);
                    if(actor.Traffic!=null)actor.Traffic.TrafficActive=false;
                    actor.ReturnAt=realTime+.6f;
                }
                if(realTime>=actor.ReturnAt)Locate(actor,player,actor.ReturnAt>0);
            }
            return actor.Segment!=null;
        }

        private void Locate(StreetActor actor,Vector2 player,bool returning)
        {
            var lanes=actor.Walker?walkSpawn:trafficSpawn;
            if(lanes.Count==0)return;
            CitySegment chosen=null;
            int sign=1,walkSide=1;
            float distance=0,best=0;
            float minimum=returning?50f:12.5f;
            for(int attempt=0;attempt<34;attempt++)
            {
                var lane=lanes[streetRandom.Next(lanes.Count)];
                int direction=actor.Walker||lane.Road.OneWay==0?(streetRandom.Next(2)==0?1:-1):lane.Road.OneWay;
                int side=streetRandom.Next(2)==0?1:-1;
                float step=lane.Length*StreetRoll(.10f,.50f);
                Vector2 point=LanePosition(actor.Walker,lane,direction,step,side);
                float gap=(point-player).sqrMagnitude;
                if(gap<minimum*minimum||gap>106*106||OccupiedByActor(actor,point))continue;
                float weight=actor.Walker?lane.Road.IsWalkway?2.2f:1f:
                    Mathf.Clamp(lane.Width*.34f,.8f,4f)+(realSignals.ContainsKey(lane.Start)||realSignals.ContainsKey(lane.End)?1.4f:0);
                if(!actor.Walker&&RealMap!=null)weight*=lane.Road.Bridge?.44f:lane.Width<5.4f?.63f:1f;
                weight*=StreetRoll(.60f,1.35f);
                if(weight<=best)continue;
                best=weight;
                chosen=lane;sign=direction;walkSide=side;distance=step;
            }
            if(chosen==null)return;
            actor.Segment=chosen;actor.Direction=sign;actor.Distance=distance;actor.WalkSide=walkSide;
            actor.KnockedAt=-1;actor.Planned=actor.Turning=false;
            actor.WaitSince=actor.FollowAfter=-1;actor.Extra=actor.Gait=0;
            actor.CurrentSpeed=actor.Speed*.73f;
            actor.Root.gameObject.SetActive(true);
            if(actor.Traffic!=null)
            {
                actor.Traffic.Broken=false;actor.Traffic.TrafficActive=true;
                actor.BrakeLights.SetActive(false);actor.LeftSignal.SetActive(false);actor.RightSignal.SetActive(false);
            }
            RenderStreetActor(actor,LanePosition(actor.Walker,chosen,sign,distance,walkSide),chosen.Axis*sign,0);
        }

        private bool OccupiedByActor(StreetActor actor,Vector2 at)
        {
            float distance=actor.Walker?1.14f:6.2f;
            foreach(var other in realActors)
                if(other!=actor&&other.Walker==actor.Walker&&other.Segment!=null&&
                    other.Traffic is not {Broken:true}&&(XZ(other.Root.position)-at).sqrMagnitude<distance*distance)return true;
            return false;
        }

        private void PlanStreetTurn(StreetActor actor)
        {
            if(actor.Planned)return;
            CitySegment road=actor.Segment;
            long node=actor.Direction>0?road.End:road.Start;
            Vector2 heading=road.Axis*actor.Direction;
            CitySegment next=null;
            int direction=-actor.Direction;
            int side=actor.Walker?actor.WalkSide:1;
            float rank=float.NegativeInfinity;
            bool crossing=markedCrossings.Contains(node);
            int driveArms=0;
            if(realJunctions.TryGetValue(node,out var outgoing))
                foreach(var branch in outgoing)
                {
                    bool driverLane=IsDriveLane(branch);
                    if(driverLane)driveArms++;
                    if(branch==road||!actor.Walker&&!driverLane||
                        actor.Walker&&branch.Road.Type is "motorway" or "motorway_link" or "trunk")continue;
                    int dir=branch.Start==node?1:-1;
                    if(!actor.Walker&&branch.Road.OneWay!=0&&dir!=branch.Road.OneWay)continue;
                    float score=Vector2.Dot(heading,branch.Axis*dir)*.94f+StreetRoll(0,1.13f);
                    if(branch.Road==road.Road)score+=.50f;
                    if(actor.Walker&&branch.Road.IsWalkway)score+=.52f;
                    if(score<=rank)continue;
                    rank=score;next=branch;direction=dir;
                }
            actor.Planned=true;
            actor.Next=next??road;
            actor.NextDirection=direction;
            bool junction=driveArms>=3||crossing;
            float approachInset=junction?CrossingInset(node,road):TurnInset(road);
            float exitInset=junction?CrossingInset(node,actor.Next):TurnInset(actor.Next);
            if(!actor.Walker&&junction)
            {
                const float margin=3.24f;
                approachInset=Mathf.Min(road.Length*.48f,approachInset+margin);
                exitInset=Mathf.Min(actor.Next.Length*.48f,exitInset+margin);
            }
            float entry=road.Length-approachInset;
            float exit=exitInset;
            if(actor.Walker)
            {
                // At a junction each sidewalk is its own route, shared by both walking directions.
                Vector2 old=LanePosition(true,road,actor.Direction,entry,actor.WalkSide);
                Vector2 one=LanePosition(true,actor.Next,direction,exit,1);
                Vector2 two=LanePosition(true,actor.Next,direction,exit,-1);
                side=(old-one).sqrMagnitude<=(old-two).sqrMagnitude?1:-1;
                if(next!=null&&crossing&&StreetRoll(0,1)<.23f)side=-side;
            }
            else if(next==null&&road.Road.OneWay!=0)
            {
                // Imported one-way roads can end at the edge of the playable data.
                actor.Next=null;
            }
            actor.NextWalkSide=side;
            Vector2 p0=LanePosition(actor.Walker,road,actor.Direction,entry,actor.WalkSide);
            Vector2 p3=LanePosition(actor.Walker,next??road,direction,exit,side);
            Vector2 center=JunctionPoint(node,road);
            bool walkCrosses=actor.Walker&&(junction||driveArms>=2&&(road.Road.IsWalkway||actor.Next.Road.IsWalkway))&&
                Vector2.Dot((p0-center).normalized,(p3-center).normalized)<.50f;
            actor.Turn=new StreetTurn(node,p0,p3,heading,(next??road).Axis*direction,entry,exit,junction,walkCrosses);
        }

        private void AdvanceTraffic(StreetActor actor,Vector2 player,Vector2 playerVelocity,float dt)
        {
            if(actor.Traffic.Broken)return;
            float previous=actor.CurrentSpeed;
            Vector2 position=XZ(actor.Root.position), heading=StreetHeading(actor);
            float need=actor.Speed;
            float travelLimit=float.PositiveInfinity;
            float nearestGap=float.PositiveInfinity,leaderSpeed=0;
            bool queued=false;
            if(!actor.Turning)
            {
                float gap=Mathf.Max(0,actor.Turn.Entry-actor.Distance);
                if(!CanDriveEnter(actor))
                {
                    Limit(gap,0);
                    if(gap<.31f&&actor.WaitSince<0)actor.WaitSince=realTime;
                    if(actor.Next==null&&actor.WaitSince>=0&&realTime-actor.WaitSince>8f&&
                        (position-player).sqrMagnitude>64*64)
                    {
                        actor.Segment=null;actor.Traffic.TrafficActive=false;actor.Traffic.TrafficVelocity=Vector2.zero;
                        actor.Root.gameObject.SetActive(false);
                        actor.ReturnAt=realTime+1f;
                        return;
                    }
                }
                else if(actor.Next!=null)
                    need=Mathf.Min(need,Mathf.Lerp(3.6f,actor.Speed,Mathf.Clamp01((Vector2.Dot(heading,
                        actor.Next.Axis*actor.NextDirection)+.19f)*.86f))+gap*.33f);
            }
            else
            {
                float turn=Vector2.Dot(actor.Segment.Axis*actor.Direction,actor.Next.Axis*actor.NextDirection);
                need=Mathf.Min(need,Mathf.Lerp(3.1f,actor.Speed,Mathf.Clamp01(turn)));
            }

            foreach(var lead in realActors)
            {
                if(lead==actor||lead.Traffic is not {Broken:false,TrafficActive:true}||lead.Segment==null)continue;
                bool same=lead.Segment==actor.Segment&&lead.Direction==actor.Direction;
                Vector2 local=XZ(lead.Root.position)-position;
                float ahead=Vector2.Dot(local,heading);
                if(ahead<=0||ahead>27f)continue;
                float sideways=(local-heading*ahead).sqrMagnitude;
                if((same||actor.Turning||lead.Turning||lead.Segment==actor.Next)&&sideways<1.56f*1.56f)
                {
                    float gap=ahead-(actor.Traffic.Half.y+lead.Traffic.Half.y+1.24f);
                    if(gap>=nearestGap)continue;
                    nearestGap=gap;leaderSpeed=lead.CurrentSpeed;
                }
            }
            if(nearestGap<float.PositiveInfinity)
            {
                Limit(nearestGap,leaderSpeed);
                if(previous<.26f&&nearestGap<2f)
                {
                    if(leaderSpeed<.25f)actor.FollowAfter=-1;
                    else
                    {
                        if(actor.FollowAfter<0)actor.FollowAfter=realTime+.33f+actor.Traffic.Id%4*.085f;
                        if(realTime<actor.FollowAfter)Limit(0,0);
                    }
                }
                else actor.FollowAfter=-1;
            }
            else actor.FollowAfter=-1;
            Vector2 towards=player-position;
            float playerAhead=Vector2.Dot(towards,heading);
            if(playerAhead>0&&playerAhead<14f&&(towards-heading*playerAhead).sqrMagnitude<2.15f*2.15f)
                Limit(playerAhead-3.72f,Mathf.Max(0,Vector2.Dot(playerVelocity,heading)));
            float railRoom=RailStopDistance(position,heading);
            if(railRoom<float.PositiveInfinity)Limit(railRoom,0);

            actor.CurrentSpeed=Mathf.MoveTowards(previous,need,(need<previous?3.65f:1.97f)*dt);
            float move=Mathf.Min(actor.CurrentSpeed*dt,travelLimit);
            actor.CurrentSpeed=move/Mathf.Max(.0001f,dt);
            StepStreetActor(actor,move,dt);
            actor.BrakeLights.SetActive(previous>actor.CurrentSpeed+.026f||queued&&actor.CurrentSpeed<.20f);
            bool signal=actor.Next!=null&&(actor.Turning||actor.Turn.Entry-actor.Distance<11f)&&
                Mathf.FloorToInt(realTime*2.6f)%2==0;
            float side=actor.Next==null?0:Vector2.SignedAngle(actor.Segment.Axis*actor.Direction,actor.Next.Axis*actor.NextDirection);
            actor.LeftSignal.SetActive(signal&&side>33f);
            actor.RightSignal.SetActive(signal&&side< -33f);

            void Limit(float room,float frontSpeed)
            {
                room=Mathf.Max(0,room);
                need=Mathf.Min(need,Mathf.Min(Mathf.Sqrt(frontSpeed*frontSpeed+2*2.65f*room),
                    frontSpeed+room*.87f));
                travelLimit=Mathf.Min(travelLimit,room);
                queued|=room<1.3f&&frontSpeed<.31f;
            }
        }

        private bool CanDriveEnter(StreetActor actor)
        {
            if(actor.Next==null)return false;
            var turn=actor.Turn;
            bool signaled=realSignals.TryGetValue(turn.Node,out var signal);
            if(signaled&&signal.Aspect(actor.Segment.Axis*actor.Direction,realTime)<2)return false;
            if(!turn.Junction)return true;
            foreach(var other in realActors)
            {
                if(other==actor||other.Segment==null||!other.Planned||other.Traffic is {Broken:true})continue;
                if(other.Turning&&other.Turn.Node==turn.Node&&(!other.Walker||other.Turn.Crossing)&&
                    !OpposingThroughRoutes(actor,other))return false;
                if(!signaled&&other.Walker&&other.Turn.Crossing&&other.Turn.Node==turn.Node&&other.WaitSince>=0&&
                    actor.CurrentSpeed<1.35f&&other.Turn.Entry-other.Distance<.55f)return false;
                if(other.Walker||other.Turning||other.Segment!=actor.Next||other.Direction!=actor.NextDirection)continue;
                if(other.Distance>=turn.Exit-1f&&other.Distance<turn.Exit+5.3f&&other.CurrentSpeed<2.5f)return false;
            }
            return true;
        }

        private static bool OpposingThroughRoutes(StreetActor a,StreetActor b)
        {
            if(b.Walker||a.Next==null||b.Next==null||a.Segment.Width<5.5f||b.Segment.Width<5.5f)return false;
            Vector2 fromA=a.Segment.Axis*a.Direction,fromB=b.Segment.Axis*b.Direction;
            return Vector2.Dot(fromA,fromB)<-.90f&&Vector2.Dot(fromA,a.Next.Axis*a.NextDirection)>.93f&&
                Vector2.Dot(fromB,b.Next.Axis*b.NextDirection)>.93f;
        }

        private void AdvanceWalker(StreetActor actor,Vector2 player,Vector2 playerVelocity,float dt)
        {
            Vector2 position=XZ(actor.Root.position),heading=StreetHeading(actor),side=new(heading.y,-heading.x);
            float speed=actor.Speed,offset=0,walkingRoom=float.PositiveInfinity;
            foreach(var other in realActors)
            {
                if(other==actor||!other.Walker||other.Segment==null)continue;
                Vector2 difference=XZ(other.Root.position)-position;
                if(difference.sqrMagnitude>3.1f*3.1f)continue;
                float ahead=Vector2.Dot(difference,heading),lateral=Vector2.Dot(difference,side);
                if(ahead<=0||Mathf.Abs(lateral)>.95f)continue;
                if(Vector2.Dot(heading,StreetHeading(other))<.18f)offset+=LeftTraffic?-.56f:.56f;
                else
                {
                    offset+=lateral>=0?-.36f:.36f;
                    if(Mathf.Abs(lateral)<.52f)
                    {
                        float following=Mathf.Max(0,ahead-.59f);
                        speed=Mathf.Min(speed,other.CurrentSpeed+following*.84f);
                        walkingRoom=Mathf.Min(walkingRoom,following);
                    }
                }
            }
            Vector2 incoming=position-player;
            if(incoming.sqrMagnitude<7f*7f&&playerVelocity.sqrMagnitude>4f&&Vector2.Dot(incoming,playerVelocity)>0)
            {
                offset+=Vector2.Dot(incoming,side)>=0?.76f:-.76f;
                speed*=1.42f;
            }
            bool clear=actor.Turning||!actor.Turn.Crossing||CanWalkEnter(actor);
            float remaining=actor.Turn.Entry-actor.Distance;
            if(!clear)
            {
                speed=Mathf.Min(speed,Mathf.Max(0,remaining)*2.4f);
                if(remaining<.40f&&actor.WaitSince<0)actor.WaitSince=realTime;
            }
            actor.CurrentSpeed=Mathf.MoveTowards(actor.CurrentSpeed,speed,dt*3.8f);
            float width=actor.Turning?.43f:.68f;
            actor.Extra=Mathf.MoveTowards(actor.Extra,Mathf.Clamp(offset,-width,width),dt*1.75f);
            float move=Mathf.Min(actor.CurrentSpeed*dt,walkingRoom);
            if(!clear)move=Mathf.Min(move,Mathf.Max(0,remaining));
            actor.CurrentSpeed=move/Mathf.Max(.0001f,dt);
            StepStreetActor(actor,move,dt);
        }

        private bool CanWalkEnter(StreetActor actor)
        {
            long node=actor.Turn.Node;
            bool signaled=realSignals.TryGetValue(node,out var signal);
            if(signaled&&!signal.WalkAllowed(realTime))return false;
            foreach(var other in realActors)
            {
                if(other.Traffic is not {Broken:false,TrafficActive:true}||other.Segment==null||!other.Planned||
                    other.Turn.Node!=node)continue;
                if(other.Turning||!signaled&&other.CurrentSpeed>1.35f&&other.Turn.Entry-other.Distance<6f)return false;
            }
            return true;
        }

        private static Vector2 StreetHeading(StreetActor actor)=>actor.Turning?actor.Turn.Heading(actor.TurnTravel):
            actor.Segment.Axis*actor.Direction;

        private void StepStreetActor(StreetActor actor,float move,float dt)
        {
            float beforeTurn=actor.Turn.Entry-actor.Distance;
            if(actor.Turning||move>Mathf.Max(0,beforeTurn)+.00001f)
            {
                if(actor.Next==null)return;
                if(!actor.Turning){actor.TurnTravel=Mathf.Max(0,move-beforeTurn);actor.Turning=true;}
                else actor.TurnTravel+=move;
                actor.WaitSince=-1;
                if(actor.TurnTravel<actor.Turn.Length)
                {
                    Vector2 tangent=actor.Turn.Heading(actor.TurnTravel);
                    Vector2 offset=new Vector2(tangent.y,-tangent.x)*actor.Extra;
                    RenderStreetActor(actor,actor.Turn.Point(actor.TurnTravel)+offset,tangent,dt);
                    return;
                }
                actor.Distance=actor.Turn.Exit+actor.TurnTravel-actor.Turn.Length;
                actor.Segment=actor.Next;actor.Direction=actor.NextDirection;actor.WalkSide=actor.NextWalkSide;
                actor.Turning=actor.Planned=false;
            }
            else actor.Distance+=move;
            var heading=actor.Segment.Axis*actor.Direction;
            Vector2 side=new(heading.y,-heading.x);
            RenderStreetActor(actor,LanePosition(actor.Walker,actor.Segment,actor.Direction,actor.Distance,actor.WalkSide)+
                side*actor.Extra,heading,dt);
        }

        private void RenderStreetActor(StreetActor actor,Vector2 at,Vector2 heading,float dt)
        {
            Vector2 previous=XZ(actor.Root.position);
            Quaternion turn=Quaternion.LookRotation(XYZ(heading),Vector3.up);
            float height=.07f;
            if(actor.Walker)
            {
                actor.Gait=Mathf.MoveTowards(actor.Gait,Mathf.Clamp01(actor.CurrentSpeed/actor.Speed),dt*5.7f);
                actor.Phase+=actor.CurrentSpeed*dt*8.35f;
                float stride=Mathf.Sin(actor.Phase)*31f*actor.Gait;
                float idle=Mathf.Sin(realTime*2.3f+actor.Phase)*1.6f*(1-actor.Gait);
                actor.Leg0.localRotation=Quaternion.Euler(stride,0,0);actor.Leg1.localRotation=Quaternion.Euler(-stride,0,0);
                actor.Arm0.localRotation=Quaternion.Euler(-stride*.65f+idle,0,0);
                actor.Arm1.localRotation=Quaternion.Euler(stride*.65f-idle,0,0);
                height+=Mathf.Abs(Mathf.Sin(actor.Phase))*.046f*actor.Gait;
                turn*=Quaternion.Euler(actor.Gait*3.2f,0,idle);
            }
            actor.Root.SetPositionAndRotation(XYZ(at,height),dt>0?
                Quaternion.Slerp(actor.Root.rotation,turn,1-Mathf.Exp(-dt*(actor.Walker?12f:18f))):turn);
            if(actor.Traffic==null)return;
            actor.Traffic.Angle=Vector2.SignedAngle(Vector2.up,XZ(actor.Root.forward));
            actor.Traffic.Position=at;
            actor.Traffic.TrafficVelocity=dt>0?(at-previous)/dt:heading*actor.CurrentSpeed;
        }

        private Vector2 LanePosition(bool walker,CitySegment road,int direction,float travel,int walkSide)
        {
            Vector2 from=direction>0?road.A:road.B;
            float sidewalk=walker&&RealMap!=null&&!road.Road.IsWalkway?FittedWalkWidth(road,walkSide*direction):1.38f;
            float lateral=walker?(road.Road.IsWalkway?Mathf.Min(.58f,road.Width*.20f):
                road.Width*.5f+(sidewalk>0?sidewalk*.50f:-.36f))*walkSide:
                (road.Road.OneWay!=0?0:Mathf.Clamp(road.Width*.237f,.56f,3.9f))*(LeftTraffic?-1:1);
            return from+(road.Axis*travel+road.Side*lateral)*direction;
        }
    }
}
