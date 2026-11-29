using UnityEngine;
using UnityEngine.Rendering;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private static readonly Color StreetIron=new Color32(55,73,67,255);
        private Color WindowTrim=>Appearance.Trim;
        private static readonly Color[] WindowFlowers={new Color32(218,93,112,255),new Color32(238,167,86,255),
            new Color32(234,223,183,255),new Color32(183,135,182,255)};

        private Light BuildStreetSun()
        {
            var child=new GameObject("Street sunlight");
            child.transform.SetParent(Root.transform,false);
            child.transform.rotation=Quaternion.LookRotation(
                new Vector3(.72f,-Mathf.Lerp(.96f,.73f,Appearance?.HighLatitude??.31f),.43f),Vector3.up);
            var sun=child.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.color=ToyPalette.Sun;
            sun.intensity=1.22f;
            sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.88f;
            sun.shadowBias=.12f;
            sun.shadowNormalBias=.18f;
            return sun;
        }

        private void CastStreetShadow(GameObject item)
        {
            if(DetailedStreets)item.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.On;
        }

        private void PaintDetailedStreet(CitySegment segment)
        {
            var road=segment.Road;
            var finish=Appearance.Road(road);
            Vector2 a=segment.A,b=segment.B,d=segment.Axis,s=segment.Side;
            float width=segment.Width;
            Color stone=Appearance.Stone;
            Color roadColor=Appearance.RoadColor(finish);
            if(road.Bridge)
            {
                Strip(ground,a,b,width+1.32f,.049f,stone*.81f,CityFinish.Slabs);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 rail=s*(width*.5f+.48f)*side;
                    var wall=Appearance.CanalFronts?CityFinish.Brick:CityFinish.Stone;
                    Face(ground,a+rail,b+rail,.014f,.66f,Appearance.WallColor(wall,3),wall);
                    ground.Wire(XYZ(a+rail,.67f),XYZ(b+rail,.67f),.28f,WindowTrim*.90f);
                    ground.Wire(XYZ(a+rail,.72f),XYZ(b+rail,.72f),.09f,StreetIron);
                }
            }
            if(road.IsWalkway)
            {
                if(road.Footway=="crossing")return;
                bool cycle=road.Type=="cycleway";
                bool boardwalk=finish==CityFinish.Timber;
                Color pathColor=cycle&&finish is CityFinish.Asphalt or CityFinish.Concrete?
                    Color.Lerp(roadColor,RealMap.European?new Color32(169,107,98,255):new Color32(97,151,157,255),.65f):roadColor;
                Strip(ground,a,b,width+(road.Bridge?.12f:.16f),road.Bridge?.053f:.033f,pathColor*.75f);
                Strip(ground,a,b,width,road.Bridge?.058f:.037f,pathColor,finish);
                if(cycle||boardwalk)
                    for(int side=-1;side<=1;side+=2)
                    {
                        Vector2 edge=s*(width*.44f*side);
                        Strip(ground,a+edge,b+edge,boardwalk?.115f:.058f,road.Bridge?.061f:.041f,
                            boardwalk?pathColor*.72f:WindowTrim*.81f,boardwalk?CityFinish.Timber:CityFinish.Plain);
                    }
                if(road.Type=="steps")
                    for(float step=.35f;step<segment.Length;step+=.43f)
                    {
                        Vector2 at=a+d*step;
                        Strip(ground,at-s*width*.46f,at+s*width*.46f,.055f,.061f,stone*.70f);
                    }
                return;
            }
            Strip(ground,a,b,width+.17f,.034f,roadColor*.80f,finish);
            Strip(ground,a,b,width,.056f,roadColor,finish);
            for(int side=-1;side<=1;side+=2)
            {
                float pathWidth=FittedWalkWidth(segment,side);
                if(pathWidth<=0)continue;
                var paving=MapAppearance.RoadTag(road.SidewalkSurface(side),true);
                if(paving==CityFinish.Plain)paving=CityFinish.Slabs;
                Vector2 path=s*(side*(width*.5f+pathWidth*.5f));
                Vector2 kerb=s*(side*(width*.5f+.06f));
                Strip(ground,a+path,b+path,pathWidth,.044f,Appearance.RoadColor(paving),paving);
                Strip(ground,a+kerb,b+kerb,.16f,.055f,WindowTrim*.86f,CityFinish.Slabs);
                Face(ground,a+kerb,b+kerb,.007f,.053f,stone*.65f);
            }
            if(segment.Length<5)return;

            if(finish==CityFinish.Setts)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 gutter=s*(side*(width*.5f-.17f));
                    Strip(ground,a+d*.16f+gutter,b-d*.16f+gutter,.20f,.059f,stone*.59f,CityFinish.Setts);
                }
            }
            if(finish is not (CityFinish.Asphalt or CityFinish.Concrete)||!road.LaneMarkings||width<5.2f)return;
            int lanes=road.Lanes>0?road.Lanes:width>7.2f&&road.OneWay==0?2:1;
            for(int lane=1;lane<lanes;lane++)
            {
                Vector2 divider=s*(width*(lane/(float)lanes-.5f));
                Color paint=RealMap.Japanese&&lane*2==lanes&&width>8.5f&&road.OneWay==0?
                    new Color32(226,183,103,255):WindowTrim*.89f;
                for(float step=1.8f;step<segment.Length-1.5f;step+=6)
                    Strip(ground,a+d*step+divider,a+d*Mathf.Min(step+2,segment.Length-.75f)+divider,.11f,.061f,paint);
            }
        }

        private void PaintWaterBank(RealCity.Shape water)
        {
            var rim=water.Rim;
            bool built=Appearance.CanalFronts||RealCity.Get(water.Tags,"water") is "canal" or "dock" or "harbour";
            float winding=Mathf.Sign(RealCity.Area(rim));
            var posts=new Forms();
            for(int i=0;i<rim.Length;i++)
            {
                Vector2 a=rim[i],b=rim[(i+1)%rim.Length],edge=b-a;
                float length=edge.magnitude;
                if(length<.16f||!RealCity.Near((a+b)*.5f,length*.5f+25))continue;
                Vector2 axis=edge/length;
                Vector2 land=new Vector2(axis.y,-axis.x)*winding;
                Color curb=built?Appearance.Stone*.91f:Appearance.Soil*.93f;
                Strip(ground,a+land*.23f,b+land*.23f,built?.68f:.90f,.027f,curb,
                    built?CityFinish.Slabs:CityFinish.Gravel);
                Strip(ground,a-land*.08f,b-land*.08f,.13f,.022f,built?StreetIron*.79f:Appearance.GroundPlant*.74f);
                if(!built)continue;
                for(float step=4;step<length-1;step+=11)
                {
                    Vector2 p=a+axis*step+land*.51f;
                    if(!RealCity.Near(p,6))continue;
                    posts.Drum(p.x,p.y,.02f,.63f,.057f,.043f,StreetIron,7);
                    posts.Drum(p.x,p.y,.65f,.08f,.067f,.041f,StreetIron*1.30f,7);
                }
            }
            var quay=Attach("Canal mooring posts",posts,Root.transform);
            CastStreetShadow(quay);
        }
    }
}
