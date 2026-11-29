using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class StreetEffects
    {
        private static readonly Color Electric=new Color(.34f,1.54f,1.9f);
        private static readonly Color Violet=new Color(1.26f,.84f,2.07f);

        public void UnitHit(Vector2 at,Vector2 direction,bool destroyed,bool command=false,bool full=true)
        {
            Vector3 point=CityWorld.XYZ(at,.68f);
            if(full||command)
                Glow(point,command?.31f:.18f,command?9.2f:destroyed?4.1f:1.9f,new Color(1.65f,.72f,.23f,.88f));
            int count=command?(Reduced?5:14):destroyed&&full?(Reduced?3:7):2;
            for(int i=0;i<count;i++)
            {
                float scale=command?1.6f:1f;
                Vector3 velocity=CityWorld.XYZ(direction)*3.7f+new Vector3(Next(-5,5),Next(2,7),Next(-5,5))*scale;
                bool metal=destroyed&&i%3==0;
                MakePiece(point,(metal?new Vector3(.31f,.16f,.48f):new Vector3(.065f,.065f,.27f))*scale,velocity,
                    metal?new Color32(199,70,55,255):new Color(1.76f,1.09f,.38f),Next(.17f,.45f),false,!metal);
            }
        }

        public void ArmamentPulse(Vector2 at,float radius,int rank,int beat)
        {
            Vector3 point=CityWorld.XYZ(at,.27f);
            int evolution=TownLoadout.Evolution(rank);
            Color edge=beat==2?Violet:Electric;
            Glow(point,.30f+evolution*.13f,radius,edge);
            if(!Reduced)
            {
                Glow(point+Vector3.up*.32f,.26f+evolution*.07f,radius*.83f,new Color(.71f,1.68f,1.9f,.95f));
                if(evolution>0)Glow(point+Vector3.up*.90f,.44f,radius*.55f,beat==2?Electric:Violet);
            }
            if(beat>0)
            {
                Shake=Mathf.Max(Shake,Reduced?.11f:.21f+beat*.18f);
                if(!Reduced)ComboGlow=Mathf.Max(ComboGlow,.32f+beat*.16f);
            }
            int count=Reduced?8:16+evolution*10;
            for(int i=0;i<count;i++)
            {
                float a=(i+beat*.5f)*Mathf.PI*2f/count;
                Vector3 axis=new(Mathf.Cos(a),0,Mathf.Sin(a));
                float speed=radius*Next(2.8f,4.1f);
                var size=new Vector3(.10f+evolution*.05f,.10f+evolution*.05f,.57f+evolution*.36f);
                MakePiece(point+axis*.42f,size,axis*speed+Vector3.up*Next(.7f,1.8f+evolution*2f),
                    i%3==0?edge:Electric,.24f+evolution*.05f,false,true);
            }
        }

        public void ArmamentArc(Vector2 start,Vector2 end,int rank,bool first)
        {
            Vector2 side=Driving.Rotate((end-start).normalized,90);
            int evolution=TownLoadout.Evolution(rank);
            if(first&&evolution>0)Glow(CityWorld.XYZ(start,.40f),.36f,5.8f+rank*.53f,Violet);
            int lines=!Reduced&&evolution==2&&first?2:1;
            for(int line=0;line<lines;line++)
            {
                Vector3 from=CityWorld.XYZ(start,1.16f);
                int segments=Reduced?3:4+evolution;
                for(int i=1;i<=segments;i++)
                {
                    float progress=(float)i/segments;
                    float fork=line==0?0:1.7f;
                    var to=CityWorld.XYZ(Vector2.Lerp(start,end,progress)+side*(i==segments?0:Next(-.85f,.85f)+fork),
                        1.16f+Mathf.Sin(progress*Mathf.PI)*(.84f+evolution*.48f+fork));
                    Vector3 span=to-from;
                    float width=.14f+evolution*(line==0?.09f:.025f);
                    if(span.sqrMagnitude>.0001f)
                        MakePiece((from+to)*.5f,new Vector3(width,width,span.magnitude),Vector3.zero,line==0?Violet:Electric,
                            .16f+evolution*.07f,false,true,orientation:Quaternion.LookRotation(span));
                    from=to;
                }
            }
        }

        public void ArmamentEvolution(Vector2 at,Color tone,int rank)
        {
            float reach=rank==TownLoadout.MaxRank?31f:18f;
            Color light=new(tone.r*1.7f,tone.g*1.7f,tone.b*1.7f,.90f);
            CombatBurst(at,reach,light,rank==TownLoadout.MaxRank?56:37,.91f);
            if(!Reduced)Flash=Mathf.Max(Flash,rank==TownLoadout.MaxRank?.48f:.25f);
        }

        public void MachineSalvo(Vector2 at,int count)
        {
            var color=count>=16?new Color(1.89f,1.16f,.32f,.91f):Electric;
            CombatBurst(at,Mathf.Min(28f,7f+count*.77f),color,Mathf.Min(60,14+count*2),count>=16?.84f:.44f);
            if(!Reduced&&count>=12)CameraPunch=Mathf.Max(CameraPunch,Mathf.Min(3.55f,.74f+count*.085f));
        }

        public void SecuritySurge(Vector2 at,int wave)
        {
            Vector3 point=CityWorld.XYZ(at,.24f);
            Glow(point,.85f,16f+wave*1.8f,new Color(1.52f,.30f,.16f,.85f));
            if(!Reduced)Glow(point+Vector3.up*.43f,.62f,11f+wave*1.6f,new Color(1.72f,.62f,.17f,.75f));
        }

        public void SecurityStrike(Vector2 at,float radius)
        {
            Vector3 point=CityWorld.XYZ(at,.34f);
            var amber=new Color(1.72f,.51f,.15f,.94f);
            Glow(point,.38f,radius,TownPursuit.Alarm);
            if(!Reduced)Glow(point+Vector3.up*.61f,.23f,radius*.69f,amber);
            int count=Reduced?6:15;
            for(int i=0;i<count;i++)
            {
                float angle=i*Mathf.PI*2/count;
                var outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                MakePiece(point+outward*Next(.1f,2.2f),new Vector3(.12f,Next(.22f,1.10f),.18f),
                    outward*Next(6,14)+Vector3.up*Next(7,15),i%3==0?TownPursuit.Alarm:amber,
                    Next(.25f,.47f),false,true);
            }
        }

        private void CombatBurst(Vector2 at,float radius,Color color,int particles,float kick)
        {
            Vector3 origin=CityWorld.XYZ(at,.26f);
            Glow(origin,.67f,radius,color);
            if(!Reduced)
            {
                Glow(origin+Vector3.up*.43f,.57f,radius*.75f,Electric);
                Glow(origin+Vector3.up*.97f,.49f,radius*.57f,Violet);
                ComboGlow=Mathf.Max(ComboGlow,kick);
            }
            Shake=Mathf.Max(Shake,Reduced?kick*.20f:kick);
            int count=Reduced?Mathf.Min(13,particles):particles;
            for(int i=0;i<count;i++)
            {
                float angle=i*Mathf.PI*2f/count;
                Vector3 dir=new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                bool column=i%5==0;
                var vel=dir*Next(radius*.37f,radius*.87f)+Vector3.up*(column?Next(10,19):Next(2,8));
                MakePiece(origin+dir*Next(.42f,2.4f),new Vector3(.13f,column?2.2f:.13f,.28f),vel,
                    i%3==0?Electric:color,Next(.37f,.77f),false,true);
            }
        }

        public void ArmorHit(Vector2 at,Vector2 direction)
        {
            Shake=Mathf.Max(Shake,.63f);
            Recoil=Mathf.Max(Recoil,.17f);
            Glow(CityWorld.XYZ(at,.72f),.30f,5.6f,TownPursuit.Alarm);
            for(int i=0;i<(Reduced?5:13);i++)
                MakePiece(CityWorld.XYZ(at,.98f),new Vector3(.08f,.08f,.32f),
                    CityWorld.XYZ(-direction.normalized)*7f+new Vector3(Next(-7,7),Next(2,7),Next(-7,7)),
                    new Color(1.71f,.47f,.20f),Next(.15f,.38f),false,true);
        }

        public void StreetBump(Vector2 at,bool powered)
        {
            Glow(CityWorld.XYZ(at,.76f),.20f,powered?2.7f:1.55f,new Color(1.44f,1.22f,.67f,.72f));
            if(powered)Shake=Mathf.Max(Shake,.16f);
        }
    }
}
