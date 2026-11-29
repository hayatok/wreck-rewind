using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private (Color color,CityFinish finish) LandSurface(RealCity.Shape shape)
        {
            if(!DetailedStreets)return (RealPark,CityFinish.Plain);
            string natural=RealCity.Get(shape.Tags,"natural"),use=RealCity.Get(shape.Tags,"landuse");
            var tagged=MapAppearance.RoadTag(RealCity.Get(shape.Tags,"surface"),true);
            if(tagged!=CityFinish.Plain&&tagged!=CityFinish.Soil)return (Appearance.RoadColor(tagged),tagged);
            if(natural=="sand")return (Appearance.RoadColor(CityFinish.Sand),CityFinish.Sand);
            if(natural=="beach")return (Appearance.RoadColor(CityFinish.Sand)*1.03f,CityFinish.Sand);
            if(natural is "bare_rock" or "shingle")return (Appearance.Stone*.91f,CityFinish.Gravel);
            if(natural=="wetland")return (Color.Lerp(Appearance.GroundPlant,Appearance.Water,.33f),CityFinish.Soil);
            if(natural is "scrub" or "heath")return (Color.Lerp(Appearance.Soil,Appearance.GroundPlant,.51f),CityFinish.Soil);
            if(natural=="wood"||use=="forest")return (Appearance.GroundPlant*.85f,CityFinish.Soil);
            string leisure=RealCity.Get(shape.Tags,"leisure");
            if(leisure=="pitch")return (Appearance.GroundPlant*1.12f,CityFinish.Soil);
            if(leisure=="playground")return (Appearance.RoadColor(CityFinish.Gravel)*1.04f,CityFinish.Gravel);
            return (Appearance.GroundPlant,CityFinish.Soil);
        }

        private void BuildRealVegetation(Func<Vector2,bool> occupied)
        {
            const int limit=390;
            int count=0,landDetails=0;
            foreach(var shape in RealMap.Land)
                if(RealCity.Get(shape.Tags,"leisure")=="pitch"&&shape.Area is >=35 and <=18000)
                    PaintPitch(shape);
            foreach(var tree in RealMap.Trees.OrderByDescending(t=>t.Tags.ContainsKey("species")||t.Tags.ContainsKey("genus")||
                t.Tags.ContainsKey("leaf_type")).ThenBy(t=>t.At.sqrMagnitude))
            {
                if(count>=300)break;
                if(CanPlant(tree.At,true))Plant(tree.At,tree.Tags,StableVariant(tree.Id),false);
            }
            foreach(var row in RealMap.TreeLines)
            {
                float until=3;
                for(int i=1;i<row.points.Length&&count<345;i++)
                {
                    Vector2 a=row.points[i-1],b=row.points[i];
                    float length=Vector2.Distance(a,b);
                    if(length<.03f)continue;
                    while(until<length&&count<345)
                    {
                        Vector2 at=Vector2.Lerp(a,b,until/length);
                        if(CanPlant(at,true))Plant(at,row.tags,i+count*3,false);
                        until+=7.8f;
                    }
                    until-=length;
                }
            }
            foreach(var shape in RealMap.Land.OrderBy(s=>s.Center.sqrMagnitude))
            {
                if(count>=limit)break;
                string leisure=RealCity.Get(shape.Tags,"leisure");
                string natural=RealCity.Get(shape.Tags,"natural");
                string use=RealCity.Get(shape.Tags,"landuse");
                if(shape.Area<45||RealCity.IsWater(shape.Tags)||RealCity.IsPavedArea(shape.Tags)||
                    RealCity.IsDistrict(shape.Tags)||RealCity.IsSurfaceParking(shape.Tags)||
                    leisure=="pitch"||natural is "sand" or "bare_rock" or "beach" or "shingle")continue;
                bool wooded=natural=="wood"||use=="forest";
                bool orchard=use is "orchard" or "vineyard" or "allotments";
                bool open=natural is "grassland" or "heath"||use is "grass" or "meadow";
                bool scrub=natural=="scrub"||natural=="heath";
                bool reeds=natural=="wetland";
                float spacing=wooded?8.6f:orchard?6f:reeds?10f:open?19:leisure=="garden"?8.7f:14.5f;
                var bounds=RealBounds(shape.Rim);
                int spot=StableVariant(shape.Id);
                for(float z=Mathf.Max(-390,bounds.min.z)+spacing*.42f;z<Mathf.Min(390,bounds.max.z)-2&&count<limit;z+=spacing)
                    for(float x=Mathf.Max(-390,bounds.min.x)+spacing*.42f;x<Mathf.Min(390,bounds.max.x)-2&&count<limit;x+=spacing)
                    {
                        spot++;
                        float drift=orchard?.22f:spacing*.24f;
                        Vector2 at=new(x+Next(-drift,drift),z+Next(-drift,drift));
                        if(!RealCity.Inside(shape.Rim,at)||shape.Holes.Any(h=>RealCity.Inside(h,at))||!CanPlant(at,false))continue;
                        if(landDetails<65&&(reeds||use is "vineyard" or "allotments"||leisure=="garden"&&spot%3==0||
                            leisure=="playground"&&spot%3==0))
                        {
                            LandDetail(at,spot,reeds?"wetland":leisure=="playground"?"playground":"planter");
                            realStreetFurniture.Add(StreetCell(at));
                            landDetails++;
                        }
                        else if(open||scrub||reeds||use is "vineyard" or "allotments")PlaceShrub(at,spot);
                        else Plant(at,shape.Tags,spot,true);
                        if((wooded||leisure=="garden")&&spot%7==0)
                        {
                            Vector2 edge=at+new Vector2(2.4f,-2.6f);
                            if(CanPlant(edge,false)&&RealCity.Inside(shape.Rim,edge))PlaceShrub(edge,spot+3);
                        }
                    }
            }

            bool CanPlant(Vector2 at,bool mapped)
            {
                if(!RealCity.Near(at,-2)||occupied(at))return false;
                Vector2Int cell=StreetCell(at);
                if(reservedApproach.Contains(cell)||realStreetFurniture.Contains(cell))return false;
                foreach(var body in realWaterways)
                    if(body.bounds.Contains(XYZ(at))&&RealCity.Inside(body.shape.Rim,at)&&
                        !body.shape.Holes.Any(h=>RealCity.Inside(h,at)))return false;
                return !InsideStreetCorridor(at,mapped?-.22f:.95f,mapped);
            }
            void Plant(Vector2 at,Dictionary<string,string> tags,int variant,bool natural)
            {
                var kind=Appearance.Tree(tags,variant,natural);
                if(kind==TreeForm.Broadleaf&&variant%5==0&&!Appearance.Dry)
                    foreach(var water in realWaterways)
                    {
                        var bank=water.bounds;
                        bank.Expand(new Vector3(22,.1f,22));
                        if(!bank.Contains(XYZ(at)))continue;
                        var edge=water.shape.Rim;
                        for(int i=0;i<edge.Length;i++)
                            if(Driving.SegmentDistanceSquared(at,edge[i],edge[(i+1)%edge.Length])<11*11)
                            {kind=TreeForm.Willow;break;}
                        if(kind==TreeForm.Willow)break;
                    }
                float guess=kind switch {TreeForm.Palm=>Next(6.9f,10.7f),TreeForm.Conifer=>Next(7.3f,14.2f),
                    TreeForm.Scrub=>Next(2.2f,4.8f),TreeForm.Flowering=>Next(4.4f,7.4f),
                    TreeForm.Willow=>Next(5.8f,9.1f),TreeForm.Columnar=>Next(6.8f,11.2f),
                    _=>Appearance.Dry?Next(3.4f,7.1f):Next(5.1f,10.2f)};
                float height=Mathf.Clamp(RealCity.Number(RealCity.Get(tags,"height"),guess),2.2f,22);
                RealTree(at,height,kind,variant);
                realStreetFurniture.Add(StreetCell(at));
                count++;
            }
            void PlaceShrub(Vector2 at,int variant)
            {
                RealTree(at,Next(1.27f,2.19f),TreeForm.Scrub,variant);
                realStreetFurniture.Add(StreetCell(at));
                count++;
            }
        }

        private void PaintPitch(RealCity.Shape shape)
        {
            if(shape.Rim.Length>16)return;
            Color chalk=Color.Lerp(Appearance.GroundPlant,RealWhite,.70f);
            EdgeLine(ground,shape.Rim,.016f,.13f,chalk);
            var rim=shape.Rim;
            if(rim.Length!=4||!RealCity.Inside(rim,shape.Center))return;
            Vector2 a=rim[0],b=rim[1],c=rim[2],d=rim[3];
            if((b-a).sqrMagnitude>(d-a).sqrMagnitude)(a,b,c,d)=(b,c,d,a);
            Strip(ground,(a+d)*.5f,(b+c)*.5f,.15f,.017f,chalk);
            float radius=Mathf.Clamp(Vector2.Distance(a,b)*.12f,.7f,7);
            for(int i=0;i<18;i++)
            {
                float t=i*Mathf.PI/9,u=(i+1)*Mathf.PI/9;
                Strip(ground,shape.Center+radius*new Vector2(Mathf.Sin(t),Mathf.Cos(t)),
                    shape.Center+radius*new Vector2(Mathf.Sin(u),Mathf.Cos(u)),.13f,.018f,chalk);
            }
        }

        private void LandDetail(Vector2 at,int style,string type)
        {
            var form=new Forms();
            Color color=type=="playground"?ToyPalette.Teal:type=="wetland"?ToyPalette.Pine:ToyPalette.Moss;
            float height=1.7f;
            if(type=="wetland")
            {
                height=1.16f;
                for(int i=0;i<8;i++)
                {
                    float angle=i*2.4f;
                    var offset=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(.16f+.064f*i);
                    float top=.46f+(i%4)*.19f;
                    form.Wire(XYZ(offset,.02f),XYZ(offset*1.18f,top),.072f,color*(.84f+(i%5)*.09f));
                    form.Drum(offset.x*1.18f,offset.y*1.18f,top-.18f,.21f,.077f,.038f,ToyPalette.Orange*.67f,6);
                }
            }
            else if(type=="playground")
            {
                for(int side=-1;side<=1;side+=2)
                {
                    form.Wire(new Vector3(side*.72f,.08f,-.57f),new Vector3(side*.72f,1.57f,0),.12f,color);
                    form.Wire(new Vector3(side*.72f,.08f,.57f),new Vector3(side*.72f,1.57f,0),.12f,color);
                    form.Wire(new Vector3(side*.34f,1.56f,0),new Vector3(side*.34f,.69f,.16f),.033f,StreetIron);
                }
                form.Wire(new Vector3(-.80f,1.56f,0),new Vector3(.80f,1.56f,0),.13f,ToyPalette.Orange);
                form.MoldedBox(0,.66f,.16f,.76f,.08f,.38f,.03f,ToyPalette.Orange);
            }
            else
            {
                height=.82f;
                form.MoldedBox(0,.21f,0,1.52f,.41f,1.06f,.09f,new Color32(161,101,76,255));
                for(int i=0;i<6;i++)
                {
                    float x=(i%3-1)*.42f,z=(i/3-.5f)*.47f;
                    form.MoldedBox(x,.53f,z,.36f,.29f,.32f,.08f,color*(.91f+i*.041f));
                    form.Peg(x,z,.72f,.10f,WindowFlowers[(style+i)%WindowFlowers.Length]);
                }
            }
            var target=AddTown(type=="playground"?Kind.Barricade:Kind.Tree,at,new Vector2(.76f,.56f),
                height,type=="playground"?2:3,color,form,score:460);
            target.Angle=style%4*90;
            target.Model.transform.rotation=Quaternion.Euler(0,-target.Angle,0);
            CastStreetShadow(target.Model);
        }

        private static int StableVariant(long id)=>(int)((ulong)id%16381);

        private void RealTree(Vector2 at,float height,TreeForm kind,int variant)
        {
            var form=new Forms();
            Color leaf=kind switch
            {
                TreeForm.Conifer=>ToyPalette.Pine,
                TreeForm.Palm=>Color.Lerp(ToyPalette.Pine,ToyPalette.Moss,.55f),
                TreeForm.Flowering=>new Color32(213,149,166,255),
                _=>Color.Lerp(Appearance.GroundPlant,ToyPalette.Moss,.33f)
            };
            leaf=Color.Lerp(leaf,ToyPalette.Moss,kind==TreeForm.Flowering?.03f:(variant%9)*.032f);
            ToyTreeShape(form,height,kind,variant,leaf);
            float half=kind==TreeForm.Scrub?.51f:.62f;
            AddTown(Kind.Tree,at,new Vector2(half,half),height,3,leaf,form,score:680).Model.name=kind.ToString();
        }
    }
}
