using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class TownPursuit
    {
        private const int FirstStrikeWave=5;
        private const int StrikeSlots=3;
        private readonly Strike[] strikes=new Strike[StrikeSlots];
        private Mesh strikeOutline,strikeClock;
        private int nextStrike;
        public bool StrikeWarning { get; private set; }

        private sealed class Strike
        {
            public Transform Outline,Clock;
            public Vector2 At;
            public float Radius;
            public int Started,ImpactAt;
        }

        private void BuildStrikes(Material light)
        {
            var outline=new Forms();
            var clock=new Forms();
            for(int i=0;i<24;i++)
            {
                float angle=i*15f*Mathf.Deg2Rad;
                var outward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                var along=new Vector3(outward.z,0,-outward.x);
                ClockMark(outline,outward,along,1f,i%6==0?.20f:.075f,i%6==0?.13f:.092f,Alarm);
                ClockMark(clock,outward,along,1f,.095f,.078f,new Color(1.57f,.83f,.27f,.85f));
            }
            var center=new Color(1.65f,.48f,.24f,.86f);
            outline.Box(0,.006f,0,.058f,.012f,.285f,center);
            outline.Box(0,.009f,0,.285f,.012f,.058f,center);
            strikeOutline=outline.Bake("Security strike boundary");
            strikeClock=clock.Bake("Security strike countdown");
            for(int i=0;i<strikes.Length;i++)
                strikes[i]=new Strike
                {
                    Outline=Model("Strike boundary",strikeOutline,light,root),
                    Clock=Model("Strike countdown",strikeClock,light,root)
                };

            static void ClockMark(Forms form,Vector3 outward,Vector3 along,float radius,float depth,float width,Color color)
            {
                Vector3 a=outward*radius,b=outward*(radius-depth),side=along*width;
                form.Quad(a-side,b-side,b+side,a+side,color);
            }
        }

        private void ResetStrikes()
        {
            nextStrike=0;StrikeWarning=false;
            foreach(var strike in strikes)
            {
                strike.ImpactAt=0;
                strike.Outline.gameObject.SetActive(false);
                strike.Clock.gameObject.SetActive(false);
            }
        }

        private bool HasCommand()
        {
            foreach(var enemy in enemies)
                if(enemy.Present&&enemy.Unit==Unit.Command)return true;
            return false;
        }

        private void AdvanceStrikes(Driving run)
        {
            if(Wave<FirstStrikeWave)return;
            int tick=run.Tick;
            Vector2 player=run.Position;
            StrikeWarning=false;
            foreach(var strike in strikes)
            {
                if(strike.ImpactAt==0)continue;
                float distance=(player-strike.At).sqrMagnitude;
                if(tick<strike.ImpactAt)
                {
                    float remaining=(strike.ImpactAt-tick)/(float)(strike.ImpactAt-strike.Started);
                    strike.Clock.localScale=new Vector3(strike.Radius*remaining,1,strike.Radius*remaining);
                    StrikeWarning|=distance<(strike.Radius+2f)*(strike.Radius+2f);
                    continue;
                }
                strike.ImpactAt=0;
                strike.Outline.gameObject.SetActive(false);
                strike.Clock.gameObject.SetActive(false);
                effects.SecurityStrike(strike.At,strike.Radius);
                if(distance<34*34)sound.Signal(Cue.StrikeImpact,0);
                if(distance<strike.Radius*strike.Radius)Damage(14+Wave*4.5f,tick,player,strike.At);
            }
            if(tick<nextStrike||Health==0)return;
            const float Range=39f;
            Enemy source=null;
            float closest=Range*Range;
            foreach(var enemy in enemies)
            {
                if(enemy.Unit!=Unit.Command||!Ready(enemy,tick))continue;
                float distance=(enemy.At-player).sqrMagnitude;
                if(distance<closest){source=enemy;closest=distance;}
            }
            nextStrike=tick+24;
            if(source==null)return;
            int delay=Wave<8?67:59;
            int shotCount=Wave==10?3:Wave>=8?2:1;
            float radius=4.55f+(Wave-FirstStrikeWave)*.40f;
            Vector2 ahead=player+run.Direction*Mathf.Clamp(run.Speed*(delay/60f)*.78f,0,23f);
            if(!ClearGround(ahead,.40f,run.Limit))ahead=player;
            Vector2 cross=Driving.Rotate(run.Direction,90)*source.Side;
            int fired=0;
            foreach(var strike in strikes)
            {
                if(strike.ImpactAt!=0)continue;
                Vector2 at=fired switch {1=>ahead+cross*radius*1.65f,2=>ahead-cross*radius*1.65f,_=>ahead};
                if(!ClearGround(at,.40f,run.Limit))
                {
                    if(fired!=0)break;
                    continue;
                }
                strike.At=at;strike.Radius=radius;strike.Started=tick;
                strike.ImpactAt=tick+delay+fired*12;
                strike.Outline.position=CityWorld.XYZ(at,.224f);
                strike.Outline.localScale=new Vector3(radius,1,radius);
                strike.Clock.position=CityWorld.XYZ(at,.234f);
                strike.Clock.localScale=strike.Outline.localScale;
                strike.Outline.gameObject.SetActive(true);
                strike.Clock.gameObject.SetActive(true);
                if(++fired==shotCount)break;
            }
            if(fired==0)return;
            nextStrike=tick+Mathf.Max(240,359-(Wave-FirstStrikeWave)*23);
            sound.Signal(Cue.StrikeWarning,.72f*Vector2.Dot((source.At-player).normalized,Driving.Rotate(run.Direction,90)));
        }

        private void Damage(float harm,int tick,Vector2 player,Vector2 source)
        {
            if(tick<immuneUntil||Health==0)return;
            Health=Mathf.Max(0,Health-Mathf.CeilToInt(harm*(1-armorReduction)));
            immuneUntil=tick+(Wave<=5?67:50);
            DamagedAt=tick;
            effects.ArmorHit(player,player-source);
            sound.Signal(Cue.ArmorHit,0);
        }
    }
}
