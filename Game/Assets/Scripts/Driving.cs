using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal enum Kind { Sign, Lamp, Vendor, ParkedCar, House, Shop, Block, Cone, Crate, Barricade, Handcart,
        Banner, Bicycle, Bin, Scooter, Truck, Tree, Boulder, Railcar, Landmark, TrafficCar, TrafficVan }
    internal enum Cue { Boost, Power, Coast, LowFuel, Empty, Blocked, Goal, Click, Install, Rewind, Refueled, Commission, SiteLink,
        OrderClear, OrderLate, Pursuit, ArmorHit, Pulse, Arc, UnitBreak, Pickup, Repair, StreetBump, Evolution, Salvo,
        StrikeWarning, StrikeImpact }
    internal enum Obstruction { None, Angle, Fuel, Speed, Weight, Water, Clearance }
    [Flags] internal enum Mods
    {
        None=0, Sweep=1, Tank=2, Wide=4, Fork=8, Steer=16, Restart=32,
        Reclaim=64, Amplify=128, Spread=256
    }

    internal sealed class Target
    {
        public int Id, Tier, FirstRound, Worksite;
        public Kind Kind;
        public Vector2 Position, Half, FallDirection;
        public Vector2 TrafficVelocity;
        public float Angle, Height;
        public BuildingOutline Outline;
        public bool Broken;
        public bool OrderLocked;
        public bool TrafficActive;
        public GameObject Model;
        public Color Tint;
        public string LandmarkName;
        public int ScoreValue;
        public bool IsLandmark => LandmarkName!=null;
        public bool LightProp => Kind == Kind.Cone || Kind == Kind.Crate || Kind == Kind.Barricade;
        public int Points => ScoreValue>0?ScoreValue:LightProp ? 60 : Tier == 1 ? 100 : Tier == 2 ? 300 : Tier == 3 ? 800 : 1600;
        public bool IsTraffic => Kind is Kind.TrafficCar or Kind.TrafficVan;
        public int Fuel => IsTraffic ? (Tier == 1 ? 4 : 7) : LightProp ? 4 : Tier == 1 ? 8 : Tier == 2 ? 14 : 18;
        public bool Building => Tier>=3&&Kind is not (Kind.Truck or Kind.Tree or Kind.Boulder or Kind.Railcar);
    }

    internal sealed class Contract
    {
        public static readonly Contract Town=new("連続走行","潮見市を走る。",1f,82,1.48f,16f);
        public static readonly Contract[] All = {
            new Contract("夜間作業", "小物で補給し、街区の奥へ。", 1f, 65, 1.4f, 30f),
            new Contract("連鎖特急", "短いコンボ猶予で連鎖をつなぐ。", 1.16f, 60, 1.15f, 30f),
            new Contract("燃料節約", "初期燃料が少なく、消費も速い。", 1.04f, 45, 1.4f, 35f)
        };
        public readonly string Name, Rule;
        public readonly float QuotaScale, Fuel, ComboWindow, Drain;
        private Contract(string name, string rule, float quota, float fuel, float combo, float drain)
        {
            Name = name; Rule = rule; QuotaScale = quota; Fuel = fuel; ComboWindow = combo; Drain = drain;
        }
    }

    internal sealed class District
    {
        public static readonly District[] All = {
            new District("京都", "中京の商店街", "角の商店から、二本の路地へ。", "kyoto", 0, 0, new Color32(43,120,107,255)),
            new District("松本", "城下の街区", "道幅の広い角と、奥の交差点。", "matsumoto", 90, 1, new Color32(105,124,164,255)),
            new District("函館", "元町の街区", "短い助走から、狭い路地を抜ける。", "hakodate", 180, 2, new Color32(77,143,119,255)),
            new District("尾道", "山手の街区", "ずれた交差点と、奥へ伸びる通り。", "onomichi", -90, 3, new Color32(166,85,95,255))
        };
        public readonly string Name, Area, Description, Map;
        public readonly float Rotation;
        public readonly int Layout;
        public readonly Color Accent;
        private District(string name, string area, string description, string map, float rotation, int layout, Color accent)
        {
            Name = name; Area = area; Description = description; Map = map; Rotation = rotation; Layout = layout; Accent = accent;
        }
    }

    internal readonly struct Impact
    {
        public readonly Target Target;
        public readonly Vector2 Position, Velocity;
        public readonly bool Direct, Five, Split, Spread;
        public readonly int Score, Combo, Depth, Amplification, Buildings, Branches, SiteBonus;
        public readonly int FiveBonus;
        public readonly float Fuel, Recovered;
        public int ComboMilestone => Five?4:Combo==16?3:Combo==8?2:Combo==4?1:0;
        public Impact(Target target, Vector2 position, Vector2 velocity, bool direct, bool five,
                      int score, int combo, int depth, float fuel,bool split,int amplification,float recovered,bool spread,int buildings,
                      int branches=0,int siteBonus=0,int fiveBonus=0)
        {
            Target = target; Position = position; Velocity = velocity; Direct = direct; Five = five;
            Score = score; Combo = combo; Depth = depth; Fuel = fuel; Split=split;
            Amplification=amplification;Recovered=recovered;Spread=spread;
            Buildings=buildings;
            Branches=branches;SiteBonus=siteBonus;
            FiveBonus=fiveBonus;
        }
    }

    internal readonly struct ComboPayout
    {
        public readonly int Count,Points,Tier,Buildings,Bonus;
        public readonly Vector2 Location;
        public ComboPayout(int count,int points,int tier,int buildings,int bonus,Vector2 location)
        {
            Count=count;Points=points;Tier=tier;Buildings=buildings;Bonus=bonus;Location=location;
        }
    }

    internal sealed class Driving
    {
        internal sealed class Carrier
        {
            public Vector2 Position, Direction;
            public int Depth, Root, LegEnd, End, Dash, Begin, WaitingTicks;
            public Target Source;
            public int Branch;
            public bool Split;
        }

        private struct Root
        {
            public int Buildings;
            public int ActiveCarriers, BranchMask, Worksite;
        }

        private static readonly int[] Quotas = { 7200, 25000, 58000 };
        private static readonly int[] Reach = { 1, 2, 5 };
        private const int FlightTicks=27;
        internal const int BuildingBeatTicks=14;
        public const float FlightStep=.6f;
        public const float SpreadAngle=38f;
        public const int LinkedSiteBonus=30000;
        private readonly Dictionary<int, Root> roots = new();
        private readonly List<Carrier> carriers = new(64);
        private readonly Stack<Carrier> spareCarriers = new();
        private readonly int[] delayedBy=new int[(int)Obstruction.Clearance+1];
        private readonly List<Target> targets;
        private int tick, dashId, dashTicks, lastHit, nextRoot, lowMotion;
        private bool boostNeedsRelease, warned, goalSent, armed;
        private Target blockedContact;
        private Mods reportedMods;
        private float cascadeFuel,recycledFuel;
        public int Round { get; private set; }
        public int Score { get; private set; }
        public int BestCombo { get; private set; }
        public int BestBuildings { get; private set; }
        public int Destroyed { get; private set; }
        public int DirectHits { get; private set; }
        public int CompletedSites { get; private set; }
        public int PassedSeconds => tick / 60;
        public int Tick => tick;
        public int Quota { get; private set; }
        public int CityGrade { get; private set; }
        private int MaximumTier => CityGrade>0?CityGrade:Round+1;
        private int ChainReach => CityGrade>0?CityGrade+1:Reach[Round-1];
        private float TownGrowth=>Mathf.Max(0,CityGrade-1);
        private float BumperOffset=>1.55f+TownGrowth*.07f;
        private float BumperRadius=>1.1f+TownGrowth*.064f;
        public int Combo { get; private set; }
        public int ComboBuildings { get; private set; }
        public int ComboBonus { get; private set; }
        public Target PendingBuilding { get; private set; }
        private int comboScore, comboPeak, nextBuildingBeat;
        private Vector2 comboLocation;
        public float Speed { get; private set; }
        public float Steering { get; private set; }
        public float Tank { get; private set; }
        public float Fuel { get; private set; }
        public float Limit { get; set; } = 227;
        public Func<Vector2,bool> RoadPassable { get; set; }
        public Func<Vector2,Vector2,Vector2> SlideAlongBank { get; set; }
        private bool waterContact;
        public float ComboRemaining => Mathf.Clamp01(1f - (tick - lastHit) / (60f * Rule.ComboWindow));
        public bool Dash { get; private set; }
        public bool Power => Dash && Speed >= (CityGrade<=2?22f:Mathf.Max(17f,22f-(CityGrade-2)*1.25f)) && dashTicks >= 8;
        public Vector2 Position { get; private set; }
        public Vector2 Direction { get; private set; }
        public IReadOnlyList<Carrier> Carriers => carriers;
        public Mods Installed { get; private set; }
        public Obstruction Blockage { get; private set; }
        public Obstruction ContactObstruction => blockedContact is {Broken:false}?Blockage:Obstruction.None;
        public Contract Rule { get; private set; }
        public event Action<Impact> Hit;
        public event Action<ComboPayout> ComboSettled;
        public event Action<Cue, Vector2> Signal;
        public event Action<Mods, float> ModApplied;

        public Obstruction MainDelay
        {
            get
            {
                int reason=0,most=23;
                for(int i=1;i<delayedBy.Length;i++)
                {
                    if(delayedBy[i]<=most)continue;
                    most=delayedBy[i];reason=i;
                }
                return (Obstruction)reason;
            }
        }

        public Driving(List<Target> targets) => this.targets = targets;

        public void Reset(int round, Mods mods, Contract rule, Vector2 start, Vector2 heading, int? practiceQuota = null)
        {
            Round = round; CityGrade=0; Rule = rule; Installed = mods; Position = start; Direction = heading;
            Score = Combo = BestCombo = BestBuildings = Destroyed = DirectHits = tick = dashId = dashTicks = nextRoot = lowMotion = 0;
            comboScore=comboPeak=ComboBuildings=ComboBonus=nextBuildingBeat=0;
            comboLocation=default;
            PendingBuilding=null;
            CompletedSites=0;
            lastHit = -999; Speed = Steering = 0f; Dash = boostNeedsRelease = warned = goalSent = armed = waterContact = false;
            cascadeFuel=recycledFuel=0;
            reportedMods=Mods.None;
            Blockage=Obstruction.None;
            blockedContact=null;
            Tank = 100 + (Has(Mods.Tank) ? 25 : 0);
            Fuel = rule.Fuel + (Has(Mods.Tank) ? 25 : 0);
            Quota = practiceQuota ?? Mathf.RoundToInt(Quotas[round - 1] * rule.QuotaScale / 100f) * 100;
            roots.Clear();
            Array.Clear(delayedBy,0,delayedBy.Length);
            foreach (var carrier in carriers) spareCarriers.Push(carrier);
            carriers.Clear();
            foreach (var target in targets) target.Broken = target.FirstRound>round;
        }

        public bool Has(Mods mod) => (Installed & mod) != 0;
        public void Install(Mods mod)
        {
            if (Has(mod)) return;
            Installed |= mod;
            if (mod != Mods.Tank) return;
            Tank += 25;
            Fuel = Mathf.Min(Tank, Fuel + 25);
        }
        public void AddFuelCapacity(int amount)
        {
            Tank+=amount;
            Fuel=Mathf.Min(Tank,Fuel+amount);
        }
        public void AddSalvoScore(int amount)=>Score+=amount;
        public void SetCityGrade(int grade,int nextQuota)
        {
            CityGrade=grade;
            Quota=nextQuota;
            goalSent=false;
        }

        private int DirectPower => Power ? MaximumTier : Speed >= 3f ? Mathf.Max(1,CityGrade-2) : 0;
        private int CarryPower => CityGrade>0?CityGrade:Round==1?1:Round+1;

        public void Step(Vector2 input, bool hold, bool driving)
        {
            tick++;
            PendingBuilding=null;
            float before=Fuel;
            if (driving) Move(input, hold);
            else { Dash = false; Speed = 0; blockedContact=null; }
            ResolveCarriers();
            if (Combo>0&&tick-lastHit>Mathf.RoundToInt(Rule.ComboWindow*60)) SettleCombo();
            if (Fuel < 15 && !warned)
            {
                warned = true;
                Signal?.Invoke(Cue.LowFuel, Position);
            }
            if (Fuel >= 20) warned = false;
            if(driving&&!Dash&&before<15&&Fuel>=15)Signal?.Invoke(Cue.Refueled,Position);
        }

        private void Move(Vector2 input, bool hold)
        {
            if (!hold)
            {
                boostNeedsRelease = false;
                if (Dash) EndDash(Cue.Coast);
            }

            bool intentional = input.sqrMagnitude > .035f;
            bool outOfFuel=hold&&intentional&&!Dash&&Fuel<15;
            Obstruction delay=outOfFuel?Obstruction.Fuel:Obstruction.None;
            if (hold && !boostNeedsRelease && (intentional || Speed >= 3))
            {
                boostNeedsRelease = true;
                if (Fuel >= 15)
                {
                    Dash = true; dashId++; dashTicks = 0; cascadeFuel=recycledFuel=0; armed = false;
                    Signal?.Invoke(Cue.Boost, Position);
                }
            }

            if (Dash)
            {
                dashTicks++;
                Fuel = Mathf.Max(0, Fuel - Rule.Drain / 60f);
                if (Fuel <= 0) EndDash(Cue.Empty);
            }
            float turn = 0;
            if (intentional)
            {
                bool steeringAssist=Dash&&Has(Mods.Steer);
                float degrees = Dash ? (steeringAssist ? 195f : 150f) : 300f;
                turn = Vector2.SignedAngle(Direction, input);
                Direction = Rotate(Direction, Mathf.Clamp(turn, -degrees / 60f, degrees / 60f));
                if(steeringAssist&&Mathf.Abs(turn)>2.5f)ReportMod(Mods.Steer);
            }

            float targetSpeed = Dash ? 28f+TownGrowth*1.65f : intentional ? 12f * Mathf.Clamp01(input.magnitude) : 0f;
            if(!Dash&&intentional&&Mathf.Abs(turn)>33f)
                targetSpeed=Mathf.Min(targetSpeed,8f);
            Steering=Mathf.MoveTowards(Steering,Mathf.Clamp(turn/58f,-1,1),.14f);
            Speed = Mathf.MoveTowards(Speed, targetSpeed, (Dash ? 65f : Speed > 12 ? 64f : 47f) / 60f);
            if (Power && !armed)
            {
                armed = true;
                Signal?.Invoke(Cue.Power, Position);
            }

            if (!Dash && Fuel < 15 && Speed >= 6)
            {
                lowMotion++;
                bool earlyRestart=Has(Mods.Restart);
                if (lowMotion >= (earlyRestart ? 42 : 60))
                {
                    Fuel = 15;
                    lowMotion = 0;
                    if(earlyRestart)ReportMod(Mods.Restart);
                }
            }
            else lowMotion = 0;

            float distance = Speed / 60f;
            Vector2 nose = Position + Direction * BumperOffset;
            bool wide=Dash&&Has(Mods.Wide);
            float radius = BumperRadius*(wide?1.30f:1f);
            if(wide)ReportMod(Mods.Wide);
            Vector2 next = Position + Direction * distance;
            Target contactThisStep = null;
            for (int i = 0; i < 5 && distance > .001f; i++)
            {
                Target target = Find(nose, Direction, distance, radius, out float at, out Vector2 normal);
                if (target == null) break;
                float incident = Vector2.Dot(Direction, -normal);
                Blockage=ApproachProblem(target,incident);
                if (Blockage==Obstruction.None)
                {
                    if(target.Building&&tick<nextBuildingBeat)
                    {
                        // Keep the dash and steering live while the next collapse is queued at the bumper.
                        PendingBuilding=target;
                        next=Position+Direction*Mathf.Max(0,at-.015f);
                        break;
                    }
                    Break(target, nose + Direction * at, Direction, true, null);
                    continue;
                }
                Vector2 tangent = Direction - normal * Vector2.Dot(Direction, normal);
                if(distance-Mathf.Max(0,at-.025f)>.002f)
                {
                    delay=Blockage;
                    contactThisStep=target;
                }
                Vector2 contact=nose+Direction*at;
                next = Position + Direction * Mathf.Max(0, at - .025f);
                bool dashStopped = false;
                if (incident < .70f && tangent.sqrMagnitude > .001f)
                {
                    Vector2 along = tangent.normalized;
                    float remainder = Mathf.Max(0, distance - at) * tangent.magnitude * .65f;
                    Find(nose + Direction * Mathf.Max(0, at - .025f), along, remainder, radius, out remainder, out _);
                    next += along * Mathf.Max(0, remainder - .015f);
                    Speed *= .94f;
                }
                else if (Speed >= 2)
                {
                    dashStopped=Dash;
                    Speed *= .35f;
                }
                if(dashStopped)EndDash(Cue.Blocked,contact);
                else if(contactThisStep!=null&&contactThisStep!=blockedContact)
                    Signal?.Invoke(Cue.Blocked,contact);
                break;
            }
            blockedContact=contactThisStep;
            next=new Vector2(Mathf.Clamp(next.x,-Limit,Limit),Mathf.Clamp(next.y,-Limit,Limit));
            if(RoadPassable!=null&&next!=Position&&!RoadPassable(next))
            {
                Blockage=Obstruction.Water;
                Vector2 slide=(SlideAlongBank?.Invoke(Position,next)??Position)-Position;
                float slip=slide.magnitude;
                if(slip>.001f&&Find(nose,slide/slip,slip,radius,out _,out _)==null)
                {
                    Position+=slide;
                    Speed*=.965f;
                    waterContact=true;
                    return;
                }
                if(!waterContact)
                {
                    if(Dash)EndDash(Cue.Blocked,Position);
                    else Signal?.Invoke(Cue.Blocked,Position);
                }
                waterContact=true;
                Speed=0;
                return;
            }
            if(next!=Position)waterContact=false;
            Position=next;
            if(delay!=Obstruction.None)delayedBy[(int)delay]++;
        }

        private void EndDash(Cue cue,Vector2? location=null)
        {
            Dash = false;
            Signal?.Invoke(cue, location??Position);
        }

        public Target Preview(out Obstruction issue,out Vector2 contact)
        {
            Vector2 nose=Position+Direction*BumperOffset;
            var target=Find(nose,Direction,Mathf.Max(Speed*.5f,3f),
                BumperRadius*(Dash&&Has(Mods.Wide)?1.30f:1f),out float at,out Vector2 normal);
            issue=target==null?Obstruction.None:ApproachProblem(target,Vector2.Dot(Direction,-normal));
            contact=nose+Direction*at;
            return target;
        }
        private Obstruction ApproachProblem(Target target,float incident)
        {
            if(target.OrderLocked)return Obstruction.Clearance;
            if(target.Tier>MaximumTier) return Obstruction.Weight;
            if(incident<(target.IsTraffic?.38f:.70f)) return Obstruction.Angle;
            if(target.IsTraffic)
            {
                float closingSpeed=Speed-Vector2.Dot(target.TrafficVelocity,Direction);
                if(Power||target.Tier==1&&Speed>=(CityGrade>=3?5.4f:6f)&&
                    closingSpeed>=(CityGrade>=3?4.8f:8f))return Obstruction.None;
            }
            else if(CanBreak(target))return Obstruction.None;
            return Fuel<15&&!Dash?Obstruction.Fuel:Obstruction.Speed;
        }

        public Target PreviewCarrier(Target source,Vector2 contact,bool split,out Vector2 origin,out Vector2 landing,
            int spreadSide=0)
        {
            Vector2 direction=Direction;
            origin=CarrierOrigin(source,contact,ref direction);
            if(split)
            {
                direction=Rotate(direction,-25);
                origin=contact+direction*.20f;
            }
            if(spreadSide!=0)origin=SpreadOrigin(source,ref direction,spreadSide);
            Target next=Find(origin,direction,FlightStep*FlightTicks,.45f,out float at,out _,true,source);
            landing=origin+direction*at;
            return next!=null&&!next.OrderLocked&&CarryPower>=next.Tier?next:null;
        }

        private static Vector2 SpreadOrigin(Target source,ref Vector2 direction,int side)
        {
            direction=Rotate(direction,SpreadAngle*side);
            return source.Position+direction*.20f;
        }

        private static Vector2 CarrierOrigin(Target source,Vector2 contact,ref Vector2 direction)
        {
            // Marked masonry falls along its supporting wall when struck head-on.
            Vector2 fall=source.FallDirection;
            if(source.IsTraffic&&source.TrafficVelocity.sqrMagnitude>1f)
                direction=(direction*28f+source.TrafficVelocity*.55f).normalized;
            if(fall!=Vector2.zero&&Vector2.Dot(direction,fall)>=.90f)
            {
                direction=fall;
                contact=source.Position+fall*Vector2.Dot(contact-source.Position,fall);
            }
            return contact+direction*.20f;
        }

        private bool CanBreak(Target target) => DirectPower>=target.Tier || target.LightProp&&Speed>=1.7f;

        private void Break(Target target, Vector2 contact, Vector2 direction, bool direct, Carrier incoming)
        {
            target.Broken = true;
            if (direct) DirectHits++;
            Destroyed++;
            if(Combo>0&&tick-lastHit>Mathf.RoundToInt(Rule.ComboWindow*60))SettleCombo();
            Combo=Mathf.Min(96,Combo+1);
            if(target.Building)
            {
                ComboBuildings++;
                nextBuildingBeat=tick+(CityGrade==0||target.IsLandmark?BuildingBeatTicks:
                    Mathf.Max(9,16-ComboBuildings));
                comboLocation=target.Position;
            }
            else if(ComboBuildings==0)comboLocation=target.Position;
            lastHit = tick;
            BestCombo = Mathf.Max(BestCombo, Combo);
            int multiplier = target.LightProp ? Mathf.Min(Combo, 2) : target.Tier == 1 ? Mathf.Min(Combo, 4) : Combo;
            int addition = target.Points * multiplier;

            bool sweep=target.Tier==1&&Has(Mods.Sweep);
            int raw = target.Fuel + (sweep ? 3 : 0);
            bool sameDash=!direct&&Dash&&incoming.Dash==dashId;
            float capacity=Tank-Fuel;
            float normalRecovery=Mathf.Floor(raw*.25f);
            float ordinary=direct?Mathf.Min(capacity,raw):sameDash?
                Mathf.Min(capacity,Mathf.Min((CityGrade>0?38f:12f)-cascadeFuel,normalRecovery)):0;
            float recovered=sameDash&&Has(Mods.Reclaim)?Mathf.Min(capacity-ordinary,
                Mathf.Min(16f-recycledFuel,Mathf.Floor(raw*.60f)-normalRecovery)):0;
            float restored=ordinary+recovered;
            Fuel += restored;
            if(direct&&sweep&&ordinary>target.Fuel)ReportMod(Mods.Sweep,ordinary-target.Fuel);
            if (!direct)
            {
                cascadeFuel+=ordinary;
                recycledFuel+=recovered;
            }

            bool powered = direct && Power && !target.LightProp;
            int rootId = direct ? (powered ? ++nextRoot : 0) : incoming.Root;
            int depth = direct ? 0 : incoming.Depth;
            bool five = false;
            bool spread = false;
            int amplification = 1;
            int buildings = 0, branches=0, siteBonus=0;
            if (rootId != 0)
            {
                roots.TryGetValue(rootId, out Root root);
                int branch=direct?0:incoming.Branch;
                if(branch!=0)root.BranchMask|=branch<0?1:2;
                branches=root.BranchMask==3?2:root.BranchMask==0?0:1;
                if (target.Building)
                {
                    if(root.Buildings==0)root.Worksite=target.Worksite;
                    root.Buildings++;
                    buildings=root.Buildings;
                    BestBuildings = Mathf.Max(BestBuildings, root.Buildings);
                    five = root.Buildings == 5;
                    if(five&&Round==3&&root.Worksite!=0)
                    {
                        int prior=CompletedSites;
                        CompletedSites|=root.Worksite;
                        if(prior!=3&&CompletedSites==3)siteBonus=LinkedSiteBonus;
                    }
                    if(root.Buildings>=3&&Has(Mods.Amplify))amplification=Mathf.Min(root.Buildings-1,4);
                    spread=root.Buildings==1&&depth<ChainReach&&Has(Mods.Spread);
                }
                roots[rootId] = root;
                if (depth < ChainReach)
                {
                    int end = direct ? tick + 84 : incoming.End;
                    int launchDash = direct ? dashId : incoming.Dash;
                    Vector2 origin=CarrierOrigin(target,contact,ref direction);
                    StartCarrier(origin,direction,depth+1,rootId,end,launchDash,target,!direct&&incoming.Split,branch);
                    if(spread)
                    {
                        for(int side=-1;side<=1;side+=2)
                        {
                            Vector2 heading=direction;
                            var originSide=SpreadOrigin(target,ref heading,side);
                            StartCarrier(originSide,heading,depth+1,rootId,end,launchDash,target,true,side);
                        }
                    }
                    if (direct && target.Tier == 2 && Has(Mods.Fork))
                    {
                        var side = Rotate(direction, -25);
                        StartCarrier(contact+side*.2f,side,depth+1,rootId,end,launchDash,target,true);
                        ReportMod(Mods.Fork);
                    }
                    if(CityGrade>0&&target.IsLandmark)
                    {
                        for(int spoke=0;spoke<8;spoke++)
                        {
                            Vector2 ray=Rotate(direction,22.5f+45f*spoke);
                            StartCarrier(target.Position+ray*.3f,ray,depth+1,rootId,tick+110,launchDash,
                                target,true,spoke%2==0?-1:1);
                        }
                    }
                }
                if (roots[rootId].ActiveCarriers == 0) roots.Remove(rootId);
            }
            else if (target.Building) BestBuildings = Mathf.Max(1, BestBuildings);

            addition*=amplification;
            int fiveBonus=five?2500*Mathf.Min(Combo,16):0;
            addition+=fiveBonus;
            addition+=siteBonus;
            Score+=addition;
            comboScore+=addition;
            ComboBonus+=fiveBonus+siteBonus;
            var impact=new Impact(target,contact,direction,direct,five,addition,Combo,depth,restored,
                !direct&&incoming.Split,amplification,recovered,spread,buildings,branches,siteBonus,fiveBonus);
            comboPeak=Mathf.Max(comboPeak,impact.ComboMilestone);
            Hit?.Invoke(impact);
            if(recovered>0)ReportMod(Mods.Reclaim,recovered);
            if(amplification>1)ReportMod(Mods.Amplify,amplification);
            if(spread)ReportMod(Mods.Spread);
            if (!goalSent && Score >= Quota)
            {
                goalSent = true;
                if (!five) Signal?.Invoke(Cue.Goal, contact);
            }
        }

        public void SettleCombo()
        {
            var result=new ComboPayout(Combo,comboScore,Mathf.Max(comboPeak,ComboBuildings>=3?2:0),
                ComboBuildings,ComboBonus,comboLocation);
            Combo=comboScore=comboPeak=ComboBuildings=ComboBonus=0;
            if(result.Tier>=2)ComboSettled?.Invoke(result);
        }

        private void ReportMod(Mods mod,float amount=0)
        {
            if((reportedMods&mod)!=0)return;
            reportedMods|=mod;
            ModApplied?.Invoke(mod,amount);
        }

        private void StartCarrier(Vector2 origin,Vector2 direction,int depth,int root,int end,int dash,Target source,bool split,int branch=0)
        {
            if (end <= tick) return;
            var carrier = spareCarriers.Count > 0 ? spareCarriers.Pop() : new Carrier();
            carrier.Position = origin; carrier.Direction = direction;
            carrier.Depth = depth; carrier.Root = root; carrier.Dash = dash;
            carrier.Begin = tick; carrier.End = end; carrier.LegEnd = Mathf.Min(end,tick+FlightTicks);
            carrier.WaitingTicks=0;
            carrier.Source=source; carrier.Split=split;
            carrier.Branch=branch;
            carriers.Add(carrier);
            Root group = roots[root];
            group.ActiveCarriers++;
            roots[root] = group;
        }

        private void ResolveCarriers()
        {
            for (int i = 0; i < carriers.Count;)
            {
                Carrier carrier = carriers[i];
                if (carrier.Begin == tick) { i++; continue; }
                const float step = FlightStep;
                Target target = Find(carrier.Position, carrier.Direction, step, .45f, out float at, out _,true);
                if (target != null && !target.OrderLocked && CarryPower >= target.Tier)
                {
                    if(target.Building&&tick<nextBuildingBeat)
                    {
                        // Hold the projectile before contact without charging the wait against its travel range.
                        PendingBuilding??=target;
                        carrier.LegEnd++;
                        carrier.End++;
                        carrier.WaitingTicks++;
                        i++;
                        continue;
                    }
                    Break(target, carrier.Position + carrier.Direction * at, carrier.Direction, false, carrier);
                }
                if (target != null || tick >= carrier.LegEnd ||
                    Mathf.Abs(carrier.Position.x) > Limit || Mathf.Abs(carrier.Position.y) > Limit)
                {
                    Root group = roots[carrier.Root];
                    if (--group.ActiveCarriers == 0) roots.Remove(carrier.Root);
                    else roots[carrier.Root] = group;
                    carriers.RemoveAt(i);
                    spareCarriers.Push(carrier);
                }
                else
                {
                    carrier.Position += carrier.Direction * step;
                    i++;
                }
            }
            if(PendingBuilding is {Broken:true})PendingBuilding=null;
        }

        private Target Find(Vector2 origin, Vector2 direction, float length, float radius,
                            out float at,out Vector2 normal,bool airborne=false,Target source=null)
        {
            at = length;
            normal = default;
            Target closest = null;
            if (length <= 0f) return null;
            foreach (Target t in targets)
            {
                if (t.Broken || t==source || (t.IsTraffic&&!t.TrafficActive) || airborne&&t.LightProp) continue;
                Vector2 p = origin - t.Position;
                float broad = Mathf.Max(t.Half.x, t.Half.y) * 1.42f + radius + length;
                if (Mathf.Abs(p.x) > broad || Mathf.Abs(p.y) > broad) continue;

                if (t.Outline != null)
                {
                    if (Mathf.Abs(p.x) > t.Half.x + radius + at || Mathf.Abs(p.y) > t.Half.y + radius + at) continue;
                    if (t.Outline.Sweep(origin,direction,at,radius,out float contact,out Vector2 wall) &&
                        (contact < at || closest == null))
                    {
                        at = contact;
                        closest = t;
                        normal = wall;
                    }
                    continue;
                }

                Vector2 o = Rotate(p, -t.Angle);
                Vector2 v = Rotate(direction, -t.Angle);
                float enter = 0, exit = at;
                Vector2 n = default;
                if (!Slab(o.x, v.x, t.Half.x + radius, Vector2.right, ref enter, ref exit, ref n) ||
                    !Slab(o.y, v.y, t.Half.y + radius, Vector2.up, ref enter, ref exit, ref n)) continue;
                if (enter >= at && closest != null) continue;
                // Allow an object already overlapped by the bumper to release when reversing.
                if (n == default)
                {
                    float dx = t.Half.x + radius - Mathf.Abs(o.x);
                    float dy = t.Half.y + radius - Mathf.Abs(o.y);
                    n = dx < dy ? Vector2.right * Mathf.Sign(o.x) : Vector2.up * Mathf.Sign(o.y);
                    if (Vector2.Dot(v, n) > .001f) continue;
                    if (n == Vector2.zero) n = -v.normalized;
                }
                at = enter;
                closest = t;
                normal = Rotate(n, t.Angle);
            }
            return closest;
        }

        private static bool Slab(float origin, float velocity, float half, Vector2 axis,
                                 ref float enter, ref float exit, ref Vector2 normal)
        {
            if (Mathf.Abs(velocity) < .0001f) return Mathf.Abs(origin) <= half;
            float a = (-half - origin) / velocity, b = (half - origin) / velocity;
            float first = Mathf.Min(a, b), last = Mathf.Max(a, b);
            if (first > enter) { enter = first; normal = axis * -Mathf.Sign(velocity); }
            exit = Mathf.Min(last, exit);
            return enter <= exit;
        }

        public static Vector2 Rotate(Vector2 v, float degrees)
        {
            if (Mathf.Abs(degrees) < .001f) return v;
            float radians = degrees * Mathf.Deg2Rad, sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        internal static float SegmentDistanceSquared(Vector2 at,Vector2 a,Vector2 b)
        {
            Vector2 delta=b-a;
            float along=Vector2.Dot(at-a,delta)/Mathf.Max(delta.sqrMagnitude,.0001f);
            return (at-a-delta*Mathf.Clamp01(along)).sqrMagnitude;
        }
    }
}
