using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WreckRewind
{
    internal sealed partial class TownPursuit : System.IDisposable
    {
        private const int Capacity=128, BladeCapacity=10;
        private const int WarningMesh=4, BladeMesh=5, PartMesh=6, RepairMesh=7;
        internal static readonly int[] WaveTimes={24,65,115,175,245,325,410,505,615,735};
        private static readonly int[] WaveSizes={18,26,36,48,62,76,90,103,115,Capacity};
        private const float CellSize=12f;
        private static readonly float[] Turns={0,39,-39,79,-79,119,-119,166};
        internal static readonly Color Alarm=new Color(1.68f,.21f,.12f);
        private static readonly Color Steel=new Color32(45,53,61,255), Ember=new Color32(205,64,48,255);
        private enum Unit { Drone, Heavy, Charger, Command }
        private sealed class Enemy
        {
            public Transform View,Beacon;
            public MeshFilter Body;
            public Vector2 At;
            public Unit Unit;
            public bool Present;
            public int Hp,ReadyAt,LastRam,LastBlade,ChargeAt,ContactAt,ContactReady,ArcStamp,Side;
            public Vector2 Heading,ChargeHeading;
        }
        private sealed class Drop
        {
            public Transform View;
            public MeshFilter Body;
            public Vector2 At;
            public int Value,Expires,Created;
            public bool Repair;
        }
        private readonly CityWorld city;
        private readonly StreetEffects effects;
        private readonly Soundtrack sound;
        private readonly Transform root;
        private readonly Enemy[] enemies=new Enemy[Capacity];
        private readonly Drop[] drops=new Drop[144];
        private readonly Transform[] blades=new Transform[BladeCapacity];
        private readonly TrailRenderer[] bladeTrails=new TrailRenderer[BladeCapacity];
        private readonly Dictionary<Vector2Int,List<Target>> walls=new();
        private readonly Mesh[] meshes=new Mesh[8];
        private System.Random random;
        private int nextSpawn,nextCoil,nextArc,immuneUntil,dropCursor,arcStamp,lastCrashSound;
        private int nextRepair;
        private int coilBeat,coilBeats,coilRank,nextCoilBeat,salvoKills,salvoEnd;
        private float armorReduction;
        public bool Active { get; private set; }
        public int Wave { get; private set; }
        public int Alive { get; private set; }
        public int Defeated { get; private set; }
        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public int DamagedAt { get; private set; }
        public static int WarningSeconds(int tick)=>Mathf.Max(0,WaveTimes[0]-tick/60);
        public event System.Action<int,Vector2> Salvo;
        public bool SalvoPending=>Active&&salvoKills>0;

        public TownPursuit(CityWorld city,StreetEffects effects,Soundtrack sound,Material world,Material light)
        {
            this.city=city;this.effects=effects;this.sound=sound;
            root=new GameObject("機械警備隊").transform;
            root.SetParent(city.Root.transform,false);
            for(int i=0;i<WarningMesh;i++)meshes[i]=Body((Unit)i).Bake(((Unit)i).ToString());
            var beacon=new Forms();
            beacon.Drum(0,0,0,.079f,1.12f,1.12f,new Color(1.32f,.26f,.16f,.65f),8);
            meshes[WarningMesh]=beacon.Bake("Ground warning");
            var blade=new Forms();
            blade.Drum(0,0,.0f,.15f,.70f,.70f,new Color32(110,121,129,255),10);
            blade.Drum(0,0,.146f,.047f,.71f,.59f,new Color(1.62f,1.13f,.40f),10);
            blade.Drum(0,0,.17f,.20f,.23f,.18f,Steel,8);
            for(int i=0;i<5;i++)
            {
                float angle=i*Mathf.PI*2f/5f;
                blade.Box(Mathf.Sin(angle)*.58f,.22f,Mathf.Cos(angle)*.58f,.32f,.11f,.32f,Ember);
            }
            meshes[BladeMesh]=blade.Bake("Orbiting cutter");
            meshes[PartMesh]=Pickup(false).Bake("Salvage pickup");
            meshes[RepairMesh]=Pickup(true).Bake("Repair pickup");
            for(int i=0;i<enemies.Length;i++)
            {
                var view=Model("Security unit",meshes[0],world,root);
                var warning=Model("Approach warning",meshes[WarningMesh],light,view);
                enemies[i]=new Enemy{View=view,Body=view.GetComponent<MeshFilter>(),Beacon=warning};
            }
            BuildStrikes(light);
            BuildStreetCaches(world);
            for(int i=0;i<drops.Length;i++)
            {
                var view=Model("Dropped component",meshes[PartMesh],world,root);
                drops[i]=new Drop{View=view,Body=view.GetComponent<MeshFilter>()};
            }
            for(int i=0;i<blades.Length;i++)
            {
                blades[i]=Model("Cutter",meshes[BladeMesh],world,root);
                var trail=blades[i].gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial=light;
                trail.startColor=new Color(1.72f,.85f,.26f,.94f);
                trail.endColor=new Color(1.32f,.24f,.06f,0);
                trail.endWidth=.025f;trail.minVertexDistance=.25f;
                trail.shadowCastingMode=ShadowCastingMode.Off;
                bladeTrails[i]=trail;
            }
            foreach(Target target in city.Targets)
            {
                if(!target.Building)continue;
                float bounds=(target.Outline!=null?Mathf.Max(target.Half.x,target.Half.y):target.Half.magnitude)+1.3f;
                Vector2 padding=Vector2.one*bounds;
                Vector2Int lo=Cell(target.Position-padding),hi=Cell(target.Position+padding);
                for(int x=lo.x;x<=hi.x;x++)
                    for(int y=lo.y;y<=hi.y;y++)
                    {
                        var at=new Vector2Int(x,y);
                        if(!walls.TryGetValue(at,out var list))walls.Add(at,list=new List<Target>());
                        list.Add(target);
                    }
            }
            Reset();
        }

        public void Reset()
        {
            Stop();
            random=new System.Random(1313);
            Health=MaxHealth=100;
            Wave=Defeated=Alive=nextSpawn=nextCoil=nextArc=immuneUntil=dropCursor=arcStamp=nextRepair=0;
            coilBeat=coilBeats=coilRank=nextCoilBeat=salvoKills=salvoEnd=0;
            armorReduction=0;
            DamagedAt=lastCrashSound=-1000;
            Active=true;
            root.gameObject.SetActive(true);
        }

        public void Stop()
        {
            Active=false;
            Alive=0;
            root.gameObject.SetActive(false);
            foreach(var enemy in enemies)
            {
                enemy.Present=false;
                enemy.View.gameObject.SetActive(false);
            }
            foreach(var drop in drops)drop.View.gameObject.SetActive(false);
            foreach(var blade in blades)blade.gameObject.SetActive(false);
            ResetStrikes();
            ClearStreetCaches();
        }

        public void AddArmor(int rank)
        {
            int previousMax=MaxHealth;
            MaxHealth=100+TownLoadout.ArmorBonus(rank);
            armorReduction=TownLoadout.ArmorReduction(rank);
            Health=Mathf.Min(MaxHealth,Health+(Wave<=3?25+rank*5:MaxHealth-previousMax+8));
        }

        public int Advance(Driving run,Vector2 before,TownLoadout loadout)
        {
            if(!Active)return 0;
            int tick=run.Tick;
            Vector2 player=run.Position;
            int stage=Wave;
            while(stage<WaveTimes.Length&&tick>=WaveTimes[stage]*60)stage++;
            if(stage!=Wave)
            {
                Wave=stage;
                nextSpawn=tick;
                if(stage==FirstStrikeWave)nextStrike=tick+120;
                sound.Signal(Cue.Pursuit,0);
                if(stage>=7)effects.SecuritySurge(player,stage);
            }
            if(stage>0&&tick>=nextSpawn)
            {
                int limit=WaveSizes[stage-1];
                for(int i=0;i<Mathf.Min(2+stage,limit-Alive);i++)
                    if(!Spawn(run))break;
                nextSpawn=tick+Mathf.Max(26,82-stage*6);
            }
            foreach(var enemy in enemies)
            {
                if(!enemy.Present)continue;
                if((enemy.At-player).sqrMagnitude>78*78){Remove(enemy);continue;}
                Move(enemy,player,tick);
            }
            Weapons(run,loadout);
            AdvanceStrikes(run);
            foreach(var enemy in enemies)
            {
                if(!Ready(enemy,tick))continue;
                float radius=enemy.Unit==Unit.Command?1.75f:enemy.Unit==Unit.Heavy?1.32f:.82f;
                Vector2 bumper=run.Direction*(run.Dash?1.60f:1.22f);
                bool hitBumper=run.Speed>=6.2f&&tick>=enemy.LastRam&&
                    Driving.SegmentDistanceSquared(enemy.At,before+bumper,player+bumper)<(radius+1.13f)*(radius+1.13f);
                if(hitBumper)
                {
                    enemy.LastRam=tick+23;
                    int bonus=loadout.Rank(TownItem.Cutters)+loadout.Rank(TownItem.Reserve);
                    if(Hit(enemy,run.Power?2+run.CityGrade+bonus/2:1+(run.CityGrade-1)/2,run.Direction,tick))continue;
                }
                if(tick<immuneUntil||(enemy.At-player).sqrMagnitude>=(radius+1.02f)*(radius+1.02f))
                {
                    if(enemy.ContactAt!=0)enemy.ContactReady=tick+25;
                    enemy.ContactAt=0;
                    continue;
                }
                if(enemy.Unit is Unit.Drone or Unit.Heavy)
                {
                    if(tick<enemy.ContactReady)continue;
                    if(enemy.ContactAt==0)enemy.ContactAt=tick+(enemy.Unit==Unit.Heavy?23:14);
                    if(tick<enemy.ContactAt)continue;
                    enemy.ContactAt=0;
                }
                if(enemy.Unit==Unit.Charger&&!IsCharging(enemy,tick))continue;
                int harm=enemy.Unit switch {Unit.Command=>26,Unit.Heavy=>15,
                    Unit.Charger=>IsCharging(enemy,tick)?(Wave>=4?26:19):10,_=>7};
                Damage(harm+Wave*(Wave<=3?1.45f:1.55f),tick,player,enemy.At);
            }
            SettleSalvo(tick,player);
            return Collect(run,loadout);
        }

        public void SettleSalvo(int tick,Vector2 at,bool force=false)
        {
            if(salvoKills==0||!force&&tick<salvoEnd)return;
            int count=salvoKills;
            salvoKills=0;
            if(count>=5)Salvo?.Invoke(count,at);
        }

        private void Weapons(Driving run,TownLoadout loadout)
        {
            Vector2 player=run.Position;
            int tick=run.Tick;
            FireCoil(player,tick,loadout.Rank(TownItem.Coil));
            SweepBlades(player,tick,loadout.Rank(TownItem.Cutters));
            FireArc(player,tick,loadout.Rank(TownItem.Arc));
        }

        private void FireCoil(Vector2 player,int tick,int rank)
        {
            if(rank==0)return;
            if(coilBeats==0)
            {
                if(tick<nextCoil)return;
                float reach=TownLoadout.CoilRadius(rank);
                bool found=false;
                foreach(var enemy in enemies)
                    if(Ready(enemy,tick)&&(enemy.At-player).sqrMagnitude<reach*reach){found=true;break;}
                if(!found)return;
                coilBeat=0;
                coilBeats=1+TownLoadout.Evolution(rank);
                coilRank=rank;
                nextCoilBeat=tick;
                nextCoil=tick+Mathf.Max(68,146-rank*8);
            }
            if(tick<nextCoilBeat)return;
            float radius=TownLoadout.CoilRadius(coilRank)*(coilBeat==0&&coilBeats>=2?.77f:coilBeat==2?1.17f:1f);
            foreach(var enemy in enemies)
            {
                Vector2 delta=enemy.At-player;
                if(Ready(enemy,tick)&&delta.sqrMagnitude<=radius*radius)
                    Hit(enemy,TownLoadout.CoilDamage(coilRank),delta.normalized,tick);
            }
            effects.ArmamentPulse(player,radius,coilRank,coilBeat);
            sound.Armament(Cue.Pulse,coilRank,coilBeat);
            coilBeat++;
            if(coilBeat>=coilBeats)coilBeats=0;
            nextCoilBeat=tick+10;
        }

        private void SweepBlades(Vector2 player,int tick,int rank)
        {
            int evolution=TownLoadout.Evolution(rank);
            int count=rank==0?0:TownLoadout.CutterCount(rank);
            int inner=evolution>0?(count+1)/2:count;
            for(int i=0;i<blades.Length;i++)
            {
                var blade=blades[i];
                var trail=bladeTrails[i];
                if(i>=count){if(blade.gameObject.activeSelf)blade.gameObject.SetActive(false);continue;}
                bool outer=i>=inner;
                int ringCount=outer?count-inner:inner;
                float orbit=tick*(2.9f+rank*.38f)*(outer?-1.22f:1f);
                Vector2 direction=Driving.Rotate(Vector2.up,orbit+(outer?i-inner:i)*360f/ringCount+(outer?33f:0));
                float radius=TownLoadout.CutterRadius(rank)+(outer?2.55f+rank*.42f:0);
                Vector2 at=player+direction*radius;
                blade.SetPositionAndRotation(CityWorld.XYZ(at,outer?.99f:.80f),Quaternion.Euler(0,tick*13f,0));
                float width=1f+rank*.056f;
                blade.localScale=Vector3.one*width;
                if(!blade.gameObject.activeSelf){blade.gameObject.SetActive(true);trail.Clear();}
                trail.emitting=rank>=3&&!effects.Reduced;
                trail.time=outer?.23f:.16f;
                trail.startWidth=outer?.43f:.27f;
                float reach=1.52f+rank*.064f;
                foreach(var enemy in enemies)
                {
                    if(!Ready(enemy,tick)||tick<enemy.LastBlade||(enemy.At-at).sqrMagnitude>reach*reach)continue;
                    enemy.LastBlade=tick+Mathf.Max(7,24-rank*2);
                    Hit(enemy,TownLoadout.CutterDamage(rank),direction,tick);
                }
            }
        }

        private void FireArc(Vector2 player,int tick,int rank)
        {
            if(rank==0||tick<nextArc)return;
            int branches=1+TownLoadout.Evolution(rank);
            arcStamp++;
            bool fired=false;
            for(int branch=0;branch<branches;branch++)
            {
                Vector2 from=player;
                for(int jump=0;jump<TownLoadout.ArcCount(rank);jump++)
                {
                    Enemy closest=null;
                    float reach=jump==0?13f+rank*1.55f:7.5f+rank*.55f;
                    float distance=reach*reach;
                    foreach(var enemy in enemies)
                    {
                        if(!Ready(enemy,tick)||enemy.ArcStamp==arcStamp)continue;
                        float gap=(enemy.At-from).sqrMagnitude;
                        if(gap>=distance)continue;
                        closest=enemy;distance=gap;
                    }
                    if(closest==null)break;
                    closest.ArcStamp=arcStamp;
                    Vector2 target=closest.At;
                    effects.ArmamentArc(from,target,rank,jump==0);
                    Hit(closest,TownLoadout.ArcDamage(rank),(target-from).normalized,tick);
                    from=target;
                    fired=true;
                }
            }
            if(fired)
            {
                nextArc=tick+Mathf.Max(41,105-rank*7);
                sound.Armament(Cue.Arc,rank,0);
            }
        }

        private bool Spawn(Driving run)
        {
            Enemy enemy=null;
            foreach(var entry in enemies)
                if(!entry.Present){enemy=entry;break;}
            if(enemy==null)return false;
            for(int i=0;i<26;i++)
            {
                bool intercept=Wave>=4&&(i%3!=2&&Alive%3==0);
                Vector2 direction=Driving.Rotate(run.Direction,intercept?Pick(-73,73):Pick(-180,180));
                Vector2 at=run.Position+direction*Pick(29,47);
                if(!ClearGround(at,1.12f,run.Limit))continue;
                bool crowded=false;
                foreach(var other in enemies)
                    if(other.Present&&(other.At-at).sqrMagnitude<2.2f*2.2f){crowded=true;break;}
                if(crowded)continue;
                int roll=random.Next(100);
                enemy.Unit=Wave>=FirstStrikeWave&&(roll<4+(Wave-FirstStrikeWave)*3||
                    roll<33&&!HasCommand())?Unit.Command:
                    Wave>=3&&roll<9+Wave*3?Unit.Charger:Wave>=2&&roll<30+Wave*4?Unit.Heavy:Unit.Drone;
                enemy.Hp=enemy.Unit switch {
                    Unit.Command=>24+Wave*5, Unit.Heavy=>4+Wave+Mathf.Max(0,Wave-5)*2,
                    Unit.Charger=>3+Wave+Mathf.Max(0,Wave-5),_=>1+(Wave-1)/2+Mathf.Max(0,Wave-6)};
                enemy.At=at;enemy.Heading=-direction;
                enemy.LastRam=enemy.LastBlade=enemy.ChargeAt=enemy.ContactAt=enemy.ContactReady=enemy.ArcStamp=0;
                enemy.Side=random.Next(2)==0?1:-1;
                enemy.ReadyAt=run.Tick+31;
                enemy.Body.sharedMesh=meshes[(int)enemy.Unit];
                enemy.View.position=CityWorld.XYZ(at);
                enemy.Beacon.localScale=Vector3.one;
                enemy.Beacon.gameObject.SetActive(true);
                enemy.View.gameObject.SetActive(true);
                enemy.Present=true;
                Alive++;
                return true;
            }
            return false;
        }

        private void Move(Enemy enemy,Vector2 player,int tick)
        {
            if(tick<enemy.ReadyAt)return;
            Vector2 delta=player-enemy.At;
            float distance=delta.magnitude;
            Vector2 toward=distance>.001f?delta/distance:enemy.Heading;
            float speed=enemy.Unit switch {Unit.Command=>6.2f+Wave*.36f,Unit.Heavy=>5.6f+Wave*.41f,
                _=>7.15f+Wave*.56f};
            if(enemy.ContactAt>tick)speed=.45f;
            if(enemy.Unit==Unit.Charger)
            {
                if(enemy.ChargeAt==0&&distance is >6 and <14)
                {
                    enemy.ChargeAt=tick+(Wave>=7?29:38);
                    enemy.ChargeHeading=toward;
                }
                if(enemy.ChargeAt>0)
                {
                    if(tick<enemy.ChargeAt){toward=enemy.ChargeHeading;speed=.16f;}
                    else if(IsCharging(enemy,tick)){toward=enemy.ChargeHeading;speed=19.5f+Wave*.61f;}
                    else if(tick>=enemy.ChargeAt+126-Wave*3)enemy.ChargeAt=0;
                }
            }
            Vector2 avoid=default;
            foreach(var other in enemies)
            {
                if(other==enemy||!Ready(other,tick))continue;
                Vector2 offset=enemy.At-other.At;
                float gap=offset.sqrMagnitude;
                if(gap is >.005f and <2.5f)avoid+=offset*((2.5f-gap)*.33f);
            }
            Vector2 aim=(toward+Vector2.ClampMagnitude(avoid,.57f)+enemy.Heading*.23f).normalized;
            float radius=enemy.Unit==Unit.Command?1.21f:enemy.Unit==Unit.Heavy?.89f:.56f;
            float step=speed/60f;
            float limit=city.RealMap==null?CityWorld.TownLimit:RealCity.Radius-4f;
            foreach(float turn in Turns)
            {
                Vector2 axis=Driving.Rotate(aim,turn*enemy.Side);
                Vector2 end=enemy.At+axis*step;
                if(!ClearGround(end,radius,limit))continue;
                enemy.At=end;
                enemy.Heading=axis;
                break;
            }
            float bob=enemy.Unit==Unit.Drone?.25f+Mathf.Sin(tick*.15f+enemy.ReadyAt)*.12f:0;
            enemy.View.SetPositionAndRotation(CityWorld.XYZ(enemy.At,bob),Quaternion.LookRotation(CityWorld.XYZ(enemy.Heading)));
            enemy.Beacon.gameObject.SetActive(enemy.ContactAt>tick||enemy.ChargeAt>tick&&tick%10<7);
            enemy.Beacon.localScale=new Vector3(1.65f,1,1.65f);
        }

        private bool Hit(Enemy enemy,int damage,Vector2 direction,int tick)
        {
            enemy.Hp-=damage;
            if(enemy.Hp>0)
            {
                Vector2 back=enemy.At+direction*.85f;
                float limit=city.RealMap==null?CityWorld.TownLimit:RealCity.Radius-4f;
                if(ClearGround(back,1f,limit))enemy.At=back;
                effects.UnitHit(enemy.At,direction,false);
                return false;
            }
            Defeated++;
            if(salvoKills==0)salvoEnd=tick+32;
            salvoKills++;
            Remove(enemy);
            effects.UnitHit(enemy.At,direction,true,enemy.Unit==Unit.Command,salvoKills<=12);
            if(tick-lastCrashSound>=7)
            {
                lastCrashSound=tick;
                sound.Signal(Cue.UnitBreak,0);
            }
            var drop=drops[dropCursor++%drops.Length];
            int repairInterval=Wave<=3?5:Wave<=6?8:12;
            drop.Repair=Defeated%repairInterval==0;
            drop.At=enemy.At;
            drop.Value=2+Wave+(Wave*Wave)/28+(enemy.Unit==Unit.Command?(Wave+1)/2:0);
            drop.Created=tick;drop.Expires=tick+960;
            drop.Body.sharedMesh=meshes[drop.Repair?RepairMesh:PartMesh];
            drop.View.position=CityWorld.XYZ(drop.At,.4f);
            drop.View.gameObject.SetActive(true);
            return true;
        }

        private int Collect(Driving run,TownLoadout loadout)
        {
            float radius=TownLoadout.PickupRadius(loadout.Rank(TownItem.Magnet));
            int salvage=CollectStreetCaches(run,radius);
            bool healed=false;
            foreach(var drop in drops)
            {
                if(!drop.View.gameObject.activeSelf)continue;
                if(run.Tick>=drop.Expires||(drop.At-run.Position).sqrMagnitude>92*92)
                {
                    drop.View.gameObject.SetActive(false);
                    continue;
                }
                float repairReach=(Wave<=6?4.3f:3.4f)+loadout.Rank(TownItem.Magnet)*.32f;
                float reach=drop.Repair&&Wave>=4?Mathf.Min(radius,repairReach):radius;
                bool pendingRepair=drop.Repair&&(Health==MaxHealth||run.Tick<nextRepair);
                if(!pendingRepair&&run.Tick>=drop.Created+10&&(drop.At-run.Position).sqrMagnitude<=reach*reach)
                {
                    drop.At=Vector2.MoveTowards(drop.At,run.Position,.70f+run.Speed/60f);
                    if((drop.At-run.Position).sqrMagnitude<1.75f*1.75f)
                    {
                        salvage+=drop.Value;
                        if(drop.Repair&&Health>0&&Health<MaxHealth&&run.Tick>=nextRepair)
                        {
                            int repair=Wave<=3?18+Wave*2:22+Mathf.Min(Wave,7);
                            Health=Mathf.Min(MaxHealth,Health+repair);
                            nextRepair=run.Tick+(Wave<=3?0:Wave<=6?155:270);
                            healed=true;
                        }
                        drop.View.gameObject.SetActive(false);
                        continue;
                    }
                }
                drop.View.SetPositionAndRotation(CityWorld.XYZ(drop.At,.48f+Mathf.Sin(run.Tick*.14f+drop.Created)*.18f),
                    Quaternion.Euler(0,run.Tick*4f,0));
            }
            if(salvage>0)sound.Signal(healed?Cue.Repair:Cue.Pickup,0);
            return salvage;
        }

        private void Remove(Enemy enemy)
        {
            enemy.Present=false;
            enemy.View.gameObject.SetActive(false);
            Alive--;
        }

        private static bool Ready(Enemy enemy,int tick)=>enemy.Present&&tick>=enemy.ReadyAt;
        private static bool IsCharging(Enemy enemy,int tick)=>enemy.ChargeAt>0&&tick>=enemy.ChargeAt&&tick<enemy.ChargeAt+34;
        private static Vector2Int Cell(Vector2 p)=>new(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.y/CellSize));
        private bool ClearGround(Vector2 at,float radius,float limit)
        {
            if(Mathf.Abs(at.x)>limit||Mathf.Abs(at.y)>limit||!city.IsRealRoadPassable(at))return false;
            if(!walls.TryGetValue(Cell(at),out var nearby))return true;
            foreach(var target in nearby)
            {
                if(target.Broken)continue;
                Vector2 offset=at-target.Position;
                if(target.Outline!=null)
                {
                    if(Mathf.Abs(offset.x)<=target.Half.x+radius&&Mathf.Abs(offset.y)<=target.Half.y+radius&&
                        target.Outline.Sweep(at,Vector2.zero,0,radius,out _,out _))return false;
                }
                else
                {
                    Vector2 local=Driving.Rotate(offset,-target.Angle);
                    if(Mathf.Abs(local.x)<target.Half.x+radius&&Mathf.Abs(local.y)<target.Half.y+radius)return false;
                }
            }
            return true;
        }

        private float Pick(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());

        private static Transform Model(string name,Mesh mesh,Material material,Transform parent)
        {
            var model=new GameObject(name);
            model.transform.SetParent(parent,false);
            model.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=model.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            model.SetActive(false);
            return model.transform;
        }

        private static Forms Body(Unit type)
        {
            var form=new Forms();
            bool command=type==Unit.Command,heavy=type is Unit.Heavy or Unit.Command,charger=type==Unit.Charger;
            float width=command?3.45f:heavy?2.6f:charger?1.62f:1.34f;
            float length=command?3.30f:heavy?2.15f:charger?2.26f:1.36f;
            float height=command?2.35f:heavy?1.9f:charger?1.15f:1.22f;
            form.MoldedBox(0,height*.48f,0,width*.82f,height*.65f,length*.83f,.092f,Steel);
            form.MoldedBox(0,height*.82f,0,width*.78f,height*.28f,length*.62f,.079f,Ember);
            form.Box(0,height*.68f,length*.43f,width*.58f,.20f,.15f,Alarm);
            form.Box(0,height*.98f,-.15f,.39f,.16f,.51f,Alarm);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*width*.49f;
                form.MoldedBox(x,.32f,0,heavy?.48f:.23f,heavy?.61f:.25f,length,.064f,Steel*.73f);
                form.Box(x,.60f,-.27f,.26f,.17f,length*.67f,heavy?Ember:Alarm);
                form.Box(x,.49f,length*.54f,.29f,.24f,.22f,charger?new Color(1.65f,.88f,.25f):Ember);
                if(!heavy)continue;
                for(int i=0;i<3;i++)form.Box(x,.68f,i*.38f-.38f,.42f,.12f,.15f,new Color32(215,148,79,255));
            }
            if(charger)form.Box(0,.43f,.88f,width*.86f,.25f,.38f,Ember);
            if(!command)
                for(int side=-1;side<=1;side+=2)
                    form.Peg(side*width*.23f,-length*.18f,height*.96f,heavy?.13f:.087f,Ember*1.17f);
            if(command)
            {
                Color brass=new(1.60f,1.00f,.27f);
                form.Drum(0,-.17f,2.28f,.44f,.72f,.48f,Steel,8);
                form.Drum(0,-.17f,2.70f,.13f,.45f,.40f,brass,8);
                for(int i=-1;i<=1;i++)
                    form.Box(i*.54f,1.37f,length*.49f,.38f,.26f,.17f,brass);
                form.Box(0,1.56f,-1.45f,1.24f,.18f,.45f,brass);
            }
            return form;
        }

        private static Forms Pickup(bool repair)
        {
            var form=new Forms();
            Color hue=repair?new Color(.42f,1.51f,.92f):new Color(.51f,1.46f,1.56f);
            form.Box(0,0,0,.57f,.68f,.50f,Steel);
            form.Box(0,.18f,.264f,.40f,.22f,.07f,hue);
            form.Box(0,.355f,0,.28f,.06f,.36f,hue);
            if(repair)form.Box(0,.15f,.272f,.14f,.52f,.08f,hue);
            return form;
        }

        public void Dispose()
        {
            if(root!=null)Object.Destroy(root.gameObject);
            foreach(var mesh in meshes)Object.Destroy(mesh);
            Object.Destroy(cacheMesh);
            Object.Destroy(strikeOutline);
            Object.Destroy(strikeClock);
        }
    }
}
