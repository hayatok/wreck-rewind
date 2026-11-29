using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private static readonly Color[] StoneWalls={new Color32(218,198,165,255),new Color32(192,173,152,255),
            new Color32(173,165,161,255),new Color32(148,163,158,255),new Color32(197,154,136,255)};
        private static readonly Color[] CanalWalls={new Color32(173,109,91,255),new Color32(223,199,160,255),
            new Color32(161,132,101,255),new Color32(180,133,111,255),new Color32(134,123,117,255)};
        private static readonly Color[] ShopColors={new Color32(176,69,77,255),new Color32(64,123,123,255),
            new Color32(57,91,132,255),new Color32(154,104,67,255),new Color32(108,96,137,255)};
        private const float FacadeCellSize=15;
        private readonly Dictionary<Vector2Int,List<(RealCity.Shape shape,float height)>> facadeNeighbors=new();

        private IEnumerable<object> BuildRealArchitecture()
        {
            var selected=new HashSet<RealCity.Shape>(RealMap.Landmarks);
            var parts=RealMap.Parts.Where(p=>p.Area>7&&p.Rim.Length<=90).ToArray();
            var partIndex=parts.GroupBy(part=>part.Id).ToDictionary(group=>group.Key,group=>group.First());
            IndexFacadeNeighbors();
            var steelLandmarks=RealMap.Landmarks.Where(shape=>shape.Rim!=null&&
                RealCity.Get(shape.Tags,"tower:construction")=="lattice").ToArray();
            int batch=0;
            foreach(var shape in RealMap.Buildings.OrderByDescending(s=>selected.Contains(s)).ThenBy(s=>s.Center.sqrMagnitude).Take(1850))
            {
                // Web players reclaim the temporary mesh builders between frames.
                if(++batch%18==0)yield return null;
                if(!RealCity.Near(shape.Center,14)||shape.Rim.Length>170||roadConflicts.Contains(shape))continue;
                if(steelLandmarks.Any(tower=>shape!=tower&&IsSeparateTowerComponent(shape,tower)))continue;
                var outline=BuildingOutline.Create(shape.Rim,shape.Holes);
                if(outline==null)continue;
                var bounds=RealBounds(outline.Vertices);
                var center=new Vector2(bounds.center.x,bounds.center.z);
                var half=new Vector2(bounds.extents.x,bounds.extents.z);
                if(Mathf.Min(half.x,half.y)<.72f)continue;
                string name=selected.Contains(shape)?shape.Landmark:null;
                string building=RealCity.Get(shape.Tags,"building");
                if(RealCity.Get(shape.Tags,"amenity")=="place_of_worship"&&RealCity.Get(shape.Tags,"religion")=="muslim")
                    building="mosque";
                string roof=RealCity.Get(shape.Tags,"roof:shape");
                bool mosque=building=="mosque";
                bool sanctuary=building is "church" or "cathedral" or "chapel" or "mosque";
                var use=ClassifyBuilding(shape,building);
                bool apartments=use==BuildingUse.Apartments||building is "apartments" or "dormitory";
                bool house=use==BuildingUse.House||building is "house" or "detached" or "semidetached_house" or "terrace";
                string visualUse=use switch
                {
                    _ when apartments=>"apartments",
                    _ when house=>building is "yes" or "residential"?"house":building,
                    BuildingUse.Office=>"office",
                    BuildingUse.Convenience=>"convenience",BuildingUse.Supermarket=>"supermarket",
                    BuildingUse.Mall=>"mall",BuildingUse.Civic=>"civic",_=>building
                };
                float height=BuildingHeight(shape,visualUse);
                int style=StableVariant(shape.Id)%30;
                CityFinish wallFinish=Appearance.Wall(shape,visualUse,height,style);
                Color wall=TaggedColor(RealCity.Get(shape.Tags,"building:colour"),DetailedStreets?
                    Appearance.WallColor(wallFinish,style):(RealMap.European?CanalWalls:StoneWalls)[style%5]);
                var adjacent=ClosestStreet(center);
                if(sanctuary)
                {
                    use=BuildingUse.Other;
                    if(roof=="")roof=mosque?"flat":"gabled";
                }
                bool activeFront=HasStorefront(use);
                if(roof=="")
                {
                    bool narrow=shape.Area<170&&Mathf.Min(half.x,half.y)<6.7f;
                    if(!house&&!apartments&&use is BuildingUse.Convenience or BuildingUse.Supermarket or BuildingUse.Mall or BuildingUse.Office)
                        roof="flat";
                    else if((RealMap.European||Appearance.CanalFronts)&&narrow&&height<24)roof=style%3==0?"hipped":"gabled";
                    else if(house&&height<16&&style%4!=0)roof="gabled";
                    else if(RealMap.Japanese&&height<8.6f&&narrow&&style%5==0)roof="hipped";
                    else if(Appearance.Warm&&narrow&&height<13&&style%4!=1)roof="hipped";
                    else roof="flat";
                }
                var (roofFinish,defaultRoofColor)=Appearance.Roof(shape,roof,wallFinish,style);
                if(sanctuary&&RealCity.Get(shape.Tags,"roof:material")=="")defaultRoofColor=mosque?
                    new Color32(198,185,149,255):new Color32(109,121,137,255);
                Color roofColor=TaggedColor(RealCity.Get(shape.Tags,"roof:colour"),defaultRoofColor);
                bool industrial=building is "warehouse" or "industrial" or "hangar";
                var form=new Forms();
                float clearance=RealCity.GroundClearance(shape.Tags);
                bool elevated=clearance>=3.4f||building=="roof";
                if(building=="pagoda"||RealMap.Japanese&&(building is "temple" or "shrine" or "gatehouse"||
                   name!=null&&RealCity.Get(shape.Tags,"religion")=="buddhist"))
                {
                    Temple(form,outline,center,height,building,roofColor);
                    wall=new Color32(177,73,65,255);
                }
                else if(name=="Westertoren")
                {
                    height=85;
                    BellTower(form,half,height,wall);
                }
                else if(RealCity.Get(shape.Tags,"tower:construction")=="lattice"&&name!=null)
                {
                    height=name=="東京タワー"?109:Mathf.Clamp(height,32,116);
                    LatticeTower(form,half,height);
                    wall=new Color32(198,89,62,255);
                }
                else
                {
                    float roofRise=Mathf.Clamp(RealCity.Number(RealCity.Get(shape.Tags,"roof:height"),
                        roof is "flat" or ""?0:sanctuary?height*.37f:Mathf.Min(half.x,half.y)*(roof=="skillion"?.28f:.61f)),0,height*.47f);
                    float min=Mathf.Clamp(building=="roof"?Mathf.Max(clearance,2.65f):clearance,0,145);
                    height=Mathf.Max(min+(elevated?.48f:1),height);
                    bool linked=RealMap.BuildingParts.TryGetValue(shape.Id,out var linkedIds);
                    var components=linked?linkedIds.Where(partIndex.ContainsKey).Select(id=>partIndex[id]).Take(22).ToArray():
                        parts.Where(part=>(part.Center-shape.Center).sqrMagnitude<=half.sqrMagnitude+12&&
                            RealCity.Inside(shape.Rim,part.Center)).Take(12).ToArray();
                    float partArea=components.Sum(part=>part.Area);
                    if(components.Length>0&&(linked||partArea>shape.Area*.65f&&partArea<shape.Area*1.9f))
                    {
                        foreach(var part in components)
                        {
                            float measured=BuildingHeight(part,building);
                            if(components.Any(other=>part!=other&&(other.Center-part.Center).sqrMagnitude<1.4f&&
                               Mathf.Abs(other.Area-part.Area)<part.Area*.16f&&BuildingHeight(other,building)>measured+1))continue;
                            var rim=BuildingOutline.Create(part.Rim,part.Holes);
                            if(rim==null)continue;
                            float from=Mathf.Clamp(RealCity.Number(RealCity.Get(part.Tags,"min_height"),
                                RealCity.Number(RealCity.Get(part.Tags,"building:min_level"),0)*3f),0,145);
                            float to=Mathf.Max(from+1,measured);
                            height=Mathf.Max(height,to);
                            var partWall=Appearance.Wall(part,building,to,style);
                            Color partColor=TaggedColor(RealCity.Get(part.Tags,"building:colour"),Appearance.WallColor(partWall,style));
                            string partShape=RealCity.Get(part.Tags,"roof:shape");
                            float partRise=Mathf.Clamp(RealCity.Number(RealCity.Get(part.Tags,"roof:height"),0),0,(to-from)*.58f);
                            if(partShape=="")partShape=partRise>.2f?"gabled":"flat";
                            var (partFinish,partRoof)=Appearance.Roof(part,partShape,partWall,style);
                            partRoof=TaggedColor(RealCity.Get(part.Tags,"roof:colour"),partRoof);
                            BuildingBody(form,rim,center,from,to,partRise,partShape,partColor,partRoof,
                                from<.2f?use:BuildingUse.Other,style,adjacent,
                                partWall,partFinish,part.Tags,sanctuary,industrial,apartments);
                        }
                    }
                    else
                    {
                        BuildingBody(form,outline,center,min,height,roofRise,roof,wall,roofColor,use,style,adjacent,
                            wallFinish,roofFinish,shape.Tags,sanctuary,industrial,apartments);
                        if(mosque&&roof=="flat"&&shape.Area>120&&RealCity.Inside(shape.Rim,shape.Center))
                            BuildMosqueCrown(form,shape.Center-center,Mathf.Min(half.x,half.y),height,wall,style);
                        if(building=="church"&&name!=null&&RealMap.European)
                        {
                            float x=half.x*.30f,z=half.y*.22f;
                            form.Drum(x,z,height-.2f,height*.24f,.63f,.14f,roofColor,8);
                            form.Box(x,height*1.24f,z,.07f,1.24f,.07f,RealWhite*.70f);
                            form.Box(x,height*1.24f+.12f,z,.78f,.07f,.07f,RealWhite*.70f);
                        }
                    }
                }
                int tier=name!=null?height>=30?6:shape.Importance>=6?5:4:
                    height>=27||shape.Area>=630?5:height>=13||shape.Area>=210?4:3;
                if(elevated&&name==null)
                {
                    var canopy=Attach("Elevated map structure",form,Root.transform);
                    canopy.transform.localPosition=XYZ(center);
                    CastStreetShadow(canopy);
                    overheadBuildings.Add(canopy);
                    continue;
                }
                AddWaterfrontFooting(form,outline,center);
                var target=AddTown(name!=null?Kind.Landmark:activeFront?Kind.Shop:tier>=4?Kind.Block:Kind.House,
                    center,half,height,tier,wall,form,score:name==null?900+tier*280:7700+tier*2100);
                if(name==null&&activeFront)target.Model.name=use.ToString();
                CastStreetShadow(target.Model);
                target.Outline=outline;
                if(name!=null)
                {
                    target.LandmarkName=name;
                    TownLandmarks.Add(target);
                }
                if(!DetailedStreets&&RealCity.Near(center,4))BuildingShadow(shape);
                if(adjacent!=null&&(name!=null||activeFront))
                {
                    string sign=name??StorefrontName(shape,use);
                    PlaceFacadeSign(target,outline,adjacent,sign,name!=null,style,use);
                }
            }

            foreach(var shape in RealMap.Landmarks.Where(item=>item.SiteForm!=null))
            {
                if(InsideStreetCorridor(shape.Center,-.28f)&&shape.SiteForm is not ("monument" or "artwork"))continue;
                var form=new Forms();
                float guessed=shape.SiteForm switch{"tower"=>20,"water_tower"=>27,"lighthouse"=>18,"obelisk"=>12,_=>6};
                float height=Mathf.Clamp(RealCity.Number(RealCity.Get(shape.Tags,"height"),guessed),3,100);
                float width=height>15?4.2f:2.3f;
                Color stone=new Color32(195,174,147,255);
                form.Box(0,.35f,0,width*1.5f,.7f,width*1.5f,stone*.78f);
                form.Box(0,.92f,0,width, .48f,width,stone);
                if(shape.SiteForm=="water_tower")
                {
                    for(int leg=0;leg<4;leg++)
                    {
                        var axis=new Vector2(leg is 1 or 2?1:-1,leg>1?1:-1);
                        form.Wire(XYZ(axis*width*.45f,.9f),XYZ(axis*width*.24f,height*.75f),.24f,RealMetal);
                        form.Wire(XYZ(axis*width*.35f,height*.32f),XYZ(new Vector2(-axis.y,axis.x)*width*.26f,height*.68f),
                            .12f,RealMetal*.85f);
                    }
                    form.Drum(0,0,height*.71f,height*.09f,width*.61f,width*.75f,stone*.71f,14);
                    form.Drum(0,0,height*.80f,height*.16f,width*.75f,width*.75f,stone,14);
                    form.Drum(0,0,height*.96f,height*.04f,width*.77f,width*.20f,RealMetal,14);
                    width*=1.17f;
                }
                else if(shape.SiteForm=="lighthouse")
                {
                    for(int band=0;band<5;band++)
                        form.Drum(0,0,1+band*(height-1)*.152f,(height-1)*.152f,width*(.54f-band*.045f),
                            width*(.495f-band*.045f),band%2==0?RealWhite:ToyPalette.Red,12);
                    form.Drum(0,0,height*.78f,.24f,width*.54f,width*.54f,RealMetal,12);
                    form.Drum(0,0,height*.80f,height*.14f,width*.31f,width*.31f,RealLight,10);
                    form.Drum(0,0,height*.94f,height*.06f,width*.48f,.06f,RealMetal,12);
                }
                else if(shape.SiteForm is "artwork" or "monument")
                {
                    Color bronze=new Color32(92,137,119,255);
                    form.MoldedBox(0,height*.19f,0,width*.72f,height*.31f,width*.67f,.10f,stone);
                    form.Drum(0,0,height*.32f,height*.22f,width*.21f,width*.23f,bronze,7);
                    form.MoldedBox(0,height*.62f,0,width*.64f,height*.31f,width*.43f,.13f,bronze);
                    form.Drum(0,0,height*.77f,height*.20f,width*.15f,width*.115f,bronze*1.09f,8);
                }
                else
                {
                    form.Drum(0,0,1.16f,height-1.1f,width*.34f,width*.11f,stone,shape.SiteForm=="obelisk"?4:8);
                    if(shape.SiteForm!="obelisk")form.Drum(0,0,height*.83f,height*.17f,width*.46f,width*.16f,stone*.81f,8);
                }
                AddTown(Kind.Landmark,shape.Center,Vector2.one*(width*.65f),height,height>15?5:4,stone,form,shape.Landmark,12200);
            }
            TownLandmarks.Sort((left,right)=>left.Tier.CompareTo(right.Tier));
        }

        private static bool IsSeparateTowerComponent(RealCity.Shape shape,RealCity.Shape tower)
        {
            float distance=(shape.Center-tower.Center).sqrMagnitude;
            if(distance<2&&Mathf.Abs(shape.Area-tower.Area)<tower.Area*.13f)return true;
            if(distance>Mathf.Max(40*40,tower.Area*.95f)&&!RealCity.Inside(tower.Rim,shape.Center))return false;
            return RealCity.Get(shape.Tags,"building")=="roof"||
                RealCity.Number(RealCity.Get(shape.Tags,"min_height"),0)>4;
        }

        private float BuildingHeight(RealCity.Shape shape,string building)
        {
            float levels=RealCity.Number(RealCity.Get(shape.Tags,"building:levels"),0);
            float fallback=levels>0?levels*3.12f:building switch
            {
                "pagoda"=>19,
                _=>Appearance.InferredHeight(shape,building)
            };
            return Mathf.Clamp(RealCity.Number(RealCity.Get(shape.Tags,"height"),fallback),2.8f,160);
        }

        private void IndexFacadeNeighbors()
        {
            foreach(var shape in RealMap.Buildings)
            {
                if(shape.Rim.Length>165||!RealCity.Near(shape.Center,26)||roadConflicts.Contains(shape))continue;
                var bounds=RealBounds(shape.Rim);
                var first=FacadeCell(new Vector2(bounds.min.x,bounds.min.z));
                var last=FacadeCell(new Vector2(bounds.max.x,bounds.max.z));
                float height=BuildingHeight(shape,RealCity.Get(shape.Tags,"building"));
                for(int x=Mathf.Max(first.x,-31);x<=Mathf.Min(last.x,31);x++)
                    for(int y=Mathf.Max(first.y,-31);y<=Mathf.Min(last.y,31);y++)
                    {
                        var key=new Vector2Int(x,y);
                        if(!facadeNeighbors.TryGetValue(key,out var items))facadeNeighbors[key]=items=new();
                        items.Add((shape,height));
                    }
            }
        }
        private static Vector2Int FacadeCell(Vector2 p)=>new(Mathf.FloorToInt(p.x/FacadeCellSize),
            Mathf.FloorToInt(p.y/FacadeCellSize));

        private bool CoveredFacade(Vector2 a,Vector2 b,Vector2 outward,float height,Dictionary<string,string> owner)
        {
            if(owner.ContainsKey("building:part"))return false;
            Vector2 near=Vector2.Lerp(a,b,.23f)+outward*.70f;
            Vector2 far=Vector2.Lerp(a,b,.77f)+outward*.70f;
            return Covered(near)&&Covered(far);
            bool Covered(Vector2 p)
            {
                if(!facadeNeighbors.TryGetValue(FacadeCell(p),out var block))return false;
                return block.Any(item=>item.shape.Tags!=owner&&item.height>height*.72f&&RealCity.Inside(item.shape.Rim,p));
            }
        }
        private static Color TaggedColor(string raw,Color fallback)
        {
            if(raw=="")return fallback;
            if(!ColorUtility.TryParseHtmlString(raw,out var color))
            {
                color=raw.ToLowerInvariant() switch
                {
                    "beige" or "cream"=>new Color32(223,207,167,255),
                    "terracotta" or "brick_red"=>new Color32(162,94,75,255),
                    "white"=>new Color32(229,227,207,255),
                    "grey" or "gray"=>new Color32(161,170,169,255),
                    "brown"=>new Color32(124,98,80,255),
                    _=>fallback
                };
            }
            return Color.Lerp(fallback,color,.64f);
        }
        private CitySegment ClosestStreet(Vector2 center)
        {
            CitySegment result=null;
            float nearest=55*55;
            foreach(var segment in realSegments)
            {
                float along=Mathf.Clamp(Vector2.Dot(center-segment.A,segment.Axis),0,segment.Length);
                float distance=(segment.A+segment.Axis*along-center).sqrMagnitude;
                if(distance>=nearest)continue;
                result=segment;nearest=distance;
            }
            return result;
        }

        private void BuildingBody(Forms form,BuildingOutline outline,Vector2 center,float low,float height,float rise,
            string roof,Color wall,Color lid,BuildingUse use,int style,CitySegment street,CityFinish wallFinish,
            CityFinish roofSurface,Dictionary<string,string> tags,bool sanctuary,bool industrial,bool apartments)
        {
            if(outline.Holes.Length>0)rise=0;
            float eave=Mathf.Max(low+.12f,height-rise);
            var rim=outline.Vertices;
            int longSide=0;
            for(int i=1;i<rim.Length;i++)
                if((rim[(i+1)%rim.Length]-rim[i]).sqrMagnitude>(rim[(longSide+1)%rim.Length]-rim[longSide]).sqrMagnitude)
                    longSide=i;
            Vector2 axis=(rim[(longSide+1)%rim.Length]-rim[longSide]).normalized;
            if(RealCity.Get(tags,"roof:orientation")=="across")axis=new Vector2(-axis.y,axis.x);
            if(roof=="skillion"&&RealCity.Number(RealCity.Get(tags,"roof:direction"),-1) is >=0 and <=360)
            {
                float degrees=RealCity.Number(RealCity.Get(tags,"roof:direction"),0)*Mathf.Deg2Rad;
                axis=new Vector2(-Mathf.Cos(degrees),Mathf.Sin(degrees));
            }
            Vector2 normal=new(-axis.y,axis.x);
            float min=rim.Min(p=>Vector2.Dot(p-center,normal)),max=rim.Max(p=>Vector2.Dot(p-center,normal));
            float ridge=(min+max)*.5f;
            bool skillion=roof=="skillion";
            float RiseAt(Vector2 p)
            {
                float off=Vector2.Dot(p-center,normal);
                float t=Mathf.InverseLerp(min,max,off);
                return eave+rise*(skillion?t:1-Mathf.Abs(t*2-1));
            }
            float winding=Mathf.Sign(RealCity.Area(rim));
            CityFinish masonry=DetailedStreets?wallFinish:CityFinish.Plain;
            CityFinish roofFinish=DetailedStreets?roofSurface:CityFinish.Plain;
            bool pitchedProfile=rise>.10f&&(roof is "hipped" or "pyramidal" or "dome" or "round" or "onion")&&
                IsConvex(rim,winding);
            bool glassFront=wallFinish==CityFinish.Glass;
            Vector2 roadAt=street==null?center-Vector2.one*15:
                street.A+street.Axis*Mathf.Clamp(Vector2.Dot(center-street.A,street.Axis),0,street.Length);
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 a=rim[i],b=rim[(i+1)%rim.Length],edge=b-a;
                float length=edge.magnitude;
                if(length<.08f)continue;
                Vector2 outward=new Vector2(edge.y,-edge.x)*(winding/length);
                float front=Vector2.Dot(outward,(roadAt-(a+b)*.5f).normalized);
                Face(form,(winding>0?a:b)-center,(winding>0?b:a)-center,low,eave,wall*((style+i)%5==0?.94f:1),masonry);
                if(rise>.09f&&!pitchedProfile)
                {
                    float aa=Vector2.Dot(a-center,normal)-ridge,bb=Vector2.Dot(b-center,normal)-ridge;
                    if(!skillion&&aa*bb<0)
                    {
                        Vector2 middle=Vector2.Lerp(a,b,aa/(aa-bb));
                        Top(a,middle);Top(middle,b);
                        if(DetailedStreets&&Appearance.CanalFronts&&!sanctuary&&front>.25f&&length<13&&
                            style%3!=0&&rise>.62f&&low<.1f)
                            StepGable(Vector2.Distance(a,middle));
                    }
                    else Top(a,b);
                }
                if(length<2.2f||eave-low<3.1f||!sanctuary&&CoveredFacade(a,b,outward,eave,tags))continue;
                Color join=Color.Lerp(wall,ToyPalette.Cream,.37f);
                TrimBox(length*.50f,low+.20f,length-.04f,.36f,.19f,.09f,join*.85f,CityFinish.Molded);
                TrimBox(length*.50f,eave-.04f,length-.035f,.23f,.22f,.12f,Color.Lerp(lid,wall,.41f)*1.12f,CityFinish.Molded);
                if(sanctuary)
                {
                    PaintArches();
                    continue;
                }
                if(industrial&&eave-low>4.5f)
                {
                    if(front>.1f&&low<.3f)
                    {
                        int gates=Mathf.Clamp(Mathf.FloorToInt(length/4.8f),1,9);
                        for(int gate=0;gate<gates;gate++)
                        {
                            float g=(gate+.5f)*length/gates,w=Mathf.Min(1.63f,length/gates*.35f);
                            TrimBox(g,1.66f,w*2.2f,3.08f,.14f,.067f,wall*.71f);
                            Rect(g-w,g+w,.18f,3.02f,.16f,RealMetal*1.18f,CityFinish.Metal);
                            TrimBox(g,3.12f,w*2.15f,.14f,.31f,.202f,WindowTrim*.81f);
                        }
                    }
                    for(float light=1.24f;light<length-.9f;light+=3.85f)
                        Rect(light-.61f,light+.61f,eave-1.6f,eave-.89f,.089f,RealGlass*1.29f,CityFinish.Glass);
                    continue;
                }
                float floorStart=low+(DetailedStreets?1.23f:1.47f);
                float spacing=DetailedStreets?(length<14?2.13f:2.82f):(style%4==1?3.07f:2.76f);
                bool facade=front>.33f&&HasStorefront(use)&&low<.2f&&length>3.9f;
                int entrance=DetailedStreets&&front>.28f&&low<.2f&&!facade&&length>2.8f?style%2:-1;
                if(facade)
                {
                    bool bigRetail=use is BuildingUse.Supermarket or BuildingUse.Mall;
                    bool convenience=use==BuildingUse.Convenience;
                    Color canvas=StorefrontColor(use,style);
                    float windowWidth=Mathf.Min(length*(bigRetail?.88f:.74f),bigRetail?24:10.2f);
                    float x=(length-windowWidth)*.5f;
                    Rect(x,x+windowWidth,.26f,2.58f,.062f,wall*.62f);
                    Rect(x+.15f,x+windowWidth-.15f,.42f,2.40f,.085f,style%3==0?RealLight*.90f:RealGlass*1.45f);
                    for(float stile=x+.55f;stile<x+windowWidth;stile+=1.18f)
                        Rect(stile,stile+.075f,.42f,2.42f,.106f,RealMetal*.87f);
                    Rect(x,x+windowWidth,2.46f,2.93f,.128f,canvas,CityFinish.Molded);
                    if(convenience)
                    {
                        Rect(x,x+windowWidth,2.49f,2.59f,.155f,ToyPalette.Orange);
                        Rect(x,x+windowWidth,2.77f,2.89f,.155f,ToyPalette.Cream);
                        for(int display=0;display<3;display++)
                        {
                            float shelf=x+windowWidth*(.15f+display*.18f);
                            TrimBox(shelf,.98f,.32f,.69f,.045f,.12f,ShopColors[(style+display)%5]);
                            TrimBox(shelf,1.34f,.36f,.048f,.052f,.15f,RealWhite);
                        }
                    }
                    else if(bigRetail)
                    {
                        TrimBox(length*.5f,3.02f,windowWidth+.24f,.31f,.82f,.54f,canvas);
                        float middle=length*.5f;
                        TrimBox(middle,1.26f,2.06f,2.41f,.15f,.22f,ToyPalette.Navy);
                        Rect(middle-.89f,middle+.89f,.12f,2.33f,.315f,RealGlass*1.48f,CityFinish.Glass);
                        TrimBox(middle,1.18f,.08f,2.28f,.11f,.33f,RealMetal);
                        if(use==BuildingUse.Mall&&eave>6)
                            for(int display=0;display<3;display++)
                            {
                                float p=x+(display+.5f)*windowWidth/3;
                                Rect(p-windowWidth*.13f,p+windowWidth*.13f,3.58f,Mathf.Min(6.9f,eave-.22f),
                                    .102f,RealGlass*1.24f,CityFinish.Glass);
                            }
                    }
                    else if((use is BuildingUse.Food or BuildingUse.Bakery or BuildingUse.Florist||
                        use==BuildingUse.Shop&&style%3!=2)&&length<19)
                        for(float u=x;u<x+windowWidth;u+=.48f)
                        {
                            float v=Mathf.Min(u+.48f,x+windowWidth);
                            Vector2 near=a-center+edge*(u/length)+outward*.11f;
                            Vector2 far=a-center+edge*(v/length)+outward*.11f;
                            form.Quad(XYZ(near,2.64f),XYZ(far,2.64f),XYZ(far+outward*.82f,2.37f),XYZ(near+outward*.82f,2.37f),
                                Mathf.RoundToInt((u-x)/.48f)%2==0?canvas:RealWhite*.89f);
                        }
                    ShopDisplay(x,windowWidth,canvas);
                    if(!bigRetail&&!convenience&&DetailedStreets&&Appearance.Warm&&length>4.1f)
                    {
                        float shade=Mathf.Min(windowWidth*.44f,3.4f);
                        for(int pier=-1;pier<=1;pier+=2)
                            TrimBox(length*.5f+shade*pier,1.25f,.23f,2.50f,.28f,.63f,Appearance.Trim);
                        TrimBox(length*.5f,2.64f,windowWidth+.22f,.21f,.75f,.46f,wall*.91f);
                    }
                    if(DetailedStreets&&RealMap.Japanese&&style%2==0)
                        TrimBox(Mathf.Clamp(length*.84f,.6f,length-.44f),2.36f,.23f,1.65f,.47f,.29f,
                            canvas*1.04f);
                    floorStart=use==BuildingUse.Mall?7.2f:4.30f;
                }
                float floorStep=DetailedStreets?(style%4==0?2.86f:2.59f):2.74f;
                bool historicFront=Appearance.IsOldFront(wallFinish,length,height);
                float windowHeight=DetailedStreets?historicFront?1.58f:glassFront?1.89f:
                    RealMap.Japanese?1.25f:1.42f:1.03f;
                int rows=Mathf.Min(Mathf.FloorToInt((eave-floorStart)/floorStep)+1,27);
                int columns=Mathf.Clamp(Mathf.RoundToInt(length/spacing),1,20);
                float bay=length/columns;
                float paneWidth=Mathf.Min(bay*(DetailedStreets?.58f:.60f),street!=null&&style%4==3?1.8f:1.32f);
                for(int row=0;row<rows;row++)
                {
                    float sill=floorStart+row*floorStep;
                    if(sill+windowHeight>eave-(DetailedStreets?.25f:.29f))break;
                    if(row>0&&(row==1||style%4==0||style%4==2&&row%2==0))
                        TrimBox(length*.50f,sill-.29f,length-.055f,.105f,.13f,.081f,Color.Lerp(wall,WindowTrim,.31f),CityFinish.Molded);
                    for(int column=0;column<columns;column++)
                    {
                        float at=(column+.5f)*bay;
                        Color glass=(style*7+i*3+row*11+column*13)%9<3?RealLight*(row==0?1.06f:.87f):RealGlass;
                        float left=at-paneWidth*.5f,right=at+paneWidth*.5f;
                        if(DetailedStreets)
                        {
                            if(glassFront)
                            {
                                float width=bay*.85f;
                                Color glassTint=Color.Lerp(RealGlass,wall,(row*13+column*17+i)%5*.12f);
                                Rect(at-width*.5f,at+width*.5f,sill-.16f,sill+windowHeight,.052f,glassTint,CityFinish.Glass);
                                Rect(at-.042f,at+.042f,sill-.15f,sill+windowHeight,.075f,RealMetal*.92f);
                                Rect(at-width*.50f,at+width*.50f,sill+windowHeight*.81f,sill+windowHeight*.81f+.045f,.068f,WindowTrim*.76f);
                            }
                            else if(row==0&&column==Mathf.Min(entrance,columns-1))
                                EntryDoor(at,paneWidth,sill+windowHeight);
                            else
                                DetailedWindow(at,left,right,sill,windowHeight,glass,row,column);
                            continue;
                        }
                        Rect(left-.1f,right+.1f,sill-.05f,sill+1.13f,.041f,RealMap.European?RealWhite*.96f:wall*.58f);
                        Rect(left,right,sill+.04f,sill+1.03f,.053f,glass);
                        Rect(at-.046f,at+.046f,sill,sill+1.06f,.065f,RealMetal);
                        Rect(left-.12f,right+.12f,sill-.065f,sill+.02f,.091f,wall*1.18f);
                        if(row==1&&column%3==style%3&&front>.15f)
                        {
                            Rect(left-.20f,right+.20f,sill-.14f,sill+.12f,.24f,RealMetal*.83f);
                            Rect(left,right,sill+.01f,sill+.18f,.251f,new Color32(86,120,89,255));
                        }
                    }
                    if(apartments&&row>0&&front>.15f&&bay>1.85f)
                        for(int column=style%2;column<columns;column+=2)
                        {
                            float at=(column+.5f)*bay,w=Mathf.Min(bay*.78f,2.23f);
                            TrimBox(at,sill-.30f,w,.17f,.74f,.43f,wall*1.04f,CityFinish.Molded);
                            TrimBox(at,sill+.06f,w,.50f,.061f,.78f,wall*.86f,CityFinish.Concrete);
                            TrimBox(at,sill+.32f,w+.045f,.06f,.09f,.812f,Appearance.Trim);
                            TrimBox(at-w*.27f,sill+.24f,.32f,.31f,.26f,.52f,ToyPalette.Moss);
                        }
                }
                void ShopDisplay(float left,float width,Color canvas)
                {
                    float mid=left+width*.50f;
                    switch(use)
                    {
                        case BuildingUse.Pharmacy:
                            TrimBox(mid,2.48f,.92f,.92f,.12f,.24f,ToyPalette.Navy);
                            TrimBox(mid,2.48f,.65f,.21f,.07f,.34f,ToyPalette.Cream);
                            TrimBox(mid,2.48f,.21f,.65f,.08f,.34f,ToyPalette.Cream);
                            for(int i=1;i<=5;i++)
                                TrimBox(left+i*width*.14f,.93f,.31f,.44f,.052f,.14f,
                                    i%2==0?ToyPalette.Cream:canvas*1.36f);
                            break;
                        case BuildingUse.Bakery:
                        case BuildingUse.Books:
                            for(int row=0;row<2;row++)
                            {
                                float y=.66f+row*.56f;
                                TrimBox(mid,y,width*.83f,.085f,.20f,.18f,StreetPalette.Timber);
                                int goods=Mathf.Clamp(Mathf.RoundToInt(width/.36f),4,19);
                                for(int i=0;i<goods;i++)
                                {
                                    float at=mid+((i+.5f)/goods-.5f)*width*.78f;
                                    if(use==BuildingUse.Bakery)
                                        TrimBox(at,y+.135f,.24f,.17f,.18f,.20f,
                                            Color.Lerp(ToyPalette.Orange,ToyPalette.Cream,((row+i)%4)*.18f));
                                    else
                                        TrimBox(at,y+.14f+(i%3)*.055f,.14f,.19f+(i%3)*.11f,.08f,.22f,
                                            ShopColors[(i+row)%ShopColors.Length]);
                                }
                            }
                            break;
                        case BuildingUse.Florist:
                            for(int box=0;box<3;box++)
                            {
                                float at=mid+(box-1)*width*.23f;
                                TrimBox(at,.61f,width*.19f,.26f,.30f,.25f,StreetPalette.Timber);
                                for(int flower=0;flower<4;flower++)
                                {
                                    float across=at+(flower-1.5f)*width*.037f;
                                    float lift=.85f+(flower%2)*.17f;
                                    TrimBox(across,.83f,.16f,.27f,.24f,.30f,ToyPalette.Moss);
                                    TrimBox(across,lift+.13f,.19f,.19f,.19f,.37f,WindowFlowers[(flower+box)%WindowFlowers.Length]);
                                }
                            }
                            break;
                        case BuildingUse.CycleShop:
                            for(int rack=-1;rack<=1;rack+=2)
                            {
                                float at=mid+rack*width*.22f;
                                for(int side=-1;side<=1;side+=2)
                                {
                                    float wheel=at+side*.34f;
                                    for(int spoke=0;spoke<8;spoke++)
                                    {
                                        float angle=spoke*Mathf.PI*.25f;
                                        TrimBox(wheel+Mathf.Cos(angle)*.23f,.89f+Mathf.Sin(angle)*.23f,
                                            .15f,.15f,.069f,.23f,ToyPalette.Navy);
                                    }
                                    form.Wire(Window(wheel,.89f,.26f),Window(at,1.23f,.26f),.077f,canvas*1.27f);
                                }
                                TrimBox(at,1.25f,.38f,.083f,.128f,.28f,ToyPalette.Cream);
                            }
                            break;
                        case BuildingUse.Workshop:
                            TrimBox(mid,1.30f,width*.83f,2.12f,.14f,.19f,RealMetal,CityFinish.Metal);
                            for(int slat=0;slat<10;slat++)
                                TrimBox(mid,.32f+slat*.213f,width*.82f,.053f,.075f,.285f,canvas*1.29f);
                            for(int stripe=0;stripe<6;stripe++)
                                TrimBox(mid+((stripe+.5f)/6-.5f)*width*.72f,.51f,width*.057f,.16f,.075f,.30f,ToyPalette.Orange);
                            break;
                    }
                }
                void Top(Vector2 from,Vector2 to)
                {
                    if(winding<0)(from,to)=(to,from);
                    form.Quad(XYZ(from-center,eave),XYZ(from-center,RiseAt(from)),
                        XYZ(to-center,RiseAt(to)),XYZ(to-center,eave),wall,masonry);
                }
                void StepGable(float at)
                {
                    float span=Mathf.Min(at,length-at);
                    if(span<1.03f)return;
                    for(int step=0;step<4;step++)
                    {
                        float w=span*(1-step*.219f);
                        float y=eave+rise*(.08f+step*.223f);
                        TrimBox(at,y,w*2,.38f+rise*.13f,.21f,.12f,wall*.94f,masonry);
                        TrimBox(at,y+.21f+rise*.064f,w*2+.10f,.115f,.26f,.165f,WindowTrim*.94f);
                    }
                    TrimBox(at,height+.09f,.45f,.26f,.29f,.143f,WindowTrim);
                }
                void EntryDoor(float at,float width,float head)
                {
                    Color paint=style%3==0?new Color32(76,103,82,255):new Color32(85,67,60,255);
                    float doorWidth=Mathf.Min(width,1.16f);
                    float door=Mathf.Min(head-.17f,2.68f);
                    TrimBox(at,door*.48f,doorWidth+.27f,door+.05f,.174f,.077f,WindowTrim*.80f);
                    Rect(at-doorWidth*.46f,at+doorWidth*.46f,.15f,door,.168f,paint);
                    Rect(at-doorWidth*.37f,at+doorWidth*.37f,door-.62f,door-.10f,.179f,RealGlass*1.13f,CityFinish.Glass);
                    for(int panel=-1;panel<=1;panel+=2)
                        Rect(at+panel*doorWidth*.21f-doorWidth*.124f,at+panel*doorWidth*.21f+doorWidth*.124f,
                            .38f,door*.50f,.181f,paint*1.20f);
                    TrimBox(at,.145f,doorWidth+.34f,.18f,.66f,.36f,Appearance.Stone*.80f);
                    TrimBox(at,door+.085f,doorWidth+.30f,.175f,.22f,.13f,WindowTrim);
                }
                void DetailedWindow(float at,float left,float right,float sill,float h,Color glass,int row,int column)
                {
                    float head=sill+h,width=right-left;
                    Color frame=wallFinish==CityFinish.Timber?new Color32(151,116,85,255):
                        RealMap.Japanese?new Color32(116,134,134,255):
                        style%4==2?new Color32(150,171,146,255):Appearance.Trim;
                    bool projecting=front>.14f&&row<=2||historicFront&&row<4;
                    Rect(left-.09f,right+.09f,sill-.09f,head+.11f,.033f,StreetIron*.72f);
                    Rect(left+.08f,right-.08f,sill+.08f,head-.08f,.061f,glass,CityFinish.Glass);
                    if(!projecting)
                    {
                        Rect(left,left+.13f,sill,head,.09f,frame);
                        Rect(right-.13f,right,sill,head,.09f,frame);
                        Rect(left,right,head-.12f,head,.09f,frame);
                        Rect(left-.12f,right+.12f,sill-.065f,sill+.09f,.10f,frame*.91f);
                        Rect(at-.037f,at+.037f,sill+.05f,head-.05f,.08f,frame*.87f);
                        return;
                    }
                    TrimBox(left+.018f,(head+sill)*.5f,.112f,h,.143f,.099f,frame*.91f);
                    TrimBox(right-.018f,(head+sill)*.5f,.112f,h,.143f,.099f,frame);
                    TrimBox(at,head-.046f,width,.111f,.14f,.104f,frame);
                    TrimBox(at,sill+.068f,width,.106f,.15f,.106f,frame*.84f);
                    Rect(at-.039f,at+.039f,sill+.095f,head-.07f,.156f,frame*.85f);
                    Rect(left+.05f,right-.05f,sill+h*.58f,sill+h*.58f+.071f,.151f,frame);
                    Rect(left+.105f,left+.205f,sill+.16f,head-.16f,.085f,glass*1.21f,CityFinish.Glass);
                    TrimBox(at,sill-.054f,width+.22f,.131f,.31f,.164f,WindowTrim*.97f);
                    if(style%3!=1)TrimBox(at,head+.137f,width+.26f,.151f,.18f,.088f,WindowTrim*.86f);
                    if(front<.11f||row>2||low>.4f||height>23)return;
                    int rhythm=(column*11+row*7+i*3+style)%12;
                    int chance=Appearance.CanalFronts?7:Appearance.Warm||historicFront?5:3;
                    if(row==1&&rhythm<chance||row<3&&rhythm<2)
                    {
                        float w=width+.065f;
                        Color leaves=style%2==0?new Color32(77,126,61,255):new Color32(102,133,68,255);
                        TrimBox(at,sill-.013f,w,.21f,.36f,.275f,style%2==0?StreetIron:Appearance.WallColor(CityFinish.Brick,4));
                        TrimBox(at,sill+.101f,w+.025f,.056f,.39f,.278f,StreetIron*1.20f);
                        for(int flower=0;flower<5;flower++)
                        {
                            float across=at+w*((flower+.5f)/5-.5f);
                            Vector3 p=Window(across,sill+.108f,.284f+.045f*((flower+rhythm)%3));
                            float r=.16f+.026f*((flower+style)%4);
                            form.MoldedBox(p.x,p.y+r*.63f,p.z,r*1.64f,r*1.36f,r*1.48f,r*.20f,
                                leaves*(.94f+flower*.044f),CityFinish.Foliage);
                            form.MoldedBox(p.x,p.y+r*1.37f,p.z,r*1.07f,r*.64f,r*.99f,r*.12f,leaves*1.22f);
                            if((flower+rhythm)%4!=0)
                            {
                                Color petal=WindowFlowers[(style+row+flower/2)%WindowFlowers.Length];
                                form.Peg(p.x,p.z,p.y+r*1.64f,r*.68f,petal);
                            }
                        }
                    }
                    else if(rhythm>9&&width>.95f)
                    {
                        Color shutter=new Color32(80,107,86,255);
                        TrimBox(left-.20f,sill+h*.50f,.28f,h*.85f,.11f,.106f,shutter);
                        TrimBox(right+.20f,sill+h*.50f,.28f,h*.85f,.11f,.106f,shutter);
                    }
                }
                void TrimBox(float x,float y,float w,float h,float depth,float push,Color c,CityFinish finish=CityFinish.Plain)
                {
                    float l=x-w*.5f,r=x+w*.5f,b=y-h*.5f,t=y+h*.5f,inner=push-depth*.5f,outer=push+depth*.5f;
                    Vector3 a0=Window(l,b,inner),b0=Window(r,b,inner),c0=Window(r,t,inner),d0=Window(l,t,inner);
                    Vector3 a1=Window(l,b,outer),b1=Window(r,b,outer),c1=Window(r,t,outer),d1=Window(l,t,outer);
                    Panel(a1,d1,c1,b1,c,finish);
                    Panel(d0,c0,c1,d1,c*1.10f,finish);
                    Panel(a0,d0,d1,a1,c*.89f,finish);
                    Panel(b0,b1,c1,c0,c*.83f,finish);
                    Panel(a0,a1,b1,b0,c*.73f,finish);
                    void Panel(Vector3 p,Vector3 q,Vector3 r,Vector3 s,Color shade,CityFinish surface)
                    {
                        if(winding>0)form.Quad(p,q,r,s,shade,surface);
                        else form.Quad(s,r,q,p,shade,surface);
                    }
                }
                void PaintArches()
                {
                    int bays=Mathf.Clamp(Mathf.RoundToInt(length/4.8f),1,16);
                    float spacing=length/bays;
                    float foot=low+(eave-low)*.26f;
                    float arch=eave-(eave-low)*.29f;
                    Color sandstone=Color.Lerp(wall,RealWhite,.70f);
                    AccentEdge(foot-.44f,.15f,sandstone*.94f);
                    AccentEdge(eave-.49f,.19f,sandstone*.85f);
                    for(int bayIndex=0;bayIndex<bays;bayIndex++)
                    {
                        float x=(bayIndex+.5f)*spacing;
                        float r=Mathf.Min(spacing*.28f,(eave-low)*.16f);
                        Rect(x-r-.13f,x+r+.13f,foot-.12f,arch,.037f,sandstone);
                        Rect(x-r,x+r,foot,arch,.059f,RealGlass*.93f);
                        Rect(x-.085f,x+.085f,foot,arch+r,.087f,sandstone*.94f);
                        Rect(x-r,x+r,foot+(arch-foot)*.43f,foot+(arch-foot)*.43f+.078f,.085f,sandstone*.81f);
                        for(int arc=0;arc<11;arc++)
                        {
                            float a=arc*Mathf.PI/11,b=(arc+1)*Mathf.PI/11;
                            Vector3 core=Window(x,arch,.056f);
                            Vector3 p=Window(x+Mathf.Cos(a)*r,arch+Mathf.Sin(a)*r,.057f);
                            Vector3 q=Window(x+Mathf.Cos(b)*r,arch+Mathf.Sin(b)*r,.057f);
                            form.Triangle(core,p,q,RealGlass*.93f);
                            form.Quad(p,q,Window(x+Mathf.Cos(b)*(r+.135f),arch+Mathf.Sin(b)*(r+.135f),.053f),
                                Window(x+Mathf.Cos(a)*(r+.135f),arch+Mathf.Sin(a)*(r+.135f),.053f),sandstone);
                        }
                        float pier=x-spacing*.5f;
                        if(pier>.21f)
                        {
                            Rect(pier-.16f,pier+.16f,low,arch,.21f,wall*.91f);
                            Rect(pier-.18f,pier+.18f,arch-.18f,arch+.08f,.226f,sandstone);
                        }
                    }
                }
                Vector3 Window(float x,float y,float push)=>XYZ(a-center+edge*(x/length)+outward*push,y);
                void AccentEdge(float y,float thickness,Color c)=>Rect(.02f,length-.02f,y,y+thickness,.056f,c);
                void Rect(float x0,float x1,float y0,float y1,float offset,Color color,CityFinish finish=CityFinish.Plain)
                {
                    Vector2 p=a-center+edge*(x0/length)+outward*offset,q=a-center+edge*(x1/length)+outward*offset;
                    if(winding>0)form.Quad(XYZ(p,y0),XYZ(p,y1),XYZ(q,y1),XYZ(q,y0),color,finish);
                    else form.Quad(XYZ(q,y0),XYZ(q,y1),XYZ(p,y1),XYZ(p,y0),color,finish);
                }
            }
            if(outline.Holes.Length>0)
            {
                var localHoles=outline.Holes.Select(ring=>ring.Select(p=>p-center).ToArray()).ToArray();
                FlatArea(form,rim.Select(p=>p-center).ToArray(),localHoles,height,lid,roofFinish);
                foreach(var ring in localHoles)
                {
                    bool positive=RealCity.Area(ring)>0;
                    for(int i=0;i<ring.Length;i++)
                    {
                        Vector2 a=ring[i],b=ring[(i+1)%ring.Length];
                        Face(form,positive?b:a,positive?a:b,low,height,wall*.91f,masonry);
                    }
                }
                AddRoofKit(form,outline,center,axis,height,lid,style,use,industrial,apartments);
                return;
            }
            if(pitchedProfile)BuildProfileRoof(form,rim,center,axis,eave,rise,roof,lid,roofFinish,winding);
            else if(rise<.09f)
            {
                outline.Roof(form,center,height,lid,roofFinish,XYZ(axis));
                AddRoofKit(form,outline,center,axis,height,lid,style,use,industrial,apartments);
            }
            else if(skillion)outline.Roof(form,center,RiseAt,lid,roofFinish,XYZ(axis));
            else
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var slice=new List<Vector2>();
                    for(int i=0;i<rim.Length;i++)
                    {
                        Vector2 a=rim[i],b=rim[(i+1)%rim.Length];
                        float aa=(Vector2.Dot(a-center,normal)-ridge)*sign,bb=(Vector2.Dot(b-center,normal)-ridge)*sign;
                        if(aa>=-.0001f)slice.Add(a);
                        if(aa*bb<-.0001f)slice.Add(Vector2.Lerp(a,b,aa/(aa-bb)));
                    }
                    var cut=BuildingOutline.Create(slice.ToArray());
                    if(cut!=null)cut.Roof(form,center,RiseAt,lid*(sign>0?1.04f:.93f),roofFinish,XYZ(axis));
                    else outline.Roof(form,center,eave,lid,roofFinish,XYZ(axis));
                }
                float axisMin=rim.Min(p=>Vector2.Dot(p-center,axis)),axisMax=rim.Max(p=>Vector2.Dot(p-center,axis));
                if(rim.Length<=6)
                    form.Wire(XYZ(axis*(axisMin+.07f)+normal*ridge,height+.025f),
                        XYZ(axis*(axisMax-.07f)+normal*ridge,height+.025f),.14f,lid*1.23f);
            }
        }

        private static void Face(Forms form,Vector2 a,Vector2 b,float low,float high,Color wall,CityFinish finish=CityFinish.Plain)=>
            form.Quad(XYZ(a,low),XYZ(a,high),XYZ(b,high),XYZ(b,low),wall,finish);

        private static bool IsConvex(Vector2[] rim,float winding)
        {
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 a=rim[(i+1)%rim.Length]-rim[i],b=rim[(i+2)%rim.Length]-rim[(i+1)%rim.Length];
                if((a.x*b.y-a.y*b.x)*winding<-.005f)return false;
            }
            return true;
        }

        private static void BuildMosqueCrown(Forms form,Vector2 center,float half,float height,Color wall,int style)
        {
            float radius=Mathf.Clamp(half*.64f,2.45f,8.7f);
            if(radius<half*.22f)return;
            Color band=new Color32(70,102,88,255);
            Color dome=style%4==0?new Color32(88,147,141,255):new Color32(214,169,82,255);
            form.Drum(center.x,center.y,height-.04f,1.23f,radius,radius,wall*.91f,16);
            form.Drum(center.x,center.y,height+1.14f,.25f,radius*1.039f,radius*1.025f,band,16);
            const int rings=8;
            for(int i=0;i<rings;i++)
            {
                float a=i/(float)rings*Mathf.PI*.5f,b=(i+1f)/rings*Mathf.PI*.5f;
                float low=Mathf.Sin(a)*radius*.77f,high=Mathf.Sin(b)*radius*.77f;
                form.Drum(center.x,center.y,height+1.38f+low,high-low,Mathf.Cos(a)*radius,
                    Mathf.Max(.001f,Mathf.Cos(b)*radius),dome*(i%3==0?1.04f:1f),20);
            }
            form.Drum(center.x,center.y,height+1.35f+radius*.76f,.83f,.16f,.048f,band,8);
        }

        private static void BuildProfileRoof(Forms form,Vector2[] rim,Vector2 center,Vector2 axis,float eave,float rise,
            string roof,Color color,CityFinish finish,float winding)
        {
            bool curve=roof is "dome" or "round" or "onion";
            Vector2 crown=RealCity.Center(rim);
            int bands=curve?7:1;
            for(int ring=0;ring<bands;ring++)
            {
                float low=ring/(float)bands,high=(ring+1)/(float)bands;
                for(int i=0;i<rim.Length;i++)
                {
                    Vector2 a=rim[i],b=rim[(i+1)%rim.Length];
                    if(winding<0)(a,b)=(b,a);
                    Vector3 p=Point(a,low),q=Point(b,low),topP=Point(a,high),topQ=Point(b,high);
                    if((topP-topQ).sqrMagnitude<.0001f)
                    {
                        form.Triangle(p,topP,q,color,finish,XYZ(axis));
                    }
                    else form.Quad(p,topP,topQ,q,color,finish,XYZ(axis));
                }
            }
            Vector3 Point(Vector2 p,float amount)
            {
                Vector2 delta=p-crown;
                Vector2 ridge=roof=="hipped"?axis*Vector2.Dot(delta,axis)*
                    Mathf.Clamp(.54f-Mathf.Abs(Vector2.Dot(delta,new Vector2(-axis.y,axis.x)))/
                        Mathf.Max(1,Mathf.Abs(Vector2.Dot(delta,axis)))*.47f,0,.64f):Vector2.zero;
                float scale=curve?Mathf.Cos(amount*Mathf.PI*.5f):1-amount;
                if(roof=="onion")scale*=1+Mathf.Sin(amount*Mathf.PI*2f)*.32f;
                float y=curve?Mathf.Sin(amount*Mathf.PI*.5f):amount;
                return XYZ(crown-center+delta*scale+ridge*amount,eave+rise*y);
            }
        }

        private void BuildingShadow(RealCity.Shape shape)
        {
            var shadow=new Vector2(1.7f,1.9f);
            var rim=shape.Rim.Select(p=>p+shadow).ToArray();
            var outline=BuildingOutline.Create(rim);
            outline?.Roof(ground,Vector2.zero,.019f,new Color32(117,123,112,255));
        }
        private void PlaceFacadeSign(Target building,BuildingOutline outline,CitySegment street,string name,bool landmark,int style,BuildingUse use)
        {
            var rim=outline.Vertices;
            Vector2 roadPoint=street.A+street.Axis*Mathf.Clamp(Vector2.Dot(building.Position-street.A,street.Axis),0,street.Length);
            float winding=Mathf.Sign(RealCity.Area(rim));
            int edge=-1;
            float priority=0;
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 a=rim[i],b=rim[(i+1)%rim.Length],axis=(b-a).normalized;
                Vector2 outward=new Vector2(axis.y,-axis.x)*winding;
                float score=Vector2.Dot(outward,(roadPoint-(a+b)*.5f).normalized)*Mathf.Min(11,(b-a).magnitude);
                if(score>priority){priority=score;edge=i;}
            }
            if(edge<0)return;
            Vector2 from=rim[edge],to=rim[(edge+1)%rim.Length],direction=(to-from).normalized;
            Vector2 normal=new Vector2(direction.y,-direction.x)*winding;
            Vector2 at=(from+to)*.5f-building.Position+normal*.22f;
            bool large=use is BuildingUse.Supermarket or BuildingUse.Mall;
            float w=Mathf.Min((to-from).magnitude*.86f,landmark?11.8f:large?9.4f:5.9f);
            if(w<1.0f)return;
            if(name.Length>27)name=name[..26]+"…";
            float size=Mathf.Min(landmark?.18f:.103f,w/(name.Length*5.5f+2));
            Quaternion angle=Quaternion.LookRotation(-XYZ(normal),Vector3.up);
            float y=landmark?Mathf.Min(5.4f,building.Height*.36f):large?3.43f:2.76f;
            var plate=new Forms();
            plate.MoldedBox(0,0,0,w,landmark?1.04f:large?.69f:.50f,.22f,.043f,
                landmark?RealMetal*.74f:StorefrontColor(use,style)*.78f);
            var tag=Attach("Street sign",plate,building.Model.transform).transform;
            tag.localPosition=XYZ(at,y);tag.localRotation=angle;
            Letter(tag,name,new Vector3(0,0,-.13f),Quaternion.identity,size,RealWhite);
            if(HasStorefront(use)&&!landmark&&(use==BuildingUse.Mall||style%4==0)&&building.Height>7&&w>2.8f&&realBillboards.Count<58)
                AddBillboard(tag,w,y,style);
        }

        private static void Temple(Forms f,BuildingOutline outline,Vector2 center,float height,string type,Color tile)
        {
            var rim=outline.Vertices;
            Vector2 longest=Vector2.right;
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 edge=rim[(i+1)%rim.Length]-rim[i];
                if(edge.sqrMagnitude>longest.sqrMagnitude)longest=edge;
            }
            Vector2 x=longest.normalized,z=new(-x.y,x.x);
            float w=rim.Max(p=>Mathf.Abs(Vector2.Dot(p-center,x)))*2;
            float d=rim.Max(p=>Mathf.Abs(Vector2.Dot(p-center,z)))*2;
            Color red=new Color32(176,65,53,255),trim=new Color32(239,200,139,255);
            tile=Color.Lerp(tile,new Color32(78,108,113,255),.67f);
            int floors=type=="pagoda"?5:type=="gatehouse"&&height>16?2:1;
            float finial=type=="pagoda"?height*.205f:0;
            float step=(height-finial)/floors;
            Color stone=new Color32(172,156,139,255);
            float foundation=Mathf.Min(1.48f,step*.17f);
            Ring(-w*.49f,w*.49f,-d*.49f,d*.49f,0,foundation,stone*.85f);
            Ring(-w*.50f,w*.50f,-d*.50f,d*.50f,foundation-.20f,foundation+.03f,stone);
            if(type!="pagoda")
                for(int side=-1;side<=1;side+=2)
                    for(int stair=0;stair<7;stair++)
                    {
                        float flight=Mathf.Min(d*.21f,3.45f);
                        float q=d*.485f+stair*flight/7;
                        EndStep(-w*.22f,w*.22f,q*side,(q+flight*.144f)*side,
                            foundation*(7-stair)/7,stone*(stair%2==0?1.04f:.98f));
                    }
            for(int level=0;level<floors;level++)
            {
                float scale=1-level*(type=="pagoda"?.118f:.18f);
                float a=w*.49f*scale,b=d*.49f*scale,baseY=step*level;
                float eave=baseY+step*(floors==1?.55f:.69f),top=baseY+step;
                float low=level==0?foundation:baseY;
                Ring(-a*.91f,a*.91f,-b*.91f,b*.91f,low,eave,red*.69f);
                for(int corner=-1;corner<=1;corner+=2)
                    {
                        TimberFacade(a,b,corner,false,low,eave);
                        TimberFacade(b,a,corner,true,low,eave);
                    }
                float nearA=a*1.12f,nearB=b*1.14f;
                float crownX=type=="pagoda"?a*.09f:a*.49f,crownZ=type=="pagoda"?b*.09f:b*.04f;
                for(int side=0;side<4;side++)
                {
                    Vector3 Outer(float ratio,bool high)
                    {
                        float m=ratio*2-1,corner=Mathf.Pow(Mathf.Abs(m),5);
                        float yy=eave+corner*step*.086f+(high?.135f:0);
                        return side switch
                        {0=>P(m*nearA,-nearB,yy),1=>P(nearA,m*nearB,yy),2=>P(-m*nearA,nearB,yy),_=>P(-nearA,-m*nearB,yy)};
                    }
                    Vector3 Ridge(float ratio)
                    {
                        float m=ratio*2-1;
                        return side switch
                        {0=>P(m*crownX,-crownZ,top),1=>P(crownX,m*crownZ,top),2=>P(-m*crownX,crownZ,top),_=>P(-crownX,-m*crownZ,top)};
                    }
                    int tiles=Mathf.Clamp(Mathf.RoundToInt((side%2==0?a:b)*1.42f),9,48);
                    int courses=Mathf.Clamp(Mathf.RoundToInt((side%2==0?b:a)*.73f),4,11);
                    for(int c=0;c<tiles;c++)
                    {
                        float q=(float)c/tiles,r=(float)(c+1)/tiles;
                        Vector3 aa=Outer(q,true),bb=Outer(r,true),cc=Ridge(q),dd=Ridge(r);
                        f.Quad(Outer(q,false),aa,bb,Outer(r,false),trim);
                        for(int course=0;course<courses;course++)
                        {
                            float start=(float)course/courses,end=(float)(course+1)/courses;
                            Vector3 frontA=PointOnRoof(aa,cc,start),frontB=PointOnRoof(bb,dd,start);
                            Vector3 backA=PointOnRoof(aa,cc,end),backB=PointOnRoof(bb,dd,end);
                            float lap=Mathf.Lerp(.083f,.15f,Mathf.InverseLerp(4,20,step));
                            Vector3 raise=Vector3.up*lap;
                            float shade=.96f+((c*7+course*13+side*2)%7)*.016f;
                            Vector3 seamFront=Vector3.Lerp(frontA,frontB,.063f)+raise;
                            Vector3 seamBack=Vector3.Lerp(backA,backB,.063f);
                            f.Quad(seamFront,seamBack,backB,frontB+raise,tile*shade,CityFinish.Molded);
                            f.Quad(frontA,frontA+raise,frontB+raise,frontB,tile*.62f,CityFinish.Molded);
                            f.Quad(frontA+raise,backA,seamBack,seamFront,tile*.79f);
                        }
                    }
                }
                int caps=Mathf.Clamp(Mathf.RoundToInt(crownX*2f/.88f),2,23);
                for(int cap=0;cap<caps;cap++)
                {
                    float offset=Mathf.Lerp(-crownX,crownX,(cap+.5f)/caps);
                    Vector3 pin=P(offset,0,top);
                    f.Peg(pin.x,pin.z,top,.19f+Mathf.Min(.11f,step*.007f),trim*.72f);
                }
            }
            if(finial>0)
            {
                f.Drum(0,0,height-finial,finial,.26f,.055f,trim,10);
                for(int i=0;i<9;i++)f.Drum(0,0,height-finial+finial*(i+.5f)/10,.24f,.66f-i*.047f,.66f-i*.047f,trim,10);
            }
            if(type=="gatehouse")
            {
                float y=step*.36f;
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 lantern=P(0,d*side*.481f,y);
                    f.Drum(lantern.x,lantern.z,y-1.33f,1.37f,.54f,.77f,red*1.47f,12);
                    f.Drum(lantern.x,lantern.z,y+.04f,1.12f,.77f,.56f,red*1.36f,12);
                }
            }

            Vector3 P(float p,float q,float y)=>XYZ(x*p+z*q,y);
            Vector3 PointOnRoof(Vector3 a,Vector3 b,float t)=>
                Vector3.Lerp(a,b,t)-Vector3.up*(step*.30f*t*(1-t));
            void Panel(float a,float b,float depth,float low,float high,Color c)=>f.Quad(P(a,depth,low),P(a,depth,high),P(b,depth,high),P(b,depth,low),c);
            void EndStep(float a,float b,float front,float back,float h,Color c)
            {
                f.Quad(P(a,front,h),P(a,back,h),P(b,back,h),P(b,front,h),c);
                Panel(a,b,back,0,h,c*.79f);
                f.Quad(P(a,front,0),P(a,back,0),P(a,back,h),P(a,front,h),c*.81f);
                f.Quad(P(b,front,0),P(b,back,0),P(b,back,h),P(b,front,h),c*.86f);
            }
            void TimberFacade(float width,float depth,int side,bool turned,float low,float high)
            {
                float interval=(high-low);
                float at=depth*.956f*side;
                int bays=Mathf.Clamp(Mathf.RoundToInt(width*.30f)+2,3,10);
                float bay=width*1.88f/bays;
                void FaceTrim(float a,float b,float y0,float y1,float push,Color color)
                {
                    float distance=at+push*side;
                    if(!turned)Panel(a,b,distance,y0,y1,color);
                    else f.Quad(P(distance,a,y0),P(distance,a,y1),P(distance,b,y1),P(distance,b,y0),color);
                }
                FaceTrim(-width*.995f,width*.995f,high-interval*.27f,high-interval*.19f,.015f,red*1.15f);
                FaceTrim(-width*1.02f,width*1.02f,high-interval*.08f,high-interval*.033f,.13f,trim*.93f);
                for(int i=0;i<=bays;i++)
                {
                    float column=-width*.94f+i*bay;
                    float thickness=Mathf.Clamp(bay*.083f,.11f,.29f);
                    FaceTrim(column-thickness,column+thickness,low+.13f,high-.12f,.075f,red*1.30f);
                    FaceTrim(column-thickness*1.44f,column+thickness*1.44f,low-.04f,low+.26f,.086f,stone*.80f);
                    FaceTrim(column-thickness*1.93f,column+thickness*1.93f,high-interval*.136f,high-.12f,.17f,trim*.99f);
                    if(i==bays)break;
                    float a=column+bay*.16f,b=column+bay*.84f;
                    FaceTrim(a,b,low+interval*.12f,high-interval*.29f,.045f,new Color32(86,53,53,255));
                    float sill=low+interval*.20f;
                    FaceTrim(a+.052f,b-.052f,sill,high-interval*.36f,.057f,trim*.84f);
                    for(int j=1;j<7;j++)
                    {
                        float edge=Mathf.Lerp(a,b,j/7f);
                        FaceTrim(edge-.026f,edge+.026f,sill,high-interval*.36f,.09f,red*.81f);
                    }
                    FaceTrim(a,b,low+interval*.49f,low+interval*.49f+.105f,.108f,red*.89f);
                }
            }
            void Ring(float a,float b,float c,float d,float low,float high,Color color)
            {
                Panel(a,b,c,low,high,color);Panel(b,a,d,low,high,color);
                f.Quad(P(a,d,low),P(a,d,high),P(a,c,high),P(a,c,low),color);
                f.Quad(P(b,c,low),P(b,c,high),P(b,d,high),P(b,d,low),color);
            }
        }

        private static void BellTower(Forms f,Vector2 half,float h,Color wall)
        {
            float w=half.x*2,d=half.y*2;
            Color brick=Color.Lerp(wall,new Color32(170,125,107,255),.6f);
            Color stone=new Color32(224,205,171,255),lead=new Color32(99,126,137,255);
            f.Box(0,h*.29f,0,w,h*.58f,d,brick,CityFinish.Brick);
            for(int layer=0;layer<5;layer++)
            {
                float y=3.1f+layer*h*.11f;
                f.Box(0,y,0,w+.18f,.33f,d+.18f,stone*.82f);
                if(layer==0)continue;
                for(int s=-1;s<=1;s+=2)
                {
                    f.Box(0,y+2.1f,s*d*.507f,w*.26f,3.2f,.10f,RealGlass);
                    f.Box(s*w*.507f,y+2.1f,0,.10f,3.2f,d*.26f,RealGlass);
                }
            }
            for(int i=0;i<3;i++)
            {
                float y=h*(.58f+i*.099f),scale=1-i*.22f;
                f.Box(0,y+h*.048f,0,w*.80f*scale,h*.097f,d*.80f*scale,stone);
                f.Box(0,y,0,w*.94f*scale,.88f,d*.94f*scale,lead);
                f.Box(0,y+h*.09f,0,w*.94f*scale,.79f,d*.94f*scale,lead*.87f);
                for(int side=-1;side<=1;side+=2)
                {
                    f.Box(0,y+h*.051f,side*d*.404f*scale,w*.23f*scale,h*.045f,.15f,RealGlass*.85f);
                    f.Box(side*w*.404f*scale,y+h*.051f,0,.15f,h*.045f,d*.23f*scale,RealGlass*.85f);
                }
            }
            f.Drum(0,0,h*.867f,h*.082f,w*.21f,w*.07f,lead,8);
            f.Drum(0,0,h*.94f,h*.034f,w*.11f,w*.16f,new Color32(76,132,157,255),10);
            f.Drum(0,0,h*.973f,h*.024f,w*.17f,0,new Color32(224,176,95,255),10);
        }

        private static void LatticeTower(Forms f,Vector2 half,float height)
        {
            Color vermilion=new Color32(210,82,54,255),cream=new Color32(232,223,193,255);
            float radius=Mathf.Clamp(Mathf.Min(half.x,half.y)*.90f,7.3f,21);
            Vector3 Corner(int corner,int tier)
            {
                float angle=corner*Mathf.PI*.5f+Mathf.PI*.25f;
                float t=tier/8f;
                float size=radius*(Mathf.Pow(1-t,2.20f)*.89f+.11f);
                return new Vector3(Mathf.Cos(angle)*size,height*.82f*t,Mathf.Sin(angle)*size);
            }
            f.Box(0,.48f,0,radius*1.56f,.96f,radius*1.56f,RealMetal*.79f);
            f.Box(0,1.85f,0,radius*1.07f,3.7f,radius*1.19f,new Color32(180,157,150,255));
            f.Box(0,3.72f,0,radius*1.12f,.22f,radius*1.26f,RealMetal*1.14f);
            for(int side=-1;side<=1;side+=2)
                for(int bay=-3;bay<=3;bay++)
                {
                    f.Box(bay*radius*.144f,2.15f,side*radius*.598f,radius*.075f,1.23f,.09f,RealGlass);
                    f.Box(side*radius*.539f,2.15f,bay*radius*.161f,.09f,1.23f,radius*.086f,RealGlass);
                }
            for(int tier=0;tier<8;tier++)
            {
                Color color=tier%3==1?cream:vermilion;
                for(int corner=0;corner<4;corner++)
                {
                    Vector3 a=Corner(corner,tier),b=Corner(corner+1,tier);
                    Vector3 upA=Corner(corner,tier+1),upB=Corner(corner+1,tier+1);
                    Brace(a,upA,.72f,color);Brace(a,b,.45f,color*.88f);
                    Brace(a,upB,.24f,color);Brace(b,upA,.24f,color);
                    Brace(Vector3.Lerp(a,upA,.53f),Vector3.Lerp(b,upB,.53f),.22f,color);
                }
                if(tier is 4 or 7)
                {
                    float y=height*.82f*tier/8;
                    float width=Mathf.Abs(Corner(0,tier).x)*2+2.0f;
                    f.Box(0,y+.87f,0,width,1.6f,width,RealGlass*1.21f);
                    f.Box(0,y+1.68f,0,width+.30f,.32f,width+.30f,cream);
                    f.Box(0,y+.025f,0,width+.34f,.26f,width+.34f,vermilion);
                }
            }
            for(int i=0;i<6;i++)
            {
                float from=height*(.82f+i*.030f);
                float lower=.67f-i*.082f,upper=Mathf.Max(.09f,lower-.069f);
                f.Drum(0,0,from,height*.0304f,lower,upper,i%2==0?vermilion:cream,8);
            }
            void Brace(Vector3 a,Vector3 b,float thickness,Color color)
            {
                Vector3 d=(b-a).normalized;
                Vector3 side=Vector3.Cross(d,Vector3.right).normalized*thickness*.5f;
                if(side.sqrMagnitude<.0001f)side=Vector3.up*thickness*.5f;
                Vector3 cross=Vector3.Cross(d,side).normalized*thickness*.5f;
                f.Quad(a-side,b-side,b+side,a+side,color);
                f.Quad(a-cross,b-cross,b+cross,a+cross,color*.88f);
            }
        }
    }
}
