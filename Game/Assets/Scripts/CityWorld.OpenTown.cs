using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        public const float TownLimit=386;
        public static readonly float[] TownStreetsX={-366,-300,-236,-170,-114,-56,0,62,126,190,252,312,374};
        public static readonly float[] TownStreetsZ={-360,-302,-240,-170,-100,-30,42,114,184,254,324,378};
        public static readonly string[] TownAreas={"末広商店街","榎坂の森","潮見中央","東ふ頭"};
        public static readonly string[] TownTracks={"kyoto","matsumoto","hakodate","onomichi"};
        public readonly List<Target> TownLandmarks=new(4);
        private readonly Forms marketPlanters=new();
        private static readonly Color TownStone=ToyPalette.Pavement;
        private static readonly Color TownNeon=new Color(1.48f,.43f,.61f);
        private static readonly Color TownFern=ToyPalette.Pine;
        private static readonly Color TownDock=new Color32(97,132,136,255);
        private static readonly Color TownWater=new Color32(52,126,144,255);
        private static readonly string[] MarketSigns={"青果","乾物","茶舗","古本","豆腐","金物","喫茶","電器"};

        public static int TownArea(Vector2 p)=>p.x<-118?1:p.x>=221?3:p.y<-168?0:2;

        private void BuildOpenTown()
        {
            ground.Box(0,-.30f,0,850,.6f,850,new Color32(137,145,130,255),CityFinish.BasePlate);
            ground.Box(-273,0,0,308,.016f,825,ToyPalette.Moss*.85f,CityFinish.BasePlate);
            ground.Box(112,0,-283,447,.016f,235,new Color32(163,144,125,255),CityFinish.BasePlate);
            ground.Box(320,0,30,141,.018f,740,TownDock*.93f,CityFinish.BasePlate);
            ground.Box(424,.004f,0,66,.022f,843,TownWater,CityFinish.Water);
            ground.Box(388,.026f,0,3.5f,.052f,778,TownStone,CityFinish.Slabs);
            for(int i=0;i<120;i++)
            {
                float x=Next(392,448),z=Next(-409,409);
                ground.Box(x,.018f,z,Next(3,12),.005f,Next(.10f,.26f),TownWater*Next(1.05f,1.7f));
            }
            foreach(float x in TownStreetsX)
                DrawRoad(new Vector2(x,-379),new Vector2(x,388),TownRoadWidth(x),x>=-114&&x<221);
            foreach(float z in TownStreetsZ)
                DrawRoad(new Vector2(-382,z),new Vector2(386,z),z==-302||z==42?12:8,z!=-360);
            for(int z=1;z<TownStreetsZ.Length-1;z++)
                for(int x=4;x<TownStreetsX.Length-1;x++)
                    Crosswalk(new Vector2(TownStreetsX[x],TownStreetsZ[z]+5.1f),true);

            for(int row=0;row<TownStreetsZ.Length-1;row++)
                for(int column=0;column<TownStreetsX.Length-1;column++)
                    FillTownBlock(column,row);

            foreach(float x in TownStreetsX)
            {
                for(int i=0;i<69;i++)
                {
                    float z=-365+i*10.7f+Next(-1.9f,1.9f);
                    if(x==0||NearTownJunction(z))continue;
                    Vector2 at=new(x+((i%2==0)?-1.55f:1.65f),z);
                    if(TownLandmarkClearance(at,22))continue;
                    int area=TownArea(at);
                    if(i%9==0&&area!=1)Place(Kind.Vendor,at.x,at.y,0);
                    else if(i%7==1&&area!=1)Place(Kind.ParkedCar,at.x,at.y,0);
                    else if(i%4==2&&area!=1)
                    {
                        var kit=(area,i%3) switch
                        {
                            (0,0)=>StreetAmenity.Phone,(0,1)=>StreetAmenity.Lockers,
                            (2,0)=>StreetAmenity.Meter,(2,1)=>StreetAmenity.BusStop,
                            (3,0)=>StreetAmenity.Lockers,_=>StreetAmenity.Utility
                        };
                        float side=i%8==2?-1:1;
                        var verge=new Vector2(x+side*(TownRoadWidth(x)*.5f+1.08f),z);
                        BuildStreetAmenity(kit,verge,side*90);
                    }
                    else TownProp(i%8,at,area);
                }
                for(int i=0;i<23;i++)
                {
                    float z=-364+i*32.0f;
                    if(NearTownJunction(z))continue;
                    Vector2 lamp=new(x+TownRoadWidth(x)*.5f+1.3f,z);
                    ground.Box(lamp.x,2.12f,lamp.y,.12f,4.23f,.12f,StreetPalette.Steel);
                    ground.Box(lamp.x-.26f,4.2f,lamp.y,.62f,.20f,.28f,StreetPalette.Lamp);
                    if(x>-114)GroundGlow(lamp,5.8f);
                }
            }
            // A visible supply line reaches the first modification before the first heavy object.
            OpeningRoadSign=Place(Kind.Sign,0,-334,0);
            TownProp(0,new Vector2(0,-330),0);
            TownProp(2,new Vector2(0,-325),0);
            TownProp(3,new Vector2(0,-320),0);
            Place(Kind.Crate,0,-314,0);
            OpeningVendor=Place(Kind.Vendor,0,-289,0);
            TownProp(4,new Vector2(0,-282),0);
            Place(Kind.Handcart,0,-274,0);
            Place(Kind.ParkedCar,0,-265,0);
            Place(Kind.Vendor,0,-256,0);
            TownProp(7,new Vector2(0,-247),0);
            Place(Kind.Sign,0,-236,0);
            for(int i=0;i<9;i++) RoadArrow(new Vector2(-3.6f,-335+i*11f),Vector2.up,StreetPalette.Ochre*.67f);

            // The main avenue introduces each new weight class. Side streets let the player build
            // score elsewhere and double back if they reach a heavier target before its upgrade.
            foreach(float z in new[]{-220f,-206,-192,-178,-164,-150})
                if(((int)z/14)%2==0)TownProp(5,new Vector2(0,z),0);
                else Add(Kind.Shop,new Vector2(0,z),new Vector2(3.85f,3.6f),5.1f,0,null);
            Place(Kind.Crate,0,-139,0);
            for(int i=0;i<10;i++)
                MakeTownBuilding(new Vector2(0,-129+i*13f),new Vector2(4.4f,3.7f),7.5f+i%3,4,i%4,
                    i%3==0?3:2);
            Place(Kind.Vendor,0,-5,0);
            for(int i=0;i<10;i++)
                MakeTownBuilding(new Vector2(0,1+i*16f),new Vector2(4.5f,4.6f),15+i%4*3,5,i%4,2);
            for(int i=0;i<13;i++)
                MakeTownBuilding(new Vector2(17+i*14.2f,42),new Vector2(4.75f,5.25f),14+i%3*3.3f,5,i%4,2);

            AddDirectionBoard(new Vector2(7,-342),"末広商店街",StreetPalette.Ochre);
            AddDirectionBoard(new Vector2(-124,39),"榎坂の森",StreetPalette.Mint);
            AddDirectionBoard(new Vector2(8,-161),"潮見中央",StreetPalette.Ochre);
            AddDirectionBoard(new Vector2(7,40),"電飾通り　→",StreetPalette.Mint);
            AddDirectionBoard(new Vector2(229,-110),"東ふ頭",StreetPalette.Mint);
            BuildTownLandmarks();
            CastStreetShadow(Attach("Market planting kit",marketPlanters,Root.transform));
        }

        private static float TownRoadWidth(float x)=>x==0?13:x<-118?7:x>=252?10:9;
        private static bool NearTownJunction(float z)
        {
            foreach(float road in TownStreetsZ)if(Mathf.Abs(z-road)<6.8f)return true;
            return false;
        }

        private static readonly Vector2[] TownLandmarkSites={new(-236,42),new(62,114),new(252,-100),new(312,184)};
        private static bool TownLandmarkClearance(Vector2 at,float radius)
        {
            foreach(var site in TownLandmarkSites)if((site-at).sqrMagnitude<radius*radius)return true;
            return false;
        }

        private void FillTownBlock(int column,int row)
        {
            float left=TownStreetsX[column],right=TownStreetsX[column+1],near=TownStreetsZ[row],far=TownStreetsZ[row+1];
            Vector2 center=new((left+right)*.5f,(near+far)*.5f);
            int area=TownArea(center);
            Color paving=area==0?new Color32(181,154,131,255):area==3?TownDock:
                new Color32(163,169,165,255);
            if(area==1)
            {
                for(int i=0;i<18;i++)
                {
                    var p=new Vector2(Mathf.Lerp(left+7,right-7,Next(0,1)),Mathf.Lerp(near+7,far-7,Next(0,1)));
                    if(TownLandmarkClearance(p,14))continue;
                    float size=Next(2.5f,6.5f);
                    float height=Next(1.1f,2.7f);
                    Color turf=ToyPalette.Moss*Next(.82f,1.16f);
                    ground.MoldedBox(p.x,height*.24f,p.y,size*1.67f,height*.49f,size*1.40f,.62f,turf,CityFinish.Foliage);
                    if(i%3==1)
                        for(int peg=-1;peg<=1;peg+=2)
                            ground.Peg(p.x+peg*size*.31f,p.y-size*.26f,height*.483f,.23f+.037f*size,turf*1.045f);
                    if(i%3==0)TownTree(p,Next(7,14),i%2==0);
                }
                foreach(int side in new[]{-1,1})
                {
                    Vector2 p=new(center.x+side*(right-left)*.26f,near+10);
                    if(!TownLandmarkClearance(p,14))TownProp(8,p,1);
                }
                return;
            }
            ground.Box(center.x,.014f,center.y,right-left-13,.018f,far-near-12,paving*.94f,CityFinish.BasePlate);
            int columns=area==3?2:3;
            for(int side=0;side<2;side++)
            for(int slot=0;slot<columns;slot++)
            {
                Vector2 at=new(Mathf.Lerp(left+12,right-12,(slot+.20f)/(columns-.6f))+Next(-1.2f,1.2f),
                    Mathf.Lerp(near+11,far-11,side)+Next(-1.4f,1.4f));
                if(TownLandmarkClearance(at,13))continue;
                if(area==0)
                {
                    Kind kind=(slot+row+side)%3!=1?Kind.Shop:Kind.House;
                    float angle=side==0?0:180;
                    if(kind==Kind.Shop&&slot%2==0)
                    {
                        int frontage=(row+column+side+slot)%5;
                        var kit=frontage switch {0=>FrontageStyle.MarineShop,1=>FrontageStyle.RepairShop,_=>FrontageStyle.DyeShop};
                        Add(kind,at,new Vector2(4.2f,5.15f),4.7f+Next(0,1.3f),angle,null,
                            kit,MarketSigns[(slot+row+column+side)%MarketSigns.Length]);
                    }
                    else
                        Add(kind,at,new Vector2(4.2f,5.15f),4.7f+Next(0,1.3f),angle,null);
                    var stall=at+Driving.Rotate(new Vector2((slot%2==0?1:-1)*2.7f,-6.35f),angle);
                    TownProp(slot%3,stall,area);
                }
                else
                {
                    int style=(slot+column+2*side+row)%4;
                    bool tower=area==2&&style!=0;
                    float height=tower?Next(13,23)+(style==3?8:0):Next(5.8f,10);
                    Vector2 half=new(tower?5.1f:6.4f,tower?6f:7.1f);
                    MakeTownBuilding(at,half,height,tower&&style>=2?5:4,style,area);
                }
            }
            if(area==0)
            {
                float width=right-left-24;
                ground.Box(center.x,.027f,center.y,width,.016f,9.5f,TownStone*.91f,CityFinish.Setts);
                for(int side=-1;side<=1;side+=2)
                    for(int bench=-1;bench<=1;bench+=2)
                    {
                        Vector2 at=center+new Vector2(bench*width*.29f,side*4.05f);
                        if(!TownLandmarkClearance(at,16))MarketPlanter(at,(column+row+side+bench+2)%4);
                    }
                for(int i=0;i<3;i++)
                {
                    Vector2 p=new Vector2(Mathf.Lerp(left+12,right-12,(i+.5f)/3f),center.y+Next(-1.7f,1.7f));
                    if(!TownLandmarkClearance(p,14))TownStall(p,(i+row+column)%MarketSigns.Length);
                }
                for(int i=0;i<8;i++)
                {
                    float x=Mathf.Lerp(left+12,right-12,i/7f);
                    ground.Box(x,4.1f,center.y-4.5f,.24f,.32f,.23f,i%2==0?StreetPalette.Lamp:TownNeon);
                }
                ground.Wire(XYZ(center-Vector2.right*(width*.5f)-Vector2.up*4.5f,4.22f),
                    XYZ(center+Vector2.right*(width*.5f)-Vector2.up*4.5f,4.22f),.12f,StreetPalette.Timber);
                return;
            }
            if(area==2)
            {
                var mid=new Vector2(Mathf.Lerp(left,right,.44f),center.y);
                if(!TownLandmarkClearance(mid,18))
                    MakeTownBuilding(mid,new Vector2(5.8f,5.6f),18+row%4,5,1+column%3,2);
            }
            Vector2 deliveryBay=center+Vector2.right*Next(-5,5);
            if(area==3&&!TownLandmarkClearance(deliveryBay,16))TownProp(row%2==0?5:6,deliveryBay,area);
        }

        private void MarketPlanter(Vector2 at,int style)
        {
            Color edge=style%2==0?ToyPalette.Orange:ToyPalette.Teal;
            marketPlanters.MoldedBox(at.x,.115f,at.y,2.60f,.20f,.88f,.068f,ToyPalette.Pavement);
            marketPlanters.MoldedBox(at.x,.29f,at.y,2.34f,.31f,.73f,.082f,edge*.86f);
            marketPlanters.Box(at.x,.464f,at.y,2.18f,.09f,.61f,StreetPalette.Timber*.88f);
            for(int cluster=-2;cluster<=2;cluster++)
            {
                float x=at.x+cluster*.39f;
                float y=.63f+Mathf.Abs(cluster%2)*.10f;
                var leaf=Color.Lerp(ToyPalette.Pine,ToyPalette.Moss,(cluster+2)*.18f);
                marketPlanters.MoldedBox(x,y,at.y,.51f,.37f,.49f,.09f,leaf,CityFinish.Foliage);
                if((style+cluster+2)%3==0)marketPlanters.Peg(x,at.y,y+.181f,.115f,ToyPalette.Trim);
            }
        }

        private void TownStall(Vector2 at,int style)
        {
            var f=new Forms();
            Color canvas=style%3==0?StreetPalette.Ochre:style%3==1?StreetPalette.Vermilion:StreetPalette.Mint*.67f;
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                f.Box(x*1.58f,1.47f,z*1.14f,.12f,2.94f,.12f,StreetPalette.Timber*1.44f);
            f.Box(0,.74f,-.28f,3.05f,.79f,1.63f,StreetPalette.Timber*1.35f);
            f.MoldedBox(0,1.16f,-.28f,3.25f,.16f,1.88f,.051f,ToyPalette.Cream);
            for(int i=-3;i<=3;i++)
            {
                Color panel=i%2==0?canvas:ToyPalette.Cream;
                f.MoldedBox(i*.52f,3f,0,.516f,.23f,2.83f,.065f,panel);
                f.MoldedBox(i*.52f,1.30f,-.36f,.36f,.24f,.47f,.056f,i%2==0?canvas*.91f:StreetPalette.Ochre);
            }
            var stall=AddTown(Kind.Shop,at,new Vector2(1.9f,1.45f),3.0f,3,canvas,f,score:690);
            Letter(stall.Model.transform,MarketSigns[style],new Vector3(0,2.65f,-1.45f),Quaternion.identity,.12f,StreetPalette.Ivory);
        }

        private Target AddTown(Kind kind,Vector2 at,Vector2 half,float height,int tier,Color color,Forms form,
            string landmark=null,int score=0)
        {
            var model=Attach(landmark??kind.ToString(),form,Root.transform);
            model.transform.position=XYZ(at);
            var target=new Target{Kind=kind,Id=nextId++,Model=model,Position=at,Half=half,Tier=tier,
                Height=height,Tint=color,LandmarkName=landmark,ScoreValue=score};
            Targets.Add(target);
            if(tier>=3)CastStreetShadow(model);
            if(landmark!=null)
            {
                TownLandmarks.Add(target);
                Letter(model.transform,landmark,new Vector3(0,3.25f,-half.y-.44f),Quaternion.identity,.23f,StreetPalette.Ivory);
            }
            return target;
        }

        private void MakeTownBuilding(Vector2 at,Vector2 half,float height,int tier,int style,int area)
        {
            var f=new Forms();
            Color wall=area==3?Color.Lerp(TownDock,ToyPalette.Orange,(style%3)*.14f):ToyPalette.Walls[(style+1)%ToyPalette.Walls.Length];
            Color lid=ToyPalette.Roofs[(style+1)%ToyPalette.Roofs.Length];
            float w=half.x*2,d=half.y*2;
            f.MoldedBox(0,.155f,0,w+1.06f,.31f,d+1.06f,.095f,TownStone*.97f);
            f.MoldedBox(0,height*.50f,0,w,height,d,.22f,wall,area==3?CityFinish.Metal:CityFinish.Plaster);
            f.MoldedBox(0,height+.12f,0,w+.42f,.42f,d+.42f,.13f,lid);
            if(area==3)
            {
                f.Roof(w+.56f,height+.25f,d+.46f,1.36f,lid*1.15f,CityFinish.RoofTile);
                for(int shutter=-1;shutter<=1;shutter++)
                {
                    float x=shutter*w*.28f;
                    f.Box(x,1.82f,-half.y-.07f,w*.21f,3.6f,.15f,StreetPalette.Steel*.66f);
                    for(int bar=1;bar<10;bar++)
                        f.Box(x,bar*.34f,-half.y-.16f,w*.21f,.043f,.045f,TownDock*1.32f);
                }
            }
            else
            {
                float unitX=style%2==0?-1.6f:1.7f;
                f.MoldedBox(unitX,height+.91f,1.2f,w*.36f,1.3f,d*.38f,.16f,wall*.82f);
                f.MoldedBox(unitX,height+1.59f,1.2f,w*.39f,.22f,d*.41f,.047f,lid*1.45f);
                for(int peg=-1;peg<=1;peg++)f.Peg(peg*w*.26f,-d*.30f,height+.34f,.30f,lid*1.17f);
                for(int floor=1;floor<(int)(height/2.55f);floor++)
                {
                    Color joint=Color.Lerp(wall,lid,.28f);
                    f.Box(0,floor*2.55f-.83f,0,w+.082f,.095f,d+.082f,joint);
                }
                for(int floor=1;floor<(int)(height/2.55f);floor++)
                    for(int window=-2;window<=2;window++)
                    {
                        Color shade=(window+floor+style)%4==0?StreetPalette.Lamp*.73f:ToyPalette.Glass;
                        float y=floor*2.55f,x=window*w*.174f,z=window*d*.174f;
                        Color frame=Color.Lerp(ToyPalette.Cream,lid,style%2==0?.36f:.65f);
                        f.Box(x,y,-half.y-.043f,w*.143f,1.19f,.142f,frame);
                        f.Box(x,y,-half.y-.118f,w*.113f,.91f,.036f,shade,CityFinish.Glass);
                        f.Box(x,y-.577f,-half.y-.128f,w*.138f,.102f,.235f,frame*1.10f);
                        f.Box(x,y,half.y+.052f,w*.139f,1.14f,.13f,frame);
                        f.Box(x,y,half.y+.124f,w*.112f,.91f,.034f,shade,CityFinish.Glass);
                        f.Box(half.x+.049f,y,z,.135f,1.15f,d*.142f,frame);
                        f.Box(half.x+.126f,y,z,.039f,.91f,d*.112f,shade,CityFinish.Glass);
                    }
                Color stripe=style%2==0?TownNeon:StreetPalette.Mint*1.29f;
                f.Box(-half.x+.55f,height*.52f,-half.y-.11f,.35f,height*.69f,.23f,stripe);
                f.Box(0,2.85f,-half.y-.43f,w*.76f,.25f,.93f,stripe*.83f);
            }
            AddTown(Kind.Block,at,half,height,tier,wall,f,score:tier==5?3200:1600);
        }

        private void TownTree(Vector2 at,float height,bool conifer)
        {
            var f=new Forms();
            ToyTreeShape(f,height,conifer?TreeForm.Conifer:TreeForm.Broadleaf,
                (Mathf.Abs(Mathf.RoundToInt(at.x+at.y))%17),conifer?TownFern:Color.Lerp(TownFern,ToyPalette.Moss,.42f));
            AddTown(Kind.Tree,at,new Vector2(.94f,.92f),height,3,TownFern,f,score:430);
        }

        private void TownProp(int item,Vector2 at,int area)
        {
            if(area==1&&item%3==1){TownTree(at,Next(6,10),true);return;}
            if(item==1){Place(Kind.Cone,at.x,at.y,0);return;}
            var f=new Forms();
            Kind type;
            Color tint;
            Vector2 half;
            float h;
            int tier=1;
            switch(item)
            {
                case 0:
                    type=Kind.Bin;tint=ToyPalette.Teal;half=new(.42f,.38f);h=1.04f;
                    f.MoldedBox(0,.49f,0,.70f,.94f,.67f,.075f,tint);
                    f.MoldedBox(0,.96f,0,.80f,.16f,.74f,.054f,tint*1.20f);
                    f.Box(0,1.061f,-.067f,.24f,.052f,.14f,ToyPalette.Navy);
                    f.Box(0,.65f,-.343f,.18f,.17f,.019f,ToyPalette.Cream);
                    break;
                case 2:
                    type=Kind.Bicycle;tint=StreetPalette.Ochre;half=new(.33f,.91f);h=1.24f;
                    for(int z=-1;z<=1;z+=2)f.Wheel(0,.37f,z*.59f,.35f,.083f,Rubber,StreetPalette.Steel);
                    f.Wire(new Vector3(0,.37f,-.59f),new Vector3(0,.93f,.14f),.16f,tint);
                    f.Wire(new Vector3(0,.39f,.59f),new Vector3(0,1.13f,.44f),.16f,tint);
                    f.Box(0,.93f,-.17f,.24f,.11f,.29f,Rubber);
                    f.Box(0,1.17f,.49f,.62f,.07f,.09f,StreetPalette.Steel);
                    break;
                case 3:
                    type=Kind.Banner;tint=area==1?TownFern*1.45f:TownNeon;half=new(.34f,.24f);h=2.5f;
                    f.Box(0,1.25f,0,.10f,2.50f,.10f,StreetPalette.Steel);
                    f.Box(.32f,1.80f,.04f,.63f,1.04f,.040f,tint);
                    f.Box(.32f,1.82f,.07f,.32f,.055f,.02f,StreetPalette.Ivory);
                    f.Box(0,.13f,0,.57f,.26f,.48f,TownStone);
                    break;
                case 4:
                    type=Kind.Scooter;tint=new Color32(102,183,193,255);half=new(.48f,.95f);h=1.38f;tier=2;
                    for(int z=-1;z<=1;z+=2)f.Wheel(0,.28f,z*.59f,.28f,.23f,Rubber,StreetPalette.Steel);
                    f.Box(0,.55f,-.25f,.78f,.46f,1.09f,tint);
                    f.Box(0,.87f,-.30f,.63f,.16f,.66f,Rubber);
                    f.Box(0,.80f,.51f,.65f,.69f,.28f,tint);
                    f.Box(0,1.24f,.48f,.93f,.13f,.17f,StreetPalette.Steel);
                    break;
                case 5:
                    type=Kind.Truck;tint=area==3?TownDock*1.47f:StreetPalette.Ochre*.78f;
                    tier=3;half=new(1.50f,3.3f);h=3.28f;
                    f.Box(0,1.85f,-.77f,2.88f,2.84f,4.34f,tint);
                    f.Box(0,1.64f,2.06f,2.63f,2.10f,2.12f,StreetPalette.Ivory*.87f);
                    f.Box(0,2.24f,3.14f,2.02f,.59f,.08f,Glass*1.55f);
                    for(int z=-1;z<=1;z+=2)for(int x=-1;x<=1;x+=2)
                        f.Wheel(x*1.31f,.53f,z*1.95f,.52f,.27f,Rubber,StreetPalette.Steel);
                    break;
                case 6:
                    type=Kind.Railcar;tint=StreetPalette.Vermilion*.86f;tier=4;half=new(1.84f,6.8f);h=3.9f;
                    f.Box(0,2.2f,0,3.58f,3.08f,13.25f,tint);
                    f.Box(0,2.75f,0,3.66f,.37f,13.30f,StreetPalette.Ivory*.91f);
                    f.Box(0,3.84f,0,3.52f,.29f,13.21f,StreetPalette.Tile);
                    for(int z=-6;z<=6;z+=2)
                    {
                        f.Box(1.83f,2.86f,z,.08f,.85f,1.10f,Glass*1.4f);
                        f.Box(-1.83f,2.86f,z,.08f,.85f,1.10f,Glass*1.4f);
                    }
                    break;
                case 8:
                    type=Kind.Boulder;tint=TownStone*.93f;tier=3;half=new(1.58f,1.24f);h=2.37f;
                    f.Drum(0,0,0,1.38f,1.56f,1.28f,tint,7);
                    f.Drum(0,0,1.37f,.98f,1.27f,.53f,tint*1.17f,7);
                    break;
                default:
                    Place(item==7?Kind.Barricade:Kind.Crate,at.x,at.y,0);
                    return;
            }
            AddTown(type,at,half,h,tier,tint,f,score:tier>=3?tier==4?1300:540:0);
        }

        private void BuildTownLandmarks()
        {
            var gate=new Forms();
            for(int side=-1;side<=1;side+=2)
            {
                gate.Drum(side*5.1f,0,0,12.3f,.87f,.69f,StreetPalette.Vermilion*1.29f,11);
                gate.Drum(side*5.1f,0,0,2.3f,1.15f,1.03f,StreetPalette.Ink*1.8f,10);
            }
            gate.Box(0,10.9f,0,16.1f,.86f,1.52f,StreetPalette.Vermilion);
            gate.MoldedBox(0,13.1f,0,19.6f,1.12f,1.85f,.31f,ToyPalette.Red);
            gate.Roof(20.5f,13.70f,2.77f,.64f,ToyPalette.Navy,CityFinish.RoofTile);
            AddTown(Kind.Landmark,TownLandmarkSites[0],new Vector2(10.3f,2.5f),14.6f,4,
                StreetPalette.Vermilion,gate,"榎坂大鳥居",10000);

            var tower=new Forms();
            tower.MoldedBox(0,1.15f,0,15.5f,2.30f,15.5f,.36f,TownStone);
            tower.MoldedBox(0,9.6f,0,8.7f,16.1f,8.7f,.38f,new Color32(178,104,78,255),CityFinish.Brick);
            tower.MoldedBox(0,18.8f,0,10.15f,4.7f,10.15f,.31f,ToyPalette.Cream);
            tower.Roof(12.6f,21.1f,12.6f,4.5f,ToyPalette.Navy,CityFinish.RoofTile);
            tower.MoldedBox(0,18.82f,-5.08f,4.67f,4.25f,.23f,.068f,ToyPalette.Trim);
            tower.MoldedBox(0,18.82f,-5.228f,3.91f,3.83f,.10f,.028f,ToyPalette.Cream);
            tower.Drum(0,0,25.25f,6,1.15f,.16f,StreetPalette.Ochre,9);
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6;
                tower.Box(Mathf.Sin(a)*1.65f,18.8f+Mathf.Cos(a)*1.65f,-5.303f,.13f,.16f,.11f,StreetPalette.Ink);
            }
            tower.Box(0,19.44f,-5.31f,.14f,1.3f,.16f,StreetPalette.Ink);
            tower.Box(.50f,18.80f,-5.31f,1.04f,.13f,.16f,StreetPalette.Ink);
            AddTown(Kind.Landmark,TownLandmarkSites[1],new Vector2(7.9f,7.9f),31,5,
                StreetPalette.Ochre,tower,"潮見時計塔",18000);

            var wheel=new Forms();
            Vector3 hub=new(0,17.1f,0);
            wheel.Box(0,.49f,0,13f,.98f,7.5f,TownStone);
            foreach(int side in new[]{-1,1})
                wheel.Wire(new Vector3(side*5.8f,.75f,-.32f),hub,1.36f,TownDock*1.4f);
            for(int i=0;i<20;i++)
            {
                float a=i*Mathf.PI/10,b=(i+1)*Mathf.PI/10;
                Vector3 p=hub+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*13f;
                Vector3 q=hub+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*13f;
                wheel.Wire(p,q,.46f,TownNeon);
                if(i%2==0)
                {
                    wheel.Wire(hub,p,.19f,StreetPalette.Steel*1.45f);
                    Color cabin=i%4==0?ToyPalette.Teal:ToyPalette.Chassis;
                    wheel.MoldedBox(p.x,p.y-1.0f,0,2.65f,1.61f,2.02f,.24f,cabin);
                    wheel.MoldedBox(p.x,p.y-.88f,-1.033f,2.10f,.88f,.10f,.03f,ToyPalette.Glass,CityFinish.Glass);
                    wheel.Peg(p.x,0,p.y-.184f,.26f,cabin*1.15f);
                }
            }
            AddTown(Kind.Landmark,TownLandmarkSites[2],new Vector2(13.7f,3.9f),31,5,TownNeon,wheel,"東ふ頭観覧車",20000);

            var crane=new Forms();
            Color steel=new Color32(86,157,177,255);
            for(int x=-1;x<=1;x+=2)
            for(int z=-1;z<=1;z+=2)
            {
                crane.Box(x*7.3f,10.6f,z*4.45f,1.4f,21.2f,1.28f,steel);
                crane.Box(x*7.3f,.68f,z*4.45f,2.86f,1.36f,2.68f,StreetPalette.Tile);
                crane.Wire(new Vector3(x*7.3f,10,z*4.45f),new Vector3(x*4.4f,19.8f,0),.82f,steel);
            }
            crane.Box(0,22.2f,0,16.6f,2.37f,11.19f,steel);
            crane.Box(-2.8f,24.6f,0,29.3f,2.10f,2.45f,StreetPalette.Ochre);
            crane.Box(6,27.5f,1.85f,3.85f,3.7f,4.55f,steel*1.43f);
            crane.Box(6,27.65f,-.47f,3.15f,1.6f,.18f,StreetPalette.Lamp*.92f);
            crane.Box(-14,18,0,.23f,12,.23f,Rubber*1.68f);
            crane.Box(-14,11.5f,0,1.19f,1.65f,.72f,StreetPalette.Ochre);
            AddTown(Kind.Landmark,TownLandmarkSites[3],new Vector2(8.8f,5.5f),29,6,steel,crane,"潮見港ガントリークレーン",34000);
            for(int i=0;i<TownLandmarkSites.Length;i++)
                for(int spoke=0;spoke<8;spoke++)
                {
                    Vector2 pos=TownLandmarkSites[i]+Driving.Rotate(Vector2.up,22.5f+45*spoke)*15;
                    if(i==0)TownTree(pos,6+spoke%3,spoke%2==0);
                    else if(spoke%2==0)TownStall(pos,(spoke+i)%MarketSigns.Length);
                    else if(i>=2)TownProp(5,pos,3);
                    else TownProp(4,pos,2);
                }
        }
    }
}
