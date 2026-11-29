using UnityEngine;

namespace WreckRewind
{
    internal enum FrontageStyle { None,DyeShop,RepairShop,BrickDepot,MarineShop }

    internal static class FrontageModel
    {
        private static readonly Color Tile = StreetPalette.Tile;
        private static readonly Color Wood = StreetPalette.Timber;
        private static readonly Color Stone = StreetPalette.Pavement;
        private static readonly Color Metal = StreetPalette.Steel;
        private static readonly Color Mortar = StreetPalette.Plaster*.92f;
        private static readonly Color Brick = Color.Lerp(StreetPalette.Vermilion,Wood,.31f);
        private static readonly Color Teal = Color.Lerp(StreetPalette.Olive,StreetPalette.Mint,.22f);
        private static readonly Color Lit = StreetPalette.Lamp;

        public static float SignHeight(Target target) => target.Height*.70f;

        public static Color Paving(FrontageStyle style) => style switch
        {
            FrontageStyle.DyeShop=>Color.Lerp(Stone,Wood,.46f),
            FrontageStyle.RepairShop=>Metal*.91f,
            FrontageStyle.BrickDepot=>Color.Lerp(Brick,Stone,.61f),
            _=>Stone*1.12f
        };

        public static void Build(Forms f,Target target,FrontageStyle style)
        {
            float w=target.Half.x*2,d=target.Half.y*2,h=target.Height;
            Color wall = style switch
            {
                FrontageStyle.DyeShop=>Color.Lerp(target.Tint,Wood,.46f),
                FrontageStyle.RepairShop=>Metal*1.07f,
                FrontageStyle.BrickDepot=>Brick,
                _=>target.Tint
            };
            target.Tint=wall;
            f.Box(0,h*.5f,0,w,h,d,wall);
            f.Box(0,.22f,0,w+.12f,.44f,d+.12f,Stone*.84f);
            switch(style)
            {
                case FrontageStyle.DyeShop:DyeShop(f,w,d,h);break;
                case FrontageStyle.RepairShop:RepairShop(f,w,d,h);break;
                case FrontageStyle.BrickDepot:BrickDepot(f,w,d,h);break;
                case FrontageStyle.MarineShop:MarineShop(f,w,d,h);break;
            }
            Signboard(f,w,h,d);
        }

        private static void DyeShop(Forms f,float w,float d,float h)
        {
            float z=-d/2;
            TiledRoof(f,w+.93f,h,d+.80f,h*.31f,Tile);
            f.Box(0,h*.90f,z-.073f,w,.25f,.16f,Wood*.81f);
            f.Box(0,h*.60f,z-.075f,w,.17f,.15f,Wood);
            f.Box(0,1.39f,z-.06f,w-.64f,2.02f,.15f,Wood*.65f);
            f.Box(-w*.23f,1.48f,z-.155f,w*.39f,1.38f,.052f,Lit*.74f);
            f.Box(w*.23f,1.48f,z-.155f,w*.38f,1.38f,.052f,CityWorld.Glass*1.45f);
            f.Box(0,1.13f,z-.176f,w*.82f,.061f,.04f,Wood*.80f);
            for(float x=-w*.44f;x<=w*.44f;x+=.25f)
                f.Box(x,1.38f,z-.182f,.09f,2.05f,.081f,Wood);
            for(int side=-1;side<=1;side+=2)
            {
                f.Box(side*(w*.5f-.26f),h*.5f,z-.086f,.22f,h,.22f,Wood*.77f);
                f.Box(side*w*.29f,h*.79f,z-.12f,w*.21f,.43f,.075f,CityWorld.Glass*1.45f);
                for(int slat=-3;slat<=3;slat++)
                    f.Box(side*w*.29f+slat*.122f,h*.80f,z-.165f,.05f,.48f,.051f,Wood*.80f);
                f.Box(side*w*.42f,2.38f,z-.54f,.26f,.46f,.25f,Lit*.92f);
                f.Box(side*w*.42f,2.65f,z-.54f,.32f,.07f,.31f,Wood);
                f.Box(side*(w*.5f+.047f),h*.35f,d*.11f,.105f,1.95f,d*.54f,Wood*.96f);
                for(float panel=-d*.12f;panel<d*.35f;panel+=.36f)
                    f.Box(side*(w*.5f+.111f),h*.35f,panel,.025f,1.84f,.032f,Wood*.72f);
            }
            Awning(f,w+1.04f,2.94f,z,1.0f,Tile*1.12f);
            for(int panel=-2;panel<=2;panel++)
                f.Box(panel*.37f,2.14f,z-.79f,.32f,.59f,.042f,Teal*(panel%2==0?.91f:1.07f));
            float rear=-z;
            f.Box(0,h*.43f,rear+.075f,w*.88f,h*.49f,.16f,Wood*.86f);
            f.Box(0,h*.61f,rear+.174f,w*.71f,h*.13f,.059f,Lit*.77f);
            for(float x=-w*.38f;x<w*.39f;x+=.24f)
                f.Box(x,h*.57f,rear+.213f,.076f,h*.21f,.067f,Wood*.91f);
            f.Box(0,h*.78f,rear+.26f,w*.92f,.135f,.62f,Tile*.92f);
            for(int panel=-2;panel<=2;panel++)
            {
                float x=panel*w*.13f;
                f.Box(x,h*.26f,rear+.19f,w*.108f,h*.18f,.068f,Teal*(panel%2==0?1.19f:1.04f));
                f.Box(x,h*.34f,rear+.242f,w*.114f,.049f,.049f,StreetPalette.Ivory*.70f);
            }
        }

        private static void RepairShop(Forms f,float w,float d,float h)
        {
            float z=-d/2;
            for(int roof=0;roof<2;roof++)
            {
                float start=z+roof*d*.5f-.26f,end=start+d*.5f+.13f;
                float rise=h+1.12f-roof*.15f;
                var a=new Vector3(-w/2-.32f,h+.02f,start);
                var b=new Vector3(w/2+.32f,h+.02f,start);
                var c=new Vector3(w/2+.32f,rise,end);
                var e=new Vector3(-w/2-.32f,rise,end);
                f.Quad(a,e,c,b,Tile*(roof==0?1.18f:1.31f));
                f.Quad(e,new Vector3(e.x,h,end),new Vector3(c.x,h,end),c,Metal*.84f);
                f.Triangle(a,new Vector3(e.x,h,end),e,Metal*.77f);
                f.Triangle(b,c,new Vector3(c.x,h,end),Metal*.83f);
                for(float panel=-w*.43f;panel<w*.46f;panel+=.77f)
                {
                    f.Wire(new Vector3(panel,h+.052f,start),new Vector3(panel,rise+.033f,end),.060f,Metal*.89f);
                    f.Box(panel,h+.38f,end+.027f,.62f,.52f,.068f,roof==0?CityWorld.Glass*1.75f:Lit*.75f);
                }
            }
            f.Box(-w*.30f,h+.65f,d*.15f,.44f,1.30f,.52f,Metal*.73f);
            f.Box(-w*.30f,h+1.32f,d*.15f,.61f,.11f,.67f,Tile);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*w*.24f;
                f.Box(x,1.42f,z-.087f,w*.42f,2.51f,.20f,Tile*.82f);
                if(side<0)
                {
                    f.Box(x,1.38f,z-.202f,w*.36f,2.20f,.07f,Metal*.94f);
                    for(float y=.37f;y<2.5f;y+=.19f)
                        f.Box(x,y,z-.247f,w*.35f,.031f,.036f,Tile*.87f);
                }
                else
                {
                    f.Box(x,1.04f,z-.205f,w*.34f,1.72f,.070f,Lit*.73f);
                    f.Box(x,1.06f,z-.249f,.071f,1.74f,.06f,Tile);
                    f.Box(x,.78f,z-.25f,w*.32f,.82f,.087f,CityWorld.Glass*1.18f);
                }
                f.Box(side*(w*.5f-.10f),h*.47f,z-.125f,.22f,h*.90f,.19f,Teal*.81f);
                for(float rib=-d*.35f;rib<d*.43f;rib+=.38f)
                    f.Box(side*(w*.5f+.034f),h*.48f,rib,.074f,h*.85f,.078f,Metal*1.19f);
                f.Box(side*w*.43f,2.83f,z-.42f,.31f,.15f,.45f,Lit);
            }
            Awning(f,w+.45f,3.11f,z,.79f,Metal*.83f);
            float rear=-z;
            f.Box(0,h*.31f,rear+.064f,w*.71f,h*.46f,.16f,Teal*.83f);
            f.Box(0,h*.60f,rear+.13f,w*.77f,.34f,.21f,Tile*.80f);
            for(float x=-w*.31f;x<w*.34f;x+=.68f)
                f.Box(x,h*.60f,rear+.258f,.49f,.22f,.075f,Lit*.76f);
            for(float x=-w*.33f;x<w*.35f;x+=.24f)
                f.Box(x,h*.31f,rear+.16f,.036f,h*.44f,.036f,Metal*.61f);
        }

        private static void BrickDepot(Forms f,float w,float d,float h)
        {
            float z=-d*.5f;
            TiledRoof(f,w+.51f,h,d+.42f,h*.36f,Tile*.90f);
            for(float y=.66f;y<h-.15f;y+=.32f)
            {
                Color course=Brick*(Mathf.RoundToInt(y/.32f)%3==0?.75f:.91f);
                f.Box(0,y,z-.026f,w,.026f,.040f,course);
                f.Box(-w*.5f-.024f,y,0,.039f,.026f,d,course);
                f.Box(w*.5f+.024f,y,0,.039f,.026f,d,course);
            }
            f.Box(0,h-.23f,z-.08f,w+.14f,.24f,.19f,Mortar);
            for(int side=-1;side<=1;side+=2)
            {
                for(int step=0;step<10;step++)
                {
                    float y=h*(step+.5f)/10;
                    f.Box(side*(w*.5f-.10f),y,z-.051f,step%2==0?.38f:.62f,h*.076f,.13f,Mortar*.90f);
                }
                float x=side*w*.29f;
                Arch(f,x,.65f,h*.42f,z-.070f,w*.093f,side<0?Lit*.76f:CityWorld.Glass*1.64f);
                f.Box(x,.67f,z-.11f,w*.225f,.12f,.22f,Mortar);
                f.Box(side*(w*.50f+.045f),h*.60f,d*.21f,.14f,.84f,1.08f,Tile*.69f);
                f.Box(side*(w*.50f+.121f),h*.60f,d*.21f,.069f,.63f,.88f,Lit*.83f);
            }
            f.Box(0,1.26f,z-.094f,w*.26f,2.28f,.20f,Wood*.82f);
            for(float x=-w*.107f;x<w*.12f;x+=.20f)
                f.Box(x,1.26f,z-.207f,.043f,2.09f,.054f,Wood*1.25f);
            f.Box(0,1.91f,z-.237f,w*.25f,.085f,.055f,Metal*.71f);
            f.Box(0,h*.76f,-z+.045f,w+.09f,.19f,.16f,Mortar);
            for(int bay=-1;bay<=1;bay++)
            {
                float x=bay*w*.28f;
                f.Box(x,h*.49f,-z+.057f,w*.166f,h*.38f,.134f,Mortar*.92f);
                f.Box(x,h*.49f,-z+.135f,w*.125f,h*.31f,.042f,bay==0?Tile*.97f:Lit*.71f);
                f.Box(x,h*.50f,-z+.164f,w*.127f,.071f,.039f,Wood*.83f);
                f.Box(x,h*.31f,-z+.113f,w*.185f,.12f,.28f,Mortar);
            }
        }

        private static void MarineShop(Forms f,float w,float d,float h)
        {
            float z=-d*.5f;
            TiledRoof(f,w+.75f,h,d+.79f,h*.27f,Tile*1.07f);
            f.Box(0,.39f,0,w+.14f,.78f,d+.22f,Stone*.86f);
            f.Box(0,.55f,z-.15f,w,.051f,.066f,Tile*.84f);
            for(float x=-w*.44f;x<w*.44f;x+=.60f)
            {
                f.Box(x,.39f,z-.13f,.037f,.25f,.029f,Tile*.89f);
                f.Box(x+.21f,.66f,z-.13f,.031f,.19f,.024f,Tile*.87f);
            }
            for(int step=0;step<3;step++)
                f.Box(0,.088f+step*.135f,z-.73f+step*.21f,w*.55f-step*.14f,.173f,.44f,Stone*(1.13f+step*.045f));
            Awning(f,w+.52f,2.98f,z,.82f,Teal);
            f.Box(-w*.18f,1.75f,z-.073f,w*.51f,1.66f,.17f,Wood);
            for(int pane=0;pane<4;pane++)
                f.Box(-w*.38f+pane*w*.135f,1.94f,z-.17f,w*.104f,.91f,.055f,pane%2==0?Lit*.83f:Lit*.67f);
            f.Box(w*.26f,1.61f,z-.086f,w*.26f,1.81f,.15f,Teal*.71f);
            for(int bar=0;bar<5;bar++)
                f.Box(w*.163f+bar*w*.045f,1.74f,z-.179f,.043f,1.43f,.052f,Metal*.94f);
            for(int side=-1;side<=1;side+=2)
            {
                f.Box(side*w*.39f,2.68f,z-.34f,.26f,.20f,.28f,Lit);
                f.Box(side*(w*.5f+.073f),h*.79f,d*.19f,.16f,.63f,1.38f,Wood);
                f.Box(side*(w*.5f+.169f),h*.80f,d*.19f,.08f,.47f,1.16f,Lit*.64f);
                f.Box(side*(w*.5f+.113f),h*.48f,-d*.36f,.14f,h*.86f,.123f,Teal*.79f);
                f.Box(side*(w*.5f+.225f),.17f,d*.06f,.39f,.34f,d*.94f,Stone*.93f);
                f.Box(side*(w*.5f+.159f),.44f,d*.06f,.28f,.22f,d*.89f,Stone*1.08f);
                for(float stone=-d*.31f;stone<d*.44f;stone+=.56f)
                    f.Box(side*(w*.5f+.426f),.146f,stone,.021f,.26f,.048f,Tile*.84f);
            }
            float rear=-z;
            f.Box(0,.44f,rear+.16f,w*.95f,.22f,.37f,Stone*1.10f);
            for(int bay=-1;bay<=1;bay++)
            {
                float x=bay*w*.26f;
                f.Box(x,h*.49f,rear+.067f,w*.19f,1.33f,.15f,Teal*.81f);
                f.Box(x,h*.54f,rear+.156f,w*.16f,.50f,.054f,bay==0?Lit*.79f:CityWorld.Glass*1.44f);
                f.Box(x,h*.72f,rear+.22f,w*.207f,.10f,.40f,Tile*.93f);
            }
        }

        private static void Signboard(Forms f,float w,float h,float d)
        {
            float fit=Mathf.Min(w*.55f,4.72f),z=-d*.5f;
            f.Box(0,h*.70f,z-.104f,fit,.68f,.17f,Wood*.66f);
            f.Box(0,h*.70f+.325f,z-.202f,fit,.043f,.041f,StreetPalette.Ivory*.80f);
            f.Box(0,h*.70f-.325f,z-.202f,fit,.043f,.041f,StreetPalette.Ivory*.70f);
        }

        private static void TiledRoof(Forms f,float w,float y,float d,float rise,Color color)
        {
            Vector3 front=new(-w/2,y,-d/2),rear=new(-w/2,y,d/2),ridge=new(-w/2,y+rise,0);
            Vector3 span=Vector3.right*w;
            f.Quad(front,ridge,ridge+span,front+span,color);
            f.Quad(ridge,rear,rear+span,ridge+span,color*.93f);
            f.Triangle(front,rear,ridge,color*.78f);
            f.Triangle(front+span,ridge+span,rear+span,color*.86f);
            for(float x=.22f;x<w-.13f;x+=.27f)
            {
                Vector3 bias=new(x,.032f,0);
                f.Wire(front+bias,ridge+bias,.031f,color*1.30f);
                f.Wire(ridge+bias,rear+bias,.031f,color*1.23f);
            }
            f.Box(0,y+rise+.046f,0,w+.15f,.17f,.235f,color*.83f);
            f.Box(0,y-.04f,-d/2,w,.15f,.13f,color*.75f);
            f.Box(0,y-.04f,d/2,w,.13f,.13f,color*.79f);
        }

        private static void Awning(Forms f,float w,float y,float z,float depth,Color color)
        {
            Vector3 front=new(-w/2,y-.42f,z-depth),back=new(-w/2,y,z);
            Vector3 span=Vector3.right*w;
            f.Quad(front,back,back+span,front+span,color);
            f.Box(0,y-.47f,z-depth,w,.115f,.088f,color*.81f);
            for(float x=.235f;x<w-.1f;x+=.36f)
            {
                Vector3 bias=new(x,.018f,0);
                f.Wire(front+bias,back+bias,.038f,color*1.21f);
            }
        }

        private static void Arch(Forms f,float x,float baseY,float spring,float z,float radius,Color glow)
        {
            float border=.13f;
            f.Box(x,(baseY+spring)*.5f,z,radius*2,spring-baseY,.074f,glow);
            f.Box(x-radius-border*.5f,(baseY+spring)*.5f,z,.14f,spring-baseY,.115f,Mortar);
            f.Box(x+radius+border*.5f,(baseY+spring)*.5f,z,.14f,spring-baseY,.115f,Mortar);
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI/10,b=(i+1)*Mathf.PI/10;
                Vector3 center=new(x,spring,z-.043f),from=new(Mathf.Cos(a),Mathf.Sin(a),0),to=new(Mathf.Cos(b),Mathf.Sin(b),0);
                f.Triangle(center,center+from*radius,center+to*radius,glow);
                f.Quad(center+from*radius,center+from*(radius+border),center+to*(radius+border),center+to*radius,
                    Mortar*(i%2==0?.90f:1.05f));
            }
            f.Box(x,(baseY+spring)*.5f,z-.069f,.078f,spring-baseY,.055f,Wood);
        }
    }
}
