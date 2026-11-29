using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class StreetEffects
    {
        private readonly int structuralPieces;
        private const int RingSegments=32;
        private static readonly Vector3[] RingDirections=MakeRingDirections();
        private sealed class Piece
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Vector3 From, Vel, Spin, Size;
            public Quaternion Orientation;
            public float Age, Life;
            public bool Spark;
        }
        private sealed class Ring { public LineRenderer Line; public float Age,Life,Size;public Vector3 At;public Color Color; }
        private readonly Piece[] pieces;
        private readonly float[] townWaveTimes=new float[4];
        private readonly Vector3[] townWavePositions=new Vector3[4];
        private readonly Target[] fallingLandmarks=new Target[4];
        private readonly float[] fallTimes=new float[4];
        private readonly Vector2[] fallDirections=new Vector2[4];
        private int townWaveSlot;
        private readonly Ring[] rings=new Ring[34];
        private readonly Vector3[] ringVertices=new Vector3[RingSegments];
        private readonly Transform[] carried=new Transform[52];
        private readonly MeshFilter[] carrierMeshes=new MeshFilter[52];
        private readonly MeshRenderer[] carrierBodies=new MeshRenderer[52];
        private readonly Target[] visibleSources=new Target[52];
        private readonly LineRenderer[] carrierTrails=new LineRenderer[52];
        private readonly bool[] branchTrail=new bool[52];
        private readonly Gradient directTrail=DebrisGradient(new Color(1.56f,.71f,.23f));
        private readonly Gradient splitTrail=DebrisGradient(new Color(.35f,1.24f,1.42f));
        private readonly Mesh cube,roof,wreck,tire,brick;
        private readonly Material world,light;
        private readonly MaterialPropertyBlock tint=new();
        private readonly System.Random random=new(180);
        private readonly TrailRenderer left,right;
        private int write, structureWrite, ringWrite, previousCarriers;
        public float Shake { get; private set; }
        public float CameraPunch { get; private set; }
        private Vector3 payoutEchoAt;
        private float payoutEchoIn;
        public float Flash { get; private set; }
        public float Recoil { get; private set; }
        public float ComboGlow { get; private set; }
        public bool Reduced { get; set; }

        public StreetEffects(Transform root,CityWorld city,Material world,Material light)
        {
            bool openTown=city.TownLandmarks.Count>0;
            structuralPieces=openTown?90:42;
            pieces=new Piece[openTown?540:272];
            this.world=world;this.light=light;
            CreateDust(root);
            var form=new Forms();form.Box(0,0,0,1,1,1,Color.white);cube=form.Bake("Street fragments");
            var block=new Forms();
            block.MoldedBox(0,-.06f,0,1,.85f,1,.077f,Color.white);
            block.Peg(-.235f,0,.365f,.17f,Color.white);
            block.Peg(.235f,0,.365f,.17f,Color.white);
            brick=block.Bake("Molded rubble brick");
            var tiled=new Forms();tiled.Roof(1,-.15f,1,.46f,Color.white);roof=tiled.Bake("Roof fragment");
            var shell=new Forms();
            shell.Box(0,0,0,1.26f,.47f,2.44f,Color.white);
            shell.Box(0,.28f,.08f,1.08f,.38f,1.25f,CityWorld.Glass*2.8f);
            shell.Box(-.06f,.52f,-.07f,1.02f,.17f,1.31f,Color.white);
            shell.Box(0,-.18f,-1.19f,1.34f,.18f,.13f,CityWorld.Rubber*3f);
            wreck=shell.Bake("Tumbling vehicle");
            var wheel=new Forms();
            wheel.Wheel(0f,0f,0f,.32f,.23f,CityWorld.Rubber*2.6f,StreetPalette.Steel);
            tire=wheel.Bake("Loose wheel");
            for(int i=0;i<pieces.Length;i++)
            {
                var shape=new GameObject("Fragment "+i);shape.transform.SetParent(root,false);
                var filter=shape.AddComponent<MeshFilter>();filter.sharedMesh=cube;
                var renderer=shape.AddComponent<MeshRenderer>();renderer.sharedMaterial=world;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                pieces[i]=new Piece{Transform=shape.transform,Filter=filter,Renderer=renderer};
                shape.SetActive(false);
            }
            for(int i=0;i<rings.Length;i++)
            {
                var shape=new GameObject("Impact ring "+i);shape.transform.SetParent(root,false);
                var line=shape.AddComponent<LineRenderer>();
                line.sharedMaterial=light;line.loop=true;line.positionCount=RingSegments;line.alignment=LineAlignment.View;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.enabled=false;
                rings[i]=new Ring{Line=line};
            }
            for(int i=0;i<carried.Length;i++)
            {
                var shape=new GameObject("Chain projectile "+i);shape.transform.SetParent(root,false);
                carrierMeshes[i]=shape.AddComponent<MeshFilter>();
                carrierMeshes[i].sharedMesh=cube;
                var m=shape.AddComponent<MeshRenderer>();m.sharedMaterial=world;
                m.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                tint.SetColor("_Tint",new Color(1.45f,.66f,.21f));m.SetPropertyBlock(tint);
                carrierBodies[i]=m;
                var tailObject=new GameObject("Debris trail");tailObject.transform.SetParent(shape.transform,false);
                var line=tailObject.AddComponent<LineRenderer>();
                line.sharedMaterial=light;line.useWorldSpace=true;line.alignment=LineAlignment.View;
                line.positionCount=3;line.colorGradient=directTrail;line.startWidth=.19f;line.endWidth=.01f;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                carrierTrails[i]=line;
                carried[i]=shape.transform;shape.SetActive(false);
            }
            left=MakeTrail(city.TrailLeft);right=MakeTrail(city.TrailRight);
        }

        private static Vector3[] MakeRingDirections()
        {
            var normals=new Vector3[RingSegments];
            for(int i=0;i<normals.Length;i++)
            {
                float angle=i/(float)RingSegments*Mathf.PI*2;
                normals[i]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            }
            return normals;
        }

        private static Gradient DebrisGradient(Color color)
        {
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(color,0),new GradientColorKey(color*.71f,1)},
                new[]{new GradientAlphaKey(.87f,0),new GradientAlphaKey(.53f,.28f),new GradientAlphaKey(0,1)});
            return gradient;
        }

        private TrailRenderer MakeTrail(Transform at)
        {
            TrailRenderer trail=at.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial=light;trail.minVertexDistance=.28f;trail.time=.34f;trail.startWidth=.55f;trail.endWidth=.04f;
            trail.startColor=new Color(.06f,.96f,1f,.87f);trail.endColor=new Color(.02f,.36f,1f,.01f);
            trail.emitting=false;trail.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }

        public void Car(Driving run)
        {
            left.emitting=right.emitting=run.Dash;
            float energy=Mathf.Clamp01((run.Combo-1)/14f);
            left.startWidth=right.startWidth=.38f+energy*1.03f;
            left.time=right.time=.27f+energy*.24f;
        }

        public void Install(Vector2 at,Vector2 heading,Color color)
        {
            Vector3 point=CityWorld.XYZ(at+heading*.6f,.28f);
            Color glow=new(color.r*1.3f,color.g*1.3f,color.b*1.3f,.9f);
            Glow(point,.27f,3.5f,glow);
            if(Reduced)return;
            Vector3 side=CityWorld.XYZ(Driving.Rotate(heading,90));
            for(int i=0;i<8;i++)
            {
                float flank=i%2==0?-1:1;
                var origin=point+side*flank*.84f+Vector3.up*.6f;
                var velocity=side*flank*Next(2.9f,5.1f)+Vector3.up*Next(1.8f,4.3f);
                MakePiece(origin,new Vector3(.098f,.12f,.255f),velocity,glow,Next(.22f,.35f),false,true);
            }
        }

        public void Hit(Impact hit)
        {
            if(hit.Direct)
            {
                Recoil=hit.Target.Building?.16f:.095f;
                Shake=Mathf.Max(Shake,hit.Target.Building?.54f:.14f);
            }
            else if(hit.Target.Building) Shake=Mathf.Max(Shake,.45f);
            if(hit.Target.Building&&!Reduced)
                CameraPunch=Mathf.Max(CameraPunch,hit.Target.IsLandmark?3.5f:.56f+Mathf.Min(hit.Combo*.07f,1.16f));
            Vector3 place=CityWorld.XYZ(hit.Target.Position,hit.Target.Building?.66f:.72f);
            Vector3 dir=CityWorld.XYZ(hit.Velocity);
            if(hit.Target.IsTraffic)
            {
                TrafficImpact(hit,place,dir);
                return;
            }
            if(hit.Target.Building)
            {
                DustAt(place,dir,hit.Target.Tint,Mathf.Clamp(hit.Target.Half.x,2,6),Reduced?2:5);
                var half=hit.Target.Half;
                var roofColor=new Color32(72,78,95,255);
                Vector3 across=new Vector3(-dir.z,0,dir.x);
                for(int i=0;i<4;i++)
                {
                    float size=Mathf.Clamp(half.x*(i==0?1.16f:.72f),1.2f,5.6f);
                    float lateral=(i-1.5f)*1.9f;
                    var origin=place+across*lateral+Vector3.up*(hit.Target.Height*(i==0?.84f:.28f+i*.12f));
                    var direction=dir*(i==0?4.2f:2.2f)+across*(lateral*3+Next(-2,2))+Vector3.up*Next(6f,13);
                    var dimensions=i==0?new Vector3(size,.75f,size*.98f):
                        new Vector3(size,Mathf.Max(1f,hit.Target.Height*.31f),.42f+i*.18f);
                    MakePiece(origin,dimensions,direction,i==0?roofColor:hit.Target.Tint,
                        1.47f+Next(0,.16f),i==0&&hit.Target.Kind!=Kind.Block,false,true);
                }
                float ripple=Mathf.Clamp(half.x*1.45f,5f,10f);
                Glow(place,.22f,ripple,new Color(1.34f,.45f,.16f,.74f));
                Glow(place+Vector3.up*.12f,.14f,ripple*.59f,new Color(1.82f,1.32f,.69f,.78f));
                if(hit.Buildings>=5&&!Reduced)
                {
                    float side=hit.Buildings%2==0?-1f:1f;
                    Vector3 origin=place+across*(side*1.8f)+Vector3.up*hit.Target.Height*.67f;
                    Vector3 flight=dir*6f+across*(side*Next(14,20))+Vector3.up*Next(13,18);
                    MakePiece(origin,new Vector3(Mathf.Clamp(half.x*1.20f,2.8f,5.4f),.34f,2.72f),flight,
                        hit.Target.Tint*1.23f,1.64f,false,false,true);
                }
                if(hit.Amplification>1)
                    Glow(place+Vector3.up*.28f,.30f,8.6f+hit.Amplification*1.8f,new Color(1.26f,.39f,1.38f,.83f));
                if(hit.Spread)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Vector3 origin=place+across*(side*3.2f)+Vector3.up*.36f;
                        Glow(origin,.33f,8.2f,new Color(.78f,.42f,1.54f,.83f));
                        for(int i=0;i<(Reduced?3:9);i++)
                        {
                            float length=Next(13,24);
                            Vector3 blast=(dir*.65f+across*(side*.75f))*length+Vector3.up*Next(3,8);
                            MakePiece(origin,new Vector3(.11f,.11f,.70f),blast,new Color(1.28f,.65f,1.55f),
                                Next(.25f,.56f),false,true);
                        }
                    }
                }
            }
            else
            {
                if(hit.Target.Kind==Kind.Sign || hit.Target.Kind==Kind.Lamp)
                {
                    MakePiece(place,new Vector3(.13f,1.85f,.13f),dir*5+Vector3.up*4,CityWorld.Rubber*2.2f,.78f,false,false);
                    MakePiece(place+Vector3.up*.98f,new Vector3(.59f,.59f,.10f),
                        dir*7+Vector3.up*3,hit.Target.Tint,.78f,false,false,true);
                }
                else if(hit.Target.Kind==Kind.Tree)
                {
                    MakePiece(place+Vector3.up*hit.Target.Height*.43f,
                        new Vector3(.7f,hit.Target.Height*.72f,.75f),dir*9+Vector3.up*4,
                        StreetPalette.Timber*1.24f,1.08f,false,false,true);
                    for(int i=0;i<(Reduced?5:18);i++)
                        MakePiece(place+Vector3.up*hit.Target.Height*.68f,new Vector3(.8f,.34f,.85f),
                            new Vector3(Next(-10,10),Next(1,6),Next(-9,9)),hit.Target.Tint*Next(.8f,1.35f),
                            Next(.45f,1.05f),false,false);
                }
                else
                {
                    MakePiece(place+Vector3.up*.33f,new Vector3(hit.Target.Half.x*1.65f,hit.Target.Height*.78f,hit.Target.Half.y*1.5f),
                        dir*10+Vector3.up*4.3f,hit.Target.Tint,.62f,false,false);
                }
                if(hit.Target.Tier>1) Glow(place,.25f,5.2f,new Color(1.4f,.49f,.12f,.87f));
                if(hit.Target.Kind==Kind.Vendor)
                {
                    Vector3 across=new Vector3(-dir.z,0,dir.x);
                    for(int i=0;i<(Reduced?6:13);i++)
                    {
                        float side=Next(-8,8);
                        float size=Next(.10f,.30f);
                        MakePiece(place+Vector3.up*.86f+across*side*.044f,new Vector3(size,size*1.3f,.035f),
                            across*side+dir*Next(2,9)+Vector3.up*Next(3,9),
                            i%3==0?new Color(.62f,1.25f,1.22f):CityWorld.Glass*2.4f,.63f,false,i%3==0);
                    }
                }
            }
            int count=hit.Target.Building?(Reduced?16:31+Mathf.Min(hit.Buildings,8)*2):hit.Target.Tier==1?
                (Reduced?5:13+Mathf.Min(hit.Combo,14)):(Reduced?11:25+Mathf.Min(hit.Combo,19));
            for(int i=0;i<count;i++)
            {
                float spread=Next(0,360)*Mathf.Deg2Rad;
                float radius=Next(3,hit.Target.Building?24:14);
                bool glint=i%3!=0;
                Vector3 velocity=new Vector3(Mathf.Sin(spread)*radius,Next(1.8f,hit.Target.Building?14:7),Mathf.Cos(spread)*radius)+dir*4;
                float scale=Next(glint?.04f:.25f,glint?.12f:hit.Target.Building?.85f:.43f);
                Color hue=glint?(hit.Split?CityWorld.Cyan*1.28f:
                    i%5==0?new Color(1.75f,1.31f,.40f):CityWorld.Amber*1.24f):hit.Target.Tint;
                float sparkLife=hit.Target.Building?Next(.10f,.28f):Next(.18f,.63f);
                MakePiece(place+Vector3.up*Next(0,hit.Target.Building?3:.5f),
                    new Vector3(scale,scale,scale*(glint?5:1)),velocity,hue,glint?sparkLife:Next(.60f,1.3f),false,glint);
            }
        }

        private void TrafficImpact(Impact hit,Vector3 place,Vector3 direction)
        {
            bool van=hit.Target.Kind==Kind.TrafficVan;
            Color panel=hit.Target.Tint;
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            DustAt(place,direction,CityWorld.Rubber*3f,1.35f,Reduced?1:3);
            Shake=Mathf.Max(Shake,van?.59f:.37f);
            if(hit.Direct)Recoil=Mathf.Max(Recoil,van?.18f:.13f);
            Glow(place-Vector3.up*.55f,.34f,van?8.1f:6.3f,new Color(1.66f,.57f,.17f,.92f));
            if(!Reduced)Glow(place-Vector3.up*.41f,.43f,van?13f:10.5f,new Color(.38f,1.65f,1.75f,.66f));
            MakePiece(place+Vector3.up*.31f,new Vector3(1.39f,.16f,van?2.21f:1.26f),
                direction*10f-side*3f+Vector3.up*8.8f,panel*1.25f,1.12f,false,false,true);
            for(int sign=-1;sign<=1;sign+=2)
            {
                MakePiece(place+side*.65f*sign,new Vector3(.14f,.75f,1.34f),
                    direction*5.4f+side*sign*8f+Vector3.up*Next(5.6f,9.4f),panel,1.06f,false,false,true);
                MakePiece(place+side*.80f*sign-Vector3.up*.37f,Vector3.one,
                    direction*9f+side*sign*Next(6,11)+Vector3.up*Next(3.4f,5.9f),
                    Color.white,.93f,false,false,true,tire);
            }
            for(int i=0;i<(Reduced?12:van?46:35);i++)
            {
                float scatter=Next(-17,17);
                bool glass=i%3==0;
                float size=Next(.09f,glass?.31f:.17f);
                MakePiece(place+side*scatter*.034f+Vector3.up*.36f,
                    new Vector3(size,size*(glass?1.4f:1),size*(glass?.17f:5f)),
                    direction*Next(3,16)+side*scatter+Vector3.up*Next(3,12),
                    glass?new Color(.69f,1.76f,1.90f):new Color(1.78f,1.13f,.30f),
                    Next(.24f,.75f),false,true);
            }
        }

        public void BuildingApproach(Target target)
        {
            if(Reduced)return;
            float reach=Mathf.Clamp(target.Half.x*.9f,3.5f,7f);
            Glow(CityWorld.XYZ(target.Position,.13f),.21f,reach,new Color(1.30f,.69f,.28f,.65f));
        }

        public void ComboBurst(Vector2 where,int tier)
        {
            Vector3 origin=CityWorld.XYZ(where,.30f);
            Color gold=new(1.97f,1.48f,.44f,.92f),pink=new(1.72f,.24f,1.18f,.80f),mint=new(.35f,1.58f,1.73f,.87f);
            Glow(origin,.52f,Reduced?10f:18f+tier*5f,gold);
            if(Reduced)return;
            bool major=tier>=3;
            ComboGlow=Mathf.Max(ComboGlow,major?1f:.44f);
            Shake=Mathf.Max(Shake,major?1.06f+tier*.34f:.88f);
            CameraPunch=Mathf.Max(CameraPunch,major?1.25f+tier*.91f:1.01f);
            Flash=Mathf.Max(Flash,major?.68f:.25f);
            if(major){payoutEchoAt=origin;payoutEchoIn=.18f;}
            Glow(origin+Vector3.up*.34f,.56f,18f+tier*6f,pink);
            Glow(origin+Vector3.up*.84f,.78f,25f+tier*7f,mint);
            int rays=major?66+tier*18:36;
            for(int i=0;i<rays;i++)
            {
                float angle=(i+Next(-.35f,.35f))*Mathf.PI*2f/rays;
                float speed=Next(16f,25f+tier*6f);
                Vector3 heading=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                Color color=i%5==0?mint:i%3==0?pink:gold;
                MakePiece(origin+heading*1.4f+Vector3.up*Next(.6f,2.4f),
                    new Vector3(.16f,.16f,Next(.42f,1.40f+tier*.42f)),
                    heading*speed+Vector3.up*Next(4f,13f+tier*2f),color,Next(.43f,.92f),false,true);
            }
        }

        public void Thud(Vector2 p)
        {
            Recoil=.14f;Shake=Mathf.Max(Shake,.21f);
            Glow(CityWorld.XYZ(p,.34f),.22f,3.3f,new Color(.77f,.52f,.24f,.65f));
        }

        public void LinkedSites(Vector2 at)
        {
            Vector3 center=CityWorld.XYZ(at,.31f);
            Glow(center,.44f,Reduced?8.4f:15f,new Color(1.58f,1.04f,.31f,.75f));
            if(!Reduced)Glow(center+Vector3.up*.22f,.59f,19.4f,new Color(1.06f,.51f,.21f,.52f));
        }

        public void Update(float dt,Driving run,bool rewind,Quaternion faceCamera)
        {
            AdvanceDust(dt,faceCamera,rewind);
            AdvanceFalls(dt);
            ComboGlow=Mathf.MoveTowards(ComboGlow,0,dt*2.5f);
            for(int i=0;i<townWaveTimes.Length;i++)
            {
                Target falling=fallingLandmarks[i];
                if(falling!=null)
                {
                    fallTimes[i]+=dt;
                    float progress=Mathf.Clamp01(fallTimes[i]/.48f);
                    Vector3 heading=CityWorld.XYZ(fallDirections[i]);
                    var model=falling.Model.transform;
                    model.SetPositionAndRotation(CityWorld.XYZ(falling.Position)+heading*(progress*4f)-
                        Vector3.up*(falling.Height*.36f*progress*progress),
                        Quaternion.AngleAxis(progress*progress*76f,Vector3.Cross(Vector3.up,heading)));
                    if(progress>=1)
                    {
                        falling.Model.SetActive(false);
                        ResetLandmarkPose(falling);
                        fallingLandmarks[i]=null;
                    }
                }
                if(townWaveTimes[i]<=0)continue;
                townWaveTimes[i]-=dt;
                if(townWaveTimes[i]<=0)
                {
                    Glow(townWavePositions[i],.71f,50f,new Color(.31f,1.43f,1.64f,.87f));
                    if(!Reduced)Glow(townWavePositions[i]+Vector3.up*.20f,.94f,67f,new Color(1.62f,.27f,.95f,.66f));
                }
            }
            Recoil=Mathf.MoveTowards(Recoil,0,dt*1.65f);
            Flash=Mathf.MoveTowards(Flash,0,dt*1.45f);
            Shake=Mathf.MoveTowards(Shake,0,dt*3.9f);
            CameraPunch*=Mathf.Exp(-dt*5.9f);
            if(CameraPunch<.025f)CameraPunch=0;
            if(payoutEchoIn>0&&(payoutEchoIn-=dt)<=0&&!Reduced)
            {
                Glow(payoutEchoAt+Vector3.up*.07f,.63f,45f,new Color(1.66f,.79f,.32f,.71f));
                Glow(payoutEchoAt+Vector3.up*.57f,.76f,57f,new Color(.28f,1.34f,1.50f,.67f));
            }
            for(int i=0;i<pieces.Length;i++)
            {
                var p=pieces[i];
                if(!p.Transform.gameObject.activeSelf) continue;
                p.Age+=rewind?-dt*2:dt;
                if(p.Age>=p.Life || p.Age<0) {p.Transform.gameObject.SetActive(false);continue;}
                Vector3 next=p.From+p.Vel*p.Age+Vector3.down*p.Age*p.Age*6.15f;
                p.Transform.position=new Vector3(next.x,Mathf.Max(.055f,next.y),next.z);
                p.Transform.rotation=p.Orientation*Quaternion.Euler(p.Spin*p.Age);
                float life=Mathf.Clamp01((p.Life-p.Age)/(p.Spark?.14f:.33f));
                p.Transform.localScale=p.Size*life;
            }
            foreach(var ring in rings)
            {
                if(!ring.Line.enabled) continue;
                ring.Age+=dt;
                float t=ring.Age/ring.Life;
                if(t>=1) {ring.Line.enabled=false;continue;}
                float radius=Mathf.Lerp(.36f,ring.Size,1f-Mathf.Pow(1f-t,2));
                for(int i=0;i<ringVertices.Length;i++)ringVertices[i]=ring.At+RingDirections[i]*radius;
                ring.Line.SetPositions(ringVertices);
                Color c=ring.Color;c.a*=1-t;
                ring.Line.startColor=ring.Line.endColor=c;
                ring.Line.widthMultiplier=Mathf.Lerp(.32f,.035f,t);
            }
            int active=Mathf.Min(carried.Length,run.Carriers.Count);
            for(int i=0;i<active;i++)
            {
                var c=run.Carriers[i];
                if(!carried[i].gameObject.activeSelf) carried[i].gameObject.SetActive(true);
                int elapsed=Mathf.Max(0,run.Tick-c.Begin-1-c.WaitingTicks);
                float bump=.78f+Mathf.Sin(Mathf.Clamp01(elapsed/26f)*Mathf.PI)*1.36f;
                Vector3 point=CityWorld.XYZ(c.Position,bump);
                carried[i].position=point;
                carried[i].rotation=Quaternion.Euler(Time.unscaledTime*215+i*19,Time.unscaledTime*152,Time.unscaledTime*87);
                bool traffic=c.Source.IsTraffic;
                carried[i].localScale=traffic?Vector3.one:c.Source.Building?
                    new Vector3(1.17f,.48f,.99f):new Vector3(.71f,.39f,.67f);
                var line=carrierTrails[i];
                if(branchTrail[i]!=c.Split)
                {
                    line.colorGradient=c.Split?splitTrail:directTrail;
                }
                if(visibleSources[i]!=c.Source||branchTrail[i]!=c.Split)
                {
                    visibleSources[i]=c.Source;
                    branchTrail[i]=c.Split;
                    carrierMeshes[i].sharedMesh=traffic?wreck:c.Source.Building?brick:cube;
                    tint.SetColor("_Tint",traffic?c.Source.Tint*1.35f:
                        c.Split?new Color(.40f,1.42f,1.46f):new Color(1.45f,.66f,.21f));
                    carrierBodies[i].SetPropertyBlock(tint);
                }
                float length=Mathf.Min(Reduced?1.8f:6.4f,elapsed*Driving.FlightStep);
                line.enabled=length>.3f;
                if(line.enabled)
                {
                    Vector3 tail=CityWorld.XYZ(c.Direction*length);
                    line.SetPosition(0,point);
                    line.SetPosition(1,point-tail*.48f-Vector3.up*.14f);
                    line.SetPosition(2,point-tail-Vector3.up*.28f);
                }
            }
            for(int i=active;i<previousCarriers;i++) carried[i].gameObject.SetActive(false);
            previousCarriers=active;
        }

        private void MakePiece(Vector3 origin,Vector3 size,Vector3 vel,Color color,float life,bool isRoof,bool spark,
            bool structural=false,Mesh mesh=null,Quaternion? orientation=null)
        {
            int index=structural ? structureWrite++%structuralPieces :
                structuralPieces+write++%(pieces.Length-structuralPieces);
            var p=pieces[index];
            p.From=origin;p.Vel=vel;p.Size=size;p.Life=life;p.Age=0;p.Spark=spark;
            p.Orientation=orientation??Quaternion.identity;
            p.Spin=orientation.HasValue?Vector3.zero:new Vector3(Next(-296,296),Next(-279,279),Next(-389,389));
            p.Filter.sharedMesh=mesh!=null?mesh:isRoof?roof:structural?brick:cube;
            p.Renderer.sharedMaterial=spark?light:world;
            tint.SetColor("_Tint",color);p.Renderer.SetPropertyBlock(tint);
            p.Transform.SetPositionAndRotation(origin,p.Orientation);
            p.Transform.localScale=size;p.Transform.gameObject.SetActive(true);
        }

        private void Glow(Vector3 center,float life,float size,Color color)
        {
            var ring=rings[ringWrite++%rings.Length];
            ring.At=center;ring.Life=life;ring.Age=0;ring.Size=size;ring.Color=color;
            ring.Line.enabled=true;
        }

        public void Clear()
        {
            System.Array.Clear(townWaveTimes,0,townWaveTimes.Length);
            foreach(var falling in fallingLandmarks)if(falling!=null)ResetLandmarkPose(falling);
            System.Array.Clear(fallingLandmarks,0,fallingLandmarks.Length);
            left.emitting=right.emitting=false;left.Clear();right.Clear();
            foreach(var p in pieces) p.Transform.gameObject.SetActive(false);
            foreach(var puff in dust)puff.Transform.gameObject.SetActive(false);
            for(int i=0;i<buildingFalls.Length;i++)
                if(buildingFalls[i].Target!=null)FinishFall(ref buildingFalls[i],false);
            foreach(var line in rings) line.Line.enabled=false;
            foreach(var obj in carried) obj.gameObject.SetActive(false);
            Shake=Flash=Recoil=ComboGlow=CameraPunch=payoutEchoIn=0;previousCarriers=0;
        }

        public void TownGrowth(Vector2 at,int grade)
        {
            Vector3 point=CityWorld.XYZ(at,.4f);
            Glow(point,.36f,9f+grade*1.7f,new Color(.37f,1.48f,1.36f,.91f));
            if(!Reduced&&grade>=4)Glow(point+Vector3.up*.14f,.48f,19f+grade,new Color(1.43f,.38f,.94f,.68f));
            Flash=Mathf.Max(Flash,Reduced?.05f:.17f+grade*.026f);
        }

        public void Landmark(Target target,Vector2 heading,int grade)
        {
            Vector3 at=CityWorld.XYZ(target.Position,.67f);
            Glow(at,.55f,33+grade*2f,new Color(1.96f,.81f,.30f,.98f));
            Glow(at+Vector3.up*.24f,.35f,22,new Color(2.16f,1.55f,.79f,.91f));
            int slot=townWaveSlot++%townWaveTimes.Length;
            townWaveTimes[slot]=.18f;
            townWavePositions[slot]=at;
            if(fallingLandmarks[slot]!=null)
            {
                fallingLandmarks[slot].Model.SetActive(false);
                ResetLandmarkPose(fallingLandmarks[slot]);
            }
            fallingLandmarks[slot]=target;
            fallTimes[slot]=0;
            fallDirections[slot]=heading;
            Shake=Mathf.Max(Shake,Reduced?.36f:1.34f);
            Flash=Mathf.Max(Flash,Reduced?.11f:.68f);
            Vector3 forward=CityWorld.XYZ(heading);
            int parts=Reduced?13:39;
            for(int i=0;i<parts;i++)
            {
                float angle=i*Mathf.PI*2/parts;
                Vector3 ray=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                bool beam=i%4==0;
                Vector3 size=beam?new Vector3(Next(.6f,1.27f),Next(3.5f,7.2f),Next(.49f,1.39f)):
                    new Vector3(Next(1.2f,3.5f),Next(.24f,1.4f),Next(1.27f,3.35f));
                float height=target.Height*Next(.18f,.69f);
                Color tint=i%5==0?StreetPalette.Ochre*1.4f:i%3==0?StreetPalette.Ivory*1.15f:target.Tint*1.2f;
                MakePiece(at+ray*Next(.7f,5.1f)+Vector3.up*height,size,
                    ray*Next(11,33)+forward*5+Vector3.up*Next(6,18),tint,Next(.85f,1.55f),false,false,true);
            }
            int sparks=Reduced?22:102;
            for(int i=0;i<sparks;i++)
            {
                float angle=Next(0,Mathf.PI*2);
                Vector3 ray=new(Mathf.Sin(angle),0,Mathf.Cos(angle));
                Color tint=i%3==0?CityWorld.Cyan*1.36f:i%3==1?new Color(2.1f,.64f,.29f):new Color(1.84f,.34f,1.12f);
                MakePiece(at+Vector3.up*Next(1.5f,target.Height*.52f),new Vector3(.14f,.14f,Next(.51f,1.92f)),
                    ray*Next(16,43)+Vector3.up*Next(4,23),tint,Next(.35f,1.0f),false,true);
            }
        }

        private static void ResetLandmarkPose(Target landmark)=>
            landmark.Model.transform.SetPositionAndRotation(CityWorld.XYZ(landmark.Position),Quaternion.identity);

        public void Dispose()
        {
            Object.Destroy(cube);Object.Destroy(roof);Object.Destroy(wreck);Object.Destroy(tire);Object.Destroy(brick);
            Object.Destroy(dustMesh);Object.Destroy(dustMaterial);
        }

        private float Next(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
    }
}
