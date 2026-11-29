using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace WreckRewind
{
    public sealed partial class Game : MonoBehaviour
    {
        private enum Phase { Main, Map, Select, Ready, Driving, Settling, LiveUpgrade, Upgrade, Rewind, Pause, Result, PatrolTransfer }
        private static readonly Mods[][] UpgradePool={
            new[]{Mods.Sweep,Mods.Tank},new[]{Mods.Wide,Mods.Fork},new[]{Mods.Steer,Mods.Restart}
        };
        internal static readonly Mods[] FinalUpgrades={Mods.Reclaim,Mods.Amplify,Mods.Spread};
        private readonly Mods[] offers=new Mods[3];
        private readonly int[] roundScores=new int[3],roundQuotas=new int[3];
        private CityWorld city;
        private Driving driving;
        private Screens screens;
        private Soundtrack sound;
        private StreetEffects effects;
        private Material cityMaterial, lightMaterial;
        private UniversalRenderPipelineAsset streetShadowAsset;
        private float originalShadowDistance;
        private int originalShadowResolution;
        private Camera view;
        private LineRenderer marker,commissionMarker,orderApproach;
        private Commission commission;
        private PatrolRun patrol;
        private OpeningGuide opening;
        private readonly LineRenderer[] carrierGuides=new LineRenderer[3];
        private MaterialPropertyBlock beamTint;
        private static readonly int TintId=Shader.PropertyToID("_Tint");
        private VolumeProfile look;
        private Bloom bloom;
        private ColorAdjustments grade;
        private Vector3 follow;
        private readonly CascadeFraming framing=new();
        private Phase phase, beforePause;
        private int district, contract, heat, total, maxCombo, maxBuildings, seed, replayTicks, settleUntil;
        private int impactStopTicks;
        private int upgradeOpenedFrame;
        private ComboPayout pendingPayout;
        private float payoutIn, payoutSpotlight;
        private bool BetweenCombos=>driving.Combo==0&&driving.Carriers.Count==0&&payoutIn<=0&&payoutSpotlight<=0;
        private Target announcedBuilding;
        private bool settlementClosed;
        private float phaseSeconds, noticeTime, drivingHelpUntil;
        private string notice="";
        private string drivingHelp="";
        private bool lab, finalLab, crt, reduced, held, upgradeAvailable, upgradeTaken, openingGuideDone;
        private Vector2 move;
        private Mods installed,shownModEffects;
        private System.Random upgrades;
        public int CityIndex => district;
        public bool Muted => sound.Mute;
        public float MusicLevel => sound.MusicVolume;
        public float EffectsLevel => sound.EffectsVolume;
        public bool Scanlines => crt;
        public bool ReducedEffects => reduced;
        internal int PatrolIndex=>patrol?.Index??-1;
        internal PatrolStop? UpcomingPatrolStop=>patrol!=null&&!patrol.Last?PatrolRun.Stops[patrol.Index+1]:null;
        internal Mods PatrolLoan=>patrol?.Loan??Mods.None;
        private bool HasUpgradeChoice=>townMode?driving.CityGrade<6:patrol!=null?!patrol.Last:heat<3;
        private bool PatrolCondition=>patrol==null||patrol.Current.Satisfied(driving,commission);
        private bool Qualified=>driving.Score>=driving.Quota&&PatrolCondition;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var active=SceneManager.GetActiveScene();
            foreach(var go in active.GetRootGameObjects()) go.SetActive(false);
            new GameObject("Wreck Rewind").AddComponent<Game>();
        }

        private void Awake()
        {
            Application.runInBackground=true;
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=1;
            Time.fixedDeltaTime=1f/60f;
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            RenderSettings.fog=false;
            var camera=new GameObject("Street camera",typeof(Camera),typeof(AudioListener),typeof(OutputCeiling));
            camera.transform.SetParent(transform,false);
            view=camera.GetComponent<Camera>();
            view.orthographic=true;view.orthographicSize=25.5f;view.nearClipPlane=.18f;view.farClipPlane=164;
            view.backgroundColor=new Color32(27,35,53,255);view.clearFlags=CameraClearFlags.SolidColor;
            view.allowHDR=true;
            view.transform.rotation=Quaternion.Euler(47,45,0);
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            look=ScriptableObject.CreateInstance<VolumeProfile>();
            bloom=look.Add<Bloom>(true);
            bloom.intensity.Override(.72f);bloom.threshold.Override(1.05f);bloom.scatter.Override(.61f);
            var vignette=look.Add<Vignette>(true);
            vignette.color.Override(new Color(.19f,.23f,.31f));
            vignette.intensity.Override(.17f);vignette.smoothness.Override(.39f);
            grade=look.Add<ColorAdjustments>(true);
            grade.contrast.Override(6);grade.saturation.Override(2);
            grade.postExposure.Override(0);
            volume.sharedProfile=look;

            cityMaterial=new Material(Resources.Load<Shader>("City")) {name="Midnight streets"};
            lightMaterial=new Material(Resources.Load<Shader>("Light")) {name="Arcade light"};
            beamTint=new MaterialPropertyBlock();
            sound=new Soundtrack(gameObject) {
                Mute=PlayerPrefs.GetInt("sound",1)==0,
                MusicVolume=PlayerPrefs.GetFloat("music-level",PlayerPrefs.GetInt("music",1)==0?0:.7f),
                EffectsVolume=PlayerPrefs.GetFloat("effects-level",.8f)
            };
            crt=PlayerPrefs.GetInt("crt",1)!=0;
            reduced=PlayerPrefs.GetInt("reduce",0)!=0;
            openingGuideDone=PlayerPrefs.GetInt("opening-guide-complete",0)!=0;
            ApplyBloomQuality();
            screens=new Screens(this);

            marker=Guide("Approach cue",.12f);
            commissionMarker=Guide("Commission canopy mark",.25f);
            orderApproach=Guide("Assigned site run-up",.18f);
            orderApproach.positionCount=5;
            orderApproach.startColor=orderApproach.endColor=new Color(1.48f,1.05f,.24f,.84f);
            commissionMarker.positionCount=3;
            commissionMarker.startColor=commissionMarker.endColor=new Color(1.55f,.72f,.40f,.89f);
            opening=new OpeningGuide(transform,lightMaterial);
            carrierGuides[0]=Guide("Fragment trajectory",.098f);
            carrierGuides[1]=Guide("Split trajectory",.16f);
            carrierGuides[2]=Guide("Second split trajectory",.16f);

            BuildCity(0,0,false,true);
            ViewCar(1,true);
            ShowMain();
            string[] args=Environment.GetCommandLineArgs();
            bool cascade=Array.IndexOf(args,"-cascadelab")>=0;
            if(cascade||Array.IndexOf(args,"-feellab")>=0) StartLab(cascade);
            if(Array.IndexOf(args,"-replaylab")>=0) ReplayLab();
        }

        private LineRenderer Guide(string title,float width)
        {
            var guide=new GameObject(title);
            guide.transform.SetParent(transform,false);
            var line=guide.AddComponent<LineRenderer>();
            line.sharedMaterial=lightMaterial;line.alignment=LineAlignment.View;
            line.shadowCastingMode=ShadowCastingMode.Off;line.widthMultiplier=width;line.enabled=false;
            return line;
        }

        public int Best(int map,int rule)=>PlayerPrefs.GetInt("upgrade_score_"+map+"_"+rule,0);
        public int TrialBest(int map,int rule)=>Mathf.Max(PlayerPrefs.GetInt("score_"+map+"_"+rule,0),
            PlayerPrefs.GetInt("night_score_"+map+"_"+rule,0));
        public bool Cleared(int map,int rule)=>PlayerPrefs.GetInt("night_clear_"+map+"_"+rule,0)>0;
        public bool CommissionCleared(int map,int rule)=>PlayerPrefs.GetInt("commission_clear_"+map+"_"+rule,0)>0;
        private int Clears()
        {
            int count=0;
            for(int d=0;d<District.All.Length;d++)for(int c=0;c<Contract.All.Length;c++) if(Cleared(d,c))count++;
            return count;
        }
        private void Record(bool won)
        {
            PlayerPrefs.SetInt("upgrade_score_"+district+"_"+contract,Mathf.Max(total,Best(district,contract)));
            if(won) PlayerPrefs.SetInt("night_clear_"+district+"_"+contract,1);
            if(won&&commission?.Achieved==true)PlayerPrefs.SetInt("commission_clear_"+district+"_"+contract,1);
            PlayerPrefs.Save();
        }

        public void ShowMain()
        {
            CancelMapLoad();
            pursuit?.Stop();
            townMode=false;
            patrol=null;
            marker.enabled=false;phase=Phase.Main;
            opening.Hide();
            sound.StopEffects();
            sound.SelectScore(null);
            screens.Main(district,contract,Clears());
        }
        public void ShowSelect()
        {
            townMode=false;
            patrol=null;
            marker.enabled=false;phase=Phase.Select;
            opening.Hide();
            sound.StopEffects();sound.SelectScore(null);screens.Tapes(district,contract);
        }
        public void SelectDistrict(int value,bool keyboardShortcut=false)
        {
            district=Mathf.Clamp(value,0,District.All.Length-1);
            sound.Signal(Cue.Click,0);
            screens.Tapes(district,contract,keyboardShortcut?null:true);
        }
        public void SelectContract(int value,bool keyboardShortcut=false)
        {
            contract=Mathf.Clamp(value,0,Contract.All.Length-1);
            sound.Signal(Cue.Click,0);
            screens.Tapes(district,contract,keyboardShortcut?null:false);
        }
        public void ToggleSound()
        {
            sound.Mute=!sound.Mute;
            PlayerPrefs.SetInt("sound",Muted?0:1);PlayerPrefs.Save();
            if(Muted) sound.StopEffects(); else sound.Signal(Cue.Click,0);
            if(phase==Phase.Main) screens.Main(district,contract,Clears());
            if(phase==Phase.Select) screens.Tapes(district,contract);
            if(phase==Phase.Pause) screens.Pause();
        }
        public void SetLevel(bool music,float level)
        {
            if(music) sound.MusicVolume=level;
            else sound.EffectsVolume=level;
            PlayerPrefs.SetFloat(music?"music-level":"effects-level",level);
        }
        public void ToggleScanlines()
        {
            crt=!crt;
            PlayerPrefs.SetInt("crt",crt?1:0);
            Announce(crt?"走査線あり":"走査線なし",1.2f);
        }
        public void ToggleEffectsMode()
        {
            reduced=!reduced;
            effects.Reduced=reduced;
            ApplyBloomQuality();
            PlayerPrefs.SetInt("reduce",reduced?1:0);
            Announce(reduced?"演出を軽くしました":"通常の演出に戻しました",1.2f);
        }

        private void ApplyBloomQuality()
        {
            bloom.downscale.Override(reduced?BloomDownscaleMode.Quarter:BloomDownscaleMode.Half);
            bloom.maxIterations.Override(reduced?4:6);
        }

        public void PlaySelected()
        {
            patrol=null;
            lab=finalLab=false;
            seed=Environment.TickCount;
            upgrades=new System.Random(seed);
            installed=Mods.None;heat=1;total=maxCombo=maxBuildings=0;
            shownModEffects=Mods.None;
            Array.Clear(roundScores,0,roundScores.Length);
            Array.Clear(roundQuotas,0,roundQuotas.Length);
            BuildCity(district,contract,false);
            sound.SelectScore(city.District.Map);
            StartHeat();
        }
        public void StartLab(bool final)
        {
            townMode=false;
            patrol=null;
            lab=true;finalLab=final;
            installed=Mods.None;heat=final?3:1;total=maxCombo=maxBuildings=0;
            shownModEffects=Mods.None;
            upgrades=new System.Random(1996);
            district=0;contract=0;
            BuildCity(district,contract,true);
            sound.SelectScore(city.District.Map);
            StartHeat();
        }

        public void StartPatrol()
        {
            if(phase!=Phase.Main&&phase!=Phase.Result)return;
            townMode=false;
            patrol=PatrolRun.Load()??new PatrolRun{Seed=Environment.TickCount};
            patrol.Save();
            LoadPatrolStop();
        }

        public void NextPatrolStop()
        {
            if(phase==Phase.PatrolTransfer&&patrol!=null)LoadPatrolStop();
        }

        private void LoadPatrolStop()
        {
            lab=finalLab=false;
            PatrolStop stop=patrol.Current;
            district=stop.District;contract=stop.Contract;heat=stop.Power;
            installed=patrol.Installed;shownModEffects=Mods.None;
            BuildCity(district,contract,false);
            sound.SelectScore(city.District.Map);
            StartHeat();
        }

        public void ReplayLab()
        {
            if (!lab || (phase!=Phase.Driving && phase!=Phase.Ready)) return;
            shownModEffects=Mods.None;
            StartHeat();
            replayTicks=finalLab?195:180;
        }

        public void SelectFinalTest(int index)
        {
            if(!finalLab||(phase!=Phase.Ready&&phase!=Phase.Driving)||index<0||index>FinalUpgrades.Length)return;
            installed=index==0?Mods.None:FinalUpgrades[index-1];
            shownModEffects=Mods.None;
            StartHeat();
            sound.Signal(Cue.Install,0);
        }
        private void BuildCity(int selected,int rule,bool isLab,bool openTown=false,RealCity realMap=null)
        {
            var replacement=new CityWorld(District.All[selected],rule,isLab,cityMaterial,lightMaterial,openTown,realMap);
            UseCity(replacement,selected,rule,isLab,openTown);
        }

        private void UseCity(CityWorld replacement,int selected,int rule,bool isLab,bool openTown)
        {
            Light currentSun=RenderSettings.sun;
            pursuit?.Dispose();
            pursuit=null;
            effects?.Dispose();
            city?.Dispose();
            sound?.StopEffects();
            city=replacement;
            city.Root.SetActive(true);
            SetStreetLight(replacement.StreetSun,currentSun);
            commission=openTown||isLab||rule==0&&city.CommissionStore==null?null:new Commission(rule,selected,city.CommissionStore);
            driving=new Driving(city.Targets);
            if(city.RealMap!=null)
            {
                driving.RoadPassable=city.IsRealRoadPassable;
                driving.SlideAlongBank=city.SlideAlongBank;
            }
            effects=new StreetEffects(city.Root.transform,city,cityMaterial,lightMaterial) {Reduced=reduced};
            driving.Hit+=OnHit;driving.Signal+=OnSignal;driving.ModApplied+=OnModApplied;
            driving.ComboSettled+=OnComboSettled;
            driving.Reset(1,Mods.None,Contract.All[rule],city.Start,city.Heading);
        }
        private void StartHeat()
        {
            city.Restore(heat);effects.Clear();sound.StopEffects();screens.ClearPopups();marker.enabled=false;
            framing.Clear();
            ClearComboPayout();
            driving.Reset(heat,installed|(patrol?.Loan??Mods.None),Contract.All[contract],finalLab?city.DemoStart:city.Start,city.Heading,
                patrol!=null?patrol.Current.Quota:lab?finalLab?35000:1600:null);
            notice="";noticeTime=0;replayTicks=0;drivingHelpUntil=0;
            upgradeAvailable=upgradeTaken=false;
            screens.ClearModFeedback();
            screens.SetCommission(patrol==null?commission:null,heat);
            screens.FinalTestOptions(finalLab,installed);
            opening.Begin(city,view,heat==1&&(lab||!openingGuideDone),lab);
            held=false;move=Vector2.zero;phase=Phase.Ready;phaseSeconds=lab?.49f:.66f;
            screens.Play();
            ViewCar(1,true);
        }
        public void TogglePause()
        {
            if(phase==Phase.Pause)
            {
                PlayerPrefs.Save();
                phase=beforePause;screens.Play();
            }
            else if(phase==Phase.Driving||phase==Phase.Ready)
            {
                beforePause=phase;phase=Phase.Pause;marker.enabled=false;
                sound.StopEffects();screens.Pause();
            }
        }
        private void EndHeat()
        {
            if(townMode){EndTown();return;}
            if(patrol!=null){EndPatrolStop();return;}
            roundScores[heat-1]=driving.Score;
            roundQuotas[heat-1]=driving.Quota;
            total+=driving.Score;maxCombo=Mathf.Max(maxCombo,driving.BestCombo);
            maxBuildings=Mathf.Max(maxBuildings,driving.BestBuildings);
            marker.enabled=false;
            bool qualified=driving.Score>=driving.Quota;
            if(qualified&&heat<3)
            {
                if (upgradeTaken) { BeginRewind(); return; }
                PrepareOffers();
                phase=Phase.Upgrade;
                screens.Upgrade(offers,heat,CommissionModification());
            }
            else
            {
                phase=Phase.Result;Record(qualified);
                screens.Result(qualified,heat,total,maxCombo,maxBuildings,installed,roundScores,roundQuotas,driving.MainDelay,commission,driving.CompletedSites);
            }
        }

        private void EndPatrolStop()
        {
            if(Qualified&&HasUpgradeChoice)
            {
                if(upgradeTaken){AdvancePatrol();return;}
                PrepareOffers();
                phase=Phase.Upgrade;
                screens.Upgrade(offers,heat,CommissionModification());
                return;
            }
            patrol.Finish(driving.Score,installed,Qualified);
            phase=Phase.Result;
            sound.StopEffects();
            if(Qualified)sound.Signal(Cue.SiteLink,0);
            screens.PatrolReport(patrol,driving.Score,Qualified?1:-1,PatrolCondition);
        }

        private void AdvancePatrol()
        {
            patrol.Advance(driving.Score,installed);
            phase=Phase.PatrolTransfer;
            sound.StopEffects();sound.Signal(Cue.Install,0);
            screens.PatrolReport(patrol,driving.Score,0,true);
        }

        public void Pick(int index)
        {
            bool atRoundEnd=phase==Phase.Upgrade;
            if ((!atRoundEnd&&(phase!=Phase.LiveUpgrade||Time.frameCount==upgradeOpenedFrame)) || !upgradeAvailable || upgradeTaken ||
                index<0 || index>=offers.Length) return;
            if(townMode){InstallTownPart(index);return;}
            Mods mod=offers[index];
            installed|=mod;
            driving.Install(mod);
            upgradeTaken=true;
            if (atRoundEnd)
            {
                if(patrol!=null)AdvancePatrol();else BeginRewind();
                return;
            }
            ResumeLiveUpgrade();
            sound.Signal(Cue.Install,0);
            effects.Install(driving.Position,driving.Direction,ModColor(mod));
            screens.ModFeedback(mod,"装着済み",ModText(mod));
        }

        private void PauseForUpgrade()
        {
            if(phase==Phase.Driving)
            {
                ViewCar(0,false);
                screens.CloseComboPayout();
                sound.UpgradeOpen();
            }
            phase=Phase.LiveUpgrade;
            upgradeOpenedFrame=Time.frameCount;
            if(townMode)screens.TownUpgrade(townLoadout,driving.CityGrade<6);
            else screens.LiveUpgrade(offers,CommissionModification());
        }

        private void ResumeLiveUpgrade()
        {
            phase=Phase.Driving;
            screens.Play();
            ReadDrivingControls(Keyboard.current,Gamepad.current);
        }

        private void PrepareOffers()
        {
            if (upgradeAvailable) return;
            upgradeAvailable=true;
            if(patrol!=null){patrol.Offers(offers);return;}
            if(heat==2)
            {
                Array.Copy(FinalUpgrades,offers,offers.Length);
                return;
            }
            for (int i=0;i<UpgradePool.Length;i++)
            {
                var pair=UpgradePool[i];
                int index=upgrades.Next(2);
                if ((installed&pair[index])!=0) index=1-index;
                offers[i]=pair[index];
            }
            if(lab&&(installed&Mods.Fork)==0)offers[1]=Mods.Fork;
        }

        private Mods CommissionModification()=>patrol!=null?patrol.Suggested:heat!=2?Mods.None:contract==1?Mods.Spread:contract==2?Mods.Reclaim:Mods.None;

        private void BeginRewind()
        {
            phase=Phase.Rewind;phaseSeconds=.82f;screens.Play();
            sound.StopEffects();sound.Signal(Cue.Rewind,0);
        }

        private void BeginSettlement()
        {
            phase=Phase.Settling;
            settlementClosed=false;
            settleUntil=driving.Tick+204;
        }

        internal static string ModName(Mods mod)=>mod switch {
            Mods.Sweep=>"燃料回収器",Mods.Tank=>"予備タンク",Mods.Wide=>"幅広ブレード",
            Mods.Fork=>"分岐射出",Mods.Steer=>"旋回強化",Mods.Restart=>"早期再点火",
            Mods.Reclaim=>"破片回収",Mods.Amplify=>"連鎖増幅",Mods.Spread=>"瓦礫拡散",_=>"標準"};
        internal static string ModText(Mods mod)=>mod switch {
            Mods.Sweep=>"小物への直撃で燃料 ＋3",Mods.Tank=>"燃料の容量・残量 ＋25",
            Mods.Wide=>"ダッシュ時の刃幅 ＋30％",Mods.Fork=>"自販機などから右にも破片を飛ばす",
            Mods.Steer=>"ダッシュ時の旋回速度 ＋30％",Mods.Restart=>"燃料が尽きても走れば0.7秒で再点火",
            Mods.Reclaim=>"同じダッシュ中の飛散物から追加補給",
            Mods.Amplify=>"同じ連鎖の３棟目から建物得点 ×2〜4",
            Mods.Spread=>"連鎖の最初の建物から左右へ破片",_=>"同じ突入を改造なしで比較"};

        internal static Color ModColor(Mods mod)=>mod switch {
            Mods.Sweep or Mods.Tank or Mods.Reclaim=>Screens.Cyan,
            Mods.Wide or Mods.Fork or Mods.Amplify=>Screens.Gold,
            Mods.None=>Screens.Cream,_=>Screens.Pink};

        private void OnModApplied(Mods mod,float amount)
        {
            if(phase!=Phase.Driving||(shownModEffects&mod)!=0)return;
            shownModEffects|=mod;
            string proof=mod switch {
                Mods.Sweep=>$"衝突で燃料 ＋{amount:0.#}",
                Mods.Wide=>"ダッシュで刃幅が ＋30％",
                Mods.Fork=>"右側にも破片を射出",
                Mods.Steer=>"ダッシュ中の旋回を加速",
                Mods.Restart=>"燃料15まで回復　ダッシュ可能",
                Mods.Reclaim=>$"着弾で燃料 ＋{amount:0.#}",
                Mods.Amplify=>$"最初の建物得点の増幅 ×{amount:0}",
                Mods.Spread=>"建物から左右に破片を射出",
                _=>ModText(mod)
            };
            screens.ModFeedback(mod,"効果発動",proof);
        }

        private void FixedUpdate()
        {
            if((phase is Phase.Driving or Phase.Settling)&&impactStopTicks>0)
            {
                impactStopTicks--;
                return;
            }
            if(phase==Phase.Driving)
            {
                if(!townMode||!townShowcase)
                    city.AdvanceRealLife(driving.Position,Time.fixedDeltaTime,driving.Direction*driving.Speed);
                bool playback=replayTicks>0;
                Vector2 before=driving.Position;
                driving.Step(playback?city.Heading:move,playback||held,true);
                if(playback&&--replayTicks==0)Announce("ここから運転できます",1.25f);
                if(townMode)
                {
                    AdvanceTownPressure(before);
                    AdvanceTownOrder();
                    if(phase==Phase.Driving)AdvanceTownUpgrade();
                }
                else if(!lab&&driving.Tick>=3600)BeginSettlement();
                else if(upgradeAvailable&&!upgradeTaken&&BetweenCombos)PauseForUpgrade();
            }
            else if(phase==Phase.Settling)
            {
                if(!settlementClosed)
                {
                    city.AdvanceRealLife(driving.Position,Time.fixedDeltaTime);
                    driving.Step(Vector2.zero,false,false);
                    if(driving.Carriers.Count!=0&&driving.Tick<settleUntil)return;
                    settlementClosed=true;
                    driving.SettleCombo();
                }
                if(!screens.ShowingComboPayout&&(!townMode||Time.unscaledTime>=orderFinishUntil))EndHeat();
            }
        }

        private void Update()
        {
            ReadInput();
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            bool frozen=phase is Phase.Pause or Phase.LiveUpgrade;
            if(!frozen&&noticeTime>0){noticeTime-=dt;if(noticeTime<=0)notice="";}
            if(phase==Phase.Ready)
            {
                phaseSeconds-=dt;
                if(phaseSeconds<=0){phase=Phase.Driving;Announce(lab?"試走開始":"作業開始",.54f);sound.Signal(Cue.Click,0);}
            }
            else if(phase==Phase.Rewind)
            {
                phaseSeconds-=dt;
                if(phaseSeconds<.40f) city.Restore(heat+1);
                if(phaseSeconds<=0){heat++;StartHeat();}
            }
            if(!frozen)
            {
                city.ShowRubble();
                if(phase!=Phase.Main&&phase!=Phase.Map&&phase!=Phase.Select&&phase!=Phase.Result&&phase!=Phase.Upgrade&&phase!=Phase.PatrolTransfer)
                {
                    effects.Update(dt,driving,phase==Phase.Rewind,view.transform.rotation);
                    effects.Car(driving);
                    ViewCar(dt,false);
                }
            }
            if(phase is Phase.Main or Phase.Map or Phase.Select or Phase.Result or Phase.Upgrade or Phase.PatrolTransfer)
                city.ClearStreetSight();
            if(phase is Phase.Driving or Phase.Settling)AdvanceComboPayout(dt);
            float glow=reduced||phase is Phase.Main or Phase.Map or Phase.Select or Phase.Result?
                0:effects.ComboGlow;
            bloom.intensity.value=.72f+glow*.86f;
            grade.postExposure.value=glow*.15f;
            grade.saturation.value=2+glow*9;
            foreach(var guide in carrierGuides)guide.enabled=false;
            if(phase==Phase.Driving) Preview();
            else marker.enabled=false;
            UpdateCommissionMarker();
            UpdateOrderApproach();
            screens.PatrolCondition(patrol,PatrolCondition,commission);
            screens.SiteProgress(city,driving,view,!lab&&heat==3&&
                (phase==Phase.Ready||phase==Phase.Driving||phase==Phase.Settling||phase==Phase.Pause),
                patrol?.Current.Goal==PatrolGoal.North);
            sound.Move(driving.Speed,driving.Dash,driving.Power,phase==Phase.Driving||phase==Phase.Settling,
                frozen||phase==Phase.Rewind,driving.Combo);
            string message=phase==Phase.Ready ? (lab ? (finalLab?"五棟連鎖試験":"操作試験") :
                patrol!=null?"巡回勤務　現場 "+(patrol.Index+1):"第"+heat+"ラウンド") : notice;
            if(phase==Phase.Rewind) message="巻き戻し";
            string openingHint=opening.Update(city,driving,phase==Phase.Driving);
            if(phase==Phase.Driving&&opening.Completed&&!openingGuideDone)
            {
                openingGuideDone=true;
                PlayerPrefs.SetInt("opening-guide-complete",1);
            }
            UpdateTown(dt);
            screens.Update(driving,view,frozen?0:dt,phase==Phase.Driving,lab,finalLab,
                           phase==Phase.Settling,message,effects.Flash,phase==Phase.Rewind?phaseSeconds:0,crt,
                           HasUpgradeChoice&&!upgradeTaken,DrivingHint(openingHint));
        }

        private string DrivingHint(string openingHint)
        {
            if(phase!=Phase.Driving)return "";
            if(townMode)return TownHint();
            if(openingHint.Length>0)return openingHint;
            if(driving.ContactObstruction!=Obstruction.None)return ContactHint(driving.ContactObstruction);
            if(Time.unscaledTime<drivingHelpUntil)return drivingHelp;
            if(patrol!=null&&driving.Score>=driving.Quota&&!PatrolCondition)
                return "目標点に到達　現場条件を達成して精算";
            if(city.Survey!=null&&driving.Tick<1800&&
                Vector2.Distance(driving.Position,city.To(city.Survey.Entrance))<12f)
                return city.Survey.Hint;
            if(!lab&&heat==1&&driving.Tick<1100&&
                Vector2.Distance(driving.Position,city.To(city.Plan.Junction))<24f)
                return "黄色い矢印は解体口　青緑は補給線　曲がる手前でダッシュを離す";
            return "";
        }

        private void ReadInput()
        {
            var key=Keyboard.current;
            var pad=Gamepad.current;
            if(phase==Phase.Map)
            {
                if((key?.escapeKey.wasPressedThisFrame??false)||(pad?.buttonEast.wasPressedThisFrame??false))ShowMain();
                return;
            }
            if(key!=null && key.f2Key.wasPressedThisFrame){StartLab(false);return;}
            if(key!=null && key.f3Key.wasPressedThisFrame){StartLab(true);return;}
            if(key!=null && key.f8Key.wasPressedThisFrame){StartTownShowcase();return;}
            if(phase==Phase.Main&&(key?.f6Key.wasPressedThisFrame??false)){StartPatrol();return;}
            if(phase==Phase.Main&&(key?.f7Key.wasPressedThisFrame??false)){ShowSelect();return;}
            if(key!=null && key.mKey.wasPressedThisFrame)ToggleSound();
            if(key?.f4Key.wasPressedThisFrame??false)ToggleScanlines();
            if(key?.f5Key.wasPressedThisFrame??false)ToggleEffectsMode();
            if((key?.escapeKey.wasPressedThisFrame??false)||(pad?.buttonEast.wasPressedThisFrame??false))
            {
                if(phase==Phase.Driving||phase==Phase.Ready||phase==Phase.Pause) TogglePause();
                else if(phase==Phase.Select) ShowMain();
                else if(phase==Phase.PatrolTransfer||phase==Phase.Result&&(patrol!=null||townMode))ShowMain();
                else if(phase==Phase.Result) ShowSelect();
                return;
            }
            if((pad?.startButton.wasPressedThisFrame??false)&&(phase==Phase.Ready||
                phase==Phase.Driving&&(townMode||lab||!Qualified||HasUpgradeChoice&&!upgradeTaken)))
            {
                TogglePause();
                return;
            }
            // The menu consumes keyboard Submit. Only live driving has a separate Enter shortcut.
            bool enter=phase==Phase.Driving&&(key?.enterKey.wasPressedThisFrame??false)||
                (pad?.startButton.wasPressedThisFrame??false);
            if(enter)
            {
                if(phase==Phase.Main){ShowRealMap();return;}
                if(phase==Phase.PatrolTransfer){NextPatrolStop();return;}
                if(phase==Phase.Result&&patrol!=null){StartPatrol();return;}
                if(phase==Phase.Result&&townMode){RestartTown();return;}
                if(phase==Phase.Select||phase==Phase.Result){PlaySelected();return;}
                if(phase==Phase.Pause){TogglePause();return;}
                if(phase==Phase.Driving&&!townMode&&!lab&&Qualified&&
                   (!HasUpgradeChoice||upgradeTaken)){BeginSettlement();return;}
            }
            int select=-1;
            if(key!=null)
            {
                if(key.digit1Key.wasPressedThisFrame)select=0;
                if(key.digit2Key.wasPressedThisFrame)select=1;
                if(key.digit3Key.wasPressedThisFrame)select=2;
                if(key.digit4Key.wasPressedThisFrame)select=3;
            }
            if(phase==Phase.Select)
            {
                if(select>=0) SelectDistrict(select,true);
                if(key?.tabKey.wasPressedThisFrame??false)SelectContract((contract+1)%Contract.All.Length,true);
            }
            bool finalTrial=finalLab&&(phase==Phase.Ready||phase==Phase.Driving);
            if(pad!=null&&(finalTrial||phase is Phase.LiveUpgrade or Phase.Upgrade))
            {
                if(pad.dpad.left.wasPressedThisFrame)select=0;
                if(pad.dpad.up.wasPressedThisFrame)select=1;
                if(pad.dpad.right.wasPressedThisFrame)select=2;
            }
            if((phase is Phase.LiveUpgrade or Phase.Upgrade)&&select>=0){Pick(select);return;}
            if(phase==Phase.Driving||phase==Phase.Ready)
            {
                if(finalTrial)
                {
                    if((key?.digit0Key.wasPressedThisFrame??false)||(pad?.dpad.down.wasPressedThisFrame??false))
                    {SelectFinalTest(0);return;}
                    if(select>=0&&select<FinalUpgrades.Length){SelectFinalTest(select+1);return;}
                }
                if(lab&&(key?.rKey.wasPressedThisFrame??false)){StartHeat();return;}
                if((lab||townMode&&townShowcase)&&((key?.pKey.wasPressedThisFrame??false)||(pad?.buttonNorth.wasPressedThisFrame??false)))
                {
                    if(townMode&&townShowcase)StartTownShowcase();else ReplayLab();
                    return;
                }
                ReadDrivingControls(key,pad);
            }
        }

        private void ReadDrivingControls(Keyboard key,Gamepad pad)
        {
            Vector2 input=pad?.leftStick.ReadValue()??Vector2.zero;
            if(key!=null)
            {
                var digital=new Vector2(
                    (key.dKey.isPressed||key.rightArrowKey.isPressed?1:0)-(key.aKey.isPressed||key.leftArrowKey.isPressed?1:0),
                    (key.wKey.isPressed||key.upArrowKey.isPressed?1:0)-(key.sKey.isPressed||key.downArrowKey.isPressed?1:0));
                if(digital!=Vector2.zero)input=digital.normalized;
            }
            Vector3 forward=view.transform.forward;forward.y=0;forward.Normalize();
            Vector3 world=view.transform.right*input.x+forward*input.y;
            move=new Vector2(world.x,world.z);
            held=(key?.spaceKey.isPressed??false)||(pad?.rightTrigger.isPressed??false);
            if(replayTicks>0&&(move.sqrMagnitude>.05f||held))replayTicks=0;
        }
        private void ViewCar(float dt,bool snap)
        {
            var pos=CityWorld.XYZ(driving.Position);
            var heading=CityWorld.XYZ(driving.Direction,0);
            Quaternion turn=heading.sqrMagnitude<.01f?Quaternion.identity:Quaternion.LookRotation(heading,Vector3.up);
            float pitch=(driving.Dash?-2.35f:0f)+effects.Recoil*14f;
            float roll=driving.Steering*Mathf.Clamp(driving.Speed*.24f,0,5.5f);
            city.Car.SetPositionAndRotation(pos+Vector3.up*.02f,turn*Quaternion.Euler(pitch,0,roll));
            city.Headlights.transform.SetPositionAndRotation(pos+Vector3.up*.082f,turn);
            beamTint.SetColor(TintId,driving.Power?new Color(.47f,1.41f,1.23f,.87f):
                new Color(1.16f,.82f,.44f,.76f));
            city.Headlights.SetPropertyBlock(beamTint);
            city.Blade.localPosition=new Vector3(0,0,1.32f-effects.Recoil);
            float growth=townMode?1f+(driving.CityGrade-1)*.045f:1;
            city.Car.localScale=Vector3.one*growth;
            city.Blade.localScale=new Vector3(driving.Has(Mods.Wide)&&driving.Dash?1.30f:1f,1,1);
            Vector3 target=pos+heading*(snap&&phase==Phase.Main?15:8.5f+driving.Speed*.17f);
            follow=snap?target:Vector3.Lerp(follow,target,1f-Mathf.Exp(-dt*8.4f));
            float time=Time.unscaledTime;
            var wobble=new Vector3(Mathf.PerlinNoise(1.2f,time*27)-.5f,0,Mathf.PerlinNoise(3.8f,time*25)-.5f)*effects.Shake;
            if(reduced)wobble*=.36f;
            else
            {
                float shock=effects.CameraPunch;
                wobble+=view.transform.right*(Mathf.Sin(time*72)*shock*.61f)+
                    view.transform.up*(Mathf.Cos(time*99)*shock*.34f);
            }
            Vector3 center=follow;
            float narrowFit=Mathf.Clamp(1.50f/view.aspect,1f,1.30f);
            float baseSize=(townMode?(city.RealMap!=null?28.9f:23.1f)+(driving.CityGrade-1)*1.55f:
                (lab&&finalLab||heat==3)?27f:23.3f)*narrowFit;
            float size=snap?baseSize:framing.Follow(view,pos,pos+heading*18f,ref center,baseSize,dt,driving.Carriers,
                reduced||phase==Phase.Rewind);
            FrameRealLandmark(ref center,ref size);
            view.transform.position=center-view.transform.forward*73+wobble;
            float response=size>view.orthographicSize?6.6f:3.1f;
            view.orthographicSize=snap?size:Mathf.Lerp(view.orthographicSize,size,1f-Mathf.Exp(-dt*response));
            if((dt>0||snap)&&phase is Phase.Driving or Phase.Ready or Phase.Settling)
                city.UpdateStreetSight(view,driving,dt,snap);
        }
        private void Preview()
        {
            Target target=driving.Preview(out Obstruction issue,out Vector2 contact);
            marker.enabled=target!=null&&driving.Speed>1.5f;
            if(!marker.enabled)return;
            bool allowed=issue==Obstruction.None;
            Vector3 center=CityWorld.XYZ(target.Position,.07f);
            Vector3 side=CityWorld.XYZ(Driving.Rotate(Vector2.right,target.Angle));
            Vector3 dir=CityWorld.XYZ(Driving.Rotate(Vector2.up,target.Angle));
            var outline=target.Outline?.Vertices;
            marker.positionCount=allowed?(outline?.Length??4)+1:2;
            marker.startColor=marker.endColor=allowed?new Color(.55f,1,1,.69f):new Color(1,.48f,.16f,.73f);
            float width=Mathf.Clamp(target.Half.x,.6f,4.4f)+.45f;
            if(allowed&&outline!=null)
            {
                for(int i=0;i<=outline.Length;i++)
                    marker.SetPosition(i,CityWorld.XYZ(outline[i%outline.Length],.07f));
            }
            else if(allowed)
            {
                float length=Mathf.Clamp(target.Half.y,.6f,4.4f)+.38f;
                marker.SetPosition(0,center+side*width-dir*length);marker.SetPosition(1,center+side*width+dir*length);
                marker.SetPosition(2,center-side*width+dir*length);marker.SetPosition(3,center-side*width-dir*length);
                marker.SetPosition(4,center+side*width-dir*length);
            }
            else
            {
                Vector3 across=CityWorld.XYZ(Driving.Rotate(driving.Direction,90));
                Vector3 edge=CityWorld.XYZ(contact,.095f);
                marker.SetPosition(0,edge-across*1.12f);marker.SetPosition(1,edge+across*1.12f);
            }
            if(allowed&&target.Tier==2&&driving.Power&&driving.Has(Mods.Fork))
            {
                PreviewFlight(target,contact,false,carrierGuides[0],new Color(1.18f,1.07f,.77f,.70f));
                PreviewFlight(target,contact,true,carrierGuides[1],new Color(.36f,1.42f,1.17f,.91f));
            }
            if(allowed&&target.Building&&driving.Power&&driving.Has(Mods.Spread))
            {
                PreviewFlight(target,contact,false,carrierGuides[0],new Color(1.18f,1.07f,.77f,.70f));
                PreviewFlight(target,contact,false,carrierGuides[1],new Color(.93f,.64f,1.45f,.90f),-1);
                PreviewFlight(target,contact,false,carrierGuides[2],new Color(.93f,.64f,1.45f,.90f),1);
            }
        }

        private void UpdateCommissionMarker()
        {
            Target store=patrol==null?commission?.Store:null;
            bool visible=phase==Phase.Driving&&commission?.Round==heat&&store!=null&&!store.Broken&&
                (store.Position-driving.Position).sqrMagnitude<51f*51f;
            commissionMarker.enabled=visible;
            if(!visible){screens.PositionCommissionTag(view,Vector3.zero,false);return;}
            Vector3 center=CityWorld.XYZ(store.Position,store.Height+1.08f);
            screens.PositionCommissionTag(view,center,true);
            Vector3 side=view.transform.right*.86f;
            Vector3 up=view.transform.up*.70f;
            commissionMarker.SetPosition(0,center+up-side);
            commissionMarker.SetPosition(1,center);
            commissionMarker.SetPosition(2,center+up+side);
        }

        private void PreviewFlight(Target source,Vector2 contact,bool split,LineRenderer line,Color color,int spreadSide=0)
        {
            var next=driving.PreviewCarrier(source,contact,split,out Vector2 from,out Vector2 to,spreadSide);
            if(next==null||Vector2.Distance(from,to)<1.2f)return;
            Vector2 axis=(to-from).normalized,side=Driving.Rotate(axis,90);
            Vector2 tip=to-axis*.20f;
            Vector2 arrow=tip-axis*.82f;
            line.enabled=true;line.positionCount=5;
            line.startColor=line.endColor=color;
            line.SetPosition(0,CityWorld.XYZ(from+axis*.95f,.18f));
            line.SetPosition(1,CityWorld.XYZ(tip,.23f));
            line.SetPosition(2,CityWorld.XYZ(arrow+side*.51f,.23f));
            line.SetPosition(3,CityWorld.XYZ(tip,.23f));
            line.SetPosition(4,CityWorld.XYZ(arrow-side*.51f,.23f));
        }
        private void OnHit(Impact hit)
        {
            if(hit.Target.Building&&!hit.Target.IsLandmark)effects.Collapse(hit.Target,hit.Velocity);
            else if(!townMode||!hit.Target.IsLandmark)hit.Target.Model.SetActive(false);
            framing.Hit(hit);
            effects.Hit(hit);
            screens.Hit(hit,driving.ComboBuildings>0);
            float pan=(view.WorldToViewportPoint(CityWorld.XYZ(hit.Position)).x-.5f)*1.45f;
            sound.Hit(hit,pan);
            if(hit.Target.Building)
            {
                int count=driving.ComboBuildings;
                sound.BuildingBeat(count,pan);
                if(hit.Target.IsLandmark||count>=2&&!screens.ShowingComboPayout)
                {
                    float emphasis=hit.Target.IsLandmark?.85f:Mathf.Min(.72f,.24f+.066f*count);
                    screens.ScreenBurst(view.WorldToViewportPoint(CityWorld.XYZ(hit.Position,2)),emphasis,hit.Target.IsLandmark);
                }
            }
            else if(hit.Depth>0) sound.Carrier(pan);
            if(townMode){OnTownHit(hit);return;}
            if(commission?.Observe(hit,driving)==true)
            {
                if(patrol==null)screens.SetCommission(commission,heat);
                if(commission.Achieved&&(patrol==null||patrol.Current.Goal is PatrolGoal.Fuel or PatrolGoal.Sides))
                    sound.Signal(Cue.Commission,0);
            }
            if(HasUpgradeChoice&&!upgradeAvailable&&driving.Score>=driving.Quota)
                PrepareOffers();
            if(hit.SiteBonus>0)
            {
                effects.LinkedSites(hit.Position);
                sound.Signal(Cue.SiteLink,0);
                Announce("二工区連鎖",1.55f);
            }
        }

        private void OnComboSettled(ComboPayout payout)
        {
            pendingPayout=payout;
            payoutIn=Screens.TallyDuration(payout.Tier);
            screens.BeginComboPayout(payout);
            sound.BeginTally(payout.Tier);
        }

        private void AdvanceComboPayout(float dt)
        {
            payoutSpotlight=Mathf.Max(0,payoutSpotlight-dt);
            var upcoming=settlementClosed?null:driving.PendingBuilding;
            if(upcoming!=announcedBuilding)
            {
                announcedBuilding=upcoming;
                if(upcoming is {Broken:false})
                {
                    float pan=(view.WorldToViewportPoint(CityWorld.XYZ(upcoming.Position)).x-.5f)*1.45f;
                    sound.BuildingApproach(pan);
                    effects.BuildingApproach(upcoming);
                }
            }
            if(payoutIn<=0)return;
            payoutIn-=dt;
            if(payoutIn>0)return;
            screens.ConfirmComboPayout(pendingPayout);
            payoutSpotlight=pendingPayout.Tier>=3?reduced?.22f:.60f:.20f;
            sound.ConfirmTally(pendingPayout.Tier);
            Vector2 origin=pendingPayout.Location;
            Vector3 viewport=view.WorldToViewportPoint(CityWorld.XYZ(origin));
            if(viewport.x is <.13f or >.87f||viewport.y is <.12f or >.90f)
                origin=driving.Position+driving.Direction*5f;
            effects.ComboBurst(origin,pendingPayout.Tier);
            if(pendingPayout.Tier>=3)
            {
                if(!TownStrikeWarning)screens.ScreenBurst(view.WorldToViewportPoint(CityWorld.XYZ(origin,1)),1f,true);
                if(!reduced)impactStopTicks=4;
            }
        }

        private void ClearComboPayout()
        {
            impactStopTicks=0;
            payoutIn=payoutSpotlight=0;
            pendingPayout=default;
            announcedBuilding=null;
            settlementClosed=false;
            screens.CloseComboPayout();
        }
        private static string ContactHint(Obstruction obstruction) => obstruction switch
        {
            Obstruction.Water => "水辺は橋を使って渡る",
            Obstruction.Angle=>"かす当たり　向きを合わせて正面から",
            Obstruction.Weight=>"この建物の解体は後のラウンド　横道へ",
            Obstruction.Clearance=>"解体許可待ち　車体を改造し、連鎖ノルマを達成",
            Obstruction.Fuel=>"燃料不足　通常走行で補給する",
            _=>"助走不足　ブレードが光ってから当てる"
        };

        private void OnSignal(Cue cue,Vector2 location)
        {
            if(cue==Cue.Goal&&(townMode||upgradeAvailable&&!upgradeTaken))return;
            sound.Signal(cue,0);
            if(cue==Cue.Blocked)
            {
                effects.Thud(location);
                drivingHelp=townMode&&driving.Blockage==Obstruction.Weight?"この対象は改造で火力を上げると壊せる":
                    ContactHint(driving.Blockage);
                drivingHelpUntil=Time.unscaledTime+1.70f;
            }
            if(cue==Cue.Goal&&!townMode)Announce("目標達成",1.15f);
            if(cue==Cue.Empty&&noticeTime<.42f)Announce("通常走行で燃料回復",.83f);
            if(cue==Cue.Refueled)
            {
                drivingHelp="燃料回復　ダッシュを踏み直せる";
                drivingHelpUntil=Time.unscaledTime+1.26f;
            }
        }
        private void Announce(string text,float seconds){notice=text;noticeTime=seconds;}
        private void OnDestroy()
        {
            CancelMapLoad();
            SetStreetLight(null);
            effects?.Dispose();
            pursuit?.Dispose();
            city?.Dispose();
            if(cityMaterial!=null)Destroy(cityMaterial);
            if(lightMaterial!=null)Destroy(lightMaterial);
            if(look!=null)Destroy(look);
            PlayerPrefs.Save();
        }
    }
}
