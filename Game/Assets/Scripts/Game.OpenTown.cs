using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WreckRewind
{
    public sealed partial class Game
    {
        private static readonly string[] TownPower={
            "路上小物","自販機・乗用車","店舗・樹木・トラック","倉庫・車両・大鳥居","高層棟・時計塔・観覧車","港湾クレーン・全対象"};
        private static readonly string[] RealTownPower={
            "標識・自転車・走行中の乗用車","自販機・停車車両・走行中のバン","低層建物・樹木","中層建物・小型史跡","大型建物・中型名所","すべての対象"};
        internal const string TownRecord="shiomi_best_v1";
        private bool townMode,townMap,townShowcase;
        private int townDestroyedLandmarks,townMusicArea,nextSalvoFlash;
        private float townTrackHold;
        private TownOrder townOrder;
        private TownOrderPlan townProgression;
        private TownLoadout townLoadout;
        private TownPursuit pursuit;
        private float orderFinishUntil;
        internal TownOrder ActiveTownOrder=>townMode?townOrder:null;
        internal bool TownMode=>townMode;
        internal bool TownShowcase=>townShowcase;
        internal RealCity ActiveRealMap=>townMode?city.RealMap:null;
        internal int TownAreaIndex=>CityWorld.TownArea(driving.Position);
        internal string TownLocation=>ActiveRealMap?.Name??CityWorld.TownAreas[TownAreaIndex];
        internal int TownScrap { get; private set; }
        internal bool TownUpgradeQueued=>townMode&&phase==Phase.Driving&&CanAffordTownPart;
        internal bool TownStrikeWarning=>townMode&&pursuit?.StrikeWarning==true;
        internal bool TownPickup(out Vector2 at,out int parts,out bool repair)
        {
            at=default;
            parts=0;
            repair=pursuit!=null&&pursuit.NearbyRepair(driving.Position,driving.Tick,out at);
            return repair||TownScrapGoal>0&&pursuit!=null&&pursuit.NearbyStreetCache(driving.Position,out at,out parts);
        }
        private bool CanAffordTownPart=>TownScrapGoal>0&&TownScrap>=TownScrapGoal;
        private bool townUpgradeAnnounced;
        internal int TownScrapGoal=>townLoadout==null||townLoadout.InstalledCount==TownLoadout.ItemCount*TownLoadout.MaxRank?0:
            driving.CityGrade>=6?townLoadout.ExtraGoal:
            townProgression?.ScrapGoal(driving.CityGrade)??TownOrderPlan.DefaultScrapGoal(driving.CityGrade);

        public void StartTown()=>StartTown(null);

        public void RestartTown()=>StartTown(city.RealMap);

        public void ToggleTownMap()
        {
            if(townMode&&phase==Phase.Driving)townMap=!townMap;
        }

        private void StartTown(RealCity realMap,bool assignOrder=true)
        {
            townOrder?.ReleaseTarget();
            townOrder=null;
            orderFinishUntil=0;
            townMode=true;
            townShowcase=false;
            townMap=false;
            townDestroyedLandmarks=0;
            TownScrap=0;
            townUpgradeAnnounced=false;
            townMusicArea=0;
            nextSalvoFlash=0;
            townTrackHold=0;
            lab=finalLab=false;
            patrol=null;
            commission=null;
            district=contract=0;
            heat=1;
            if(city.RealMap!=realMap||realMap==null&&city.TownLandmarks.Count==0)BuildCity(0,0,false,true,realMap);
            city.Restore();
            effects.Clear();framing.Clear();sound.StopEffects();
            ClearComboPayout();
            sound.SelectScore(CityWorld.TownTracks[0]);
            opening.Begin(city,view,false,false);
            installed=shownModEffects=Mods.None;
            upgrades=new System.Random(Environment.TickCount);
            driving.Reset(1,Mods.None,Contract.Town,city.Start,city.Heading,0);
            driving.Limit=realMap==null?CityWorld.TownLimit:RealCity.Radius-4;
            driving.SetCityGrade(1,0);
            townProgression=assignOrder?city.PrepareTownOrder():null;
            if(townProgression!=null)townOrder=new TownOrder(townProgression);
            townLoadout=assignOrder?new TownLoadout():null;
            if(assignOrder)
            {
                if(pursuit==null)
                {
                    pursuit=new TownPursuit(city,effects,sound,cityMaterial,lightMaterial);
                    pursuit.Salvo+=OnMachineSalvo;
                }
                else pursuit.Reset();
            }
            else pursuit?.Stop();
            notice="";noticeTime=0;drivingHelpUntil=0;
            replayTicks=0;upgradeAvailable=upgradeTaken=false;
            held=false;move=Vector2.zero;
            screens.ClearPopups();
            screens.ClearModFeedback();
            screens.SetCommission(null,1);
            screens.FinalTestOptions(false,Mods.None);
            phase=Phase.Driving;
            screens.Play();
            screens.InitializeTownMap(city);
            ViewCar(1,true);
        }

        public void StartTownShowcase()
        {
            StartTown(null,false);
            townShowcase=true;
            Target crane=city.TownLandmarks[3];
            installed=Mods.Wide|Mods.Spread|Mods.Amplify|Mods.Reclaim;
            driving.Reset(1,installed,Contract.Town,crane.Position-Vector2.up*31,Vector2.up,0);
            driving.SetCityGrade(6,0);
            city.Restore();
            replayTicks=170;
            townMusicArea=3;
            sound.SelectScore(CityWorld.TownTracks[3]);
            ViewCar(1,true);
        }

        private void UpdateTown(float dt)
        {
            if(!townMode||phase is not (Phase.Driving or Phase.Settling or Phase.LiveUpgrade))
            {
                screens.HideTownHud();
                screens.PursuitHud(null,null,0);
                return;
            }
            if(phase==Phase.Driving)
            {
                if((Keyboard.current?.tabKey.wasPressedThisFrame??false)||
                   (Gamepad.current?.selectButton.wasPressedThisFrame??false))ToggleTownMap();
                int area=city.RealMap==null?TownAreaIndex:city.RealMap.European?1:0;
                if(area==townMusicArea)townTrackHold=0;
                else if((townTrackHold+=dt)>.90f)
                {
                    townMusicArea=area;
                    sound.SelectScore(CityWorld.TownTracks[area]);
                    townTrackHold=0;
                }
            }
            Target nearest=null;
            float distance=float.PositiveInfinity;
            foreach(var site in city.TownLandmarks)
            {
                if(site.Broken||site.Tier>driving.CityGrade&&nearest!=null&&nearest.Tier<=driving.CityGrade)continue;
                float offset=(site.Position-driving.Position).sqrMagnitude;
                if(nearest==null||site.Tier<=driving.CityGrade&&nearest.Tier>driving.CityGrade||offset<distance)
                {
                    nearest=site;
                    distance=offset;
                }
            }
            screens.TownHud(driving,view,nearest,townDestroyedLandmarks,city.TownLandmarks,
                (city.RealMap==null?TownPower:RealTownPower)[driving.CityGrade-1],townMap&&phase!=Phase.LiveUpgrade,townOrder);
            screens.PursuitHud(pursuit,townLoadout,driving.Tick);
        }

        private string TownHint()
        {
            if(Time.unscaledTime<drivingHelpUntil)return drivingHelp;
            if(townShowcase)return "港湾クレーン試験　／　P・Y　同じ走行を再生";
            if(driving.Tick<420)return "WASD／左スティック　操舵　／　Space／RT　長押しでダッシュ";
            if(driving.CityGrade==1)return "小物を壊せば最初の改造　／　Tab・View　街の地図";
            if(orderApproach.enabled)
                return "路面の矢印に沿って助走し、刃が光ってから当てる";
            if(townOrder is {Authorized:false,ChainReady:false} waiting&&driving.Tick%2100<370)
                return waiting.Plan.BuildingGoal>0&&waiting.BuildingsInBest==0?
                    "建物を巻き込む連鎖を狙う　／　衝突後にダッシュを離すと瓦礫が先に当たる":
                    "刃が光ってから列の先頭に当て、ダッシュを離して瓦礫を先に飛ばす";
            return "";
        }

        private void UpdateOrderApproach()
        {
            orderApproach.enabled=false;
            if(!townMode||phase!=Phase.Driving||townOrder is not {Authorized:true} active||active.Plan.Target.Broken)return;
            var plan=active.Plan;
            if(plan.Heading.sqrMagnitude<.1f||(plan.RunUp-driving.Position).sqrMagnitude>72*72)return;
            var side=Driving.Rotate(plan.Heading,90);
            Vector2 tip=plan.RunUp+plan.Heading*8.5f;
            Vector2 feather=tip-plan.Heading*2.0f;
            orderApproach.enabled=true;
            orderApproach.SetPosition(0,CityWorld.XYZ(plan.RunUp,.18f));
            orderApproach.SetPosition(1,CityWorld.XYZ(tip,.18f));
            orderApproach.SetPosition(2,CityWorld.XYZ(feather+side*.85f,.18f));
            orderApproach.SetPosition(3,CityWorld.XYZ(tip,.18f));
            orderApproach.SetPosition(4,CityWorld.XYZ(feather-side*.85f,.18f));
        }

        private void OnTownHit(Impact hit)
        {
            if(townLoadout!=null)
                TownScrap+=pursuit?.RegisterDemolition(hit,driving)??TownOrderPlan.Salvage(hit.Target);
            city.LeaveRubble(hit.Target);
            if(hit.Target.IsLandmark)
            {
                townDestroyedLandmarks++;
                effects.Landmark(hit.Target,hit.Velocity,driving.CityGrade);
                sound.Landmark();
                Announce(hit.Target.LandmarkName+"　崩壊",2.03f);
            }
            if(townOrder is {Result:OrderResult.Running} order)
            {
                bool ready=order.ChainReady,authorized=order.Authorized;
                order.Observe(hit,driving);
                if(order.Result==OrderResult.Running)
                {
                    if(!authorized&&order.Authorized)AnnounceAuthorization();
                    else if(!ready&&order.ChainReady)
                    {
                        sound.Signal(Cue.Commission,0);
                        Announce("連鎖ノルマ達成",1.75f);
                    }
                }
            }
        }

        private bool OfferTownParts()
        {
            if(upgradeAvailable||!CanAffordTownPart)return false;
            bool armorNeeded=pursuit is {Active:true}&&
                (pursuit.Health*3<=pursuit.MaxHealth*2||townLoadout.InstalledCount==3&&townLoadout.Rank(TownItem.Armor)==0);
            townLoadout.Offer(upgrades,armorNeeded);
            upgradeAvailable=true;
            townUpgradeAnnounced=false;
            PauseForUpgrade();
            return true;
        }

        private void AdvanceTownUpgrade()
        {
            if(!CanAffordTownPart)return;
            if(BetweenCombos&&pursuit?.SalvoPending!=true)
            {
                OfferTownParts();
                return;
            }
            if(townUpgradeAnnounced)return;
            townUpgradeAnnounced=true;
            sound.UpgradeQueued();
        }

        private void InstallTownPart(int index)
        {
            if(townLoadout==null||index>=townLoadout.ChoiceCount)return;
            var item=townLoadout.Choices[index];
            int oldGrade=driving.CityGrade,grade=Mathf.Min(6,oldGrade+1);
            townLoadout.Install(item,grade,TownScrapGoal);
            int rank=townLoadout.Rank(item);
            driving.Install(TownLoadout.Emblem(item));
            if(item==TownItem.Coil&&rank>=3)driving.Install(Mods.Amplify);
            if(item==TownItem.Magnet)driving.Install(Mods.Sweep);
            if(item==TownItem.Reserve&&rank>1)driving.AddFuelCapacity(TownLoadout.FuelBonus(rank));
            if(item==TownItem.Armor)pursuit.AddArmor(rank);
            driving.SetCityGrade(grade,0);
            upgradeAvailable=false;
            effects.Install(driving.Position,driving.Direction,TownLoadout.ColorOf(item));
            if(grade!=oldGrade)effects.TownGrowth(driving.Position,grade);
            string title=TownLoadout.Name(item)+"　LV."+rank;
            if(rank is 5 or TownLoadout.MaxRank)
            {
                effects.ArmamentEvolution(driving.Position,TownLoadout.ColorOf(item),rank);
                sound.Armament(Cue.Evolution,rank,0);
                Announce(title+"　"+(rank==TownLoadout.MaxRank?"最大強化":"段階強化"),2.05f);
            }
            else
            {
                sound.Signal(Cue.Install,0);
                Announce(grade!=oldGrade?title+" ／ 解体力 "+grade:title,1.65f);
            }
            if(townOrder is {Authorized:false} order)
            {
                order.CheckAuthorization(grade);
                if(order.Authorized)AnnounceAuthorization();
            }
            if(!OfferTownParts())ResumeLiveUpgrade();
        }

        private void AnnounceAuthorization()
        {
            sound.Signal(Cue.Commission,0);
            Announce("指定対象の解体許可",2.1f);
        }

        private void AdvanceTownOrder()
        {
            bool disabled=pursuit is {Active:true,Health:0};
            if(townOrder is {Result:OrderResult.Running})
            {
                if(disabled)townOrder.Finish(OrderResult.Disabled,driving.Tick);
                else if(driving.Tick>=townOrder.Plan.Seconds*60)townOrder.Finish(OrderResult.Late,driving.Tick);
            }
            if(!disabled&&townOrder?.Result is not (OrderResult.Cleared or OrderResult.Late))return;
            pursuit?.SettleSalvo(driving.Tick,driving.Position,true);
            Announce(townOrder?.Result==OrderResult.Cleared?"解体指令　完了":disabled?"車体大破　走行不能":"作業時間終了",1.50f);
            orderFinishUntil=Time.unscaledTime+1.36f;
            BeginSettlement();
        }

        private void AdvanceTownPressure(Vector2 before)
        {
            if(city.BumpWalkers(driving,before,out Vector2 contact))
            {
                effects.StreetBump(contact,driving.Power);
                float pan=(view.WorldToViewportPoint(CityWorld.XYZ(contact)).x-.5f)*1.25f;
                sound.Signal(Cue.StreetBump,pan);
            }
            if(townOrder is {Result:not OrderResult.Running})return;
            if(pursuit?.Active!=true)return;
            int scrap=pursuit.Advance(driving,before,townLoadout);
            if(scrap<=0)return;
            TownScrap+=scrap;
        }

        private void OnMachineSalvo(int count,Vector2 at)
        {
            int points=75*count*count;
            driving.AddSalvoScore(points);
            effects.MachineSalvo(at,count);
            if(count>=16&&!screens.ShowingComboPayout&&driving.ComboBuildings==0&&driving.Tick>=nextSalvoFlash)
            {
                nextSalvoFlash=driving.Tick+84;
                screens.ScreenBurst(view.WorldToViewportPoint(CityWorld.XYZ(at)),Mathf.Min(.82f,.29f+count*.015f),count>=32,true);
            }
            sound.Armament(Cue.Salvo,count,0);
            if(!screens.ShowingComboPayout)Announce($"{count}機 一掃　＋{points:N0}",count>=16?1.45f:.95f);
        }

        public void SettleTown()
        {
            if(townMode&&phase is Phase.Driving or Phase.Pause)
            {
                townOrder?.Finish(OrderResult.Abandoned,driving.Tick);
                pursuit?.SettleSalvo(driving.Tick,driving.Position,true);
                orderFinishUntil=0;
                screens.Play();
                BeginSettlement();
            }
        }

        public void ContinueTown()
        {
            if(!townMode||phase!=Phase.Result||townOrder==null&&pursuit is not {Active:true,Health:0})return;
            townOrder?.ReleaseTarget();
            townOrder=null;
            pursuit?.Stop();
            orderFinishUntil=0;
            phase=Phase.Driving;
            held=false;move=Vector2.zero;
            notice="";
            screens.ClearPopups();
            screens.Play();
            AdvanceTownUpgrade();
        }

        private void EndTown()
        {
            phase=Phase.Result;
            marker.enabled=false;
            sound.StopEffects();
            string record=city.RealMap==null?TownRecord:"osm_best_v1_"+city.RealMap.Key;
            int best=PlayerPrefs.GetInt(record);
            if(!townShowcase)
            {
                best=Mathf.Max(best,driving.Score);
                PlayerPrefs.SetInt(record,best);
                PlayerPrefs.Save();
            }
            int bestTime=0;
            if(townOrder!=null)
            {
                string timeKey="town_order_time_v1_"+(city.RealMap?.Key??"shiomi");
                bestTime=PlayerPrefs.GetInt(timeKey);
                if(townOrder.Result==OrderResult.Cleared)
                {
                    if(bestTime==0||townOrder.EndTick<bestTime)
                    {
                        bestTime=townOrder.EndTick;
                        PlayerPrefs.SetInt(timeKey,bestTime);
                        PlayerPrefs.Save();
                    }
                    sound.Signal(Cue.OrderClear,0);
                }
                else if(townOrder.Result is OrderResult.Late or OrderResult.Disabled)sound.Signal(Cue.OrderLate,0);
            }
            screens.TownResult(driving,best,townDestroyedLandmarks,city.TownLandmarks.Count,townOrder,bestTime,pursuit);
        }
    }
}
