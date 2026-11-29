using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private static readonly Vector2 DesignSize=new(1920,1080);
        public static readonly Color Cream=StreetPalette.Ivory;
        public static readonly Color Cyan=StreetPalette.Mint;
        public static readonly Color Gold=StreetPalette.Ochre;
        public static readonly Color Pink=new Color32(227,113,95,255);
        private static readonly Color Amplified=new Color32(255,190,246,255);
        private static readonly Color Muted=new Color32(176,190,182,255);
        private static readonly Color Subtle=new Color32(34,50,54,255);
        private static readonly Color Panel=new Color32(19,28,34,247);
        private static readonly Color Ink=StreetPalette.Ink;
        private readonly Font display,mono;
        private readonly RectTransform root,fxLayer,hudLayer,screen,finalTest,replayButton,pauseButton;
        private readonly RectTransform modFeedback;
        private readonly CanvasGroup modFeedbackFade;
        private readonly Text modFeedbackName,modFeedbackState,modFeedbackDetail;
        private readonly UpgradeGlyph modFeedbackIcon;
        private float modFeedbackTime;
        private const float ModFeedbackDuration=2.45f;
        private readonly Text time,score,combo,location,notice,instruction,roundCount,fuelRecovery;
        private readonly Text scoreHeading,locationSource;
        private readonly Text commissionTitle,commissionStatus,commissionTagText;
        private readonly RectTransform commissionPanel,commissionTag;
        private readonly RectTransform sitePanel;
        private readonly Text siteTitle,siteDetail;
        private readonly RectTransform patrolPanel;
        private readonly Text patrolGoal;
        private int displayedPatrol=-1,displayedPatrolProgress;
        private bool displayedPatrolCondition;
        private int displayedSites=-1;
        private float nextSiteReadout;
        private readonly Image progress,comboLine,terminalFlash,menuWash;
        private readonly RectTransform gradeBacking;
        private float scoreKick,gradeKick;
        private readonly RawImage crt;
        private readonly Piece[] fly=new Piece[22];
        private readonly Piece[] ordered=new Piece[22];
        private readonly ScorePlacement scorePlacement=new();
        private readonly Image rewindBand;
        private readonly Game game;
        private float fuelRecoveryTime,fuelRecovered;
        private Driving displayedDriving;
        private int displayedScore=-1,displayedQuota=-1,displayedTime=-2,displayedRound,displayedCombo=-1;
        private bool displayedLab,displayedFinalLab;
        private sealed class Piece
        {
            public Text Text;
            public Image Leader;
            public Vector3 At;
            public Vector2 Half,Shift;
            public float Life,Age,Bounce;
            public int Points,Amplification;
            public bool House,Split;
            public float Priority => (House?200:100)+Amplification*5-Age*19;
        }

        public Screens(Game game)
        {
            this.game=game;
            display=StreetPalette.LoadJapanese();
            mono=Resources.Load<Font>("Fonts/SpaceMono") ?? display;
            condensed=Resources.Load<Font>("Fonts/BarlowCondensed") ?? mono;
            impactFigures=Resources.Load<Font>("Fonts/BarlowCondensed-BlackItalic") ?? condensed;
            fadeInk=MakeInkFade();
            paperGrain=MakePaperGrain();
            var go=new GameObject("Arcade display",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(game.transform,false);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=50;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=DesignSize;scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            root=go.GetComponent<RectTransform>();
            var eventSystem=new GameObject("Menu input",typeof(EventSystem),typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(game.transform,false);
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            fxLayer=Full(root,"Optical effects");
            crt=Full(fxLayer,"Scanlines").gameObject.AddComponent<RawImage>();
            var texture=new Texture2D(2,4,TextureFormat.RGBA32,false) {name="CRT phosphor",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Point};
            texture.SetPixels(new[]{new Color(0,0,0,.12f),new Color(0,0,0,.12f),
                new Color(0,0,0,.036f),new Color(0,0,0,.036f),new Color(0,0,0,0),new Color(0,0,0,0),
                new Color(0,0,0,.041f),new Color(0,0,0,.041f)});
            texture.Apply();
            crt.texture=texture;crt.uvRect=new Rect(0,0,1,270);crt.raycastTarget=false;
            terminalFlash=Full(fxLayer,"Peak tint").gameObject.AddComponent<Image>();
            terminalFlash.raycastTarget=false;terminalFlash.color=Color.clear;
            rewindBand=Block(fxLayer,"Tracking line",0,0,0,20,new Color32(118,227,241,113));
            rewindBand.rectTransform.anchorMax=Vector2.one;
            rewindBand.enabled=false;
            hudLayer=Full(root,"HUD");
            var upperVignette=Pin(hudLayer,"HUD top wash",0,0,0,180);
            upperVignette.anchorMax=new Vector2(1,1);
            InkFade(upperVignette,new Color32(9,11,14,163),true);
            var topLeft=DesignFrame(hudLayer,"Score corner",new Vector2(0,1));
            var top=DesignFrame(hudLayer,"Upper center",new Vector2(.5f,1));
            var topRight=DesignFrame(hudLayer,"Location corner",Vector2.one);
            var bottom=DesignFrame(hudLayer,"Lower center",new Vector2(.5f,0));
            var bottomLeft=DesignFrame(hudLayer,"Pause corner",Vector2.zero);
            var bottomRight=DesignFrame(hudLayer,"Replay corner",new Vector2(1,0));
            scoreHeading=Label(topLeft,"破壊得点／目標",42,26,240,23,18,Cream);
            score=Figures(topLeft,"0 / 7,200",40,43,421,63,56,SignalYellow);
            score.font=impactFigures;
            score.horizontalOverflow=HorizontalWrapMode.Overflow;
            Outline(score,Ink,2.6f);
            Outline(scoreHeading,Ink,1.25f);
            Block(topLeft,"Quota track",43,114,405,4,new Color32(232,223,194,75));
            progress=Block(topLeft,"Quota",43,114,0,4,SignalYellow);
            commissionPanel=Pin(topLeft,"Commission progress",35,175,491,80);
            Corner(commissionPanel,0,0,491,80);
            Block(commissionPanel,"Commission rule",0,0,4,80,Gold);
            commissionTitle=Label(commissionPanel,"追加依頼",18,6,448,27,17,Gold);
            commissionStatus=Label(commissionPanel,"",18,31,455,38,22,Cream);
            commissionPanel.gameObject.SetActive(false);
            patrolPanel=Pin(topLeft,"Patrol condition",35,175,491,80);
            Corner(patrolPanel,0,0,491,80);
            Block(patrolPanel,"Patrol rule",0,0,4,80,Gold);
            Label(patrolPanel,"通過条件",18,6,450,27,17,Gold);
            patrolGoal=Label(patrolPanel,"",18,31,450,38,20,Cream);
            patrolPanel.gameObject.SetActive(false);
            sitePanel=Pin(topLeft,"Worksite links",35,273,491,76);
            Corner(sitePanel,0,0,491,76);
            Block(sitePanel,"Worksite rule",0,0,4,76,Gold);
            siteTitle=Label(sitePanel,"",18,5,450,28,17,Gold);
            siteDetail=Label(sitePanel,"",18,32,450,35,22,Cream);
            sitePanel.gameObject.SetActive(false);
            MakeTownHud(topLeft);
            gradeBacking=Pin(top,"Demolition gauge",832,23,256,89);
            var gradePlate=Block(gradeBacking,"Grade face",0,0,256,83,new Color32(14,19,24,218));
            gradePlate.rectTransform.localRotation=Quaternion.Euler(0,0,-3);
            Block(gradeBacking,"Grade rule",26,81,206,3,SignalYellow);
            for(int i=0;i<3;i++)
                for(int side=0;side<2;side++)
                {
                    var tooth=Block(gradeBacking,"Grade edge",side==0?10+i*8:230+i*8,13,4,49,
                        new Color32(251,193,63,(byte)(205-i*49)));
                    tooth.rectTransform.localRotation=Quaternion.Euler(0,0,-10);
                }
            gradeBacking.gameObject.SetActive(false);
            roundCount=Label(top,"第１ラウンド",861,26,198,24,17,Cream,false,TextAnchor.MiddleCenter);
            time=Figures(top,"01:00",861,48,198,49,46,Cream,TextAnchor.MiddleCenter);
            time.font=impactFigures;
            Outline(time,Ink,1.4f);Outline(roundCount,Ink,1.25f);
            location=Label(topRight,"京都 ／ 夜間作業",1417,30,459,40,30,Cream,false,TextAnchor.MiddleRight);
            location.fontStyle=FontStyle.Bold;
            Outline(location,Ink,1.35f);
            location.resizeTextForBestFit=true;
            location.resizeTextMinSize=18;location.resizeTextMaxSize=29;
            locationSource=Label(topRight,"© OpenStreetMap contributors",1473,95,403,21,14,Cream,false,TextAnchor.MiddleRight);
            Outline(locationSource,Ink,1.2f);
            MakeMapKey(topRight);
            MakePursuitHud(topRight,bottomRight);
            BuildFuel(bottom);
            fuelRecovery=Label(bottom,"",1158,999,215,36,20,MintLed);
            Outline(fuelRecovery,Ink,2.5f);
            fuelRecovery.enabled=false;
            combo=Label(hudLayer,"",0,0,182,52,35,Gold,true,TextAnchor.MiddleCenter);
            combo.font=impactFigures;
            Outline(combo,new Color32(14,13,19,255),3);
            comboLine=Block(hudLayer,"Combo time",0,0,0,4,Gold);
            notice=Label(top,"",585,151,750,76,39,Gold,false,TextAnchor.MiddleCenter);
            Outline(notice,Ink,3.5f);
            instruction=Label(bottom,"",320,928,1280,55,26,Cream,false,TextAnchor.MiddleCenter);
            Outline(instruction,Ink,2.7f);
            MakeComboDisplay();
            var replay=ActionButton(bottomRight,"走行を再生","",1631,999,246,41,()=>game.ReplayLab(),Cream,
                contentInset:12,chevron:false);
            replay.fontSize=21;
            KeyLegend((RectTransform)replay.transform.parent,"P / Y",171,3,63,32,Cream);
            replayButton=(RectTransform)replay.transform.parent;
            replayButton.gameObject.SetActive(false);
            var pause=ActionButton(bottomLeft,"一時停止","",39,998,186,41,()=>game.TogglePause(),Cream,
                contentInset:12,chevron:false);
            pause.fontSize=21;
            KeyLegend((RectTransform)pause.transform.parent,"Esc",120,3,49,32,Cream);
            pauseButton=(RectTransform)pause.transform.parent;
            pauseButton.gameObject.SetActive(false);
            var leaders=Full(hudLayer,"Score leaders");
            for(int i=0;i<fly.Length;i++)
            {
                var leader=Block(leaders,"Score leader",0,0,0,2,Color.clear);
                leader.rectTransform.pivot=new Vector2(0,.5f);
                leader.enabled=false;
                var label=Label(hudLayer,"",0,0,430,88,34,Gold,true,TextAnchor.MiddleCenter);
                label.horizontalOverflow=HorizontalWrapMode.Overflow;
                label.rectTransform.pivot=new Vector2(.5f,.5f);
                Outline(label,new Color32(28,15,34,255),4);
                label.gameObject.SetActive(false);
                fly[i]=new Piece {Text=label,Leader=leader};
            }
            commissionTag=Pin(hudLayer,"Commission store sign",0,0,150,38);
            Corner(commissionTag,0,0,150,38);
            Block(commissionTag,"Commission sign stripe",0,0,150,2,Gold);
            commissionTagText=Label(commissionTag,"",7,0,136,38,21,Cream,false,TextAnchor.MiddleCenter);
            commissionTag.gameObject.SetActive(false);
            // Draw the upgrade cards above score labels, while anchoring them at the right edge.
            var rightOverlay=DesignFrame(hudLayer,"Upgrade corner",Vector2.one);
            finalTest=Full(rightOverlay,"Final test upgrades");
            finalTest.gameObject.SetActive(false);
            modFeedback=Pin(rightOverlay,"Installed modification",1433,149,452,101);
            modFeedbackFade=modFeedback.gameObject.AddComponent<CanvasGroup>();
            modFeedbackFade.interactable=modFeedbackFade.blocksRaycasts=false;
            Corner(modFeedback,0,0,452,101);
            modFeedbackIcon=Glyph(modFeedback,16,24,45);
            modFeedbackName=Label(modFeedback,"",76,13,240,34,26,Cream);
            modFeedbackState=Label(modFeedback,"",315,15,117,30,19,Cyan,false,TextAnchor.MiddleRight);
            modFeedbackDetail=Label(modFeedback,"",77,48,357,42,18,Muted);
            modFeedback.gameObject.SetActive(false);
            menuWash=Full(root,"Menu wash").gameObject.AddComponent<Image>();
            menuWash.raycastTarget=false;menuWash.enabled=false;
            menuShade=InkFade(root,new Color32(13,15,17,250));
            menuShade.enabled=false;
            screen=DesignFrame(root,"Menus",new Vector2(.5f,.5f));
        }

        public void Main(int selected,int rule,int clears)
        {
            ResetMenu();
            hudLayer.gameObject.SetActive(false);
            menuShade.enabled=true;
            var stencil=Block(screen,"Night shift marking",99,82,129,50,SignalYellow).rectTransform;
            stencil.localRotation=Quaternion.Euler(0,0,-7);
            Label(stencil,"夜間",0,1,129,48,32,PaperInk,false,TextAnchor.MiddleCenter).fontStyle=FontStyle.Bold;
            Label(screen,"解体班",79,117,730,188,175,Cream).fontStyle=FontStyle.Bold;
            Figures(screen,"WRECK REWIND",100,294,500,44,33,SignalYellow);
            Block(screen,"Wordmark rule",103,351,109,3,SignalYellow);

            var dispatch=ActionButton(screen,"地図から街をつくる","共有リンク・座標から出動",101,406,679,99,
                ()=>game.ShowRealMap(),SignalYellow,true,22,false);
            KeyLegend((RectTransform)dispatch.transform.parent,"Enter",578,18,77,52,PaperInk);
            Focus(dispatch);
            var checkpoint=PatrolRun.Load();
            ActionButton(screen,"潮見市","港町の解体指令に挑む",101,526,679,76,()=>game.StartTown(),Cream).fontSize=34;
            var duty=ActionButton(screen,checkpoint==null?"巡回勤務":"巡回を再開","複数の現場を巡る",
                101,611,679,76,()=>game.StartPatrol(),Cream,chevron:false);
            duty.fontSize=34;
            KeyLegend((RectTransform)duty.transform.parent,"F6",586,16,66,43,SignalYellow);

            Label(screen,"試走",102,743,94,33,21,SignalYellow).fontStyle=FontStyle.Bold;
            Block(screen,"Trials divider",173,762,607,1,InkRule);
            Trial("操作試験","F2",102,792,307,()=>game.StartLab(false));
            Trial("五棟連鎖試験","F3",421,792,359,()=>game.StartLab(true));
            Trial("港湾クレーン試験","F8",102,851,307,()=>game.StartTownShowcase());
            Trial("作業区画","F7",421,851,359,()=>game.ShowSelect());
            Label(screen,"© OpenStreetMap contributors",103,987,510,29,16,Cream);
            var audio=ActionButton(screen,game.Muted?"消音中":"音声あり","",1602,990,213,42,()=>game.ToggleSound(),Cream,
                contentInset:12,chevron:false);
            audio.fontSize=21;
            KeyLegend((RectTransform)audio.transform.parent,"M",154,4,40,31,Cream);

            int bestTown=PlayerPrefs.GetInt(Game.TownRecord);
            if(bestTown>0)
            {
                var record=Figures(screen,Format(bestTown),1496,91,320,61,52,SignalYellow,TextAnchor.MiddleRight);
                Outline(record,Ink,2f);
                Outline(Label(screen,"潮見市の最高得点",1489,63,327,30,20,Cream,false,TextAnchor.MiddleRight),Ink,1.6f);
            }
            int bestPatrol=PlayerPrefs.GetInt(PatrolRun.Best,0);
            if(bestPatrol>0)
            {
                Outline(Label(screen,$"巡回の最高得点　{Format(bestPatrol)}",1461,bestTown>0?158:69,355,39,20,Cream,
                    false,TextAnchor.MiddleRight),Ink,1.5f);
            }

            void Trial(string label,string key,float x,float y,float w,Action action)
            {
                var title=ActionButton(screen,label,"",x,y,w,49,action,Cream,contentInset:10,chevron:false);
                title.fontSize=24;
                KeyLegend((RectTransform)title.transform.parent,key,w-51,2,40,42,SignalYellow);
            }
        }

        public void Tapes(int district,int contract,bool? focusDistrict=null)
        {
            ResetMenu(new Color32(8,14,25,237));
            hudLayer.gameObject.SetActive(false);
            Label(screen,"作業区画",74,51,1055,150,109,Cream);
            Label(screen,"地域と作業条件を選ぶ",83,202,980,41,25,Cyan);
            Text back=ActionButton(screen,"戻る","Esc",1531,72,302,89,()=>game.ShowMain()); back.fontSize=32;
            var loc=District.All[district];
            for(int i=0;i<District.All.Length;i++)
            {
                int index=i;
                var d=District.All[i];
                float y=285+i*146;
                var button=ActionButton(screen,$"{i+1:00}   {d.Name}",d.Area+"   /   "+d.Description,83,y,697,122,()=>game.SelectDistrict(index),i==district?Cyan:Muted,i==district);
                if(i==district&&focusDistrict==true)Focus(button);
            }
            Corner(screen,831,285,1004,558);
            Label(screen,loc.Name,871,301,923,89,76,Cream);
            Label(screen,loc.Area,875,394,915,30,20,Cyan,true);
            RouteSketch(loc,1459,434);
            for(int i=0;i<Contract.All.Length;i++)
            {
                int index=i;
                var c=Contract.All[i];
                var best=game.Best(district,i);
                var trial=game.TrialBest(district,i);
                var button=ActionButton(screen,c.Name,
                    c.Rule,872,450+i*116,552,95,
                    ()=>game.SelectContract(index),i==contract?Gold:Muted,i==contract);
                if(best>0||trial>0)
                {
                    string record=best>0?(game.Cleared(district,i)?"達成　":"最高　")+Format(best):"旧記録 "+Format(trial);
                    Label((RectTransform)button.transform.parent,record,325,15,171,30,18,Muted,
                        false,TextAnchor.MiddleRight);
                }
                if(i==contract&&focusDistrict==false)Focus(button);
            }
            string commissionLine=game.CommissionCleared(district,contract)?"追加依頼　達成済み":"追加依頼";
            Label(screen,commissionLine,876,784,543,25,18,Gold);
            Label(screen,Commission.Brief(contract,loc.Layout),876,809,564,28,19,Cream);
            var start=ActionButton(screen,"作業開始","60秒 × ３ラウンド／改造２回",831,874,1004,96,()=>game.PlaySelected(),Cyan,true);
            if(!focusDistrict.HasValue)Focus(start);
            Label(screen,"1〜4　地域　／　Tab　作業条件　／　Enter　開始",83,1008,1170,31,22,Muted);
            AudioToggle(screen,1408,983);
        }

        private void RouteSketch(District district,float x,float y)
        {
            var plan=new DistrictPlan(district.Layout);
            var survey=SurveyRoad.Load(district.Map);
            var sketch=Pin(screen,"作業地図",x,y,332,376);
            Corner(sketch,0,0,332,376);
            Label(sketch,"作業地図",20,10,284,38,24,Cream);
            var low=new Vector2(plan.Left-6,-60);
            var high=new Vector2(plan.Right+6,plan.NorthAccess.y+6);
            if(survey!=null)
                foreach(var point in survey.Points)
                {
                    low=Vector2.Min(low,point-new Vector2(4,4));
                    high=Vector2.Max(high,point+new Vector2(4,4));
                }
            float scale=Mathf.Min(283f/(high.x-low.x),242f/(high.y-low.y));
            Vector2 center=(low+high)*.5f;
            Vector2 Point(Vector2 local) => new(165+(local.x-center.x)*scale,185-(local.y-center.y)*scale);
            void Road(Vector2 from,Vector2 to,float width,Color color)
            {
                Vector2 a=Point(from),b=Point(to),delta=b-a;
                var line=Block(sketch,"道路",a.x,a.y-width*.5f,delta.magnitude,width,color).rectTransform;
                line.pivot=new Vector2(0,.5f);
                line.anchoredPosition=new Vector2(a.x,-a.y);
                line.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
            foreach(float lane in new[]{plan.Left,0,plan.Right})
                Road(new Vector2(lane,-55),new Vector2(lane,71),7,Subtle*1.6f);
            foreach(float crossing in new[]{-54,plan.Crossing,63})
                Road(new Vector2(plan.Left,crossing),new Vector2(plan.Right,crossing),7,Subtle*1.6f);
            Road(new Vector2(0,-52),plan.Junction,4,Cream*.76f);
            Road(plan.Junction,plan.SupplyTurn,4,Cyan*.86f);
            Vector2 supply=survey==null?plan.SupplyTurn+Vector2.up*39:survey.Entrance;
            Road(plan.SupplyTurn,supply,4,Cyan*.67f);
            if(survey!=null)
                for(int i=1;i<survey.Points.Length;i++)
                    Road(survey.Points[i-1],survey.Points[i],i>survey.First&&i<=survey.Last?5.5f:3.4f,Cyan*.93f);
            Road(plan.Junction,plan.WorkTurn,4,Gold);
            Road(plan.WorkTurn,plan.Approach,4,Gold);
            Road(plan.Approach,plan.Entry+plan.Heading*46,4,Gold);
            Vector2 serviceBay=new((plan.Entry+plan.Heading*61).x,78);
            Vector2 nextLane=new(plan.NorthAccess.x,78);
            Road(serviceBay,nextLane,3,Gold*.63f);
            Road(nextLane,new Vector2(plan.NorthAccess.x,plan.Upper),3,Gold*.63f);
            Road(new Vector2(plan.NorthAccess.x,plan.Upper),plan.NorthAccess,3,Gold*.80f);
            Road(plan.NorthAccess,plan.NorthEntry+plan.NorthDirection*47,4,Gold*.80f);
            Block(sketch,"開始",Point(new Vector2(0,-52)).x-4,Point(new Vector2(0,-52)).y-4,8,8,Cream);
            Vector2 entry=Point(plan.Entry);
            Block(sketch,"解体口",entry.x-5,entry.y-5,10,10,Gold);
            Label(sketch,"解体口",21,333,79,29,18,Gold);
            Label(sketch,"補給線",123,333,83,29,18,Cyan);
            Label(sketch,"出発",236,333,79,29,18,Cream);
            Label(sketch,survey?.Name??plan.Landmark,125,9,186,39,17,Muted,false,TextAnchor.MiddleRight);
        }

        public void Play()
        {
            ResetMenu();
            hudLayer.gameObject.SetActive(true);
        }

        public void Pause()
        {
            ResetMenu(new Color32(7,12,18,141));
            var sheet=PaperSheet(screen,"Pause sheet",99,127,778,795);
            Block(sheet,"Pause header rule",40,42,64,4,PaperInk);
            Label(sheet,"一時停止",37,51,695,103,73,PaperInk).fontStyle=FontStyle.Bold;
            var resume=ActionButton(sheet,"作業を再開","",39,176,697,76,()=>game.TogglePause(),active:true,chevron:false,paper:true);
            KeyLegend((RectTransform)resume.transform.parent,"Esc / Enter",493,16,173,43,PaperInk);
            Focus(resume);
            if(game.TownMode)
            {
                ActionButton(sheet,"走行を精算","得点を記録する",39,265,330,77,()=>game.SettleTown(),paper:true).fontSize=29;
                ActionButton(sheet,"タイトルに戻る","",404,265,332,77,()=>game.ShowMain(),paper:true).fontSize=29;
            }
            else if(game.PatrolIndex>=0)
                ActionButton(sheet,"タイトルに戻る","いまの現場の最初から再開できます",39,265,697,77,()=>game.ShowMain(),paper:true);
            else ActionButton(sheet,"区画選択に戻る","",39,265,697,77,()=>game.ShowSelect(),paper:true);
            Label(sheet,"音量",40,382,100,33,24,PaperInk).fontStyle=FontStyle.Bold;
            Block(sheet,"Audio settings separator",114,404,622,1,new Color32(128,110,72,188));
            VolumeSlider(sheet,"音楽",437,game.MusicLevel,true);
            VolumeSlider(sheet,"効果音",493,game.EffectsLevel,false);
            Text scan=null, motion=null;
            scan=ActionButton(sheet,game.Scanlines?"走査線あり":"走査線なし","",39,592,330,58,()=>{
                game.ToggleScanlines();
                scan.text=game.Scanlines?"走査線あり":"走査線なし";
            },chevron:false,paper:true);
            motion=ActionButton(sheet,game.ReducedEffects?"演出を軽減中":"通常の演出","",404,592,332,58,()=>{
                game.ToggleEffectsMode();
                motion.text=game.ReducedEffects?"演出を軽減中":"通常の演出";
            },chevron:false,paper:true);
            KeyLegend((RectTransform)scan.transform.parent,"F4",261,10,54,38,PaperNote);
            KeyLegend((RectTransform)motion.transform.parent,"F5",261,10,54,38,PaperNote);
            var audio=ActionButton(sheet,game.Muted?"消音中":"音声あり","",39,671,330,58,()=>game.ToggleSound(),
                chevron:false,paper:true);
            KeyLegend((RectTransform)audio.transform.parent,"M",261,9,54,39,PaperNote);
        }

        private void VolumeSlider(RectTransform sheet,string title,float y,float value,bool music)
        {
            Label(sheet,title,41,y,135,48,25,PaperInk);
            var number=Figures(sheet,Mathf.RoundToInt(value*100)+"%",647,y,88,48,29,PaperInk,TextAnchor.MiddleRight);
            var track=Block(sheet,title+"の音量",178,y+15,435,16,new Color32(172,157,124,255));
            track.raycastTarget=true;
            var fill=Block(track.rectTransform,"Level",0,0,435,16,PaperInk);
            fill.rectTransform.sizeDelta=Vector2.zero;
            var thumb=Block(track.rectTransform,"Handle",0,-5,12,24,SignalYellow);
            thumb.rectTransform.pivot=new Vector2(.5f,1);
            thumb.rectTransform.sizeDelta=new Vector2(12,10);
            var slider=track.gameObject.AddComponent<Slider>();
            slider.minValue=0;slider.maxValue=10;slider.wholeNumbers=true;
            slider.fillRect=fill.rectTransform;slider.handleRect=thumb.rectTransform;slider.targetGraphic=thumb;
            slider.SetValueWithoutNotify(value*10);
            slider.onValueChanged.AddListener(level=>{
                number.text=Mathf.RoundToInt(level*10)+"%";
                game.SetLevel(music,level/10);
            });
        }

        public void Upgrade(Mods[] mods,int round,Mods commissionChoice)
        {
            ResetMenu(new Color32(4,10,19,218));
            PatrolStop? upcoming=game.UpcomingPatrolStop;
            Label(screen,game.PatrolIndex>=0?"現場通過":$"第{round}ラウンド達成",125,136,1644,40,26,Cyan);
            Label(screen,"改造を選ぶ",113,187,1700,154,112,Cream);
            if(upcoming is PatrolStop next)
            {
                Label(screen,UpcomingWork(next),125,345,1610,50,32,Cream);
                if(next.Goal!=PatrolGoal.Points)Label(screen,next.Instruction,125,400,1610,39,24,Cyan);
            }
            else
                Label(screen,"装着したら街を巻き戻し、次の作業へ。",125,347,1610,50,35,Muted);
            for(int i=0;i<mods.Length;i++)
            {
                int index=i;
                var mod=mods[i];
                float left=125+i*564;
                var color=Game.ModColor(mod);
                Corner(screen,left,481,520,266);
                Label(screen,$"{i+1}　{ModificationCategory(mod)}",left+26,505,472,37,22,color);
                string context=ChoiceContext(mod,commissionChoice,upcoming);
                if(context.Length>0)Label(screen,context,left+285,505,207,37,21,Gold,false,TextAnchor.MiddleRight);
                var button=ActionButton(screen,Game.ModName(mod),Game.ModText(mod),left+25,560,470,157,
                    ()=>game.Pick(index),color);
                if(i==0)Focus(button);
            }
            Label(screen,"1・2・3　選択",125,826,1560,36,23,Muted);
        }

        public void LiveUpgrade(Mods[] mods,Mods commissionChoice)
        {
            PatrolStop? upcoming=game.UpcomingPatrolStop;
            string context=upcoming is PatrolStop next?UpcomingWork(next):"";
            string condition=upcoming is PatrolStop stop&&stop.Goal!=PatrolGoal.Points?stop.Instruction:"";
            var sheet=UpgradeSheet("改造を選ぶ",mods.Length,context,condition,out float firstRow);
            for(int i=0;i<mods.Length;i++)
            {
                var mod=mods[i];
                UpgradeRow(sheet,i,firstRow,Game.ModName(mod),Game.ModText(mod),mod,
                    Game.ModColor(mod),ChoiceContext(mod,commissionChoice,upcoming));
            }
        }

        public void FinalTestOptions(bool visible,Mods installed)
        {
            finalTest.gameObject.SetActive(visible);
            if(!visible)return;
            ClearLayer(finalTest);
            Corner(finalTest,1433,149,452,347);
            Block(finalTest,"Test stripe",1433,149,452,3,Gold);
            Label(finalTest,"終盤改造を試す",1450,157,417,43,24,Gold);
            for(int i=0;i<=Game.FinalUpgrades.Length;i++)
            {
                int index=i;
                Mods mod=i==0?Mods.None:Game.FinalUpgrades[i-1];
                LiveChoice(finalTest,mod,204+i*69,()=>game.SelectFinalTest(index),$"{i} ／ パッド{"↓←↑→"[i]}",installed==mod);
            }
        }

        private static string UpcomingWork(PatrolStop stop)=>$"次の現場　{stop.Name}　{Format(stop.Quota)}点";

        private static string ModificationCategory(Mods mod)=>mod switch {
            Mods.Sweep or Mods.Tank or Mods.Restart or Mods.Reclaim=>"燃料",
            Mods.Wide or Mods.Fork=>"破壊",
            Mods.Amplify=>"得点",
            Mods.Spread=>"拡散",
            _=>"操縦"};

        private string ChoiceContext(Mods mod,Mods commissionChoice,PatrolStop? upcoming)
        {
            if(upcoming==null)return mod==commissionChoice?(mod==Mods.Spread?"依頼に必須":"依頼向け"):"";
            if(mod==game.PatrolLoan)return "持ち越せる";
            return (upcoming.Value.Goal,mod) switch {
                (PatrolGoal.Fuel,Mods.Reclaim)=>"連鎖で補給",
                (PatrolGoal.Fuel,Mods.Tank)=>"燃料に余裕",
                (PatrolGoal.Sides,Mods.Spread)=>"左右着弾向け",
                _=>""};
        }

        private void LiveChoice(RectTransform parent,Mods mod,float y,Action select,string controls,bool active=false)
        {
            Color color=Game.ModColor(mod);
            Text title=ActionButton(parent,Game.ModName(mod),Game.ModText(mod),1450,y,415,61,
                select,color,active,67,false);
            title.fontSize=23;
            var card=(RectTransform)title.transform.parent;
            Glyph(card,16,12,36).Show(mod,active?PaperInk:color);
            KeyLegend(card,controls.Substring(0,1),377,6,30,27,active?PaperInk:SignalYellow);
            Label(card,controls.Substring(controls.Length-1),344,6,28,27,17,active?PaperInk:Muted,false,TextAnchor.MiddleCenter);
            if(active)
            {
                Label(card,"試験中",223,7,56,26,15,PaperInk,false,TextAnchor.MiddleRight);
            }
        }

        private static UpgradeGlyph Glyph(RectTransform parent,float x,float y,float size)
        {
            var glyph=Pin(parent,"Modification glyph",x,y,size,size).gameObject.AddComponent<UpgradeGlyph>();
            glyph.raycastTarget=false;
            return glyph;
        }

        public void ModFeedback(Mods mod,string state,string detail)
        {
            Color color=Game.ModColor(mod);
            modFeedbackIcon.Show(mod,color);
            modFeedbackName.text=Game.ModName(mod);
            modFeedbackState.text=state;
            modFeedbackState.color=color;
            modFeedbackDetail.text=detail;
            modFeedbackTime=ModFeedbackDuration;
            modFeedback.gameObject.SetActive(true);
        }

        public void ClearModFeedback()
        {
            modFeedbackTime=0;
            modFeedback.gameObject.SetActive(false);
        }

        public void SetCommission(Commission commission,int round)
        {
            bool visible=commission!=null&&commission.Round==round;
            commissionPanel.gameObject.SetActive(visible);
            if(!visible)return;
            commissionTitle.text=commission.Achieved?"追加依頼　達成":"追加依頼";
            commissionTitle.color=commission.Achieved?Cyan:Gold;
            commissionStatus.text=commission.Status;
            if(commission.Store!=null)commissionTagText.text=commission.StoreLabel;
        }

        public void PositionCommissionTag(Camera camera,Vector3 world,bool visible)
        {
            if(visible)
            {
                Vector2 point=UiPoint(camera,world);
                float width=root.rect.width,height=root.rect.height;
                visible=point.x>32&&point.x<width-32&&point.y<-110&&point.y>120-height;
                if(visible)commissionTag.anchoredPosition=new Vector2(Mathf.Clamp(point.x-75,15,width-165),point.y+52);
            }
            if(commissionTag.gameObject.activeSelf!=visible)commissionTag.gameObject.SetActive(visible);
        }

        public void PatrolCondition(PatrolRun run,bool condition,Commission commission)
        {
            bool visible=run!=null&&run.Current.Goal!=PatrolGoal.Points;
            if(patrolPanel.gameObject.activeSelf!=visible)patrolPanel.gameObject.SetActive(visible);
            if(!visible){displayedPatrol=-1;return;}
            bool readCommission=run.Current.Goal is PatrolGoal.Fuel or PatrolGoal.Sides;
            int progress=readCommission?commission?.Progress??-1:0;
            if(displayedPatrol==run.Index&&displayedPatrolCondition==condition&&displayedPatrolProgress==progress)return;
            displayedPatrol=run.Index;displayedPatrolCondition=condition;displayedPatrolProgress=progress;
            string task=readCommission?commission?.Status??run.Current.Instruction:run.Current.Instruction;
            patrolGoal.text=task+(condition?"　達成":run.Loan!=Mods.None?"　改造支給中":"");
            patrolGoal.color=condition?Cyan:Cream;
        }

        public void SiteProgress(CityWorld city,Driving run,Camera camera,bool visible,bool northFirst)
        {
            if(sitePanel.gameObject.activeSelf!=visible)sitePanel.gameObject.SetActive(visible);
            if(!visible){displayedSites=-1;return;}
            int sites=run.CompletedSites;
            sitePanel.anchoredPosition=new Vector2(35,commissionPanel.gameObject.activeSelf||patrolPanel.gameObject.activeSelf?-269:-175);
            if(displayedSites==sites&&Time.unscaledTime<nextSiteReadout)return;
            displayedSites=sites;
            nextSiteReadout=Time.unscaledTime+.12f;
            siteTitle.text=sites switch {0=>"工区の五棟連鎖　0 / 2",3=>"工区の五棟連鎖　2 / 2",_=>"工区の五棟連鎖　1 / 2"};
            siteTitle.color=sites==3?Cyan:Gold;
            if(sites==0&&!northFirst){siteDetail.text="中央解体口 ／ 北資材区";return;}
            if(sites==3){siteDetail.text="二工区連鎖　＋"+Format(Driving.LinkedSiteBonus);return;}
            bool north=sites!=2;
            Vector2 destination=city.To(north?city.Plan.NorthAccess:city.Plan.Approach);
            Vector2 offset=destination-run.Position;
            Vector3 arrow=CityWorld.XYZ(offset);
            Vector3 forward=camera.transform.forward;forward.y=0;forward.Normalize();
            float angle=Mathf.Atan2(Vector3.Dot(arrow,camera.transform.right),Vector3.Dot(arrow,forward))*Mathf.Rad2Deg;
            int heading=(Mathf.RoundToInt(angle/45)+8)%8;
            string glyph=offset.sqrMagnitude<36?"":"↑↗→↘↓↙←↖"[heading]+" ";
            siteDetail.text=(north?"北資材区":"中央解体口")+"　"+glyph+Mathf.RoundToInt(offset.magnitude)+" m";
        }

        public void PatrolReport(PatrolRun run,int lastScore,int ending,bool condition)
        {
            ResetMenu(new Color32(6,13,23,232));
            hudLayer.gameObject.SetActive(false);
            bool transfer=ending==0;
            string title=transfer?"次の現場へ":ending>0?"巡回完了":"巡回終了";
            Label(screen,"巡回勤務",126,87,1670,57,28,Gold);
            Label(screen,title,112,137,1659,141,102,Cream);
            string summary=transfer?run.Current.Name:$"通過した現場　{run.Index+(ending>0?1:0)} ／ {PatrolRun.Stops.Length}";
            Label(screen,summary,126,276,1460,51,34,Cyan);
            Corner(screen,125,357,1670,206);
            Label(screen,"累計得点",152,374,740,37,24,Muted);
            Label(screen,Format(run.Total),145,416,785,105,75,Gold,true);
            Label(screen,transfer?"次の現場の目標点　"+Format(run.Current.Quota):"この現場の得点　"+Format(lastScore),
                970,389,790,45,31,Cream);
            string task=transfer?run.Current.Instruction:ending>0?"すべての現場を通過":
                condition?"目標まであと "+Format(Mathf.Max(0,run.Current.Quota-lastScore))+" 点":run.Current.Instruction;
            Label(screen,task,970,454,790,50,24,Muted);
            for(int i=0;i<PatrolRun.Stops.Length;i++)
            {
                var stop=PatrolRun.Stops[i];
                float x=i<4?131:977,y=588+56*(i%4);
                bool cleared=i<run.Index||ending>0&&i==run.Index;
                bool active=i==run.Index&&ending<=0;
                Label(screen,$"{i+1:00}　{stop.Name}",x,y,540,45,25,active?Gold:cleared?Cyan:Muted);
                Label(screen,run.Scores[i]>0?Format(run.Scores[i]):active?(transfer?"次の現場":"未達"):"",x+550,y,220,45,23,Cream,true,TextAnchor.MiddleRight);
            }
            if(run.Installed!=Mods.None)
            {
                var parts=new List<string>();
                foreach(var mod in PatrolRun.Parts)if((run.Installed&mod)!=0)parts.Add(Game.ModName(mod));
                Label(screen,"装着　"+string.Join(" ／ ",parts),130,827,1655,59,23,Cream);
            }
            if(transfer)
                Focus(ActionButton(screen,"次の現場を開始","Enter　現場へ",127,921,796,94,()=>game.NextPatrolStop(),Cyan,true));
            else
                Focus(ActionButton(screen,"もう一度巡回する","Enter　最初の現場から",127,921,796,94,()=>game.StartPatrol(),Cyan,true));
            ActionButton(screen,"タイトルに戻る",transfer?"Esc　ここから再開できます":"Esc",975,921,820,94,()=>game.ShowMain());
        }

        private void UpdateModFeedback(float dt)
        {
            if(modFeedbackTime<=0)return;
            modFeedbackTime=Mathf.Max(0,modFeedbackTime-dt);
            if(modFeedbackTime==0){ClearModFeedback();return;}
            float entry=Mathf.Clamp01((ModFeedbackDuration-modFeedbackTime)/.14f);
            float top=finalTest.gameObject.activeSelf?513:pursuitPanel.gameObject.activeSelf?184:149;
            modFeedback.anchoredPosition=new Vector2(1433+19*(1-entry)*(1-entry),-top);
            modFeedbackFade.alpha=Mathf.Min(.70f+.30f*entry,modFeedbackTime/.27f);
        }

        public void Result(bool won,int round,int total,int longest,int buildings,Mods installed,
            int[] scores,int[] quotas,Obstruction delay,Commission commission,int completedSites)
        {
            ResetMenu(new Color32(6,12,23,231));
            hudLayer.gameObject.SetActive(false);
            Label(screen,won?"作業完了":"作業終了",110,113,1690,146,116,Cream);
            Label(screen,$"{(won?"全ラウンド達成":"第"+round+"ラウンドで終了")} ／ {District.All[game.CityIndex].Name}",
                123,267,1650,54,29,won?Cyan:Gold);
            if(completedSites==3)
                Label(screen,"二工区連鎖　＋"+Format(Driving.LinkedSiteBonus),972,267,796,54,29,Gold,false,TextAnchor.MiddleRight);
            Corner(screen,120,387,1683,232);
            Label(screen,"合計得点",160,417,730,33,22,Muted);
            Label(screen,Format(total),150,468,733,101,87,Gold,true);
            Label(screen,"最大コンボ",899,417,370,33,22,Muted);
            Label(screen,"×"+longest,898,470,367,92,70,Cream,true);
            Label(screen,"一連鎖の最大棟数",1305,417,470,33,22,Muted);
            Label(screen,buildings.ToString(),1302,470,435,92,70,Cream,true);
            if(installed!=Mods.None)
            {
                var upgrades=new List<string>(2);
                foreach(Mods mod in Enum.GetValues(typeof(Mods)))
                    if(mod!=Mods.None&&(installed&mod)!=0)upgrades.Add(Game.ModName(mod));
                Label(screen,"装着　"+string.Join("　／　",upgrades),126,629,848,49,26,Cyan);
            }
            if(commission!=null&&round>=commission.Round)
            {
                string state=commission.Achieved?(won?"追加依頼達成":"作業完了で記録"):"追加依頼　未達成";
                Label(screen,state,975,626,315,53,23,commission.Achieved?Gold:Muted);
                Label(screen,commission.Status,1255,626,541,53,22,Cream,false,TextAnchor.MiddleRight);
            }
            Focus(ActionButton(screen,"もう一度走る","Enter　同じ作業を最初から",120,701,805,111,()=>game.PlaySelected(),Cyan,true));
            ActionButton(screen,"区画選択","Esc　別の作業を選ぶ",966,701,837,111,()=>game.ShowSelect());
            Corner(screen,120,835,1683,154);
            for(int index=0;index<scores.Length;index++)
            {
                float x=151+index*548;
                Label(screen,$"第{index+1}ラウンド",x,849,190,33,21,Muted);
                if(index>=round)Label(screen,"—",x+190,848,330,36,24,Muted,true);
                else Label(screen,Format(scores[index])+" / "+Format(quotas[index]),x+190,848,330,36,27,
                    scores[index]>=quotas[index]?Cyan:Gold,true);
            }
            if(won)return;
            int missing=Mathf.Max(0,quotas[round-1]-scores[round-1]);
            string next=delay switch
            {
                Obstruction.Weight=>"重い建物で失速。標識や自販機のある横道から得点をつなぐ。",
                Obstruction.Angle=>"かす当たりで失速。角でダッシュを離し、正面を向いて踏み直す。",
                Obstruction.Speed=>"助走不足で失速。距離を取ってから加速し、刃が光ったところで当てる。",
                Obstruction.Fuel=>"燃料不足で失速。小物か通常走行で補給し、ダッシュを踏み直す。",
                _=>"最初の交差点で曲がり、横道の小物から次の連鎖を始める。"
            };
            Label(screen,"あと "+Format(missing)+" 点",151,906,300,52,31,Gold);
            Label(screen,next,466,906,1297,52,25,Cream);
        }

        public void Update(Driving d,Camera camera,float dt,bool running,bool lab,bool finalLab,
                           bool settling,string message,float flash,float rewind,bool crtOn,bool choosing,string drivingHint)
        {
            crt.enabled=crtOn;
            UpdateCabinetBurst(dt);
            crt.uvRect=new Rect(0,0,1,Mathf.Max(2,Screen.height/4));
            terminalFlash.color=new Color(1f,.27f,.69f,flash*.32f+rewind*.05f);
            rewindBand.enabled=rewind>0;
            if(rewind>0)
            {
                float height=root.rect.height;
                rewindBand.rectTransform.anchoredPosition=new Vector2(0,-Mathf.Repeat(rewind*2.4f*height,height));
                terminalFlash.color=new Color(.11f,.70f,.83f,.12f+Mathf.Sin(rewind*105)*.07f);
            }
            if(d==null || !hudLayer.gameObject.activeSelf) return;
            UpdateModFeedback(dt);
            bool canReplay=running&&lab;
            if (replayButton.gameObject.activeSelf!=canReplay) replayButton.gameObject.SetActive(canReplay);
            if (pauseButton.gameObject.activeSelf!=running) pauseButton.gameObject.SetActive(running);
            int remaining=Mathf.Max(0,60-d.PassedSeconds);
            bool town=game.TownMode;
            int clock=town?-10-d.CityGrade:settling?0:lab?-1:remaining;
            if(clock!=displayedTime)
            {
                if(town&&clock< -11)gradeKick=1;
                displayedTime=clock;
                time.text=town?"LV."+d.CityGrade:clock<0?"--:--":clock==60?"01:00":"00:"+clock.ToString("00");
            }
            gradeBacking.gameObject.SetActive(town);
            gradeKick=Mathf.MoveTowards(gradeKick,0,dt*3.3f);
            scoreKick=Mathf.MoveTowards(scoreKick,0,dt*3.6f);
            bool motion=!game.ReducedEffects;
            float gradePop=motion&&town?gradeKick:0;
            float scorePop=motion?scoreKick:0;
            time.fontSize=town?58:46;
            time.rectTransform.localScale=Vector3.one*(1f+gradePop*.15f);
            time.color=remaining<=10&&!lab&&!town?Pink:Color.Lerp(AmberLed,Cream,gradePop);
            score.rectTransform.localScale=Vector3.one*(1f+scorePop*.085f);
            score.color=Color.Lerp(SignalYellow,Cream,scorePop);
            int scoreOnMeter=d.Score-d.ComboBonus-BonusDuringTally;
            int difference=scoreOnMeter-displayedScore;
            int currentScore=displayedScore<0||difference<0?scoreOnMeter:
                displayedScore+Mathf.CeilToInt(difference*(1f-Mathf.Exp(-dt*16f)));
            if(currentScore!=displayedScore||d.Quota!=displayedQuota)
            {
                displayedScore=currentScore;displayedQuota=d.Quota;
                score.text=d.Quota>0?Format(currentScore)+" / "+Format(d.Quota):Format(currentScore);
                score.fontSize=score.text.Length>14?52:score.text.Length>11?57:66;
                progress.rectTransform.sizeDelta=new Vector2(405*(d.Quota>0?Mathf.Clamp01((float)d.Score/d.Quota):1),6);
            }
            if(d!=displayedDriving||d.Round!=displayedRound||lab!=displayedLab||finalLab!=displayedFinalLab)
            {
                displayedDriving=d;displayedRound=d.Round;displayedLab=lab;displayedFinalLab=finalLab;
                roundCount.text=lab?(finalLab?"五棟連鎖試験":"操作試験"):game.PatrolIndex>=0?
                    $"巡回 {game.PatrolIndex+1} ／ {PatrolRun.Stops.Length}":$"第 {d.Round} ／ 3 ラウンド";
                location.text=District.All[game.CityIndex].Name+"  /  "+d.Rule.Name;
            }
            if(town)
            {
                roundCount.text="車体の解体力";
                location.text=game.TownLocation;
            }
            scoreHeading.text=town?"スコア":"得点 ／ ノルマ";
            if(town)
            {
                float meter=game.TownScrapGoal>0?Mathf.Clamp01((float)game.TownScrap/game.TownScrapGoal):1f;
                progress.rectTransform.sizeDelta=new Vector2(405*meter,6);
            }
            progress.color=town&&game.TownUpgradeQueued?MintLed:SignalYellow;
            mapKey.gameObject.SetActive(town&&running);
            locationSource.text=town&&game.ActiveRealMap==null?"潮見市　連続走行":"© OpenStreetMap contributors";
            DrawFuel(d);
            if(fuelRecoveryTime>0)
            {
                fuelRecoveryTime-=dt;
                fuelRecovery.enabled=fuelRecoveryTime>0;
                fuelRecovery.color=new Color(Cyan.r,Cyan.g,Cyan.b,Mathf.Clamp01(fuelRecoveryTime*3f));
            }
            notice.text=settling&&string.IsNullOrEmpty(message)?"連鎖を集計中":message;
            instruction.text=running
                ?drivingHint!=""?drivingHint:
                    lab?(finalLab?"W＋A＋Space　突入　／　P　同じ走行を再生　／　0〜3　終盤改造を比較":
                    "W＋A　道に沿って走る　／　Space　ダッシュ　／　P　再生　／　R　初期位置"):
                    town?"":d.Score>=d.Quota&&!choosing?"Enter　作業を締める　／　走り続けて得点を伸ばす":
                    d.Tick<260?"WASD／左スティック　操舵　／　Space／RT　長押しでダッシュ":
                    d.Round==1&&d.Tick<720?"角の手前でダッシュを離し、路面の矢印に沿って横道へ":""
                :"";
            Vector2 car=UiPoint(camera,CityWorld.XYZ(d.Position,2.4f));
            bool localCombo=d.Combo>1&&d.ComboBuildings==0&&!settling&&!ShowingComboPayout;
            combo.gameObject.SetActive(localCombo);
            comboLine.enabled=localCombo;
            if(localCombo)
            {
                if(d.Combo!=displayedCombo){displayedCombo=d.Combo;combo.text="×"+d.Combo;}
                bool rising=d.Combo is 6 or 7 or 13 or 14 or 15;
                var accent=d.Combo>=16?Amplified:d.Combo>=8?Pink:rising?Cream:Gold;
                combo.color=comboLine.color=accent;
                combo.rectTransform.localScale=Vector3.one*(rising&&!game.ReducedEffects?
                    1f+.19f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,1f,d.ComboRemaining)):1f);
                combo.rectTransform.anchoredPosition=new Vector2(car.x-91,car.y+66);
                comboLine.rectTransform.anchoredPosition=new Vector2(car.x-39,car.y+12);
                comboLine.rectTransform.sizeDelta=new Vector2(78*d.ComboRemaining,4);
            }
            UpdateComboDisplay(dt,d,camera);
            UpdateScores(camera,car,dt);
        }

        private void UpdateScores(Camera camera,Vector2 car,float dt)
        {
            int active=0;
            foreach(var p in fly)
            {
                if(!p.Text.gameObject.activeSelf) continue;
                p.Age+=dt;
                if(p.Age>=p.Life)
                {
                    p.Text.gameObject.SetActive(false);
                    p.Leader.enabled=false;
                    continue;
                }
                p.Bounce=1f+.23f*Mathf.Sin(Mathf.Min(p.Age/.20f,1f)*Mathf.PI);
                int insert=active;
                while(insert>0&&ordered[insert-1].Priority<p.Priority)
                {
                    ordered[insert]=ordered[insert-1];insert--;
                }
                ordered[insert]=p;
                active++;
            }
            if(active==0)return;

            float width=root.rect.width,height=root.rect.height;
            scorePlacement.Reset(new Rect(17,-height+158,width-34,height-304));
            scorePlacement.Reserve(new Rect(car.x-82,car.y-63,164,140));
            float extraWidth=width-DesignSize.x;
            if(notice.text.Length>0)scorePlacement.Reserve(new Rect(579+extraWidth*.5f,-228,762,77));
            var payoutRect=CurrentPayoutRect();
            if(payoutRect!=null)
            {
                var half=payoutRect.sizeDelta*(payoutRect.localScale.x*.5f);
                float angle=payoutRect.localEulerAngles.z*Mathf.Deg2Rad;
                float c=Mathf.Abs(Mathf.Cos(angle)),s=Mathf.Abs(Mathf.Sin(angle));
                var size=new Vector2(half.x*c+half.y*s,half.x*s+half.y*c);
                var center=new Vector2(width*payoutRect.anchorMin.x,-height*(1-payoutRect.anchorMin.y))+payoutRect.anchoredPosition;
                scorePlacement.Reserve(new Rect(center-size,size*2f));
            }
            if(commissionPanel.gameObject.activeInHierarchy)scorePlacement.Reserve(new Rect(28,-262,505,94));
            if(patrolPanel.gameObject.activeInHierarchy)scorePlacement.Reserve(new Rect(28,-262,505,94));
            if(townPanel.gameObject.activeInHierarchy)
                scorePlacement.Reserve(new Rect(25,townPanel.anchoredPosition.y-townPanel.sizeDelta.y,478,townPanel.sizeDelta.y));
            if(townMapPanel.gameObject.activeInHierarchy)
                scorePlacement.Reserve(new Rect(23,townMapPanel.anchoredPosition.y-560,577,569));
            if(sitePanel.gameObject.activeInHierarchy)
                scorePlacement.Reserve(new Rect(28,sitePanel.anchoredPosition.y-83,505,90));
            if(commissionTag.gameObject.activeInHierarchy)
            {
                Vector2 tag=commissionTag.anchoredPosition;
                scorePlacement.Reserve(new Rect(tag.x-4,tag.y-42,158,46));
            }
            if(finalTest.gameObject.activeInHierarchy)scorePlacement.Reserve(new Rect(1426+extraWidth,-503,467,361));
            if(pursuitPanel.gameObject.activeInHierarchy)
                scorePlacement.Reserve(new Rect(1426+extraWidth,-180,467,67));
            if(modFeedback.gameObject.activeInHierarchy)
            {
                Vector2 at=modFeedback.anchoredPosition;
                scorePlacement.Reserve(new Rect(at.x-7+extraWidth,at.y-108,467,115));
            }

            for(int i=0;i<active;i++)
            {
                var p=ordered[i];
                Vector2 source=UiPoint(camera,p.At);
                float rise=Mathf.Lerp(17,p.House?110:64,Mathf.Clamp01(p.Age/p.Life*1.65f));
                Vector2 natural=source+Vector2.up*rise;
                Vector2 half=p.Half*p.Bounce;
                p.Leader.enabled=false;
                if(source.x<-160||source.x>width+160||source.y>150||source.y<-height-130||
                    !scorePlacement.TryPlace(natural,half,p.Shift,out Vector2 center))
                {
                    p.Text.enabled=false;
                    continue;
                }
                p.Text.enabled=true;
                p.Shift=center-natural;
                p.Text.rectTransform.anchoredPosition=center;
                p.Text.rectTransform.localScale=Vector3.one*p.Bounce;
                var color=p.Amplification>1?Amplified:p.House?Gold:p.Split?Cyan:Cream;
                color.a=Mathf.Clamp01((p.Life-p.Age)/(p.House?.37f:.23f));
                p.Text.color=color;
                if(p.House&&p.Shift.sqrMagnitude>43f*43f)
                    DrawScoreLeader(p.Leader,source,center,half,color);
            }
        }

        private static void DrawScoreLeader(Image line,Vector2 source,Vector2 center,Vector2 half,Color color)
        {
            Vector2 towardSource=source-center;
            float factor=Mathf.Max(Mathf.Abs(towardSource.x)/half.x,Mathf.Abs(towardSource.y)/half.y);
            if(factor<1.12f)return;
            Vector2 tip=center+towardSource/factor;
            Vector2 delta=tip-source;
            if(delta.sqrMagnitude<14f*14f)return;
            var transform=line.rectTransform;
            transform.anchoredPosition=source;
            transform.sizeDelta=new Vector2(delta.magnitude,1.8f);
            transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            color.a*=.39f;
            line.color=color;
            line.enabled=true;
        }

        public void Hit(Impact hit,bool buildingRun)
        {
            if(hit.Recovered>=.5f)
            {
                fuelRecovered=hit.Recovered+(fuelRecoveryTime>.45f?fuelRecovered:0);
                fuelRecoveryTime=.83f;
                fuelRecovery.text="破片回収 ＋"+Mathf.RoundToInt(fuelRecovered);
                fuelRecovery.enabled=true;
            }
            if(ShowingComboPayout&&comboDisplayAge<.55f)return;
            if(hit.Target.Building)
            {
                foreach(var p in fly)
                {
                    p.Text.gameObject.SetActive(false);
                    p.Leader.enabled=false;
                }
            }
            else if(buildingRun)return;
            Piece chosen=null;
            bool aggregate=false;
            foreach(var p in fly)
            {
                if(!p.Text.gameObject.activeSelf) {if(chosen==null)chosen=p;continue;}
                if(hit.Target.Tier==1 && !p.House && p.Split==hit.Split && p.Age<.11f &&
                    Vector3.Distance(p.At,CityWorld.XYZ(hit.Target.Position,p.At.y))<5.5f)
                {
                    chosen=p;aggregate=true;break;
                }
            }
            if(chosen==null)
            {
                foreach(var p in fly)
                    if(!p.House&&(chosen==null||p.Age>chosen.Age))chosen=p;
            }
            if(chosen==null) return;
            chosen.At=CityWorld.XYZ(hit.Target.Position,hit.Target.Building?hit.Target.Height*.57f:1.42f);
            chosen.Age=0;chosen.House=hit.Target.Building;chosen.Split=hit.Split;
            chosen.Shift=Vector2.zero;
            chosen.Amplification=hit.Amplification;
            chosen.Points=hit.Score-hit.FiveBonus-hit.SiteBonus+(aggregate?chosen.Points:0);
            chosen.Life=chosen.House?.50f:.65f;
            chosen.Text.text=(chosen.Amplification>1?$"<size=25>×{chosen.Amplification} </size>":"")+"+"+Format(chosen.Points);
            chosen.Text.fontSize=chosen.House?Mathf.Clamp(37+chosen.Points/1400,38,53):29;
            chosen.Half=new Vector2(Mathf.Ceil(chosen.Text.preferredWidth)*.5f+8f,chosen.Text.fontSize*.51f+6f);
            chosen.Text.rectTransform.sizeDelta=chosen.Half*2f;
            chosen.Text.enabled=true;
            chosen.Leader.enabled=false;
            var outline=chosen.Text.GetComponent<Outline>();
            outline.effectColor=chosen.House?new Color32(105,28,103,255):Ink;
            outline.effectDistance=chosen.House?new Vector2(3.5f,-3.5f):new Vector2(1.9f,-1.9f);
            chosen.Text.gameObject.SetActive(true);
        }

        public void ClearPopups()
        {
            comboDisplayAge=comboDisplayTime=0;
            comboDisplay.gameObject.SetActive(false);
            comboAtmosphere.gameObject.SetActive(false);
            nextBuildingTag.gameObject.SetActive(false);
            displayedScore=-1;
            ClearScoreLabels();
            fuelRecoveryTime=fuelRecovered=0;
            fuelRecovery.enabled=false;
        }

        private void ClearScoreLabels()
        {
            foreach(var p in fly)
            {
                p.Text.gameObject.SetActive(false);
                p.Leader.enabled=false;
            }
        }

        private Vector2 UiPoint(Camera cam, Vector3 p)
        {
            Vector3 viewport=cam.WorldToViewportPoint(p);
            return new Vector2(viewport.x*root.rect.width,-(1-viewport.y)*root.rect.height);
        }
        private void AudioToggle(RectTransform parent,float x,float y)
        {
            ActionButton(parent,game.Muted?"消音中":"音声あり","M　切り替え",x,y,318,62,()=>game.ToggleSound());
        }
        private void ResetMenu(Color wash=default)
        {
            ClearLayer(screen);
            menuWash.color=wash;menuWash.enabled=wash.a>0;
            menuShade.enabled=false;
        }
        private static void Focus(Text label) => EventSystem.current.SetSelectedGameObject(label.transform.parent.gameObject);

        private static void ClearLayer(RectTransform layer)
        {
            for(int i=layer.childCount-1;i>=0;i--)
            {
                var child = layer.GetChild(i).gameObject;
                child.SetActive(false); UnityEngine.Object.Destroy(child);
            }
        }
        private static RectTransform Full(RectTransform parent,string name)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent,false);t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;t.offsetMin=t.offsetMax=Vector2.zero;
            return t;
        }

        private static RectTransform DesignFrame(RectTransform parent,string name,Vector2 anchor)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent,false);
            t.anchorMin=t.anchorMax=t.pivot=anchor;
            t.sizeDelta=DesignSize;t.anchoredPosition=Vector2.zero;
            return t;
        }
        private static RectTransform Pin(RectTransform p,string name,float x,float y,float w,float h)
        {
            var tr=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            tr.SetParent(p,false);
            tr.anchorMin=tr.anchorMax=new Vector2(0,1);tr.pivot=new Vector2(0,1);
            tr.anchoredPosition=new Vector2(x,-y);tr.sizeDelta=new Vector2(w,h);
            return tr;
        }
        private static Image Block(RectTransform p,string name,float x,float y,float w,float h,Color c)
        {
            var t=Pin(p,name,x,y,w,h);
            var image=t.gameObject.AddComponent<Image>();image.color=c;image.raycastTarget=false;
            return image;
        }
        private static void Corner(RectTransform p,float x,float y,float w,float h)
        {
            Block(p,"Readout backing",x,y,w,h,new Color32(13,17,21,228));
            Block(p,"Readout rule",x,y,w,1,InkRule);
        }
        private Text Label(RectTransform p,string value,float x,float y,float w,float h,int size,Color c,
                           bool code=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var tr=Pin(p,string.IsNullOrEmpty(value)?"Label":value,x,y,w,h);
            var label=tr.gameObject.AddComponent<Text>();
            label.font=code && !ContainsJapanese(value)?mono:display;
            label.text=value;label.fontSize=size;label.color=c;label.alignment=align;label.raycastTarget=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Overflow;
            return label;
        }
        private static bool ContainsJapanese(string value)
        {
            foreach(char c in value)
                if(c>=0x2e80 && c<=0xffef)return true;
            return false;
        }
        private Text ActionButton(RectTransform p,string title,string detail,float x,float y,float w,float h,
                                  Action act,Color? accent=null,bool active=false,float contentInset=21,bool chevron=true,bool paper=false)
        {
            var background=Block(p,title,x,y,w,h,Color.white);
            background.raycastTarget=true;
            background.canvasRenderer.cullTransparentMesh=false;
            var t=background.rectTransform;
            var button=t.gameObject.AddComponent<Button>();button.targetGraphic=background;
            var colors=ColorBlock.defaultColorBlock;
            Color highlight=paper?new Color32(99,80,37,35):new Color32(230,215,174,29);
            colors.normalColor=active?SignalYellow:new Color32(24,21,15,1);
            colors.highlightedColor=active?new Color32(255,215,107,255):highlight;
            colors.selectedColor=active?new Color32(255,206,82,255):highlight;
            colors.pressedColor=active?new Color32(215,156,37,255):new Color32(157,127,68,75);
            colors.disabledColor=paper?new Color32(173,161,133,58):new Color32(63,63,61,83);
            background.canvasRenderer.SetColor(colors.normalColor);
            colors.fadeDuration=.10f;button.colors=colors;
            button.onClick.AddListener(()=>act());
            Color c=active||paper?PaperInk:accent??Cream;
            if(!active&&h>=40)Block(t,"Row rule",0,h-1,w,1,paper?new Color32(102,84,51,95):InkRule);
            float headHeight=detail.Length==0?h:h<75?36:50;
            var heading=Label(t,title,contentInset,0,w-contentInset-(chevron?37:7),headHeight,h<75?28:40,c);
            heading.fontStyle=FontStyle.Bold;
            if(detail.Length!=0)
                Label(t,detail,contentInset+1,headHeight-2,w-contentInset-(chevron?36:10),h-headHeight-1,h<75?17:21,
                    paper||active?PaperNote:Muted);
            if(chevron)Label(t,"›",w-34,0,27,h,34,active||paper?PaperInk:SignalYellow,false,TextAnchor.MiddleCenter);
            return heading;
        }
        private static void Outline(Text t,Color color,float pixels)
        {
            var o=t.gameObject.AddComponent<Outline>();o.effectColor=color;o.effectDistance=new Vector2(pixels,-pixels);
        }
        private static string Format(int value)=>value.ToString("N0",CultureInfo.InvariantCulture);
    }
}
