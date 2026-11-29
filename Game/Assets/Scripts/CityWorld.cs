using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace WreckRewind
{
    [Serializable] internal sealed class CitySnapshot { public float size; public MapRoad[] roads; public MapBuilding[] buildings; }
    [Serializable] internal sealed class MapRoad { public float width; public float[] points; }
    [Serializable] internal sealed class MapBuilding { public string id; public float height; public float[] points; }

    internal sealed partial class CityWorld : IDisposable
    {
        private static readonly Dictionary<string, CitySnapshot> Snapshots = new();
        public static readonly Color Cyan = new Color(.04f,.95f,1.28f);
        public static readonly Color Amber = new Color(1.37f,.52f,.08f);
        public static readonly Color Yellow = StreetPalette.Ochre;
        public static readonly Color Rubber = new Color32(31,33,52,255);
        public static readonly Color Glass = new Color32(40,58,78,255);
        private static readonly Color Road = StreetPalette.Asphalt;
        private static readonly Color Curb = StreetPalette.Pavement;
        private static readonly Color Stripe = StreetPalette.Ivory;
        private static readonly Color Soil = StreetPalette.Olive * .69f;
        private static readonly Color LitWindow = StreetPalette.Lamp;
        private static readonly string[] ShopNames = { "青果", "たばこ", "食料品", "雑貨", "電器" };
        private readonly System.Random random;
        private readonly List<Mesh> meshes = new();
        public readonly List<Target> Targets = new();
        public readonly GameObject Root;
        public Transform Car { get; private set; }
        public Transform Blade { get; private set; }
        public Transform TrailLeft { get; private set; }
        public Transform TrailRight { get; private set; }
        public MeshRenderer Headlights { get; private set; }
        public Vector2 Start { get; private set; }
        public Vector2 Heading { get; private set; }
        public readonly Vector2 DemoStart;
        public Target OpeningRoadSign { get; private set; }
        public Target OpeningVendor { get; private set; }
        public readonly District District;
        public readonly DistrictPlan Plan;
        public readonly SurveyRoad Survey;
        public readonly List<Target> SurveyCargo=new();
        public Vector2 WorksiteEntry => lab?new Vector2(0,8):Plan.Entry;
        public Vector2 WorksiteDirection => lab?Vector2.up:Plan.Heading;
        private readonly Forms ground = new();
        private readonly Forms illumination = new();
        private readonly Material material;
        private readonly Material streetMaterial;
        internal readonly MapAppearance Appearance;
        internal readonly Light StreetSun;
        private bool DetailedStreets=>streetMaterial!=null;
        private readonly Font lettering;
        private readonly Material worldLettering;
        private readonly bool lab;
        private readonly int challenge;
        private int nextId;

        public CityWorld(District district, int challenge, bool lab, Material material, Material light = null,bool openTown=false,
            RealCity realMap=null,bool deferRealTown=false)
        {
            District=district; this.challenge=challenge; this.lab=lab; this.material=material;
            RealMap=realMap;
            Plan=new DistrictPlan(district.Layout);
            Survey=lab||openTown?null:SurveyRoad.Load(district.Map);
            lettering=StreetPalette.LoadJapanese();
            var letteringShader=Resources.Load<Shader>("WorldLettering");
            if(letteringShader!=null)
            {
                worldLettering=new Material(letteringShader){name="World lettering"};
                UpdateLetteringAtlas(lettering);
                Font.textureRebuilt+=UpdateLetteringAtlas;
            }
            random=new System.Random(1419 + district.Layout * 59);
            Root=new GameObject("District • "+district.Name);
            if(realMap!=null)Appearance=new MapAppearance(realMap);
            if(openTown)
            {
                var shader=Resources.Load<Shader>("RealTownSurface");
                if(shader!=null&&shader.isSupported)
                {
                    streetMaterial=new Material(shader){name="Molded street kit"};
                    streetMaterial.SetFloat("_Warmth",Appearance?.Dry==true?.49f:Appearance?.Warm==true?.46f:.74f);
                    StreetSun=BuildStreetSun();
                }
            }
            Start=To(new Vector2(0,openTown?-342:-52));
            DemoStart=To(new Vector2(0,-1));
            Heading=Driving.Rotate(Vector2.up,district.Rotation);
            if(realMap!=null)
            {
                if(deferRealTown)
                {
                    Root.SetActive(false);
                    return;
                }
                foreach(var step in BuildRealTown()) { }
            }
            else if(openTown){BuildOpenTown();BuildShiomiLife();}
            else
            {
                ground.Box(0,-.20f,0,518,.4f,518,Soil);
                LoadMap();
                BuildCourse();
                if(Survey!=null)
                {
                    BuildSurveyRoad();
                    BuildFrontages();
                }
                BuildSpreadYard();
                if(!lab)BuildNorthWorksite();
            }
            FinishGeometry(light);
        }

        internal IEnumerable<object> PrepareRealTown(Material light)
        {
            foreach(var step in BuildRealTown())yield return step;
            FinishGeometry(light);
        }

        private void FinishGeometry(Material light)
        {
            Attach("Street surface",ground,Root.transform);
            if(light!=null) Attach("Streetlight glow",illumination,Root.transform).GetComponent<MeshRenderer>().sharedMaterial=light;
            Car=new GameObject("D-01 Demolition loader").transform;
            Car.SetParent(Root.transform,false);
            var body=new Forms();
            var wedge=new Forms();
            BuildToyLoader(body,wedge);
            CastStreetShadow(Attach("D-01 molded chassis",body,Car));
            Blade=Attach("Blade",wedge,Car).transform;
            CastStreetShadow(Blade.gameObject);
            Blade.localPosition=new Vector3(0,0,1.32f);
            TrailLeft=Anchor("Left trail",Car,new Vector3(-.86f,.18f,-1.9f));
            TrailRight=Anchor("Right trail",Car,new Vector3(.86f,.18f,-1.9f));
            if(light!=null)
            {
                var beams=new Forms();
                for(int lamp=-1;lamp<=1;lamp+=2)
                {
                    Vector3 origin=new(lamp*.83f,0,3.28f);
                    for(int point=0;point<15;point++)
                    {
                        Vector3 Edge(float angle)
                        {
                            float depth=Mathf.Cos(angle);
                            return origin+new Vector3(Mathf.Sin(angle)*(1.62f+.71f*depth),0,
                                depth*(depth>0?7.1f:1.43f));
                        }
                        float a=point*Mathf.PI*2/15,b=(point+1)*Mathf.PI*2/15;
                        beams.TriangleFade(origin,Edge(a),Edge(b),new Color(.81f,.70f,.56f,.36f));
                    }
                }
                Headlights=Attach("Headlights on pavement",beams,Root.transform).GetComponent<MeshRenderer>();
                Headlights.sharedMaterial=light;
            }
            BuildStreetSight(light);
        }

        public Vector2 To(Vector2 local) => Driving.Rotate(local,District.Rotation);
        public Vector2 From(Vector2 world) => Driving.Rotate(world,-District.Rotation);
        public static Vector3 XYZ(Vector2 v,float y=0) => new(v.x,y,v.y);

        private static Transform Anchor(string name,Transform parent,Vector3 offset)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=offset;return t;
        }

        private GameObject Attach(string name,Forms forms,Transform parent)
        {
            var mesh=forms.Bake(name,DetailedStreets);
            meshes.Add(mesh);
            var item=new GameObject(name);
            item.transform.SetParent(parent,false);
            item.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=streetMaterial??material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return item;
        }

        private void LoadMap()
        {
            if(!Snapshots.TryGetValue(District.Map,out var snapshot))
            {
                TextAsset data=Resources.Load<TextAsset>("Maps/"+District.Map);
                if(data==null) return;
                snapshot=JsonUtility.FromJson<CitySnapshot>(data.text);
                Snapshots.Add(District.Map,snapshot);
            }
            foreach (var road in snapshot.roads)
            {
                for (int i=2;i<road.points.Length;i+=2)
                {
                    Vector2 a=new(road.points[i-2],road.points[i-1]), b=new(road.points[i],road.points[i+1]);
                    if (!InCore(From((a+b)*.5f),6))
                    {
                        DrawRoad(a,b,road.width,false);
                        if(Survey!=null) surveySideStreets.Add((From(a),From(b),road.width*.5f+.72f));
                    }
                }
            }
            foreach(var building in snapshot.buildings)
            {
                var bounds=new Bounds();
                bool first=true;
                var points=new Vector2[building.points.Length/2];
                for(int i=0;i<points.Length;i++)
                {
                    var p=new Vector2(building.points[i*2],building.points[i*2+1]);
                    points[i]=p;
                    if(first) {bounds=new Bounds(XYZ(p),Vector3.zero);first=false;}
                    else bounds.Encapsulate(XYZ(p));
                }
                Vector2 center=new(bounds.center.x,bounds.center.z);
                if(InCore(From(center),Mathf.Min(17,bounds.extents.magnitude)) || bounds.size.x>100 || bounds.size.z>100 ||
                   bounds.size.x<2 || bounds.size.z<2) continue;
                if(SurveyClearance(From(center),Mathf.Min(11,bounds.extents.magnitude)))
                {
                    PreservePlacementOrder();
                    continue;
                }
                var outline=BuildingOutline.Create(points);
                if(outline==null)
                {
                    PreservePlacementOrder();
                    continue;
                }
                var kind=building.height>10 || bounds.size.x>14 ? Kind.Block : Kind.House;
                float height=building.height>1 ? Mathf.Clamp(building.height,3,22) : kind==Kind.Block ? 8f : 4.6f;
                Add(kind,center,new Vector2(bounds.extents.x,bounds.extents.z),height,0,outline);
            }
        }

        private static bool InCore(Vector2 p,float extra) =>
            p.x>-61-extra && p.x<61+extra && p.y>-65-extra && p.y<118+extra;

        private bool SurveyClearance(Vector2 center,float margin)
        {
            if(Survey==null)return false;
            float approach= Mathf.Sign(Survey.Entrance.x)*center.x;
            bool feeder=approach>=-margin&&approach<=Mathf.Abs(Survey.Entrance.x)+margin&&
                Mathf.Abs(center.y-Plan.Crossing)<2.75f+margin;
            return feeder||Survey.Within(center,Survey.Width*.50f+margin);
        }

        private void PreservePlacementOrder()
        {
            nextId++;
            Next(.88f,1.09f);
        }

        private void DrawRoad(Vector2 a,Vector2 b,float width,bool authored)
        {
            float length=Vector2.Distance(a,b);
            if(length<.4f) return;
            Vector2 dir=(b-a)/length, side=new(-dir.y,dir.x);
            if(DetailedStreets)
            {
                float top=.029f+(Mathf.Abs(dir.x)>.8f?.0025f:0);
                Strip(ground,a,b,width+(authored?3.10f:1.30f),top-.009f,ToyPalette.Pavement*.89f,CityFinish.Slabs);
                Strip(ground,a,b,width+.21f,top-.003f,ToyPalette.Navy*.78f);
                Strip(ground,a,b,width,top,ToyPalette.Road,CityFinish.Asphalt);
            }
            else
            {
                Strip(a,b,side,width+(authored?2.7f:1.1f),.017f,Curb*.67f);
                Strip(a,b,side,width,.027f,Road);
            }
            if(width<5f) return;
            if (authored)
            {
                Strip(a+side*(width*.46f),b+side*(width*.46f),side,.125f,.036f,Stripe*.83f);
                Strip(a-side*(width*.46f),b-side*(width*.46f),side,.125f,.036f,Stripe*.83f);
                PaveEdges(a,b,side,width);
            }
            for(float z=1;z<length-2;z+=7f)
                Strip(a+dir*z,a+dir*(z+2.4f),side,.16f,.048f,authored? new Color32(214,161,65,255):Stripe*.65f);
        }

        private void PaveEdges(Vector2 a,Vector2 b,Vector2 side,float width)
        {
            float length=Vector2.Distance(a,b);
            Vector2 dir=(b-a)/length;
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 edge=side*sign*(width*.5f+.67f);
                if(DetailedStreets)
                    Strip(ground,a+edge,b+edge,1.18f,.038f,ToyPalette.Pavement,CityFinish.Slabs);
                else Strip(a+edge,b+edge,side,1.14f,.030f,Curb*.91f);
                if(!DetailedStreets)
                    for(float d=1f;d<length-1f;d+=1.65f)
                    {
                        Vector2 point=a+edge+dir*d;
                        Strip(point-dir*.034f,point+dir*.034f,side,1.12f,.032f,Road*.80f);
                    }
                for(float d=7f;d<length-2;d+=18f)
                {
                    Vector2 drain=a+side*sign*(width*.5f-.17f)+dir*d;
                    Strip(drain-dir*.53f,drain+dir*.53f,side,.37f,.052f,StreetPalette.Ink);
                    for(int k=-3;k<=3;k++)
                    {
                        Vector2 bar=drain+dir*k*.13f;
                        Strip(bar-dir*.020f,bar+dir*.020f,side,.34f,.056f,StreetPalette.Steel*.7f);
                    }
                }
            }
        }

        private void Strip(Vector2 a,Vector2 b,Vector2 side,float width,float y,Color color)
        {
            var offset=side*(width*.5f);
            if(Vector2.Dot(offset,new Vector2(b.y-a.y,a.x-b.x))<0)offset=-offset;
            ground.Quad(XYZ(a-offset,y),XYZ(b-offset,y),XYZ(b+offset,y),XYZ(a+offset,y),color);
        }

        private void Crosswalk(Vector2 center,bool vertical)
        {
            var dir=vertical?Vector2.up:Vector2.right;
            var side=new Vector2(-dir.y,dir.x);
            for(int i=-4;i<=4;i++)
            {
                Vector2 start=center+side*i*.78f-dir*1.4f, end=start+dir*2.8f;
                Strip(To(start),To(end),To(side),.41f,.055f,Stripe);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Vector2 foot=center+side*sign*4.5f;
                for(int i=0;i<4;i++)
                {
                    Vector2 tile=foot+dir*(i-1.5f)*.25f;
                    Strip(To(tile-dir*.103f),To(tile+dir*.103f),To(side),.73f,.06f,StreetPalette.Ochre*.77f);
                }
            }
        }

        private void BuildCourse()
        {
            float left=Plan.Left,right=Plan.Right,cross=Plan.Crossing,outer=Plan.Upper;
            DrawRoad(To(new(0,-70)),To(new(0,outer+14)),9,true);
            DrawRoad(To(new(left-16,cross)),To(new(right+16,cross)),8,true);
            DrawRoad(To(new(left,-64)),To(new(left,outer+11)),7,true);
            DrawRoad(To(new(right,-59)),To(new(right,outer+12)),8,true);
            DrawRoad(To(new(left-13,outer)),To(new(right+15,outer)),8,true);
            DrawRoad(To(new(left-10,-54)),To(new(right+15,-54)),6,true);
            DrawRoad(To(new(left,63)),To(new(right,63)),6,true);
            Crosswalk(new Vector2(0,cross-5.3f),true);
            Crosswalk(new Vector2(0,cross+5.3f),true);
            Crosswalk(new Vector2(-5.6f,cross),false);
            Crosswalk(new Vector2(right,cross+5),true);
            Crosswalk(new Vector2(left,outer-5),true);
            RoadLetter("止まれ",new Vector2(2.45f,cross-10),0);
            RoadLetter("徐行",new Vector2(left+1.55f,cross-12),0);

            OpeningRoadSign=Place(Kind.Sign,0,-42,0);
            OpeningVendor=Place(Kind.Vendor,0,-31,0);
            Place(Kind.Sign,0,-24,0);
            Place(Kind.Vendor,0,-16,0);
            Place(Kind.Lamp,0,-8,0);
            PlaceStreetFurniture(left,right,cross,outer);

            foreach(float x in new[]{left,right})
            {
                float entry=x==left?23:27;
                PlaceInLot(Kind.ParkedCar,x,entry,0,new Vector2(1.05f,1.85f));
                PlaceInLot(Kind.Shop,x,entry+11,0,new Vector2(4.0f,2.7f));
                PlaceInLot(Kind.House,x,entry+21,0,new Vector2(4.1f,2.65f));
                PlaceInLot(Kind.Block,x,entry+31,0,new Vector2(4.0f,2.75f));
                int n=0;
                for(float z=-46;z<-10;z+=7.1f)
                    Place(n++%3==2?Kind.Vendor:Kind.Sign,x,z,0);
                Place(Kind.Sign,x,cross+9,0);
                Place(Kind.Lamp,x,cross+16,0);
                Place(Kind.Vendor,x,76,0);
                Place(Kind.Sign,x,84,0);
            }
            Place(Kind.ParkedCar,left+9,outer,90);
            Place(Kind.Shop,left+20,outer,90,new Vector2(3.7f,2.5f));
            Place(Kind.House,left+30,outer,90,new Vector2(4.4f,2.7f));
            Place(Kind.Block,left+40,outer,90,new Vector2(3.8f,2.65f));

            int count=0;
            for(float x=left+6;x<=right-6;x+=7.15f)
            {
                if(Mathf.Abs(x)>5)
                {
                    int shifted=count+challenge;
                    Place(shifted%3==2?Kind.Vendor:Kind.Sign,x,cross,90);
                    Place(shifted%4==3?Kind.ParkedCar:Kind.Sign,x,-54,90);
                    if(shifted%2==0 && !InWorksite(new Vector2(x,63),2.5f)) Place(Kind.Vendor,x,63,90);
                    count++;
                }
            }
            for(int block=0;block<4;block++)
            {
                float z=-45+block*37;
                for(int i=0;i<3;i++)
                {
                    float x=11.3f+i*7.2f;
                    var kind=i%2==1?Kind.House:block%2==0?Kind.Shop:Kind.Block;
                    string shopfront=kind==Kind.Shop?OpeningSign(block,i):null;
                    PlaceInLot(kind,x,z+Next(-3,2),i%2==0?0:90,new Vector2(2.7f,3.6f),shopfront);
                    PlaceInLot(kind,-x,z+Next(-3,2),i%2==1?0:90,new Vector2(2.55f,3.1f),shopfront==null?null:OpeningSign(block,2-i));
                    if(block<3) PlaceInLot(Kind.House,-x,z+12+Next(-2,3),0,new Vector2(2.75f,2.7f));
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<7;i++)
                {
                    float z=-44+i*9.5f;
                    if(Mathf.Abs(z-cross)<6.2f)continue;
                    float x=side*(28+Next(-1.1f,1.1f));
                    PlaceInLot(i%3==0?Kind.Shop:Kind.House,x,z,side==1?90:-90,new Vector2(3.25f,3.0f));
                }
            }
            for(int i=0;i<12;i++)
            {
                float x=i%2==0?-6.7f:6.7f;
                float z=-61+i*13;
                if (z>cross-6 && z<cross+7) continue;
                if (InWorksite(new Vector2(x,z),2.1f)) continue;
                Vector2 baseOfPole=To(new Vector2(x,z));
                ground.Box(baseOfPole.x,2.35f,baseOfPole.y,.13f,4.7f,.13f,new Color32(100,104,115,255));
                ground.Box(baseOfPole.x,4.25f,baseOfPole.y,.68f,.12f,.28f,new Color32(110,110,122,255));
                if(i<10)
                {
                    Vector2 next=To(new Vector2(x,z+26));
                    ground.Wire(XYZ(baseOfPole,4.27f),XYZ(next,4.34f),.026f,Rubber);
                }
                ground.Box(baseOfPole.x+.22f,4.5f,baseOfPole.y,.40f,.09f,.15f,LitWindow);
                GroundGlow(baseOfPole+To(new Vector2(-x*.48f,0)),4.85f);
            }
            for(int i=0;i<64;i++)
            {
                float x=Next(-57,57), z=Next(-65,110);
                if(Mathf.Abs(x)<7 || Mathf.Abs(x-left)<6 || Mathf.Abs(x-right)<6 ||
                    Mathf.Abs(z-cross)<7 || Mathf.Abs(z-outer)<7 || Mathf.Abs(z+54)<6 || Mathf.Abs(z-63)<5) continue;
                if (InWorksite(new Vector2(x,z),4f)) continue;
                var p=To(new Vector2(x,z));
                Color color=i%2==0?StreetPalette.Olive*.89f:StreetPalette.Olive*1.18f;
                ground.Box(p.x,.65f,p.y,.22f,1.3f,.22f,new Color32(75,64,58,255));
                ground.Box(p.x,1.65f,p.y,1.3f,1.28f,1.25f,color);
                ground.Box(p.x,2.32f,p.y,.88f,.52f,.88f,color*1.12f);
            }
            if(lab)
            {
                Place(Kind.Sign,-7,-32,0);Place(Kind.Vendor,-7,-21,0);Place(Kind.Sign,-7,-14,0);
                Place(Kind.Sign,7,-32,0);Place(Kind.Vendor,7,-21,0);Place(Kind.Sign,7,-14,0);
            }
            BuildStreetLots(cross);
            BuildWorksite(cross);
            BuildForkTarget();
            if(!lab) BuildLandmark();
        }

        private void BuildStreetLots(float crossing)
        {
            BuildOpeningBlocks(crossing);
            var lots=new[] {
                new Vector2(-18,-34),new Vector2(14,-30),new Vector2(-19,crossing+19),
                new Vector2(21,crossing+21),new Vector2(-19,72),new Vector2(18,77)
            };
            for(int index=0;index<lots.Length;index++)
            {
                Vector2 center=lots[index];
                if(InWorksite(center,8.5f))continue;
                Vector2 a=To(center-Vector2.up*5.2f),b=To(center+Vector2.up*5.2f),across=To(Vector2.right);
                Strip(a,b,across,9.4f,.008f,StreetPalette.Pavement*.73f);
                Strip(a,b,across,8.8f,.012f,Road*1.24f);
                for(int stall=0;stall<4;stall++)
                {
                    Vector2 at=center+new Vector2(-3.70f+stall*2.43f,2.37f);
                    Strip(To(at-Vector2.up*2.45f),To(at+Vector2.up*2.4f),across,.080f,.018f,Stripe*.66f);
                }
                Strip(To(center+new Vector2(-3.7f,4.82f)),To(center+new Vector2(3.6f,4.82f)),
                    To(Vector2.up),.095f,.018f,Stripe*.66f);
                if(index%2!=0)continue;
                Vector2 lamp=To(center+new Vector2(3.9f,-3.6f));
                ground.Box(lamp.x,1.4f,lamp.y,.12f,2.8f,.13f,StreetPalette.Steel);
                ground.Box(lamp.x,2.85f,lamp.y,.28f,.15f,.39f,LitWindow);
                GroundGlow(lamp,3.9f);
            }
        }

        private void BuildOpeningBlocks(float crossing)
        {
            Color storefront=FrontageModel.Paving(LocalFrontageStyle);
            Color sidewalk=Color.Lerp(Curb,storefront,.55f)*.76f;
            Color yard=Color.Lerp(Soil,storefront,.37f);
            Vector2 right=To(Vector2.right);
            const float first=-49.5f;
            float last=crossing-5.2f;
            for(int side=-1;side<=1;side+=2)
            {
                float edge=side<0?-Plan.Left:Plan.Right;
                float inside=5.71f, outside=edge-5.1f;
                float center=side*(inside+outside)*.5f;
                Strip(To(new Vector2(center,first)),To(new Vector2(center,last)),right,
                    outside-inside,.006f,yard);

                // A continuous walkway joins the doorways to both intersections.
                float walk=side*7.1f;
                Strip(To(new Vector2(walk,first)),To(new Vector2(walk,last)),right,2.89f,.010f,sidewalk);
                float border=side*8.61f;
                Strip(To(new Vector2(border,first)),To(new Vector2(border,last)),right,.14f,.014f,sidewalk*.70f);
                for(float seam=first+.4f;seam<last;seam+=2.3f)
                    Strip(To(new Vector2(walk,seam)),To(new Vector2(walk,seam+.065f)),right,
                        2.89f,.014f,sidewalk*.76f);

                // Break each block into yards with their own paved entrances.
                for(int plot=0;plot<3;plot++)
                {
                    float focus=Mathf.Lerp(first,last,(plot+.50f)/3f);
                    float approach=side*(plot%2==0?13.0f:10.6f);
                    float width=Mathf.Abs(approach-walk);
                    float pad=(approach+walk)*.5f;
                    Strip(To(new Vector2(pad,focus-1.43f)),To(new Vector2(pad,focus+1.43f)),
                        right,width,.013f,sidewalk*.94f);
                    if(plot==2)continue;
                    float boundary=Mathf.Lerp(first,last,(plot+1f)/3f);
                    float span=outside-9.25f;
                    float middle=side*(9.25f+span*.5f);
                    Strip(To(new Vector2(middle,boundary)),To(new Vector2(middle,boundary+.18f)),right,
                        span,.010f,yard*.78f);
                }
            }
        }

        private void BuildWorksite(float crossing)
        {
            if(!lab)
            {
                Vector2 approach=Plan.Approach;
                Vector2 end=WorksiteEntry+WorksiteDirection*61;
                DrawRoad(To(new Vector2(approach.x,crossing)),To(approach),6,true);
                DrawRoad(To(approach),To(end),8.5f,true);
                DrawRoad(To(end),To(new Vector2(end.x,78)),6,true);
                AddSiteMarker(approach,WorksiteDirection);
                Vector2 shoulder=Driving.Rotate(WorksiteDirection,90);
                for(int i=0;i<6;i++)
                {
                    var start=WorksiteEntry-WorksiteDirection*(13.5f-i*2.12f)+shoulder*(i%2==0?.88f:-.88f);
                    Place(i%3==0?Kind.Crate:Kind.Cone,start.x,start.y,0);
                }
                for(int i=0;i<3;i++)
                    RoadArrow(approach+WorksiteDirection*(i*3.5f),WorksiteDirection,StreetPalette.Ochre);
            }

            float angle=Vector2.SignedAngle(Vector2.up,WorksiteDirection);
            Vector2 side=Driving.Rotate(WorksiteDirection,90);
            Place(Kind.Vendor,WorksiteEntry.x,WorksiteEntry.y,angle).FallDirection=To(WorksiteDirection);
            for(int i=0;i<5;i++)
            {
                var center=WorksiteEntry+WorksiteDirection*(10.8f+i*(9.52f+District.Layout*.06f))-side*1.65f;
                var hit=Place(i==0?Kind.Shop:(i%2==0?Kind.House:Kind.Block),
                    center.x,center.y,angle,new Vector2(4.4f,2.65f));
                hit.Worksite=1;
                hit.FallDirection=To(WorksiteDirection);
            }
        }

        private void BuildForkTarget()
        {
            // The machine on the first straight reaches both street signs with the split attachment.
            Place(Kind.Sign,4.72f,-21.4f,-25f);
        }

        private void BuildSpreadYard()
        {
            Vector2 forward=WorksiteDirection;
            Vector2 firstBuilding=WorksiteEntry+forward*10.8f-Driving.Rotate(forward,90)*1.65f;
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 ray=Driving.Rotate(forward,Driving.SpreadAngle*side);
                for(float distance=11.6f;distance<16.1f;distance+=1.9f)
                {
                    Vector2 site=firstBuilding+ray*distance;
                    if(SurveyObstacle(site)||Survey!=null&&Survey.Within(site,Survey.Width*.5f+1.1f))continue;
                    var anchor=Place(side>0?Kind.Vendor:Kind.Handcart,site.x,site.y,
                        Vector2.SignedAngle(Vector2.up,ray));
                    anchor.FallDirection=To(ray);
                    GroundGlow(anchor.Position,3.2f);
                    Vector2 edge=Driving.Rotate(ray,90);
                    Strip(To(site-ray*1.52f),To(site+ray*1.26f),To(edge),2.22f,.013f,StreetPalette.Pavement*.84f);
                    Vector2 follow=site+ray*5.2f;
                    if(!SurveyObstacle(follow)&&!(Survey!=null&&Survey.Within(follow,Survey.Width*.5f+1.1f)))
                        Place(Kind.Sign,follow.x,follow.y,Vector2.SignedAngle(Vector2.up,ray));
                    break;
                }
            }
        }

        private void BuildSurveyRoad()
        {
            Color pavement=Color.Lerp(Road,StreetPalette.Olive,.22f);
            Color border=StreetPalette.Mint*.72f;
            var points=Survey.Points;
            float width=Survey.Width;
            for(int i=1;i<points.Length;i++)
            {
                Vector2 a=To(points[i-1]),b=To(points[i]),side=Driving.Rotate((b-a).normalized,90);
                Strip(a,b,side,width+1.34f,.036f,Curb*.83f);
                Strip(a,b,side,width,.051f,pavement);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector2 edge=side*sign*(width*.5f-.44f);
                    Strip(a+edge,b+edge,side,.145f,.061f,border);
                }
                if(i<points.Length-1)
                {
                    RoundJoint(b,width*.5f+.67f,.036f,Curb*.83f);
                    RoundJoint(b,width*.5f,.051f,pavement);
                }
            }

            Vector2 entrance=Survey.Sample(3.7f,out var entranceAxis);
            Vector2 shoulder=Driving.Rotate(entranceAxis,90);
            AddDirectionBoard(entrance+shoulder*(width*.5f+.96f),"補給路",StreetPalette.Mint);
            GroundGlow(To(entrance+shoulder*width*.45f),5.6f);
            for(float station=5f;station<Survey.LastStation+5f;station+=9.3f)
            {
                Vector2 at=Survey.Sample(station,out var axis);
                RoadArrow(at,axis,StreetPalette.Mint*.78f);
            }

            int supply=0;
            for(float station=8f;station<Survey.FirstStation-3.2f;station+=7.4f)
            {
                Vector2 at=Survey.Sample(station,out var axis);
                var kind=supply++%2==0?Kind.Cone:Kind.Crate;
                AddSurveyCargo(kind,at,axis);
            }

            int stops=0;
            for(float station=Survey.FirstStation+3.5f;station<Survey.LastStation-2.4f;station+=5.2f)
            {
                Vector2 at=Survey.Sample(station,out var axis);
                Survey.Sample(station-3.1f,out var before);
                Survey.Sample(station+3.1f,out var after);
                bool straight=Vector2.Dot(before,after)>.955f;
                bool roomToBuildSpeed=Survey.FirstStation<40||station-Survey.FirstStation>14f;
                Kind cargo=District.Layout!=0&&straight&&roomToBuildSpeed&&stops%4==1?Kind.Vendor:
                    stops%3==1?Kind.Sign:stops%2==0?Kind.Crate:Kind.Cone;
                if(!straight) cargo=stops%2==0?Kind.Crate:Kind.Cone;
                float offset=cargo==Kind.Cone||cargo==Kind.Crate?(stops%2==0?.48f:-.48f):0;
                at+=Driving.Rotate(axis,90)*offset;
                if(!AddSurveyCargo(cargo,at,axis))continue;
                if(cargo==Kind.Vendor)
                    GroundGlow(To(at+Driving.Rotate(axis,90)*width*.46f),4.1f);
                stops++;
            }
            if(District.Layout==0)
            {
                // The measured bend leads to a straight where the loader can build speed again.
                foreach(var item in new[]{(Kind.Crate,58f),(Kind.Crate,54.6f),(Kind.Vendor,49.5f),
                    (Kind.Sign,44.0f),(Kind.Sign,38.5f)})
                {
                    Vector2 at=Survey.Sample(Survey.Length-item.Item2,out var axis);
                    AddSurveyCargo(item.Item1,at,axis);
                }
            }
            BuildSurveyRoadside();
        }

        private void BuildSurveyRoadside()
        {
            int index=0;
            float spacing=District.Layout==1?12.7f:10.2f;
            for(float station=Survey.FirstStation+5.8f;station<Survey.LastStation-3.5f;station+=spacing)
            {
                Vector2 center=Survey.Sample(station,out var axis);
                Vector2 side=Driving.Rotate(axis,90);
                float offset=Survey.Width*.5f+3.45f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector2 at=center+side*sign*offset;
                    if(Survey.Within(at,Survey.Width*.5f+1.35f)||SurveyObstacle(at)||
                       InWorksite(at,4.2f)||OnArcadeStreet(at))continue;
                    var detail=new Forms();
                    detail.Box(0,.075f,0,3.36f,.15f,4.3f,Curb*.69f);
                    if(District.Layout==0)
                    {
                        detail.Box(0,.24f,0,2.64f,.34f,3.34f,StreetPalette.Timber*.74f);
                        detail.Box(0,.47f,0,2.41f,.17f,3.12f,StreetPalette.Olive*.82f);
                        PlantSurveyTree(detail,0,-.38f,index%2==0?2.8f:2.4f);
                        for(int limb=-1;limb<=1;limb+=2)
                            detail.Box(limb*1.06f,.73f,.95f,.42f,.45f,1.06f,StreetPalette.Olive*1.13f);
                    }
                    else if(District.Layout==1)
                    {
                        detail.Box(0,.29f,0,2.79f,.50f,3.81f,StreetPalette.Steel*.82f);
                        detail.Box(.17f,1.01f,.22f,1.52f,1.47f,1.92f,StreetPalette.Steel*.90f);
                        detail.Box(.17f,1.83f,.22f,1.62f,.17f,2.04f,StreetPalette.Tile);
                        for(int slat=0;slat<5;slat++)
                            detail.Box(.17f,.73f+slat*.13f,-.753f,1.28f,.053f,.045f,StreetPalette.Ink);
                        detail.Box(-.83f,.76f,.61f,.32f,1.21f,.36f,StreetPalette.Vermilion*.80f);
                    }
                    else if(District.Layout==2)
                    {
                        detail.Box(0,.37f,0,2.71f,.56f,3.75f,StreetPalette.Vermilion*.60f);
                        detail.Box(0,.71f,0,2.79f,.15f,3.86f,Curb*1.11f);
                        for(int sill=-1;sill<=1;sill+=2)
                        {
                            float z=sill*1.39f;
                            detail.Box(-.94f,.68f,z,.45f,1.23f,.50f,StreetPalette.Steel);
                            detail.Box(-.94f,1.34f,z,.53f,.16f,.56f,Curb*1.15f);
                        }
                        detail.Box(.47f,.86f,-.17f,1.31f,.20f,2.53f,StreetPalette.Olive*.93f);
                        detail.Box(.45f,1.12f,-.17f,.93f,.32f,2.30f,StreetPalette.Olive*1.31f);
                    }
                    else
                    {
                        for(int row=0;row<3;row++)
                        {
                            detail.Box(-.24f+row*.30f,.24f+row*.26f,.03f,2.67f-row*.43f,.30f,3.83f,
                                StreetPalette.Pavement*(.83f+row*.10f));
                            for(int joint=-2;joint<=2;joint++)
                                detail.Box(-1.61f+row*.51f,.22f+row*.26f,
                                    joint*.68f+(row%2==0?.21f:-.1f),.023f,.22f,.04f,StreetPalette.Tile*.80f);
                        }
                        detail.Box(.49f,.97f,.11f,1.78f,.27f,3.02f,StreetPalette.Olive*.93f);
                        PlantSurveyTree(detail,.43f,.70f,2.27f);
                    }
                    if((index+sign+1)%3==0)
                    {
                        detail.Box(.97f,1.82f,-1.13f,.12f,3.64f,.124f,StreetPalette.Steel*.91f);
                        detail.Box(.66f,3.64f,-1.13f,.78f,.117f,.20f,StreetPalette.Steel);
                        detail.Box(.42f,3.54f,-1.13f,.31f,.112f,.28f,LitWindow);
                        GroundGlow(To(center+side*sign*Survey.Width*.28f),5.3f);
                    }
                    var group=Attach("補給路の街路設備",detail,Root.transform).transform;
                    group.position=XYZ(To(at));
                    group.rotation=Quaternion.Euler(0,-District.Rotation-Vector2.SignedAngle(Vector2.up,axis),0);
                }
                index++;
            }
        }

        private static void PlantSurveyTree(Forms detail,float x,float z,float height)
        {
            detail.Box(x,height*.40f,z,.21f,height*.79f,.23f,StreetPalette.Timber*.92f);
            detail.Drum(x,z,height*.62f,height*.39f,.72f,.27f,StreetPalette.Olive*1.2f,8);
            detail.Drum(x+.24f,z-.21f,height*.52f,height*.30f,.52f,.16f,StreetPalette.Olive*1.08f,7);
        }

        private bool OnArcadeStreet(Vector2 at)
        {
            if(at.y<Plan.Upper+12&&at.y>-68&&
                Mathf.Min(Mathf.Abs(at.x),Mathf.Min(Mathf.Abs(at.x-Plan.Left),Mathf.Abs(at.x-Plan.Right)))<5.7f)
                return true;
            if(at.x<Plan.Right+13&&at.x>Plan.Left-13)
                return Mathf.Abs(at.y-Plan.Crossing)<5.4f||Mathf.Abs(at.y+54)<4.4f||
                    Mathf.Abs(at.y-63)<4.5f||Mathf.Abs(at.y-Plan.Upper)<5.7f;
            return false;
        }

        private bool AddSurveyCargo(Kind cargo,Vector2 at,Vector2 axis)
        {
            if(SurveyObstacle(at))return false;
            var target=Place(cargo,at.x,at.y,Vector2.SignedAngle(Vector2.up,axis));
            target.FallDirection=To(axis);
            SurveyCargo.Add(target);
            return true;
        }

        private bool SurveyObstacle(Vector2 at)
        {
            Vector2 point=To(at);
            foreach(var target in Targets)
            {
                Vector2 relative=Driving.Rotate(point-target.Position,-target.Angle);
                if(Mathf.Abs(relative.x)<target.Half.x+1.15f&&Mathf.Abs(relative.y)<target.Half.y+1.15f)
                    return true;
            }
            return false;
        }

        private void RoundJoint(Vector2 center,float radius,float height,Color tint)
        {
            const int segments=14;
            for(int i=0;i<segments;i++)
            {
                float a=i*2*Mathf.PI/segments,b=(i+1)*2*Mathf.PI/segments;
                var p=center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;
                var q=center+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius;
                ground.Triangle(XYZ(center,height),XYZ(p,height),XYZ(q,height),tint);
            }
        }

        private void BuildLandmark()
        {
            float workSide=Mathf.Sign(Plan.Approach.x);
            AddDirectionBoard(Plan.Junction+new Vector2(workSide*5.6f,-6.7f),
                "解体口",StreetPalette.Ochre);
            AddDirectionBoard(Plan.Junction+new Vector2(-workSide*5.6f,-6.7f),
                "補給線",StreetPalette.Mint);
            for(int i=1;i<=3;i++)
            {
                RoadArrow(Plan.Junction+new Vector2(workSide*(i*3.7f+.9f),-.88f),
                    Vector2.right*workSide,StreetPalette.Ochre);
                RoadArrow(Plan.Junction+new Vector2(-workSide*(i*3.7f+.9f),.88f),
                    -Vector2.right*workSide,StreetPalette.Mint*.80f);
            }

            var structure=new Forms();
            Vector2 forward=Plan.Heading;
            Vector2 across=Driving.Rotate(forward,90);
            Vector2 center=Plan.Approach+forward*3.1f;
            string lettering;
            Vector3 label;
            switch(District.Layout)
            {
                case 0:
                    Color paint=StreetPalette.Vermilion*.86f;
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*4.65f;
                        structure.Box(x,.37f,0,.78f,.74f,.91f,StreetPalette.Pavement);
                        structure.Box(x,2.22f,0,.38f,4.45f,.46f,paint);
                        structure.Box(x,3.96f,-.34f,.46f,.77f,.35f,LitWindow*.86f);
                    }
                    structure.Box(0,4.68f,0,9.83f,.71f,.58f,paint);
                    structure.Box(0,4.68f,-.33f,4.9f,.57f,.094f,StreetPalette.Timber);
                    structure.Roof(10.17f,5.03f,1.62f,.49f,StreetPalette.Tile);
                    for(int slat=-4;slat<=4;slat++)
                        structure.Box(slat*1.03f,5.07f,-.73f,.12f,.22f,.18f,StreetPalette.Timber);
                    lettering="中京商店街";
                    label=new Vector3(0,4.68f,-.397f);
                    break;
                case 1:
                    center+=across*5.15f;
                    structure.Box(0,.29f,0,3.08f,.58f,3.0f,Curb);
                    structure.Box(0,2.06f,0,2.4f,3.36f,2.35f,StreetPalette.Steel*.87f);
                    structure.Box(0,3.86f,0,2.67f,.24f,2.61f,StreetPalette.Tile);
                    for(int pipe=-1;pipe<=1;pipe+=2)
                    {
                        structure.Drum(pipe*.55f,0,3.9f,3.4f,.35f,.30f,StreetPalette.Vermilion,8);
                        structure.Drum(pipe*.55f,0,6.95f,.39f,.39f,.39f,StreetPalette.Steel,8);
                        structure.Drum(pipe*.55f,0,5.76f,.40f,.36f,.36f,StreetPalette.Ivory,8);
                    }
                    for(int rung=0;rung<8;rung++)
                        structure.Box(.68f,.52f+rung*.37f,-1.25f,.44f,.074f,.14f,StreetPalette.Timber);
                    structure.Box(-.04f,2.78f,-1.22f,1.84f,.41f,.095f,StreetPalette.Ink);
                    lettering="機械室";
                    label=new Vector3(-.04f,2.78f,-1.29f);
                    break;
                case 2:
                    center+=across*5.65f;
                    Color iron=StreetPalette.Steel*.92f;
                    structure.Box(0,.25f,0,3.14f,.50f,3.1f,Curb);
                    structure.Drum(0,0,.5f,1.05f,.96f,.77f,iron,8);
                    structure.Box(0,2.60f,0,.58f,3.92f,.77f,iron);
                    structure.Box(-1.43f,4.59f,0,3.97f,.30f,.41f,StreetPalette.Ochre*.72f);
                    var upright=new Vector3(0,4.48f,0);
                    for(int side=-1;side<=1;side+=2)
                    {
                        structure.Wire(new Vector3(side*.23f,2.32f,-.32f),
                            new Vector3(-2.75f,4.52f,-.25f),.25f,iron);
                        structure.Wire(upright+new Vector3(side*.24f,0,0),
                            new Vector3(-3.09f,2.82f,-.11f),.092f,StreetPalette.Ink);
                    }
                    structure.Box(-3.09f,2.66f,-.13f,.33f,.23f,.39f,StreetPalette.Vermilion);
                    structure.Box(0,3.25f,-.43f,1.76f,.44f,.094f,StreetPalette.Ink);
                    lettering="荷役所";
                    label=new Vector3(0,3.25f,-.50f);
                    break;
                default:
                    center+=across*6.4f;
                    for(int step=0;step<8;step++)
                    {
                        float height=.28f*(step+1);
                        structure.Box(0,height*.5f,-1.66f+step*.48f,2.53f,height,.50f,
                            Curb*(step%2==0?1.12f:.96f));
                    }
                    for(int side=-1;side<=1;side+=2)
                    {
                        float x=side*1.63f;
                        structure.Box(x,1.19f,1.42f,.65f,2.38f,3.65f,StreetPalette.Pavement*.82f);
                        structure.Box(x,2.42f,1.42f,.74f,.18f,3.71f,StreetPalette.Tile);
                        structure.Box(x,2.64f,2.68f,.32f,.39f,.33f,LitWindow*.78f);
                        for(int joint=0;joint<4;joint++)
                            structure.Box(x+side*.333f,.55f+joint*.49f,1.42f,.024f,.035f,3.62f,StreetPalette.Tile);
                    }
                    structure.Box(0,2.94f,2.60f,2.9f,.44f,.17f,StreetPalette.Timber);
                    lettering="山手階段";
                    label=new Vector3(0,2.94f,2.49f);
                    break;
            }
            var landmark=Attach(Plan.Landmark,structure,Root.transform).transform;
            landmark.position=XYZ(To(center));
            float orientation=District.Rotation+Vector2.SignedAngle(Vector2.up,forward);
            landmark.rotation=Quaternion.Euler(0,-orientation,0);
            Letter(landmark,lettering,label,Quaternion.identity,.123f,StreetPalette.Ivory);
            GroundGlow(To(center),6.9f);
        }

        private void AddDirectionBoard(Vector2 at,string value,Color color,Transform parent=null)
        {
            var form=new Forms();
            form.Box(.98f,1.38f,.04f,.115f,2.76f,.115f,StreetPalette.Steel);
            form.Box(0,2.63f,0,3.05f,.68f,.20f,StreetPalette.Ink);
            form.Box(0,2.96f,-.025f,3.06f,.079f,.20f,color);
            var sign=Attach(value,form,parent!=null?parent:Root.transform).transform;
            sign.position=XYZ(To(at));
            sign.rotation=Quaternion.Euler(0,45f,0);
            Letter(sign,value,new Vector3(0,2.65f,-.119f),Quaternion.identity,.123f,color);
        }

        private void RoadArrow(Vector2 center,Vector2 heading,Color marking)
        {
            Vector2 at=To(center),forward=To(heading),across=Driving.Rotate(forward,90);
            Strip(at-forward*.69f,at+forward*.44f,across,.38f,.071f,marking);
            ground.Triangle(XYZ(at+forward*1.22f,.071f),XYZ(at+across*.75f,.071f),
                XYZ(at-across*.75f,.071f),marking);
        }

        private void AddSiteMarker(Vector2 approach,Vector2 direction)
        {
            Vector2 side=Driving.Rotate(direction,90);
            var p=To(approach+side*4.75f);
            ground.Box(p.x,1.05f,p.y,.12f,2.1f,.13f,StreetPalette.Steel);
            ground.Box(p.x,2.05f,p.y,1.8f,.47f,.24f,StreetPalette.Vermilion);
            Letter(Root.transform,"解体口",XYZ(p,2.05f)+new Vector3(0,0,-.15f),Quaternion.identity,.097f,StreetPalette.Ivory);
        }

        private void PlaceInLot(Kind kind,float x,float z,float angle,Vector2 half,string frontageSign=null)
        {
            Vector2 center=new(x,z);
            if(InWorksite(center,half.magnitude+3.15f)) return;
            if(SurveyClearance(center,half.magnitude+.9f))
            {
                bool arcadeRow=Mathf.Min(Mathf.Abs(x-Plan.Left),Mathf.Abs(x-Plan.Right))<.2f;
                if(arcadeRow)
                    for(int shift=1;shift<=4;shift++)
                    {
                        Vector2 at=center+Vector2.left*(Mathf.Sign(x)*3.8f*shift);
                        if(SurveyClearance(at,half.magnitude+.9f)||InWorksite(at,half.magnitude+3.15f))continue;
                        Place(kind,at.x,at.y,angle,half,frontageSign);
                        return;
                    }
                PreservePlacementOrder();
                return;
            }
            Place(kind,x,z,angle,half,frontageSign);
        }

        private bool InWorksite(Vector2 center,float allowance)
        {
            if(lab)return false;
            Vector2 local=center-WorksiteEntry;
            float along=Vector2.Dot(local,WorksiteDirection);
            if(along < -19 || along > 64) return false;
            return Mathf.Abs(Vector2.Dot(local,Driving.Rotate(WorksiteDirection,90)))<allowance;
        }

        private void GroundGlow(Vector2 p,float size)
        {
            const int segments=18;
            var center=XYZ(p,.064f);
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments, b=(i+1)*Mathf.PI*2/segments;
                var left=new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size);
                var right=new Vector3(Mathf.Cos(b)*size,0,Mathf.Sin(b)*size);
                illumination.TriangleFade(center,center+left,center+right,new Color(.56f,.28f,.084f,.21f));
            }
        }

        private void PlaceStreetFurniture(float left,float right,float cross,float outer)
        {
            Place(Kind.Cone,0,-47,0);
            Place(Kind.Crate,.56f,-37,0);
            Place(Kind.Cone,-.75f,-34.5f,0);
            Place(Kind.Crate,.62f,-27.3f,0);
            Place(Kind.Cone,-.63f,-20.4f,0);
            Place(Kind.Barricade,.74f,-12.5f,0);
            Place(Kind.Crate,-2.8f,-41,9);
            Place(Kind.Barricade,2.8f,-35,-14);
            Place(Kind.Cone,-3.25f,-29,0);
            Place(Kind.Crate,3.2f,-22,18);
            Place(Kind.Handcart,4.0f,-15.5f,0);

            foreach(float lane in new[]{left,right})
            {
                int row=0;
                for(float z=-49;z<-12;z+=5.3f)
                {
                    float offset=row%2==0?.75f:-.85f;
                    Place(row++%3==0?Kind.Crate:Kind.Cone,lane+offset,z,0);
                }
                float outboard=lane<0?-1:1;
                for(float z=12;z<83;z+=6.8f)
                {
                    RoadsideProp(row++%3==0?Kind.Barricade:Kind.Crate,lane+outboard*3.65f,z);
                    if(row%4==0)RoadsideProp(Kind.Handcart,lane-outboard*3.5f,z+1.8f,8);
                }
            }
            int i=0;
            for(float x=left+7;x<right-6;x+=4.3f)
            {
                if(Mathf.Abs(x)<5.6f)continue;
                float offset=i%2==0?.75f:-.95f;
                Place(i%3==0?Kind.Barricade:Kind.Cone,x,cross+offset,90);
                if(i%2==0)Place(Kind.Crate,x,-54-offset,90);
                if(i%3==0)Place(Kind.Cone,x,outer-3.5f,90);
                i++;
            }
        }

        private void RoadsideProp(Kind kind,float x,float z,float angle=0)
        {
            if(SurveyClearance(new Vector2(x,z),.45f))
            {
                PreservePlacementOrder();
                return;
            }
            Place(kind,x,z,angle);
        }

        private void RoadLetter(string value,Vector2 local,float angle)
        {
            var position=XYZ(To(local),.075f);
            Letter(Root.transform,value,position,Quaternion.Euler(90,-(District.Rotation+angle),0),.22f,Stripe*.83f);
        }

        private void Letter(Transform parent,string value,Vector3 at,Quaternion turn,float size,Color color)
        {
            var plate=new GameObject("Lettering");
            plate.transform.SetParent(parent,false);
            plate.transform.localPosition=at;
            plate.transform.localRotation=turn;
            var text=plate.AddComponent<TextMesh>();
            text.font=lettering;
            text.text=value;
            text.fontSize=56;
            text.characterSize=size;
            text.anchor=TextAnchor.MiddleCenter;
            text.alignment=TextAlignment.Center;
            text.color=color;
            var renderer=plate.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=worldLettering!=null?worldLettering:lettering.material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void UpdateLetteringAtlas(Font source)
        {
            if(source==lettering)worldLettering.mainTexture=source.material.mainTexture;
        }

        private Target Place(Kind kind,float x,float z,float angle,Vector2? half=null,string frontageSign=null)
        {
            var extents=half ?? (kind switch {
                Kind.Sign => new Vector2(.26f,.24f), Kind.Lamp => new Vector2(.28f,.27f),
                Kind.Vendor => new Vector2(.62f,.48f), Kind.ParkedCar => new Vector2(1.05f,1.85f),
                Kind.Cone => new Vector2(.25f,.25f), Kind.Crate => new Vector2(.47f,.37f),
                Kind.Barricade => new Vector2(.68f,.25f), Kind.Handcart => new Vector2(.56f,.80f),
                _ => new Vector2(3.1f,3.25f) });
            float height=kind switch { Kind.House=>4.25f,Kind.Shop=>4.8f,Kind.Block=>9.0f,Kind.Vendor=>1.9f,
                Kind.ParkedCar=>1.30f,Kind.Sign=>2.38f,Kind.Cone=>.78f,Kind.Crate=>.72f,
                Kind.Barricade=>.90f,Kind.Handcart=>.85f,_=>3.6f };
            return Add(kind,To(new Vector2(x,z)),extents,height,District.Rotation+angle,null,
                frontageSign==null?FrontageStyle.None:LocalFrontageStyle,frontageSign);
        }

        private Target Add(Kind kind,Vector2 p,Vector2 half,float height,float angle,BuildingOutline outline,
            FrontageStyle frontage=FrontageStyle.None,string sign=null)
        {
            int tier=kind switch {
                Kind.Vendor or Kind.ParkedCar or Kind.Handcart=>2, Kind.Shop or Kind.House=>3, Kind.Block=>4, _=>1
            };
            var target=new Target {Id=nextId++,Kind=kind,Tier=tier,
                Position=p,Half=half,Height=height,Angle=angle,Outline=outline};
            var f=new Forms();
            float v=Next(.88f,1.09f);
            target.Tint=(Color)(kind switch {
                Kind.Sign or Kind.Vendor or Kind.Cone => StreetPalette.Vermilion,
                Kind.ParkedCar => StreetPalette.Ivory,
                Kind.Lamp or Kind.Handcart => StreetPalette.Steel,
                Kind.Barricade => StreetPalette.Ochre,
                Kind.Crate => StreetPalette.Timber*1.56f,
                Kind.Block => StreetPalette.Steel*1.28f,
                _ => DetailedStreets?ToyPalette.Walls[(target.Id/2+target.Id/7)%ToyPalette.Walls.Length]:StreetPalette.Plaster
            }) * v;
            switch(kind)
            {
                case Kind.Sign:
                    f.Box(0,1.05f,0,.12f,2.1f,.13f,StreetPalette.Steel);
                    f.MoldedBox(0,2.12f,0,.72f,.72f,.10f,.05f,target.Tint);
                    f.Box(0,2.12f,-.045f,.43f,.44f,.027f,new Color32(229,222,203,255));
                    f.Box(0,2.12f,-.064f,.11f,.42f,.015f,target.Tint);
                    f.MoldedBox(0,.09f,0,.43f,.18f,.43f,.047f,ToyPalette.Pavement);
                    break;
                case Kind.Lamp:
                    f.Box(0,1.73f,0,.14f,3.46f,.14f,target.Tint);
                    f.Box(.20f,3.48f,0,.51f,.13f,.23f,target.Tint);
                    f.Box(.34f,3.43f,0,.31f,.075f,.20f,LitWindow);
                    f.Box(0,.23f,0,.22f,.43f,.22f,Amber*.63f);
                    break;
                case Kind.Vendor:
                    f.MoldedBox(0,.93f,0,half.x*2,1.86f,.89f,.068f,target.Tint);
                    f.MoldedBox(0,.16f,.015f,half.x*1.90f,.31f,.93f,.057f,ToyPalette.Navy);
                    f.MoldedBox(0,1.75f,-.425f,1.11f,.235f,.184f,.047f,ToyPalette.Cream);
                    f.MoldedBox(0,1.23f,-.439f,1.06f,.99f,.10f,.044f,ToyPalette.Navy);
                    for(int a=0;a<3;a++) for(int i=0;i<6;i++)
                    {
                        Color drink=(i+a)%4==0?ToyPalette.Trim:(i+a)%4==1?ToyPalette.Teal:
                            (i+a)%4==2?target.Tint*1.31f:ToyPalette.Cream;
                        f.Box(i*.148f-.415f,1.556f-a*.211f,-.497f,.081f,.135f,.043f,drink);
                        f.Box(i*.148f-.415f,1.621f-a*.211f,-.50f,.053f,.031f,.048f,ToyPalette.Cream*.83f);
                    }
                    f.Box(.44f,1.13f,-.504f,.092f,.34f,.047f,StreetPalette.Steel);
                    f.Box(.44f,1.19f,-.531f,.058f,.076f,.018f,ToyPalette.Moss*1.22f);
                    f.MoldedBox(-.037f,.375f,-.452f,.80f,.238f,.096f,.043f,ToyPalette.Navy);
                    f.Box(0,.464f,-.505f,.69f,.044f,.04f,ToyPalette.Cream*.85f);
                    break;
                case Kind.ParkedCar:
                    ToyTrafficBody(f,target.Tint,(TrafficBody)(target.Id%3));
                    break;
                case Kind.Cone:
                    f.Box(0,.055f,0,.50f,.11f,.50f,Rubber);
                    f.Drum(0,0,.10f,.60f,.19f,.045f,target.Tint,10);
                    f.Drum(0,0,.26f,.10f,.153f,.128f,StreetPalette.Ivory,10);
                    break;
                case Kind.Crate:
                    f.Box(0,.31f,0,.92f,.62f,.73f,target.Tint);
                    for(int slat=0;slat<3;slat++)
                    {
                        float y=.13f+slat*.19f;
                        f.Box(0,y,-.374f,.96f,.061f,.035f,StreetPalette.Timber*.83f);
                        f.Box(.465f,y,0,.028f,.058f,.75f,StreetPalette.Timber*.84f);
                    }
                    f.Box(-.36f,.33f,-.389f,.095f,.69f,.059f,StreetPalette.Timber*1.08f);
                    f.Box(.36f,.33f,-.389f,.095f,.69f,.059f,StreetPalette.Timber*1.08f);
                    break;
                case Kind.Barricade:
                    f.Box(-.55f,.39f,0,.095f,.76f,.100f,StreetPalette.Steel);
                    f.Box(.55f,.39f,0,.095f,.76f,.100f,StreetPalette.Steel);
                    f.Box(0,.61f,0,1.39f,.23f,.12f,target.Tint);
                    for(int strip=0;strip<6;strip++)
                        f.Box(strip*.22f-.55f,.61f,-.064f,.113f,.21f,.018f,StreetPalette.Ink);
                    f.Box(-.55f,.055f,0,.28f,.11f,.46f,Rubber);
                    f.Box(.55f,.055f,0,.28f,.11f,.46f,Rubber);
                    break;
                case Kind.Handcart:
                    f.Box(0,.26f,0,1.11f,.16f,1.58f,target.Tint);
                    f.Box(0,.80f,-.71f,1.08f,.083f,.10f,StreetPalette.Vermilion);
                    for(int side=-1;side<=1;side+=2)
                    {
                        f.Box(side*.5f,.52f,-.71f,.09f,.61f,.09f,target.Tint);
                        f.Wheel(side*.49f,.16f,-.49f,.17f,.19f,Rubber,target.Tint);
                        f.Wheel(side*.49f,.16f,.49f,.17f,.19f,Rubber,target.Tint);
                    }
                    f.Box(-.10f,.56f,.21f,.71f,.46f,.71f,StreetPalette.Timber*1.54f);
                    break;
                default:
                    if(frontage==FrontageStyle.None)BuildFacade(f,target);
                    else FrontageModel.Build(f,target,frontage);
                    break;
            }
            target.Model=Attach((sign??kind.ToString())+" "+target.Id,f,Root.transform);
            target.Model.transform.position=XYZ(p);
            target.Model.transform.rotation=Quaternion.Euler(0,-angle,0);
            if(kind==Kind.ParkedCar)target.Model.transform.localScale=new Vector3(1.13f,1,1);
            if(target.Building||kind is Kind.Vendor or Kind.ParkedCar or Kind.Sign)
                CastStreetShadow(target.Model);
            if(frontage!=FrontageStyle.None)
            {
                Letter(target.Model.transform,sign,new Vector3(0,FrontageModel.SignHeight(target),-half.y-.20f),
                    Quaternion.identity,.115f,StreetPalette.Ivory);
                GroundGlow(p+Driving.Rotate(new Vector2(0,-half.y-1.50f),angle),4.35f);
            }
            else if(kind==Kind.Shop && outline==null)
            {
                Letter(target.Model.transform,ShopNames[target.Id%ShopNames.Length],
                    new Vector3(0,3.25f,-half.y-.172f),Quaternion.identity,.10f,StreetPalette.Ivory);
                GroundGlow(p+Driving.Rotate(new Vector2(0,-half.y-1.24f),angle),2.73f);
            }
            if(kind==Kind.Vendor)
                Letter(target.Model.transform,"飲料",new Vector3(0,1.758f,-.547f),Quaternion.identity,.054f,ToyPalette.Navy);
            Targets.Add(target);
            return target;
        }

        private void BuildFacade(Forms f,Target t)
        {
            float w=t.Half.x*2,d=t.Half.y*2,h=t.Height;
            Color wall=t.Tint;
            Color roof=DetailedStreets?ToyPalette.Roofs[(t.Id/3)%ToyPalette.Roofs.Length]:StreetPalette.Tile;
            if(t.Outline!=null)
            {
                var footprint=t.Outline.Vertices;
                t.Outline.Roof(f,t.Position,h,roof);
                for(int i=0;i<footprint.Length;i++)
                {
                    Vector2 a=footprint[i]-t.Position,b=footprint[(i+1)%footprint.Length]-t.Position;
                    f.Quad(XYZ(a),XYZ(a,h),XYZ(b,h),XYZ(b),wall*((i%2==0)?1f:.88f));
                    if(Vector2.Distance(a,b)>3f)
                        for(float y=1.32f;y<h-.42f;y+=2.65f)
                        {
                            Vector2 middle=Vector2.Lerp(a,b,.51f);
                            Vector2 delta=(b-a).normalized;
                            float span=Mathf.Min(Vector2.Distance(a,b)*.27f,2.05f);
                            float offset=.045f;
                            Vector3 surfaceOffset=XYZ(new Vector2(-delta.y,delta.x)*offset);
                            var shade=(i+(int)y+t.Id)%3==0?LitWindow*.83f:Glass*1.16f;
                            Vector3 l=XYZ(middle-delta*span,y-.28f), r=XYZ(middle+delta*span,y-.28f);
                            f.Quad(l+surfaceOffset,l+surfaceOffset+Vector3.up*.62f,r+surfaceOffset+Vector3.up*.62f,r+surfaceOffset,shade);
                            f.Quad(r-surfaceOffset,r-surfaceOffset+Vector3.up*.62f,l-surfaceOffset+Vector3.up*.62f,l-surfaceOffset,shade);
                        }
                }
                return;
            }

            if(DetailedStreets)f.MoldedBox(0,.086f,-.11f,w+.74f,.172f,d+.86f,.054f,ToyPalette.Pavement);
            else f.Box(0,.055f,-.11f,w+.74f,.11f,d+.86f,StreetPalette.Pavement*.80f);
            if(DetailedStreets)f.MoldedBox(0,h*.50f,0,w,h,d,.14f,wall,CityFinish.Plaster);
            else f.Box(0,h*.5f,0,w,h,d,wall);
            f.Box(0,.18f,0,w+.16f,.36f,d+.15f,wall*.70f);
            f.Box(0,h-.18f,0,w+.13f,.13f,d+.14f,StreetPalette.Timber*.91f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                f.Box(sign*(w*.5f-.14f),h*.50f,-d*.5f-.026f,.16f,h,.11f,StreetPalette.Timber*.88f);
                f.Box(sign*(w*.5f+.02f),h*.49f,d*.27f,.081f,h*.92f,.095f,StreetPalette.Steel*.82f);
            }
            if(t.Kind==Kind.Block)
            {
                f.Box(0,h+.1f,0,w+.42f,.2f,d+.34f,roof);
                f.Box(w*.23f,h+.46f,d*.18f,1.15f,.58f,1.1f,Curb*.84f);
                for(float y=2.25f;y<h-.3f;y+=2.18f)
                {
                    f.Box(0,y-.54f,-d*.5f-.19f,w-.24f,.18f,.5f,Curb*1.18f);
                    f.Box(0,y-.28f,-d*.5f-.40f,w-.25f,.28f,.085f,roof*1.42f);
                }
                if(t.Id%3==0)
                {
                    Color duct=StreetPalette.Steel*.72f;
                    f.Box(-w*.5f-.093f,h*.52f,d*.28f,.11f,h*.94f,.13f,duct);
                    for(float y=1.58f;y<h-1;y+=2.18f)
                    {
                        f.Box(-w*.5f-.19f,y,-d*.20f,.37f,.52f,.78f,StreetPalette.Pavement);
                        for(int grille=0;grille<5;grille++)
                            f.Box(-w*.5f-.38f,y,-d*.20f+(grille-2)*.123f,.026f,.35f,.044f,duct);
                    }
                }
            }
            else if(t.Kind==Kind.Shop&&t.Id%3==1)
            {
                f.Box(0,h+.10f,0,w+.52f,.22f,d+.48f,roof);
                f.Box(0,h+.31f,-d/2-.23f,w+.50f,.22f,.13f,StreetPalette.Steel);
                f.Box(w*.25f,h+.49f,d*.29f,.93f,.56f,.72f,StreetPalette.Steel*.84f);
            }
            else
            {
                float ridge=t.Kind==Kind.Shop?.92f:t.Id%3==0?1.48f:1.12f;
                f.Roof(w+.60f,h,d+.55f,ridge,roof,DetailedStreets?CityFinish.RoofTile:CityFinish.Plain);
                f.Box(0,h+ridge,d*.015f,.19f,.16f,d+.72f,roof*.69f);
                f.Box(-w*.5f-.25f,h-.04f,0,.14f,.14f,d+.45f,StreetPalette.Timber);
                f.Box(w*.5f+.25f,h-.04f,0,.14f,.14f,d+.45f,StreetPalette.Timber);
            }
            int windows=Mathf.Max(2,(int)(w/1.52f));
            for(float y=t.Kind==Kind.Shop?1.35f:1.65f;y<h-.42f;y+=2.26f)
            {
                for(int i=0;i<windows;i++)
                {
                    float x=((i+.5f)/windows-.5f)*w;
                    Color pane=(i+(int)y+t.Id)%3==0?LitWindow:Glass*1.11f;
                    f.Box(x,y,-d*.5f-.04f,.82f,.88f,.09f,roof*.65f);
                    f.Box(x,y+.035f,-d*.5f-.087f,.70f,.72f,.04f,pane);
                    f.Box(x,y+.035f,-d*.5f-.105f,.042f,.72f,.046f,roof*.84f);
                    f.Box(x,y,d*.5f+.04f,.76f,.78f,.1f,pane*.92f);
                }
                int rows=Mathf.Max(1,(int)(d/1.45f));
                for(int j=0;j<rows;j++)
                {
                    float z=((j+.5f)/rows-.5f)*d;
                    Color pane=(j+(int)y+t.Id)%3==1?LitWindow*.88f:Glass*1.13f;
                    f.Box(-w*.5f-.05f,y,z,.11f,.76f,.76f,pane);
                    f.Box(w*.5f+.05f,y,z,.11f,.76f,.76f,pane);
                }
            }
            if(t.Kind==Kind.Shop)
            {
                Color awning=t.Id%3==0?StreetPalette.Vermilion*.89f:District.Accent;
                f.Box(0,1.33f,-d/2-.058f,w-.38f,1.78f,.13f,Glass*1.66f);
                for(int i=0;i<windows;i++)
                {
                    float x=((i+.5f)/windows-.5f)*w;
                    f.Box(x,1.15f,-d/2-.135f,w/windows-.21f,1.27f,.045f,(i%2==0?LitWindow*.86f:Glass*1.42f));
                    f.Box(x-.42f,1.32f,-d/2-.174f,.07f,1.69f,.06f,roof);
                }
                f.Quad(new Vector3(-w*.52f,2.84f,-d/2),new Vector3(w*.52f,2.84f,-d/2),
                       new Vector3(w*.52f,2.35f,-d/2-.88f),new Vector3(-w*.52f,2.35f,-d/2-.88f),awning);
                f.Box(0,2.29f,-d/2-.865f,w*1.04f,.15f,.12f,awning*.80f);
                f.Box(0,3.25f,-d/2-.085f,w*.72f,.49f,.12f,StreetPalette.Timber);
                f.Box(0,3.49f,-d/2-.154f,w*.72f,.027f,.018f,StreetPalette.Ivory*.66f);
                for(int stripe=0;stripe<6;stripe++)
                    f.Box((stripe-2.5f)*w/6,2.26f,-d/2-.884f,w*.072f,.018f,.040f,StreetPalette.Ivory*.80f);
                f.Box(0,.14f,-d/2-.31f,w*.72f,.17f,.64f,StreetPalette.Pavement);
                if(t.Id%3==0)
                {
                    float sx=w*.29f;
                    f.Box(sx,1.31f,-d/2-.185f,w*.30f,1.81f,.055f,StreetPalette.Steel*.81f);
                    for(int l=0;l<12;l++)
                        f.Box(sx,.45f+l*.145f,-d/2-.219f,w*.30f,.026f,.017f,StreetPalette.Tile*.86f);
                }
            }
            else if(t.Kind==Kind.House)
            {
                float side=t.Id%2==0?-1:1;
                float x=w*.21f*side;
                f.Box(x,1.05f,-d*.50f-.077f,1.04f,2.10f,.14f,StreetPalette.Timber*.76f);
                f.Box(x,1.30f,-d*.50f-.151f,.72f,.96f,.026f,Glass*1.38f);
                for(int slat=-3;slat<=3;slat++)
                    f.Box(x+slat*.108f,1.30f,-d*.50f-.173f,.039f,1f,.022f,StreetPalette.Timber);
                f.Box(x,.10f,-d*.50f-.25f,1.38f,.16f,.51f,StreetPalette.Pavement);
                f.Box(x,2.18f,-d*.50f-.24f,1.49f,.11f,.58f,roof);
                f.Box(x+.67f,1.74f,-d*.50f-.099f,.16f,.25f,.16f,LitWindow*.90f);
            }
        }
        public void Restore(int round=1)
        {
            ClearStreetSight();
            ClearRubble();
            foreach(var target in Targets)
            {
                if(target.IsTraffic)continue;
                bool available=target.FirstRound<=round;
                if(target.Model.activeSelf!=available)target.Model.SetActive(available);
            }
            if(northYard!=null&&northYard.activeSelf!=(round>=3))northYard.SetActive(round>=3);
            ResetStreetLife();
        }
        public void Dispose()
        {
            if(StreetSun!=null)StreetSun.enabled=false;
            if(worldLettering!=null)
            {
                Font.textureRebuilt-=UpdateLetteringAtlas;
                Discard(worldLettering);
            }
            if(streetMaterial!=null)Discard(streetMaterial);
            Discard(Root);
            foreach(var mesh in meshes) Discard(mesh);
        }
        private static void Discard(Object item)
        {
            if(Application.isPlaying)Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
        private float Next(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
    }
}
