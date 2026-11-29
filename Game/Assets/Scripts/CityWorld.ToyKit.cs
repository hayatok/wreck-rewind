using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class CityWorld
    {
        private void BuildToyLoader(Forms body,Forms blade)
        {
            Color yellow=ToyPalette.Chassis,ivory=ToyPalette.Trim,ink=ToyPalette.Rubber,glass=ToyPalette.Glass;
            body.MoldedBox(0,.72f,-.34f,2.74f,.70f,3.33f,.14f,yellow);
            body.MoldedBox(0,.49f,-.27f,2.55f,.29f,3.54f,.075f,ink);
            body.MoldedBox(0,1.03f,-1.21f,2.33f,.55f,1.27f,.13f,yellow*.92f);
            body.MoldedBox(0,1.63f,-.43f,1.49f,1.18f,1.46f,.085f,ink);
            body.MoldedBox(0,2.29f,-.44f,1.79f,.26f,1.77f,.11f,yellow);
            body.Box(0,2.37f,-.45f,1.34f,.17f,1.21f,yellow*1.08f);
            body.MoldedBox(0,1.73f,.315f,1.25f,.70f,.10f,.036f,glass,CityFinish.Glass);
            body.Box(-.32f,1.87f,.372f,.48f,.10f,.018f,new Color32(118,174,194,255));
            body.Box(0,1.73f,.382f,.075f,.71f,.029f,ink);
            body.MoldedBox(0,1.06f,.80f,1.27f,.36f,.98f,.10f,ivory);
            body.Box(0,1.251f,.79f,.74f,.035f,.46f,ToyPalette.Navy);
            body.MoldedBox(0,1.03f,-1.91f,1.49f,.31f,.14f,.045f,ink);
            for(int fin=-3;fin<=3;fin++)
                body.Box(fin*.162f,1.040f,-1.990f,.054f,.195f,.027f,StreetPalette.Steel*.95f);
            for(int s=-1;s<=1;s+=2)
            {
                body.Peg(s*.49f,-.30f,2.46f,.20f,ivory);
                body.Peg(s*.51f,-1.41f,1.33f,.18f,yellow*1.04f);
                body.MoldedBox(s*.74f,1.72f,-.43f,.10f,.70f,1.09f,.034f,glass,CityFinish.Glass);
                body.Box(s*.803f,1.84f,-.56f,.025f,.13f,.68f,new Color32(107,158,184,255));
                body.MoldedBox(s*1.09f,1.05f,.94f,.55f,.38f,.95f,.10f,yellow);
                body.MoldedBox(s*1.11f,1.05f,1.47f,.42f,.22f,.14f,.045f,ivory);
                body.Box(s*1.10f,1.05f,1.55f,.207f,.115f,.035f,new Color(1.65f,1.28f,.65f));
                body.Box(s*.95f,1.09f,-1.91f,.27f,.20f,.123f,ToyPalette.Red*1.26f);
                body.MoldedBox(s*1.21f,.81f,.03f,.44f,.16f,.78f,.046f,ink);
                for(int rung=0;rung<4;rung++)
                    body.Box(s*1.27f,.904f,(rung-1.5f)*.16f,.31f,.05f,.071f,StreetPalette.Steel);
                body.Box(s*.88f,.86f,-.83f,.04f,.12f,.46f,ivory);
                ToyWheel(body,s*1.18f,.585f,-1.13f,.59f,.54f,yellow);
                ToyWheel(body,s*1.18f,.585f,1.12f,.59f,.54f,yellow);
            }
            body.MoldedBox(0,2.56f,-.87f,.52f,.20f,.40f,.06f,ToyPalette.Teal);
            body.Box(0,2.66f,-.87f,.38f,.075f,.29f,new Color(1.32f,.76f,.26f));
            body.Drum(.91f,-1.31f,1.22f,.56f,.115f,.10f,ink,8);
            body.Drum(.91f,-1.31f,1.73f,.12f,.145f,.124f,StreetPalette.Steel,8);

            blade.MoldedBox(0,.52f,.27f,2.77f,.58f,.82f,.116f,yellow);
            blade.Quad(new Vector3(-1.32f,.23f,.90f),new Vector3(1.32f,.23f,.90f),
                new Vector3(1.32f,.71f,.62f),new Vector3(-1.32f,.71f,.62f),ivory,CityFinish.Molded);
            blade.MoldedBox(0,.201f,.87f,2.89f,.18f,.24f,.057f,ink);
            for(int i=0;i<7;i++)
            {
                float x=(i-3)*.387f;
                blade.MoldedBox(x,.19f,1.022f,.24f,.14f,.29f,.034f,yellow*.83f);
                blade.Box(x,.434f,.790f,.18f,.102f,.095f,i%2==0?ToyPalette.Orange:ink);
            }
            blade.Peg(-.95f,.22f,.818f,.19f,ivory);
            blade.Peg(.95f,.22f,.818f,.19f,ivory);
        }

        private static void ToyWheel(Forms f,float x,float y,float z,float radius,float width,Color hub)
        {
            f.Wheel(x,y,z,radius,width,ToyPalette.Rubber,hub*.84f);
            f.Wheel(x,y,z,radius*.65f,width+.045f,hub*.67f,hub*1.12f);
            float face=x+Mathf.Sign(x)*(width*.5f+.045f);
            f.Box(face,y,z,.055f,radius*.37f,radius*.37f,ToyPalette.Navy);
            for(int i=0;i<10;i++)
            {
                float phase=(i+.5f)*Mathf.PI*.2f;
                Vector3 radial=new(0,Mathf.Cos(phase),Mathf.Sin(phase));
                Vector3 tangent=new(0,-radial.z,radial.y);
                Vector3 at=new Vector3(x,y,z)+radial*(radius*.976f);
                Vector3 along=Vector3.right*(width*.38f),across=tangent*(radius*.105f);
                f.Quad(at-along+across,at+along+across,at+along-across,at-along-across,ToyPalette.Navy*.86f);
            }
        }

        private enum TrafficBody { Saloon, Hatchback, Wagon, Taxi, Courier, Service }

        private static void ToyTrafficBody(Forms f,Color paint,TrafficBody body)
        {
            Color ink=ToyPalette.Rubber,trim=ToyPalette.Cream,glass=ToyPalette.Glass;
            bool van=body is TrafficBody.Courier or TrafficBody.Service;
            f.MoldedBox(0,.64f,0,1.72f,.56f,3.61f,.12f,paint);
            f.MoldedBox(0,.42f,0,1.61f,.23f,3.66f,.065f,ink);
            if(van)
            {
                f.MoldedBox(0,1.17f,-.65f,1.57f,1.06f,2.25f,.12f,paint);
                f.MoldedBox(0,1.18f,.63f,1.48f,.80f,1.07f,.12f,paint);
                f.Box(0,1.26f,1.183f,1.24f,.44f,.045f,glass,CityFinish.Glass);
                f.Box(0,1.205f,-1.792f,.061f,.77f,.036f,paint*.68f);
                f.Box(0,1.69f,-.53f,1.14f,.105f,1.71f,paint*1.14f);
                if(body==TrafficBody.Service)
                {
                    f.Box(0,1.81f,.40f,1.01f,.065f,.31f,ink);
                    f.MoldedBox(0,1.92f,.40f,.78f,.19f,.26f,.055f,ToyPalette.Orange*1.32f);
                    f.Box(0,1.03f,-1.807f,1.31f,.21f,.045f,ToyPalette.Orange);
                }
                else
                    for(int side=-1;side<=1;side+=2)
                    {
                        f.MoldedBox(side*.792f,1.20f,-.68f,.062f,.64f,1.52f,.030f,trim);
                        f.Box(side*.827f,1.17f,-.89f,.030f,.12f,.61f,paint);
                        f.Box(side*.828f,1.31f,-.54f,.031f,.13f,.44f,paint);
                    }
            }
            else
            {
                float roofAt=body switch {TrafficBody.Hatchback=>-.48f,TrafficBody.Wagon=>-.43f,_=>-.13f};
                float length=body switch {TrafficBody.Hatchback=>1.82f,TrafficBody.Wagon=>2.53f,_=>1.94f};
                float top=body==TrafficBody.Hatchback?1.44f:body==TrafficBody.Wagon?1.37f:1.29f;
                f.MoldedBox(0,(.81f+top)*.5f,roofAt,1.46f,top-.76f,length,.12f,glass,CityFinish.Glass);
                f.MoldedBox(0,top,roofAt-.08f,1.45f,.16f,length-.27f,.06f,
                    body is TrafficBody.Taxi or TrafficBody.Hatchback?trim:paint);
                if(body==TrafficBody.Hatchback)
                    f.Box(0,1.23f,-1.40f,1.38f,.10f,.38f,trim);
                if(body==TrafficBody.Taxi)
                {
                    f.MoldedBox(0,1.51f,-.09f,.54f,.30f,.27f,.067f,ink);
                    f.Box(0,1.56f,-.232f,.41f,.13f,.041f,ToyPalette.Orange*1.20f);
                    f.Box(0,1.56f,.054f,.41f,.13f,.041f,ToyPalette.Orange*1.20f);
                }
                if(body==TrafficBody.Wagon)
                    for(int side=-1;side<=1;side+=2)
                    {
                        f.Box(side*.55f,1.50f,-.53f,.091f,.115f,1.77f,ink);
                        f.Box(side*.739f,1.08f,-1.08f,.053f,.40f,.14f,paint);
                    }
            }
            for(int s=-1;s<=1;s+=2)
            {
                for(int a=-1;a<=1;a+=2)ToyWheel(f,s*.73f,.302f,a*1.09f,.30f,.23f,trim*.85f);
                f.MoldedBox(s*.62f,.66f,1.803f,.34f,.20f,.11f,.035f,trim);
                f.Box(s*.62f,.665f,-1.825f,.263f,.14f,.063f,ToyPalette.Red*1.28f);
                f.Box(s*.865f,.79f,.30f,.045f,.12f,.28f,paint*.65f);
                f.Box(s*.86f,.49f,0,.052f,.09f,1.35f,trim*.74f);
                f.Box(s*.73f,van?1.22f:1.05f,.48f,.077f,.12f,.075f,ink);
                if(body is TrafficBody.Taxi or TrafficBody.Service)
                    for(int tile=0;tile<7;tile++)
                        f.Box(s*.869f,.67f+(tile%2)*.109f,.98f-tile*.276f,.051f,.11f,.266f,
                            body==TrafficBody.Taxi?ink:ToyPalette.Orange);
            }
            f.MoldedBox(0,.49f,-1.829f,.50f,.145f,.095f,.031f,trim);
            f.Box(0,.498f,-1.884f,.31f,.027f,.018f,ink);
        }

        private static void ToyTreeShape(Forms f,float height,TreeForm kind,int variant,Color leaf)
        {
            float trunk=Mathf.Clamp(height*.09f,.25f,.88f);
            Color bark=StreetPalette.Timber*1.22f;
            if(kind!=TreeForm.Scrub)f.MoldedBox(0,height*.30f,0,trunk,height*.61f,trunk,.10f,bark);
            if(kind==TreeForm.Palm)
            {
                for(int i=1;i<=5;i++)
                    f.Box(0,i*height*.125f,0,trunk*(1.08f-i*.066f),height*.024f,trunk*(1.10f-i*.066f),bark*.77f);
                f.MoldedBox(0,height*.81f,0,trunk*.93f,height*.48f,trunk*.93f,.10f,bark);
                f.MoldedBox(0,height*.99f,0,height*.22f,height*.12f,height*.22f,.13f,leaf);
                for(int s=-1;s<=1;s+=2)
                {
                    f.MoldedBox(s*height*.169f,height*.975f,0,height*.32f,height*.068f,height*.105f,.13f,leaf*1.06f);
                    f.MoldedBox(s*height*.30f,height*.923f,0,height*.20f,height*.075f,height*.084f,.12f,leaf*.88f);
                    f.MoldedBox(0,height*.94f,s*height*.174f,height*.096f,height*.076f,height*.29f,.11f,leaf);
                }
                return;
            }
            if(kind==TreeForm.Conifer)
            {
                for(int layer=0;layer<4;layer++)
                {
                    float width=height*(.50f-.108f*layer)*(variant%4==0?.82f:1);
                    f.MoldedBox(0,height*(.386f+layer*.165f),0,width,height*.225f,width*.93f,width*.19f,
                        leaf*(.86f+layer*.15f),CityFinish.Foliage);
                }
                return;
            }
            if(kind==TreeForm.Columnar)
            {
                for(int layer=0;layer<5;layer++)
                {
                    float width=height*(layer==0?.21f:.30f-layer*.047f);
                    f.MoldedBox(0,height*(.47f+layer*.114f),0,width,height*.22f,width*.92f,width*.20f,
                        leaf*(.82f+layer*.086f),CityFinish.Foliage);
                }
                return;
            }
            if(kind==TreeForm.Willow)
            {
                float span=height*.25f;
                f.MoldedBox(0,height*.79f,0,span*1.81f,height*.26f,span*1.70f,span*.21f,
                    leaf*1.13f,CityFinish.Foliage);
                for(int i=0;i<7;i++)
                {
                    float angle=i*Mathf.PI*2/7;
                    float x=Mathf.Sin(angle)*span*.79f,z=Mathf.Cos(angle)*span*.76f;
                    float drop=height*(.32f+(variant+i)%4*.048f);
                    f.MoldedBox(x,height*.76f-drop*.40f,z,span*.56f,drop,span*.58f,span*.11f,
                        leaf*(.83f+i*.043f),CityFinish.Foliage);
                }
                return;
            }
            bool hedge=kind==TreeForm.Scrub;
            float bottom=hedge?.16f:.51f,wide=height*(hedge?.67f:.40f);
            f.MoldedBox(0,height*bottom,0,wide,height*.29f,wide*.90f,wide*.16f,leaf*.86f,CityFinish.Foliage);
            for(int i=0;i<4;i++)
            {
                float x=(i%2==0?-1:1)*wide*.24f,z=(i<2?-1:1)*wide*.25f;
                float tone=1.03f+((variant+i*7)%5)*.062f;
                f.MoldedBox(x,height*(bottom+.17f+i%2*.032f),z,wide*.60f,height*.27f,wide*.56f,wide*.11f,
                    leaf*tone,CityFinish.Foliage);
            }
            f.MoldedBox(wide*.066f,height*(bottom+.36f),-wide*.12f,wide*.61f,height*.20f,wide*.65f,wide*.103f,
                leaf*1.17f,CityFinish.Foliage);
            if(kind==TreeForm.Flowering)
                for(int i=0;i<3;i++)
                    f.Peg((i-1)*wide*.21f,-wide*.09f,height*(bottom+.461f),wide*.12f,ToyPalette.Cream);
        }

        private static void AddRoofKit(Forms form,BuildingOutline outline,Vector2 center,Vector2 axis,float top,Color lid,
            int style,BuildingUse use,bool industrial,bool apartments)
        {
            if(top>95)return;
            Vector2 across=new(-axis.y,axis.x);
            float area=Mathf.Abs(RealCity.Area(outline.Vertices));
            float span=Mathf.Clamp(Mathf.Sqrt(area)*.25f,2.9f,8f);
            bool large=area>=185;
            Vector2 first=default,second=default;
            int installed=0;
            for(int slot=0;slot<7&&installed<(area>=385?3:1);slot++)
            {
                float angle=(slot*2.4f+style*.78f);
                Vector2 at=slot==0?center:center+(axis*Mathf.Cos(angle)+across*Mathf.Sin(angle))*span*(slot<4?.72f:1.35f);
                float margin=large?1.92f:.96f;
                if(!Fits(at,margin))continue;
                if(installed>=1&&(at-first).sqrMagnitude<13||installed>=2&&(at-second).sqrMagnitude<13)continue;
                Vector2 local=at-center;
                float x=local.x,z=local.y;
                Color shell=Color.Lerp(lid,ToyPalette.Pavement,.63f);
                if(large&&(industrial||use is BuildingUse.Supermarket or BuildingUse.Mall)&&installed<2)
                {
                    Color frame=ToyPalette.Navy*.93f;
                    form.MoldedBox(x,top+.22f,z,3.62f,.44f,1.63f,.14f,shell);
                    float baseY=top+.42f,ridgeY=top+.99f;
                    form.Quad(new Vector3(x-1.72f,baseY,z-.74f),new Vector3(x-1.72f,ridgeY,z),
                        new Vector3(x+1.72f,ridgeY,z),new Vector3(x+1.72f,baseY,z-.74f),frame,CityFinish.Glass);
                    form.Quad(new Vector3(x-1.72f,ridgeY,z),new Vector3(x-1.72f,baseY,z+.74f),
                        new Vector3(x+1.72f,baseY,z+.74f),new Vector3(x+1.72f,ridgeY,z),frame*.87f,CityFinish.Glass);
                    for(int mullion=-1;mullion<=1;mullion++)
                        form.Wire(new Vector3(x+mullion*1.08f,top+.95f,z),new Vector3(x+mullion*1.08f,top+.45f,z-.72f),.058f,shell);
                }
                else if(large&&use==BuildingUse.Office)
                {
                    form.MoldedBox(x,top+.21f,z,3.65f,.42f,1.88f,.095f,shell*.85f);
                    for(int unit=-1;unit<=1;unit++)
                    {
                        float shift=x+unit*1.09f;
                        form.MoldedBox(shift,top+.57f,z,1.01f,.62f,1.49f,.10f,shell*1.16f);
                        form.Drum(shift,z,top+.89f,.075f,.32f,.32f,ToyPalette.Navy,10);
                        for(int fin=-1;fin<=1;fin++)
                            form.Box(shift+fin*.15f,top+.969f,z,.050f,.035f,.48f,shell);
                    }
                }
                else if(apartments&&large)
                {
                    form.MoldedBox(x,top+.36f,z,2.35f,.73f,1.52f,.13f,shell);
                    form.Drum(x,z,top+.68f,.74f,.65f,.60f,Color.Lerp(ToyPalette.Teal,shell,.46f),12);
                    form.Drum(x,z,top+1.42f,.21f,.62f,.38f,shell*1.13f,12);
                    form.Box(x,top+.08f,z-1.0f,2.63f,.16f,.57f,ToyPalette.Pavement*.80f);
                }
                else
                {
                    form.MoldedBox(x,top+.24f,z,1.28f,.48f,.95f,.084f,shell);
                    form.MoldedBox(x,top+.52f,z,1.39f,.13f,1.04f,.041f,shell*1.1f);
                    if(style%3==0)
                    {
                        form.Box(x,top+.89f,z,.067f,.67f,.067f,ToyPalette.Navy);
                        form.Box(x,top+1.13f,z,.53f,.062f,.065f,ToyPalette.Navy);
                    }
                    else form.Peg(x+.74f,z,top,.19f,shell*.77f);
                }
                if(installed==0)first=at;
                else if(installed==1)second=at;
                installed++;
            }

            bool Fits(Vector2 at,float margin)
            {
                for(int x=-1;x<=1;x+=2)
                    for(int z=-1;z<=1;z+=2)
                        if(!outline.Contains(at+new Vector2(x*margin,z*margin)))return false;
                return true;
            }
        }

        private void AddWaterfrontFooting(Forms form,BuildingOutline outline,Vector2 center)
        {
            if(realWaterways.Count==0)return;
            var rim=outline.Vertices;
            bool besideWater=!IsRealRoadPassable(center);
            for(int i=0;i<rim.Length&&!besideWater;i++)
            {
                Vector2 at=(rim[i]+rim[(i+1)%rim.Length])*.5f;
                besideWater=!IsRealRoadPassable(at+(at-center).normalized*.50f);
            }
            if(!besideWater)return;
            var foundation=new Vector2[rim.Length];
            for(int i=0;i<rim.Length;i++)foundation[i]=rim[i]+(rim[i]-center).normalized*.36f;
            var footing=BuildingOutline.Create(foundation);
            if(footing==null)return;
            var color=Color.Lerp(Appearance.Stone,ToyPalette.Pavement,.61f);
            footing.Roof(form,center,.145f,color,CityFinish.Slabs);
            bool forward=RealCity.Area(foundation)>0;
            for(int i=0;i<foundation.Length;i++)
            {
                Vector2 a=foundation[i]-center,b=foundation[(i+1)%foundation.Length]-center;
                Face(form,forward?a:b,forward?b:a,-.055f,.145f,color*.79f,CityFinish.Stone);
            }
        }
    }
}
