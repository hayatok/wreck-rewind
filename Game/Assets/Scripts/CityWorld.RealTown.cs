using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        internal readonly RealCity RealMap;
        private readonly List<CitySegment> realSegments=new();
        private readonly Dictionary<long,List<CitySegment>> realJunctions=new();
        private readonly HashSet<Vector2Int> realStreetFurniture=new();
        private readonly HashSet<Vector2Int> reservedApproach=new();
        private readonly List<CitySegment> realBridges=new();
        private readonly List<(RealCity.Shape shape,Bounds bounds)> realWaterways=new();
        private readonly List<(Vector2 at,Vector2 axis)> parkingStalls=new();
        private static readonly Color RealPaving=new Color32(177,166,151,255);
        private static readonly Color RealRoad=new Color32(73,84,94,255);
        private static readonly Color RealPark=new Color32(107,137,112,255);
        private static readonly Color RealWater=new Color32(52,99,119,255);
        private static readonly Color RealWhite=new Color32(230,214,186,255);
        private static readonly Color RealMetal=new Color32(74,91,100,255);
        private static readonly Color RealGlass=new Color32(54,83,101,255);
        private static readonly Color RealLight=new Color(1.36f,1.02f,.56f);

        private sealed class CitySegment
        {
            public RealCity.Road Road;
            public Vector2 A,B,Axis,Side;
            public int Index;
            public float Length,FittedWidth,LeftClearance=float.PositiveInfinity,RightClearance=float.PositiveInfinity;
            public float Width=>FittedWidth>0?FittedWidth:Road.Width;
            public long Start=>Road.Nodes[Index];
            public long End=>Road.Nodes[Index+1];
        }

        private IEnumerable<object> BuildRealTown()
        {
            ground.Box(0,-.28f,0,960,.5f,960,Color.Lerp(Appearance.Soil,ToyPalette.Pavement,.13f),CityFinish.BasePlate);
            foreach(var shape in RealMap.Land.OrderBy(s=>RealCity.IsWater(s.Tags)))
            {
                if(RealCity.IsDistrict(shape.Tags))continue;
                if(RealCity.IsWater(shape.Tags))
                {
                    FlatArea(ground,shape.Rim,shape.Holes,.008f,DetailedStreets?Appearance.Water:RealWater,
                        DetailedStreets?CityFinish.Water:CityFinish.Plain);
                    if(DetailedStreets)PaintWaterBank(shape);
                    else
                    {
                        EdgeLine(ground,shape.Rim,.028f,.7f,new Color32(97,134,136,255));
                        AddWaterShimmer(shape);
                    }
                    realWaterways.Add((shape,RealBounds(shape.Rim)));
                    continue;
                }
                if(RealCity.IsPavedArea(shape.Tags))
                {
                    PaintPlaza(shape);
                    continue;
                }
                if(RealCity.IsSurfaceParking(shape.Tags))
                {
                    PaintSurfaceParking(shape);
                    continue;
                }
                var (color,finish)=LandSurface(shape);
                FlatArea(ground,shape.Rim,shape.Holes,.005f,color,finish);
            }
            foreach(var channel in RealMap.Waterways)
                for(int i=1;i<channel.Length;i++)
                {
                    Vector2 a=channel[i-1],b=channel[i];
                    if((b-a).sqrMagnitude>10000||!RealCity.Near((a+b)*.5f,55))continue;
                    Strip(ground,a,b,2.4f,DetailedStreets?.006f:.015f,DetailedStreets?Appearance.Water:RealWater,
                        DetailedStreets?CityFinish.Water:CityFinish.Plain);
                }

            foreach(var road in RealMap.Roads)
                for(int i=1;i<road.Path.Length;i++)
                {
                    Vector2 a=road.Path[i-1],b=road.Path[i],at=(a+b)*.5f;
                    float length=Vector2.Distance(a,b);
                    if(length<.45f||!RealCity.Near(at,length*.5f+5))continue;
                    Vector2 axis=(b-a)/length;
                    var segment=new CitySegment{Road=road,Index=i-1,A=a,B=b,Axis=axis,
                        Side=new Vector2(axis.y,-axis.x),Length=length};
                    realSegments.Add(segment);
                    if(road.Bridge)realBridges.Add(segment);
                    Register(segment.Start,segment);
                    Register(segment.End,segment);
                }
            foreach(var step in FitRealStreets())yield return step;
            int batch=0;
            foreach(var segment in realSegments)
            {
                if(++batch%96==0)yield return null;
                PaintRealStreet(segment);
            }
            foreach(var pair in realJunctions)
            {
                if(++batch%96==0)yield return null;
                var junction=pair.Value;
                if(junction.Count<2)continue;
                Vector2 at=junction[0].Start==pair.Key?junction[0].A:junction[0].B;
                float widest=junction.Max(segment=>segment.Width);
                if(junction.All(s=>s.Road.IsWalkway))continue;
                if(DetailedStreets)
                {
                    var road=junction.OrderByDescending(s=>s.Width).First().Road;
                    var finish=Appearance.Road(road);
                    float radius=junctionClearance.GetValueOrDefault(pair.Key,float.PositiveInfinity);
                    if(radius<=.25f)continue;
                    if(junction.All(lane=>FittedWalkWidth(lane,1)>.95f&&FittedWalkWidth(lane,-1)>.95f))
                        Disc(ground,at,Mathf.Min(radius,widest*.47f+.36f),.041f,Appearance.Stone,16,CityFinish.Slabs);
                    Disc(ground,at,Mathf.Min(radius,Mathf.Max(widest*.44f,.48f)),.057f,Appearance.RoadColor(finish),16,finish);
                }
                else
                {
                    Disc(ground,at,widest*.57f+.32f,.041f,RealPaving*.81f,12);
                    Disc(ground,at,Mathf.Max(widest*.49f,.9f),.057f,RealRoad,12);
                }
            }

            yield return null;
            foreach(var step in BuildRealArchitecture())yield return step;
            yield return null;
            var approach=realSegments.Where(s=>RealCity.Near((s.A+s.B)*.5f,-30)&&s.Length>=25)
                .OrderBy(s=>(s.A+s.B).sqrMagnitude*.25f-Mathf.Min(s.Length,100)*85+
                    Mathf.Max(0,6-s.Width)*6400+
                    (s.Road.IsWalkway?16000:0)+(s.Road.Type is "motorway" or "trunk"?30000:0)+
                    (s.Road.Bridge?100000:0)+OpeningWaterPenalty(s))
                .Take(90).FirstOrDefault(IsClearApproach)
                ??realSegments.Where(s=>s.Length>=15&&RealCity.Near((s.A+s.B)*.5f,-12))
                    .OrderBy(s=>((s.A+s.B)*.5f).sqrMagnitude).FirstOrDefault()
                ??realSegments.OrderBy(s=>((s.A+s.B)*.5f).sqrMagnitude).First();
            Vector2 heading=approach.Road.OneWay<0?-approach.Axis:approach.Axis;
            Vector2 origin=approach.Road.OneWay<0?approach.B:approach.A;
            Vector2 start=origin+heading*Mathf.Min(5,approach.Length*.22f);
            if(!RealCity.Near(start,-9))start=(approach.A+approach.B)*.5f;
            for(int i=0;i<8;i++)
            {
                Vector2 at=start+heading*(4+i*3.95f);
                if(!RealCity.Near(at,-1)||Vector2.Dot(at-origin,heading)>approach.Length-1)break;
                reservedApproach.Add(StreetCell(at));
                var target=Place(i switch{0=>Kind.Sign,1=>Kind.Cone,2=>Kind.Crate,3=>Kind.Barricade,4=>Kind.Vendor,
                    5=>Kind.Handcart,6=>Kind.ParkedCar,_=>Kind.Vendor},at.x,at.y,0);
                if(i==0)OpeningRoadSign=target;
                if(i==4)OpeningVendor=target;
            }

            var structureLookup=new Dictionary<Vector2Int,List<Target>>();
            foreach(var item in Targets)
            {
                int x0=Mathf.FloorToInt((item.Position.x-item.Half.x-2)/12),x1=Mathf.FloorToInt((item.Position.x+item.Half.x+2)/12);
                int z0=Mathf.FloorToInt((item.Position.y-item.Half.y-2)/12),z1=Mathf.FloorToInt((item.Position.y+item.Half.y+2)/12);
                for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++)
                {
                    var key=new Vector2Int(x,z);
                    if(!structureLookup.TryGetValue(key,out var nearby))structureLookup[key]=nearby=new List<Target>();
                    nearby.Add(item);
                }
            }
            bool Occupied(Vector2 at)
            {
                var cell=new Vector2Int(Mathf.FloorToInt(at.x/12),Mathf.FloorToInt(at.y/12));
                return structureLookup.TryGetValue(cell,out var items)&&items.Any(item=>item.Outline!=null?
                    item.Outline.Contains(at):Mathf.Abs(item.Position.x-at.x)<item.Half.x+.8f&&
                    Mathf.Abs(item.Position.y-at.y)<item.Half.y+.8f);
            }
            BuildRealRail(start);
            yield return null;
            foreach(var (at,axis) in parkingStalls.OrderBy(x=>(x.at-start).sqrMagnitude).Take(34))
            {
                if(Occupied(at)||Occupied(at+axis*1.55f)||Occupied(at-axis*1.55f)||InStartingLane(at)||
                    IsOnGroundTrack(at)||InsideStreetCorridor(at,.36f,true)||!realStreetFurniture.Add(StreetCell(at)))continue;
                Place(Kind.ParkedCar,at.x,at.y,Mathf.Atan2(-axis.x,axis.y)*Mathf.Rad2Deg);
            }
            parkingStalls.Clear();
            foreach(var pin in RealMap.StreetFixtures.OrderBy(p=>(p.At-start).sqrMagnitude).Take(150))
            {
                Vector2 at=pin.At;
                if(!RealCity.Near(at,-2)||Occupied(at)||InStartingLane(at)||IsOnGroundTrack(at))continue;
                var street=ClosestStreet(at);
                if(street==null||!IsRealRoadPassable(at))continue;
                if(!street.Road.IsWalkway&&InsideStreetCorridor(at,-.28f,true))continue;
                if(!realStreetFurniture.Add(StreetCell(at)))continue;
                float yaw=Mathf.Atan2(-street.Axis.x,street.Axis.y)*Mathf.Rad2Deg;
                string facility=RealCity.Get(pin.Tags,"amenity");
                string vend=RealCity.Get(pin.Tags,"vending");
                if(facility=="vending_machine"&&vend is not ("parking_tickets" or "parcel_pickup" or "parcel_mail_in"))
                    Place(Kind.Vendor,at.x,at.y,yaw);
                else
                {
                    StreetAmenity kit=facility switch
                    {
                        "post_box"=>StreetAmenity.Postbox,"bicycle_parking"=>StreetAmenity.Rack,
                        "waste_basket"=>StreetAmenity.Bin,"bench"=>StreetAmenity.Bench,
                        "telephone"=>StreetAmenity.Phone,
                        "vending_machine" when vend=="parking_tickets"=>StreetAmenity.Meter,
                        "parcel_locker" or "vending_machine"=>StreetAmenity.Lockers,
                        _=>StreetAmenity.BusStop
                    };
                    BuildStreetAmenity(kit,at,yaw,pin.Name);
                }
            }
            BuildSupplyBays(start,Occupied,InStartingLane);
            yield return null;
            BuildRealVegetation(at=>Occupied(at)||InStartingLane(at)||IsOnGroundTrack(at));
            yield return null;
            int streets=0;
            foreach(var segment in realSegments.OrderBy(s=>((s.A+s.B)*.5f-start).sqrMagnitude))
            {
                if(++batch%48==0)yield return null;
                if(segment.Length<6)continue;
                float inset=segment.Road.IsWalkway?.32f:Mathf.Max(.5f,segment.Width*.5f-.74f);
                for(float offset=5;offset<segment.Length-2;offset+=segment.Road.IsWalkway?12:9)
                {
                    if(streets>=1040)break;
                    if(KeepJunctionClear(segment.Start,segment,offset)||
                        KeepJunctionClear(segment.End,segment,segment.Length-offset))continue;
                    Vector2 center=segment.A+segment.Axis*offset;
                    if(!RealCity.Near(center,-1))continue;
                    int variant=(streets+segment.Index)%28;
                    int side=variant%2==0?1:-1;
                    float walk=segment.Road.IsWalkway?0:FittedWalkWidth(segment,side);
                    bool parked=variant%10==0&&segment.Width>=6.7f&&!segment.Road.IsWalkway;
                    bool vendor=variant%10==5&&walk>=1.24f&&!segment.Road.IsWalkway;
                    float edge=parked?segment.Width*.5f-1.14f:walk>=.76f?segment.Width*.5f+walk*.66f:inset;
                    Vector2 at=center+segment.Side*edge*side;
                    Vector2Int key=StreetCell(at);
                    if(Occupied(at)||reservedApproach.Contains(key)||IsOnGroundTrack(at)||
                        InStartingLane(at)||
                        !realStreetFurniture.Add(key))continue;
                    if((parked||vendor)&&(Occupied(at+segment.Axis*1.72f)||Occupied(at-segment.Axis*1.72f)||
                        Occupied(at+segment.Side*.72f)||Occupied(at-segment.Side*.72f)))parked=vendor=false;
                    streets++;
                    if(variant%4==1&&!segment.Road.IsWalkway)
                    {
                        Vector2 lamp=at+segment.Side*(variant%2==0?1.9f:-1.9f);
                        if(!Occupied(lamp)&&!IsOnGroundTrack(lamp))StreetLamp(lamp,segment.Side*(variant%2==0?-1:1));
                    }
                    if(parked||vendor)
                        Place(parked?Kind.ParkedCar:Kind.Vendor,at.x,at.y,Mathf.Atan2(-segment.Axis.x,segment.Axis.y)*Mathf.Rad2Deg);
                    else RealStreetFixture(walk<.76f&&!segment.Road.IsWalkway?(variant%2==0?0:1):variant,at,segment,walk);
                }
                if(streets>=1040)break;
            }
            yield return null;
            BuildRealLife();
            RoadArrow(start-heading*1.8f,heading,StreetPalette.Ochre);
            (Start,Heading)=(start,heading);

            bool InStartingLane(Vector2 at)
            {
                Vector2 offset=at-start;
                float along=Vector2.Dot(offset,heading);
                return along>-3&&along<37&&(offset-heading*along).sqrMagnitude<3.45f*3.45f;
            }
            bool IsClearApproach(CitySegment segment)
            {
                Vector2 direction=segment.Road.OneWay<0?-segment.Axis:segment.Axis;
                Vector2 from=segment.Road.OneWay<0?segment.B:segment.A;
                float run=Mathf.Min(37,segment.Length-1.4f);
                Vector2 middle=from+direction*(run*.5f);
                if(!RealCity.Near(middle,-20))return false;
                for(int step=3;step<=run;step+=3)
                    if(!IsRealRoadPassable(from+direction*step))return false;
                foreach(var item in Targets)
                {
                    if(Mathf.Abs(item.Position.x-middle.x)>item.Half.x+run*.5f+2||
                        Mathf.Abs(item.Position.y-middle.y)>item.Half.y+run*.5f+2)continue;
                    if(item.Outline!=null&&item.Outline.Sweep(from+direction*2,direction,run-2,1.62f,out _,out _))return false;
                    if(item.Outline==null&&item.Kind==Kind.Tree&&
                        (item.Position-(from+direction*Mathf.Clamp(Vector2.Dot(item.Position-from,direction),0,run))).sqrMagnitude<2.8f)
                        return false;
                }
                return true;
            }
            float OpeningWaterPenalty(CitySegment segment)
            {
                Vector2 from=segment.Road.OneWay<0?segment.B:segment.A;
                Vector2 direction=segment.Road.OneWay<0?-segment.Axis:segment.Axis;
                Vector2 near=from+direction*Mathf.Min(segment.Length*.55f,19);
                return (IsRealRoadPassable(near+segment.Side*10)?0:7800)+
                    (IsRealRoadPassable(near-segment.Side*10)?0:7800);
            }
        }

        private void BuildSupplyBays(Vector2 start,System.Func<Vector2,bool> occupied,System.Func<Vector2,bool> openingLane)
        {
            var bays=new List<Vector2>();
            foreach(var lane in realSegments.Where(s=>!s.Road.Bridge&&!s.Road.IsWalkway&&s.Width>=4.6f&&s.Length>=19)
                .OrderBy(s=>((s.A+s.B)*.5f-start).sqrMagnitude).Take(85))
            {
                Vector2 middle=(lane.A+lane.B)*.5f;
                float distance=(middle-start).sqrMagnitude;
                if(distance is <24*24 or >115*115||bays.Any(bay=>(bay-middle).sqrMagnitude<23*23))continue;
                for(int edge=-1;edge<=1;edge+=2)
                {
                    Vector2 bay=middle+lane.Side*edge*(lane.Width*.5f+1.55f);
                    if(!HasRoom(bay-4.8f*lane.Axis)||!HasRoom(bay)||!HasRoom(bay+4.8f*lane.Axis))continue;
                    float yaw=Mathf.Atan2(-lane.Axis.x,lane.Axis.y)*Mathf.Rad2Deg;
                    Strip(ground,bay-6.7f*lane.Axis,bay+6.7f*lane.Axis,2.32f,.052f,Appearance.Stone*.79f,CityFinish.Slabs);
                    Strip(ground,bay-6.2f*lane.Axis,bay+6.2f*lane.Axis,.103f,.056f,ToyPalette.Orange*.92f);
                    Add(Kind.Sign,bay-4.8f*lane.Axis);
                    Add(Kind.Crate,bay);
                    Add(bays.Count%2==0?Kind.Handcart:Kind.Vendor,bay+4.8f*lane.Axis);
                    bays.Add(middle);
                    break;

                    bool HasRoom(Vector2 at)=>RealCity.Near(at,-4)&&!occupied(at)&&!openingLane(at)&&
                        IsRealRoadPassable(at)&&!IsOnGroundTrack(at)&&!realStreetFurniture.Contains(StreetCell(at))&&
                        !InsideStreetCorridor(at,.42f,true)&&
                        !occupied(at+lane.Side*edge*.80f)&&!occupied(at+lane.Axis*.80f)&&!occupied(at-lane.Axis*.80f)&&
                        IsRealRoadPassable(at+lane.Side*edge*.86f);
                    void Add(Kind kind,Vector2 at)
                    {
                        realStreetFurniture.Add(StreetCell(at));
                        Place(kind,at.x,at.y,yaw);
                    }
                }
                if(bays.Count>=4)return;
            }
        }

        private void Register(long node,CitySegment segment)
        {
            if(node==0)return;
            if(!realJunctions.TryGetValue(node,out var members))realJunctions[node]=members=new List<CitySegment>();
            members.Add(segment);
        }
        internal bool IsRealRoadPassable(Vector2 at)
        {
            foreach(var body in realWaterways)
            {
                if(!body.bounds.Contains(XYZ(at))||!RealCity.Inside(body.shape.Rim,at)||
                    body.shape.Holes.Any(hole=>RealCity.Inside(hole,at)))continue;
                foreach(var bridge in realBridges)
                {
                    float along=Vector2.Dot(at-bridge.A,bridge.Axis);
                    float off=Mathf.Abs(Vector2.Dot(at-bridge.A,bridge.Side));
                    if(along>-1.12f&&along<bridge.Length+1.12f&&off<bridge.Width*.5f+1.1f)return true;
                }
                return false;
            }
            return true;
        }

        internal Vector2 SlideAlongBank(Vector2 from,Vector2 attempted)
        {
            Vector2 tangent=Vector2.zero;
            float nearest=float.PositiveInfinity;
            foreach(var body in realWaterways)
            {
                if(!body.bounds.Contains(XYZ(attempted))||!RealCity.Inside(body.shape.Rim,attempted)||
                    body.shape.Holes.Any(hole=>RealCity.Inside(hole,attempted)))continue;
                Edge(body.shape.Rim);
                foreach(var hole in body.shape.Holes)Edge(hole);
            }
            Vector2 along=tangent*Vector2.Dot(attempted-from,tangent)*.86f;
            return along.sqrMagnitude>.000001f&&IsRealRoadPassable(from+along)?from+along:from;

            void Edge(Vector2[] rim)
            {
                for(int i=0,j=rim.Length-1;i<rim.Length;j=i++)
                {
                    Vector2 axis=(rim[i]-rim[j]).normalized;
                    if(axis==Vector2.zero)continue;
                    float distance=Driving.SegmentDistanceSquared(from,rim[j],rim[i]);
                    if(distance>=nearest)continue;
                    nearest=distance;
                    tangent=axis;
                }
            }
        }
        private static Vector2Int StreetCell(Vector2 at)=>new(Mathf.FloorToInt(at.x/3.1f),Mathf.FloorToInt(at.y/3.1f));

        private void PaintRealStreet(CitySegment segment)
        {
            if(DetailedStreets)
            {
                PaintDetailedStreet(segment);
                return;
            }
            var road=segment.Road;
            Vector2 a=segment.A,b=segment.B,d=segment.Axis,s=segment.Side;
            float width=segment.Width;
            if(road.Bridge)
            {
                Color stone=new Color32(148,141,137,255);
                Strip(ground,a,b,width+1.1f,.051f,stone);
                for(int edge=-1;edge<=1;edge+=2)
                {
                    Vector2 rail=segment.Side*(width*.5f+.28f)*edge;
                    ground.Wire(XYZ(a+rail,.40f),XYZ(b+rail,.40f),.24f,stone*1.12f);
                    Face(ground,a+rail,b+rail,.007f,.40f,stone*.75f);
                }
            }
            if(road.IsWalkway)
            {
                Strip(ground,a,b,width,road.Bridge?.055f:.037f,RealPaving*(road.Type=="steps"?.77f:.87f));
                return;
            }
            Strip(ground,a,b,width+2.6f,.039f,RealPaving*.77f);
            Strip(ground,a,b,width+1.4f,.043f,RealPaving);
            Strip(ground,a,b,width+.37f,.052f,RealPaving*.75f);
            Strip(ground,a,b,width,.056f,RealRoad);
            if(segment.Length<5)return;
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 shoulder=s*(side*(width*.5f-.18f));
                Strip(ground,a+d*.6f+shoulder,b-d*.6f+shoulder,.075f,.061f,RealWhite*.73f);
                shoulder=s*(side*(width*.5f+.85f));
                for(float i=2.5f;i<segment.Length-1;i+=2.6f)
                    Strip(ground,a+d*i+shoulder-s*.29f,a+d*i+shoulder+s*.29f,.041f,.047f,RealPaving*.64f);
            }
            if(road.OneWay!=0||width<5.5f)return;
            for(float offset=2;offset<segment.Length-2;offset+=5.6f)
                Strip(ground,a+d*offset,a+d*Mathf.Min(segment.Length-1.2f,offset+2.3f),.12f,.061f,
                    road.Width>=10&&RealMap.Japanese?new Color32(213,176,108,255):RealWhite*.88f);
        }

        private void PaintPlaza(RealCity.Shape shape)
        {
            Color color=new Color32(168,157,140,255);
            bool roadArea=RealCity.Get(shape.Tags,"area:highway") is "service" or "residential" or "parking";
            var finish=MapAppearance.RoadTag(RealCity.Get(shape.Tags,"surface"),!roadArea);
            if(finish==CityFinish.Plain)finish=roadArea?CityFinish.Asphalt:CityFinish.Slabs;
            FlatArea(ground,shape.Rim,shape.Holes,.024f,DetailedStreets?Appearance.RoadColor(finish):color,
                DetailedStreets?finish:CityFinish.Plain);
            if(DetailedStreets)return;
            if(shape.Area<45||shape.Area>6000)return;
            var bounds=RealBounds(shape.Rim);
            for(float z=Mathf.Max(-404,bounds.min.z)+.9f;z<Mathf.Min(404,bounds.max.z)-.8f;z+=.96f)
                for(float x=Mathf.Max(-404,bounds.min.x)+1;x<Mathf.Min(404,bounds.max.x)-1;x+=2.55f)
                {
                    Vector2 a=new(x,z),b=new(x+1.95f,z+.09f);
                    bool At(Vector2 p)=>RealCity.Inside(shape.Rim,p)&&!shape.Holes.Any(hole=>RealCity.Inside(hole,p));
                    if(At(a)&&At(b))Strip(ground,a,b,.046f,.027f,color*.90f);
                }
        }

        private void PaintSurfaceParking(RealCity.Shape shape)
        {
            var finish=MapAppearance.RoadTag(RealCity.Get(shape.Tags,"surface"),false);
            if(finish==CityFinish.Plain)finish=CityFinish.Asphalt;
            FlatArea(ground,shape.Rim,shape.Holes,.019f,Appearance.RoadColor(finish)*.91f,finish);
            if(shape.Area is <40 or >18000)return;
            var rim=shape.Rim;
            int side=0;
            for(int i=1;i<rim.Length;i++)
                if((rim[(i+1)%rim.Length]-rim[i]).sqrMagnitude>(rim[(side+1)%rim.Length]-rim[side]).sqrMagnitude)side=i;
            Vector2 a=rim[side],b=rim[(side+1)%rim.Length],axis=(b-a).normalized;
            Vector2 inward=new Vector2(-axis.y,axis.x)*Mathf.Sign(RealCity.Area(rim));
            float length=Mathf.Min(78,Vector2.Distance(a,b));
            int salt=StableVariant(shape.Id);
            for(float offset=1.9f;offset<length-1.8f;offset+=2.62f)
            {
                Vector2 at=a+axis*offset+inward*.66f,tip=at+inward*4.35f;
                if(!Inside(at)||!Inside(tip))continue;
                Strip(ground,at,tip,.10f,.023f,RealWhite*.76f);
                if((salt++%4 is 0 or 2)&&Inside(at+axis*1.28f+inward*2.1f))
                    parkingStalls.Add((at+axis*1.28f+inward*2.1f,inward));
            }
            bool Inside(Vector2 p)=>RealCity.Near(p,-3)&&RealCity.Inside(rim,p)&&
                !shape.Holes.Any(hole=>RealCity.Inside(hole,p));
        }

        private static void Strip(Forms forms,Vector2 a,Vector2 b,float width,float y,Color color,
            CityFinish finish=CityFinish.Plain)
        {
            Vector2 axis=(b-a).normalized;
            Vector2 side=new Vector2(axis.y,-axis.x)*(width*.5f);
            forms.Quad(XYZ(a-side,y),XYZ(b-side,y),XYZ(b+side,y),XYZ(a+side,y),color,finish,XYZ(axis));
        }
        private static void Disc(Forms forms,Vector2 center,float radius,float y,Color color,int sides,
            CityFinish finish=CityFinish.Plain)
        {
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
                forms.Triangle(XYZ(center,y),XYZ(center+radius*new Vector2(Mathf.Sin(a),Mathf.Cos(a)),y),
                    XYZ(center+radius*new Vector2(Mathf.Sin(b),Mathf.Cos(b)),y),color,finish);
            }
        }
        private static void EdgeLine(Forms forms,Vector2[] ring,float y,float width,Color color)
        {
            for(int i=0;i<ring.Length;i++)
            {
                Vector2 a=ring[i],b=ring[(i+1)%ring.Length];
                if(RealCity.Near((a+b)*.5f,Vector2.Distance(a,b)*.5f+35))Strip(forms,a,b,width,y,color);
            }
        }

        private static void FlatArea(Forms forms,Vector2[] rim,Vector2[][] holes,float y,Color color,
            CityFinish finish=CityFinish.Plain)
        {
            const float limit=465;
            var rings=new List<Vector2[]>{rim};
            rings.AddRange(holes);
            var heights=rings.SelectMany(ring=>ring.Select(p=>p.y)).Where(z=>z>-limit&&z<limit)
                .Append(-limit).Append(limit).Distinct().OrderBy(z=>z).ToArray();
            var crossings=new List<(float mid,float start,float end)>();
            for(int j=1;j<heights.Length;j++)
            {
                float z0=heights[j-1],z1=heights[j],mid=(z0+z1)*.5f;
                if(z1-z0<.002f)continue;
                crossings.Clear();
                foreach(var ring in rings)
                    for(int i=0,k=ring.Length-1;i<ring.Length;k=i++)
                    {
                        Vector2 a=ring[k],b=ring[i];
                        if((a.y>mid)==(b.y>mid))continue;
                        float slope=(b.x-a.x)/(b.y-a.y);
                        crossings.Add((a.x+(mid-a.y)*slope,a.x+(z0-a.y)*slope,a.x+(z1-a.y)*slope));
                    }
                crossings.Sort((a,b)=>a.mid.CompareTo(b.mid));
                for(int i=1;i<crossings.Count;i+=2)
                {
                    var left=crossings[i-1];var right=crossings[i];
                    if(right.mid<-limit||left.mid>limit)continue;
                    forms.Quad(new Vector3(Mathf.Max(-limit,left.start),y,z0),new Vector3(Mathf.Max(-limit,left.end),y,z1),
                        new Vector3(Mathf.Min(limit,right.end),y,z1),new Vector3(Mathf.Min(limit,right.start),y,z0),color,finish);
                }
            }
        }

        private void AddWaterShimmer(RealCity.Shape shape)
        {
            var bounds=RealBounds(shape.Rim);
            for(int i=0;i<Mathf.Min(shape.Area/58,190);i++)
            {
                Vector2 at=new(Next(Mathf.Max(-420,bounds.min.x),Mathf.Min(420,bounds.max.x)),
                    Next(Mathf.Max(-420,bounds.min.z),Mathf.Min(420,bounds.max.z)));
                if(RealCity.Inside(shape.Rim,at)&&!shape.Holes.Any(h=>RealCity.Inside(h,at)))
                    Strip(ground,at,at+new Vector2(Next(.7f,3.8f),.16f),Next(.08f,.21f),.021f,RealWater*Next(1.05f,1.34f));
            }
        }
        private void StreetLamp(Vector2 at,Vector2 arm)
        {
            Vector2 head=at+arm*1.22f;
            ground.MoldedBox(at.x,.13f,at.y,.43f,.26f,.43f,.073f,RealMetal*.84f);
            ground.Drum(at.x,at.y,0,5.1f,.081f,.052f,RealMetal,7);
            ground.Wire(XYZ(at,5.03f),XYZ(head,5.18f),.115f,RealMetal);
            ground.MoldedBox(head.x,5.15f,head.y,.63f,.22f,.43f,.052f,ToyPalette.Navy);
            ground.Box(head.x,5.034f,head.y,.48f,.044f,.32f,RealLight);
            for(int i=0;i<16;i++)
            {
                float aa=i*Mathf.PI/8,bb=(i+1)*Mathf.PI/8;
                illumination.TriangleFade(XYZ(head,.084f),XYZ(head+new Vector2(Mathf.Sin(aa),Mathf.Cos(aa))*5.5f,.084f),
                    XYZ(head+new Vector2(Mathf.Sin(bb),Mathf.Cos(bb))*5.5f,.084f),new Color(.95f,.62f,.27f,.28f));
            }
        }
        private enum StreetAmenity { Postbox, Planter, Rack, Bin, Bench, BusStop, Meter, Phone, Lockers, Utility }

        private void RealStreetFixture(int variant,Vector2 at,CitySegment street,float walk)
        {
            float yaw=Mathf.Atan2(-street.Axis.x,street.Axis.y)*Mathf.Rad2Deg;
            if(variant>=16&&variant%3!=0)
            {
                StreetAmenity kit=variant switch
                {
                    16=>StreetAmenity.Bench,
                    19=>StreetAmenity.Utility,
                    22 when walk>=1.5f=>StreetAmenity.Phone,
                    23 when walk>=1.12f&&!street.Road.IsWalkway=>StreetAmenity.Meter,
                    26 when walk>=1.65f=>StreetAmenity.Lockers,
                    _=>(StreetAmenity)(variant%4)
                };
                BuildStreetAmenity(kit,at,yaw);
                return;
            }
            switch(variant%8)
            {
                case 0: TownProp(0,at,0);return;
                case 1: Place(Kind.Cone,at.x,at.y,yaw);return;
                case 2: TownProp(2,at,0);return;
                case 3: TownProp(3,at,0);return;
                case 4: TownProp(4,at,0);return;
            }
            var model=new Forms();
            Color color=variant%8==5?new Color32(143,99,76,255):ShopColors[variant%5];
            var half=new Vector2(.66f,.39f);
            if(variant%8==5)
            {
                for(int end=-1;end<=1;end+=2)model.Box(end*.55f,.25f,0,.12f,.5f,.53f,RealMetal);
                for(int slat=0;slat<4;slat++)model.Box(0,.49f,-.24f+slat*.145f,1.48f,.085f,.121f,color);
                for(int slat=0;slat<3;slat++)model.Box(0,.69f+slat*.117f,.28f,1.48f,.088f,.081f,color*1.11f);
            }
            else if(variant%8==6)
            {
                model.MoldedBox(0,.49f,0,1.31f,.98f,.64f,.081f,RealMetal*1.05f);
                model.MoldedBox(0,.91f,0,1.42f,.14f,.70f,.047f,color*1.11f);
                model.Box(0,.61f,-.335f,1.12f,.28f,.045f,color);
                model.Box(.45f,.44f,-.354f,.13f,.19f,.032f,RealWhite);
                model.Box(-.21f,.64f,-.357f,.48f,.051f,.041f,RealMetal*.58f);
            }
            else
            {
                model.Box(0,.64f,0,.12f,1.28f,.12f,RealMetal);
                model.MoldedBox(0,1.43f,0,1.26f,.49f,.17f,.041f,color);
                model.Box(0,1.43f,-.10f,1.12f,.39f,.058f,RealMetal*.72f);
            }
            var item=AddTown(Kind.Sign,at,half,1.76f,1,color,model);
            item.Angle=yaw;
            item.Model.transform.rotation=Quaternion.Euler(0,-yaw,0);
            if(variant%8==7)
            {
                string name=street.Road.Name;
                if(name.Length>12)name=name[..12];
                if(name!="")Letter(item.Model.transform,name,new Vector3(0,1.43f,-.15f),Quaternion.identity,
                    Mathf.Min(.087f,.21f/name.Length),RealWhite);
            }
        }

        private void BuildStreetAmenity(StreetAmenity type,Vector2 at,float yaw,string label="")
        {
            var form=new Forms();
            bool japanese=RealMap?.Japanese??true;
            Color stone=Appearance?.Stone??ToyPalette.Pavement;
            Color bright=type==StreetAmenity.Postbox?(japanese?ToyPalette.Red:ToyPalette.Teal):
                type==StreetAmenity.Planter?ToyPalette.Moss:RealMetal;
            var half=new Vector2(.59f,.41f);
            float height=1.35f;
            if(type==StreetAmenity.Postbox)
            {
                form.MoldedBox(0,.86f,0,.79f,.85f,.58f,.089f,bright);
                form.Box(0,.58f,0,.24f,1.16f,.24f,bright*.76f);
                form.Box(0,1.06f,-.31f,.49f,.08f,.088f,ToyPalette.Navy);
                form.Box(0,.91f,-.315f,.23f,.10f,.045f,RealWhite);
            }
            else if(type==StreetAmenity.Planter)
            {
                height=.94f;
                form.MoldedBox(0,.25f,0,1.19f,.48f,.72f,.09f,stone*.86f);
                for(int i=-1;i<=1;i++)
                {
                    form.MoldedBox(i*.31f,.59f,0,.41f,.37f,.56f,.103f,bright*(1+i*.09f));
                    form.Peg(i*.31f,.14f,.78f,.107f,WindowFlowers[i+1]);
                }
            }
            else if(type==StreetAmenity.Rack)
            {
                height=.82f;
                for(int rack=-1;rack<=1;rack++)
                {
                    float x=rack*.34f;
                    form.Wire(new Vector3(x,.03f,-.28f),new Vector3(x,.73f,-.28f),.071f,bright);
                    form.Wire(new Vector3(x,.73f,-.28f),new Vector3(x,.73f,.28f),.071f,bright);
                    form.Wire(new Vector3(x,.73f,.28f),new Vector3(x,.03f,.28f),.071f,bright);
                }
            }
            else if(type==StreetAmenity.Bin)
            {
                height=1.21f;
                form.MoldedBox(0,.51f,0,.66f,.94f,.67f,.08f,bright);
                form.MoldedBox(0,1.00f,0,.72f,.14f,.74f,.05f,ToyPalette.Teal);
                form.Box(0,.86f,-.35f,.38f,.089f,.05f,ToyPalette.Navy);
                form.Box(0,.48f,-.35f,.19f,.21f,.025f,RealWhite);
            }
            else if(type==StreetAmenity.Bench)
            {
                height=.84f;
                bright=new Color32(145,104,76,255);
                for(int end=-1;end<=1;end+=2)form.MoldedBox(end*.47f,.21f,0,.13f,.41f,.48f,.033f,RealMetal);
                for(int slat=0;slat<4;slat++)form.Box(0,.46f,-.21f+slat*.126f,1.25f,.078f,.104f,bright);
                for(int slat=0;slat<3;slat++)form.Box(0,.60f+slat*.106f,.23f,1.25f,.079f,.086f,bright*1.07f);
            }
            else if(type==StreetAmenity.BusStop)
            {
                height=2.59f;
                bright=ToyPalette.Teal;
                form.MoldedBox(0,.08f,0,.49f,.16f,.45f,.052f,RealMetal);
                form.Drum(0,0,.14f,2.31f,.074f,.063f,RealMetal,8);
                form.MoldedBox(0,2.22f,0,.89f,.54f,.18f,.04f,bright);
                form.MoldedBox(0,1.36f,0,.63f,.51f,.12f,.032f,RealWhite);
                for(int stripe=0;stripe<3;stripe++)form.Box(0,1.18f+stripe*.105f,-.068f,.43f,.027f,.018f,RealMetal);
            }
            else if(type==StreetAmenity.Meter)
            {
                height=1.48f;half=new Vector2(.23f,.24f);bright=new Color32(73,119,150,255);
                form.MoldedBox(0,.51f,0,.23f,1.02f,.27f,.038f,RealMetal);
                form.MoldedBox(0,1.19f,0,.44f,.54f,.41f,.054f,bright);
                form.Box(0,1.28f,-.221f,.31f,.17f,.032f,ToyPalette.Navy);
                form.Box(0,1.32f,-.243f,.21f,.055f,.018f,ToyPalette.Teal*1.3f);
                form.Box(0,1.10f,-.22f,.25f,.061f,.029f,ToyPalette.Cream);
                form.Box(0,1.474f,0,.32f,.037f,.29f,ToyPalette.Navy);
            }
            else if(type==StreetAmenity.Phone)
            {
                height=2.35f;half=new Vector2(.48f,.41f);bright=japanese?ToyPalette.Teal:ToyPalette.Red;
                form.MoldedBox(0,.12f,0,.92f,.23f,.68f,.052f,stone);
                form.MoldedBox(0,2.19f,0,1.01f,.30f,.83f,.073f,bright);
                form.Box(0,1.21f,.303f,.84f,1.96f,.072f,ToyPalette.Glass,CityFinish.Glass);
                for(int side=-1;side<=1;side+=2)
                {
                    form.Box(side*.416f,1.17f,.23f,.085f,2.10f,.125f,bright);
                    form.Box(side*.416f,1.17f,-.29f,.085f,2.10f,.125f,bright);
                    form.Box(side*.418f,1.19f,-.03f,.05f,1.79f,.53f,ToyPalette.Glass*1.17f,CityFinish.Glass);
                }
                form.MoldedBox(0,1.30f,.18f,.45f,.57f,.27f,.035f,ToyPalette.Navy);
                form.Box(-.13f,1.34f,.019f,.092f,.37f,.07f,ToyPalette.Cream);
                form.Box(0,2.195f,-.431f,.78f,.14f,.049f,ToyPalette.Cream);
            }
            else if(type==StreetAmenity.Lockers)
            {
                height=1.83f;half=new Vector2(.65f,.30f);bright=ToyPalette.Orange;
                form.MoldedBox(0,.94f,0,1.26f,1.73f,.53f,.072f,ToyPalette.Navy);
                for(int row=0;row<4;row++)
                    for(int column=0;column<3;column++)
                    {
                        float x=(column-1)*.369f,y=.36f+row*.316f;
                        form.Box(x,y,-.282f,.338f,.279f,.055f,column==1&&row==2?ToyPalette.Glass:bright*(.83f+row*.065f));
                        form.Box(x+.101f,y,-.315f,.073f,.03f,.020f,ToyPalette.Cream);
                    }
                form.MoldedBox(0,1.74f,0,1.31f,.16f,.60f,.047f,bright);
            }
            else
            {
                height=1.06f;half=new Vector2(.53f,.28f);bright=new Color32(102,132,118,255);
                form.MoldedBox(0,.55f,0,1.04f,.97f,.53f,.066f,bright);
                for(int panel=-1;panel<=1;panel+=2)
                {
                    form.Box(panel*.246f,.54f,-.276f,.43f,.82f,.038f,bright*.77f);
                    for(int vent=0;vent<4;vent++)
                        form.Box(panel*.246f,.52f+vent*.085f,-.303f,.272f,.026f,.037f,ToyPalette.Navy);
                }
                form.Box(-.11f,.32f,-.310f,.13f,.09f,.026f,ToyPalette.Orange);
            }
            var target=AddTown(Kind.Sign,at,half,height,1,bright,form);
            target.Model.name=type.ToString();
            target.Angle=yaw;
            target.Model.transform.rotation=Quaternion.Euler(0,-yaw,0);
            if(type==StreetAmenity.BusStop)Letter(target.Model.transform,label.Length==0?(japanese?"バス":"BUS"):label[..Mathf.Min(label.Length,10)],
                new Vector3(0,2.23f,-.106f),Quaternion.identity,.051f,RealWhite);
            if(type==StreetAmenity.Phone)Letter(target.Model.transform,japanese?"電話":"TEL",
                new Vector3(0,2.195f,-.466f),Quaternion.identity,.048f,ToyPalette.Navy);
            CastStreetShadow(target.Model);
        }
        private static Bounds RealBounds(Vector2[] points)
        {
            var bounds=new Bounds(XYZ(points[0]),Vector3.zero);
            foreach(Vector2 p in points)bounds.Encapsulate(XYZ(p));
            return bounds;
        }
    }
}
