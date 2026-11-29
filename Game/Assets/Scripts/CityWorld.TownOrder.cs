using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private TownOrderPlan orderPlan;

        public TownOrderPlan PrepareTownOrder()
        {
            if(orderPlan!=null)return orderPlan;
            int chainable=Targets.Count(t=>!t.IsTraffic&&!t.LightProp&&t.Tier<=3);
            int buildings=Targets.Count(t=>t.Building&&t.Tier<=4);
            var supplied=chainable<16?PlaceOrderSupplyLine():null;
            var salvage=new int[7];
            foreach(var item in Targets)
                if(!item.IsTraffic)
                    for(int grade=item.Tier;grade<salvage.Length;grade++)
                        salvage[grade]+=TownOrderPlan.DirectSalvage(item);

            int maximum=2;
            for(int grade=3;grade<=5;grade++)
            {
                if(salvage[grade-1]<TownOrderPlan.DefaultScrapGoal(grade-1)*.80f)break;
                maximum=grade;
            }
            bool dense=maximum>=3&&buildings>=28&&chainable>=100;
            bool denseCore=dense&&buildings>=90&&chainable>=250;
            Target destination=null;
            Vector2 runUp=default,heading=default;
            foreach(var candidate in Targets.Where(t=>!t.IsTraffic&&t.Tier<=maximum&&t.Tier>=2&&
                (t.Position-Start).sqrMagnitude>=26*26&&OrderGround(t.Position)&&!OrderStarterLane(t.Position)&&
                !(supplied?.Contains(t)??false))
                .OrderByDescending(t=>t.IsLandmark)
                .ThenByDescending(t=>t.Tier)
                .ThenBy(t=>(t.Position-Start).sqrMagnitude).Take(64))
            {
                if(!OrderApproach(candidate,out runUp,out heading))continue;
                destination=candidate;
                break;
            }
            if(destination==null)
            {
                destination=PlaceOrderDepot();
                if(destination==null)
                    destination=Targets.LastOrDefault(t=>!t.IsTraffic&&t.Tier<=2&&t!=OpeningRoadSign&&
                        !(supplied?.Contains(t)??false));
                if(destination==null)return null;
                OrderApproach(destination,out runUp,out heading);
            }
            // A protected target cannot fund its own authorization.
            for(int grade=destination.Tier;grade<salvage.Length;grade++)
                salvage[grade]-=TownOrderPlan.DirectSalvage(destination);
            string name=destination.LandmarkName??(destination.Building?"指定工区の建物":
                destination.Kind==Kind.Truck?"資材置場の作業車":"指定の設備");
            int combo=denseCore?10:dense?7:chainable>=32?6:4;
            int debris=denseCore?3:dense?2:1;
            int collapses=denseCore?2:dense?1:0;
            orderPlan=new TownOrderPlan(destination,name,runUp,heading,combo,debris,collapses,dense?18*60:14*60,salvage);
            return orderPlan;
        }

        private bool OrderGround(Vector2 point)
        {
            float limit=RealMap==null?TownLimit:RealCity.Radius-6f;
            return Mathf.Abs(point.x)<limit&&Mathf.Abs(point.y)<limit&&(RealMap==null||IsRealRoadPassable(point));
        }

        private bool OrderStarterLane(Vector2 point)
        {
            Vector2 offset=point-Start;
            float along=Vector2.Dot(offset,Heading);
            return along>=-2&&along<39&&(offset-Heading*along).sqrMagnitude<4.5f*4.5f;
        }

        private bool OrderApproach(Target item,out Vector2 start,out Vector2 heading)
        {
            float search=item.Half.magnitude+21f;
            for(int i=0;i<16;i++)
            {
                var aim=Driving.Rotate(Vector2.up,item.Angle+22.5f*i);
                Vector2 from=item.Position-aim*search;
                float impact=search-Mathf.Min(item.Half.x,item.Half.y);
                if(item.Outline!=null&&(!item.Outline.Sweep(from,aim,search,1.5f,out impact,out Vector2 face)||
                    Vector2.Dot(aim,-face)<.76f))continue;
                Vector2 approach=from+aim*Mathf.Max(0,impact-14f);
                if(!OrderGround(approach)||!OrderGround(approach+aim*6)||!OrderGround(approach+aim*10)||
                    !OrderGround(from+aim*impact))continue;
                bool blocked=false;
                foreach(var blocker in Targets)
                {
                    if(blocker==item||!blocker.Building||blocker.Tier<=item.Tier)continue;
                    if((blocker.Position-approach).sqrMagnitude>Mathf.Pow(blocker.Half.magnitude+17f,2))continue;
                    if(blocker.Outline?.Sweep(approach,aim,16f,1.55f,out _,out _)==true)
                    {blocked=true;break;}
                }
                if(blocked)continue;
                start=approach;
                heading=aim;
                return true;
            }
            start=heading=Vector2.zero;
            return false;
        }

        private bool OrderOpen(Vector2 at,float radius)
        {
            if(!OrderGround(at))return false;
            foreach(var item in Targets)
            {
                if(item.IsTraffic)continue;
                Vector2 local=Driving.Rotate(at-item.Position,-item.Angle);
                if(Mathf.Abs(local.x)>item.Half.x+radius||Mathf.Abs(local.y)>item.Half.y+radius)continue;
                if(item.Outline==null||RealCity.Inside(item.Outline.Vertices,at))return false;
            }
            return true;
        }

        private HashSet<Target> PlaceOrderSupplyLine()
        {
            var supplies=new HashSet<Target>();
            // On sparse maps, give the opening district a reachable line of chainable work signs.
            for(int angle=0;angle<16;angle++)
            {
                Vector2 direction=Driving.Rotate(Heading,22.5f*angle);
                int free=0,longest=0;
                for(int i=0;i<9;i++)
                {
                    free=OrderOpen(Start+direction*(10f+i*4.3f),.9f)?free+1:0;
                    longest=Mathf.Max(longest,free);
                }
                if(longest<5)continue;
                for(int i=0;i<9;i++)
                {
                    Vector2 at=Start+direction*(10f+i*4.3f);
                    if(OrderOpen(at,.9f))supplies.Add(Place(Kind.Sign,at.x,at.y,0));
                }
                break;
            }
            return supplies;
        }

        private Target PlaceOrderDepot()
        {
            var metal=new Color32(191,148,83,255);
            for(int distance=22;distance>=8;distance-=7)
                for(int angle=0;angle<12;angle++)
                {
                    Vector2 aim=Driving.Rotate(Heading,angle*30);
                    Vector2 at=Start+aim*distance;
                    if(OrderStarterLane(at)||!OrderOpen(at,2.5f)||!OrderGround(at-aim*6))continue;
                    var form=new Forms();
                    form.Box(0,.57f,0,2.06f,.60f,3.82f,StreetPalette.Steel*.78f);
                    form.Box(0,1.08f,1.05f,1.95f,1.04f,1.21f,metal);
                    form.Box(0,1.43f,-.77f,1.99f,1.54f,2.13f,StreetPalette.Steel);
                    form.Box(0,1.29f,1.676f,1.59f,.42f,.04f,Glass*1.58f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        form.Wheel(side*.90f,.31f,1.16f,.31f,.20f,Rubber,RealMetal);
                        form.Wheel(side*.90f,.31f,-1.08f,.31f,.20f,Rubber,RealMetal);
                    }
                    for(int rib=-3;rib<=3;rib++)
                        form.Box(rib*.27f,.97f,-1.857f,.13f,.14f,.04f,rib%2==0?metal:Rubber);
                    var depot=AddTown(Kind.Truck,at,new Vector2(1.03f,1.93f),2.26f,2,metal,form,score:760);
                    depot.Angle=Vector2.SignedAngle(Vector2.up,aim);
                    depot.Model.transform.rotation=Quaternion.LookRotation(XYZ(aim));
                    CastStreetShadow(depot.Model);
                    return depot;
                }
            return null;
        }
    }
}
