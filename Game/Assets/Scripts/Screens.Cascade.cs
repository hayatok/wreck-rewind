using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private RectTransform comboDisplay;
        private CanvasGroup comboFade;
        private Text comboTitle,comboValue,comboStatus;
        private Image comboFuse;
        private RectTransform nextBuildingTag;
        private Image comboBackground,receiptRule;
        private readonly Font impactFigures;
        private PayoutRays comboAtmosphere;
        private RectTransform payoutHero,payoutBonusPlate;
        private CanvasGroup payoutHeroFade;
        private Text payoutAmount,payoutShadow,payoutAccent,payoutDetails,payoutBonus;
        private Image payoutSlash;
        private float comboDisplayAge,comboDisplayTime;
        private int comboDisplayTier,comboAward,comboReadout,tallyBonus,payoutHits;
        private enum ComboPhase { Live, Tally, Locked }
        private ComboPhase comboPhase;
        public bool ShowingComboPayout=>comboDisplay.gameObject.activeSelf&&comboPhase!=ComboPhase.Live;
        private int BonusDuringTally=>ShowingComboPayout&&comboPhase==ComboPhase.Tally?tallyBonus:0;
        public const float TallySeconds=.42f;
        public static float TallyDuration(int tier)=>tier>=3?.54f:.28f;

        private void MakeComboDisplay()
        {
            MakeCabinetBurst();
            comboAtmosphere=Full(fxLayer,"Payout convergence").gameObject.AddComponent<PayoutRays>();
            comboAtmosphere.gameObject.SetActive(false);

            nextBuildingTag=Pin(hudLayer,"Next building tag",0,0,42,39);
            nextBuildingTag.pivot=new Vector2(.5f,.5f);
            Block(nextBuildingTag,"Pending impact",0,0,42,32,SignalYellow);
            Label(nextBuildingTag,"次",0,0,42,32,19,PaperInk,false,TextAnchor.MiddleCenter).fontStyle=FontStyle.Bold;
            var point=Block(nextBuildingTag,"Impact pointer",17,28,8,8,SignalYellow).rectTransform;
            point.localRotation=Quaternion.Euler(0,0,45);
            nextBuildingTag.gameObject.SetActive(false);

            const float width=660f,height=148f;
            comboDisplay=Pin(hudLayer,"Cascade display",0,0,width,height);
            comboDisplay.pivot=new Vector2(.5f,.5f);
            comboDisplay.anchorMin=comboDisplay.anchorMax=new Vector2(.5f,.23f);
            comboDisplay.anchoredPosition=Vector2.zero;
            comboFade=comboDisplay.gameObject.AddComponent<CanvasGroup>();
            comboFade.interactable=comboFade.blocksRaycasts=false;
            comboBackground=Block(comboDisplay,"Score print stock",0,0,width,height,Paper);
            receiptRule=Block(comboDisplay,"Score print line",30,114,width-60,2,PaperInk);
            comboTitle=Label(comboDisplay,"連鎖",59,4,542,31,25,PaperInk,false,TextAnchor.MiddleCenter);
            comboTitle.fontStyle=FontStyle.Bold;
            comboValue=Figures(comboDisplay,"",59,33,542,69,88,PaperInk,TextAnchor.MiddleCenter);
            comboValue.font=impactFigures;
            comboValue.horizontalOverflow=HorizontalWrapMode.Overflow;
            comboStatus=Label(comboDisplay,"",36,117,588,27,19,PaperInk,false,TextAnchor.MiddleCenter);
            comboFuse=Block(comboDisplay,"Chain window",29,height-6,width-58,4,MintLed);
            comboDisplay.gameObject.SetActive(false);

            payoutHero=Pin(hudLayer,"Payout typography",0,0,1460,420);
            payoutHero.anchorMin=payoutHero.anchorMax=new Vector2(.5f,.44f);
            payoutHero.pivot=new Vector2(.5f,.5f);
            payoutHeroFade=payoutHero.gameObject.AddComponent<CanvasGroup>();
            payoutHeroFade.blocksRaycasts=payoutHeroFade.interactable=false;
            payoutSlash=Block(payoutHero,"Impact slash",111,253,1238,13,SignalYellow);
            payoutSlash.rectTransform.localRotation=Quaternion.Euler(0,0,-2.5f);
            Block(payoutHero,"Combo detail shadow",565,358,433,44,Ink);
            Block(payoutHero,"Combo detail banner",555,349,433,44,Paper);
            payoutDetails=Label(payoutHero,"",567,349,407,44,26,PaperInk,false,TextAnchor.MiddleCenter);
            payoutDetails.fontStyle=FontStyle.Bold;
            payoutBonusPlate=Pin(payoutHero,"Bonus banner",1010,336,310,48);
            Block(payoutBonusPlate,"Bonus shadow",8,7,310,48,Ink);
            Block(payoutBonusPlate,"Bonus face",0,0,310,48,new Color32(19,18,24,248));
            Block(payoutBonusPlate,"Bonus edge",0,0,5,48,Cyan);
            payoutBonus=Label(payoutBonusPlate,"",13,0,280,48,23,Cream,false,TextAnchor.MiddleCenter);
            payoutBonus.horizontalOverflow=HorizontalWrapMode.Overflow;
            Block(payoutHero,"Stamp backing",129,28,320,61,new Color32(19,18,24,248));
            Block(payoutHero,"Stamp edge",129,28,7,61,SignalYellow);
            Label(payoutHero,"獲得確定",156,28,266,61,47,Cream,false,TextAnchor.MiddleCenter).fontStyle=FontStyle.Bold;
            payoutShadow=PayoutNumber(14,72,new Color32(13,13,21,255),16);
            payoutAccent=PayoutNumber(13,60,new Color32(223,77,85,255),4);
            payoutAmount=PayoutNumber(0,53,SignalYellow,6);
            payoutHero.gameObject.SetActive(false);
        }

        private Text PayoutNumber(float x,float y,Color tint,float stroke)
        {
            var value=Figures(payoutHero,"",x,y,1460,239,248,tint,TextAnchor.MiddleCenter);
            value.font=impactFigures;
            value.horizontalOverflow=HorizontalWrapMode.Overflow;
            Outline(value,Ink,stroke);
            return value;
        }

        public void BeginComboPayout(ComboPayout payout)
        {
            ClearScoreLabels();
            ShowComboDisplay(ComboPhase.Tally,payout.Tier,TallyDuration(payout.Tier)+.15f);
            comboTitle.text="連鎖得点を集計中";
            comboStatus.text=PayoutDetail(payout);
            comboValue.text=game.ReducedEffects?"…":"+0";
            comboAward=payout.Points;
            tallyBonus=payout.Bonus;
        }

        public void CloseComboPayout()
        {
            comboDisplay.gameObject.SetActive(false);
            comboAtmosphere.gameObject.SetActive(false);
            payoutHero.gameObject.SetActive(false);
            CloseCabinetBurst();
        }

        public void ConfirmComboPayout(ComboPayout payout)
        {
            ShowComboDisplay(ComboPhase.Locked,payout.Tier,payout.Tier>=3?1.54f:.98f);
            comboTitle.text="獲得確定";
            comboValue.text="+"+Format(payout.Points);
            comboStatus.text=PayoutDetail(payout)+(payout.Bonus>0?$"　／　ボーナス +{Format(payout.Bonus)}":"");
            payoutHits=payout.Count;
            scoreKick=payout.Tier>=3?1f:.52f;
            payoutDetails.text=PayoutDetail(payout);
            payoutBonusPlate.gameObject.SetActive(payout.Bonus>0);
            payoutBonus.text=$"ボーナス +{Format(payout.Bonus)}";
            string amount=comboValue.text;
            comboValue.fontSize=amount.Length>12?82:96;
            int size=amount.Length<=9?268:amount.Length<=11?242:amount.Length<=13?214:182;
            payoutAmount.fontSize=payoutShadow.fontSize=payoutAccent.fontSize=size;
            payoutAmount.text=payoutShadow.text=payoutAccent.text=amount;
        }

        private static string PayoutDetail(ComboPayout payout)=>payout.Buildings>0?
            $"{payout.Buildings}棟崩壊　／　{payout.Count}連鎖":$"{payout.Count}連鎖";

        private void ShowComboDisplay(ComboPhase phase,int tier,float duration)
        {
            comboDisplayAge=comboAward=comboReadout=0;
            comboAtmosphere.gameObject.SetActive(false);
            payoutHero.gameObject.SetActive(false);
            comboPhase=phase;
            comboDisplayTier=tier;
            comboDisplayTime=duration;
            bool print=phase==ComboPhase.Locked;
            comboBackground.color=print?SignalYellow:new Color32(10,13,16,213);
            comboTitle.color=print?PaperInk:phase==ComboPhase.Live?Cream:SignalYellow;
            comboValue.color=print?PaperInk:Cream;
            comboStatus.color=print?PaperInk:Cream;
            comboValue.fontSize=print?96:80;
            receiptRule.enabled=print;
            comboDisplay.gameObject.SetActive(true);
        }

        private void UpdateComboDisplay(float dt,Driving run,Camera camera)
        {
            var upcoming=run.PendingBuilding;
            bool newCascade=run.ComboBuildings>0||upcoming is {Broken:false};
            bool activeTag=upcoming is {Broken:false};
            if(activeTag)
            {
                Vector2 point=UiPoint(camera,CityWorld.XYZ(upcoming.Position,upcoming.Height+1.3f));
                activeTag=point.x>54&&point.x<root.rect.width-54&&point.y< -150&&point.y> -root.rect.height+165;
                nextBuildingTag.anchoredPosition=point;
            }
            if(nextBuildingTag.gameObject.activeSelf!=activeTag)nextBuildingTag.gameObject.SetActive(activeTag);
            if(!ShowingComboPayout)
            {
                bool live=run.ComboBuildings>0&&run.Combo>0;
                if(!live)
                {
                    comboDisplay.gameObject.SetActive(false);
                    return;
                }
                if(!comboDisplay.gameObject.activeSelf)ShowComboDisplay(ComboPhase.Live,0,0);
                comboTitle.text="解体した建物";
                comboValue.text=run.ComboBuildings.ToString("00");
                comboStatus.text=run.PendingBuilding!=null?$"{run.Combo}連鎖　／　次の着弾":$"{run.Combo}連鎖";
                comboFuse.enabled=true;
                comboFuse.rectTransform.sizeDelta=new Vector2(602*run.ComboRemaining,4);
                comboFuse.color=run.PendingBuilding!=null?AmberLed:MintLed;
            }
            if(!comboDisplay.gameObject.activeSelf)return;
            comboDisplayAge+=dt;
            float remaining=comboDisplayTime-comboDisplayAge;
            if(remaining<=0&&comboPhase!=ComboPhase.Live)
            {
                comboDisplay.gameObject.SetActive(false);
                comboAtmosphere.gameObject.SetActive(false);
                payoutHero.gameObject.SetActive(false);
                return;
            }
            bool reduced=game.ReducedEffects;
            bool locked=comboPhase==ComboPhase.Locked,livePhase=comboPhase==ComboPhase.Live;
            bool major=comboDisplayTier>=3;
            bool featured=locked&&major&&!newCascade&&!game.TownStrikeWarning&&!reduced;
            float hit=Mathf.Clamp01(1-comboDisplayAge/.24f);
            float scale=locked?.86f+(reduced?0:hit*.12f):livePhase?.69f:major?.94f:.74f;
            comboDisplay.localScale=Vector3.one*scale;
            comboDisplay.localRotation=Quaternion.Euler(0,0,reduced||livePhase||game.TownStrikeWarning?0:locked?5.5f:3.5f);
            comboDisplay.anchorMin=comboDisplay.anchorMax=new Vector2(.5f,.23f);
            comboFade.alpha=featured?0:livePhase?1:Mathf.Clamp01(remaining/.26f);
            comboFuse.enabled=livePhase;
            UpdatePayoutHero(featured,remaining);
            if(comboPhase==ComboPhase.Tally&&!reduced)
            {
                float progress=Mathf.Clamp01(comboDisplayAge/TallyDuration(comboDisplayTier));
                int tally=Mathf.FloorToInt(comboAward*.94f*progress);
                if(tally!=comboReadout)
                {
                    comboReadout=tally;
                    comboValue.text="+"+Format(tally);
                }
            }
        }

        private void UpdatePayoutHero(bool featured,float remaining)
        {
            payoutHero.gameObject.SetActive(featured);
            const float raysDuration=.86f;
            if(featured&&comboDisplayAge<raysDuration)
                comboAtmosphere.Show(comboDisplayAge/raysDuration,payoutHits>=16);
            else comboAtmosphere.gameObject.SetActive(false);
            if(!featured)return;

            float entry=Mathf.Clamp01(comboDisplayAge/.24f);
            float inertia=(1-entry)*(1-entry);
            float recoil=Mathf.Sin(entry*Mathf.PI)*.13f;
            float leave=1-Mathf.Clamp01(remaining/.29f);
            payoutHero.localScale=Vector3.one*(.99f+.18f*inertia+recoil-.16f*leave);
            payoutHero.localRotation=Quaternion.Euler(0,0,8f+11f*inertia-3f*leave);
            payoutHero.anchoredPosition=new Vector2(-135f*inertia+165f*leave,43f+96f*inertia-32f*leave);
            payoutHeroFade.alpha=1-leave;
            payoutAmount.color=Color.Lerp(SignalYellow,Cream,Mathf.Clamp01(1-comboDisplayAge/.115f));
            payoutSlash.color=Color.Lerp(SignalYellow,Cyan,entry*.58f);
        }

        private RectTransform CurrentPayoutRect()
        {
            if(payoutHero.gameObject.activeSelf)return payoutHero;
            return comboDisplay.gameObject.activeSelf?comboDisplay:null;
        }
    }
}
