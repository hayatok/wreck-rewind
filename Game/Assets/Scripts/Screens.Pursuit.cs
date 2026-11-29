using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private RectTransform pursuitPanel,moduleStrip;
        private Image armorFill,armorAfterimage,guardStripe,guardWash;
        private Text pursuitCall,armorNumber,armorDelta;
        private readonly Image[] waveLamps=new Image[10];
        private readonly Text[] moduleRanks=new Text[TownLoadout.ItemCount];
        private readonly Image[] moduleLamps=new Image[TownLoadout.ItemCount];
        private readonly int[] shownRanks=new int[TownLoadout.ItemCount];
        private readonly float[] rankKick=new float[TownLoadout.ItemCount];
        private int lastArmor,lastArmorMax,lastShownWave;
        private float armorEcho=1,armorDeltaLife,waveKick;
        private static readonly Color GuardRed=new Color32(249,133,107,255);

        private void MakePursuitHud(RectTransform topRight,RectTransform bottomRight)
        {
            pursuitPanel=Pin(topRight,"Vehicle integrity and security",1433,120,452,52);
            Block(pursuitPanel,"Monitor face",0,0,452,52,new Color32(10,16,21,202));
            guardWash=Block(pursuitPanel,"Security lamp cover",0,0,225,52,new Color32(249,133,107,0));
            guardStripe=Block(pursuitPanel,"Warning stripe",0,0,5,52,GuardRed);
            Block(pursuitPanel,"Instrument divider",225,10,1,31,InkRule);
            pursuitCall=Label(pursuitPanel,"",13,1,205,32,19,GuardRed);
            pursuitCall.fontStyle=FontStyle.Bold;
            for(int i=0;i<waveLamps.Length;i++)
            {
                waveLamps[i]=Block(pursuitPanel,"Security phase lamp",15+20*i,36,15,6,Subtle);
                waveLamps[i].rectTransform.localRotation=Quaternion.Euler(0,0,-11);
            }
            Label(pursuitPanel,"耐久",239,5,50,21,15,Cream);
            armorDelta=Figures(pursuitPanel,"",286,4,48,23,19,GuardRed);
            armorDelta.enabled=false;
            armorNumber=Figures(pursuitPanel,"",322,-1,116,33,26,Cream,TextAnchor.MiddleRight);
            armorNumber.font=impactFigures;
            armorNumber.horizontalOverflow=HorizontalWrapMode.Overflow;
            Block(pursuitPanel,"Armor track",239,32,198,8,new Color32(83,79,67,255));
            armorAfterimage=Block(pursuitPanel,"Armor afterimage",239,32,198,8,GuardRed);
            armorFill=Block(pursuitPanel,"Armor level",239,32,198,8,SignalYellow);
            for(int i=1;i<8;i++)Block(pursuitPanel,"Armor tick",239+198*i/8f,32,1,8,new Color32(14,19,24,126));
            pursuitPanel.gameObject.SetActive(false);

            moduleStrip=Pin(bottomRight,"Fitted equipment",1456,995,429,51);
            Block(moduleStrip,"Equipment face",0,0,429,51,new Color32(10,16,21,202));
            Label(moduleStrip,"装備",10,3,44,44,16,Cream);
            for(int i=0;i<moduleRanks.Length;i++)
            {
                float left=60+i*60;
                var item=(TownItem)i;
                Block(moduleStrip,"Equipment divider",left-2,9,1,32,new Color32(81,80,73,210));
                Glyph(moduleStrip,left+4,12,25).Show(TownLoadout.Emblem(item),TownLoadout.ColorOf(item));
                moduleRanks[i]=Figures(moduleStrip,"",left+29,5,24,41,25,TownLoadout.ColorOf(item),TextAnchor.MiddleCenter);
                moduleRanks[i].font=impactFigures;
                moduleRanks[i].horizontalOverflow=HorizontalWrapMode.Overflow;
                moduleLamps[i]=Block(moduleStrip,"Module rank strip",left+4,43,48,3,Subtle);
            }
            moduleStrip.gameObject.SetActive(false);
        }

        public void PursuitHud(TownPursuit pursuit,TownLoadout loadout,int tick)
        {
            bool visible=pursuit?.Active==true;
            bool resumed=visible&&!pursuitPanel.gameObject.activeSelf;
            pursuitPanel.gameObject.SetActive(visible);
            bool motion=!game.ReducedEffects;
            float dt=Time.unscaledDeltaTime;
            bool hasItems=loadout is {InstalledCount:>0};
            moduleStrip.gameObject.SetActive(hasItems);
            if(hasItems)
                for(int i=0;i<moduleRanks.Length;i++)
                {
                    int rank=loadout.Rank((TownItem)i);
                    string value=rank==0?"–":rank.ToString();
                    if(moduleRanks[i].text!=value)moduleRanks[i].text=value;
                    if(shownRanks[i]!=rank)
                    {
                        shownRanks[i]=rank;
                        rankKick[i]=motion&&rank>0?1:0;
                    }
                    rankKick[i]=Mathf.MoveTowards(rankKick[i],0,dt*3.3f);
                    var tint=TownLoadout.ColorOf((TownItem)i);
                    moduleRanks[i].color=rank==0?Muted:Color.Lerp(tint,Cream,rankKick[i]);
                    moduleRanks[i].rectTransform.localScale=Vector3.one*(1f+(motion?rankKick[i]*.19f:0));
                    moduleLamps[i].color=rank==0?Subtle:rank is 5 or TownLoadout.MaxRank?Cream:tint;
                    moduleLamps[i].rectTransform.sizeDelta=new Vector2(8+rank*4f,3);
                }
            if(!visible){lastArmorMax=0;return;}
            float health=(float)pursuit.Health/pursuit.MaxHealth;
            if(resumed||lastArmorMax!=pursuit.MaxHealth)
            {
                lastArmor=pursuit.Health;
                lastArmorMax=pursuit.MaxHealth;
                lastShownWave=pursuit.Wave;
                armorEcho=health;
                armorDeltaLife=waveKick=0;
            }
            if(pursuit.Wave!=lastShownWave)
            {
                lastShownWave=pursuit.Wave;
                waveKick=motion?1:0;
            }
            waveKick=Mathf.MoveTowards(waveKick,0,dt*2.4f);
            var signal=pursuit.StrikeWarning?SignalYellow:Color.Lerp(GuardRed,Cream,waveKick);
            guardStripe.color=signal;
            guardWash.color=new Color(signal.r,signal.g,signal.b,pursuit.StrikeWarning?.27f:.06f+waveKick*.18f);
            for(int i=0;i<waveLamps.Length;i++)
                waveLamps[i].color=i<pursuit.Wave?signal:i==pursuit.Wave?new Color32(142,116,78,255):Subtle;
            string call=pursuit.StrikeWarning?"砲撃範囲から離脱":
                pursuit.Wave==0?$"襲撃まで {TownPursuit.WarningSeconds(tick):00} 秒":
                    $"警備波 {pursuit.Wave}　接近 {pursuit.Alive}機";
            if(pursuitCall.text!=call)pursuitCall.text=call;
            pursuitCall.color=signal;
            string number=$"{pursuit.Health} / {pursuit.MaxHealth}";
            if(armorNumber.text!=number)armorNumber.text=number;
            if(pursuit.Health!=lastArmor)
            {
                int delta=pursuit.Health-lastArmor;
                lastArmor=pursuit.Health;
                armorDelta.text=delta>0?$"+{delta}":delta.ToString();
                armorDelta.color=delta>0?MintLed:GuardRed;
                armorDeltaLife=.85f;
            }
            armorDeltaLife=Mathf.Max(0,armorDeltaLife-dt);
            armorDelta.enabled=armorDeltaLife>0;
            var tintDelta=armorDelta.color;
            tintDelta.a=Mathf.Clamp01(armorDeltaLife*4);
            armorDelta.color=tintDelta;
            Color armorColor=pursuit.Health<=pursuit.MaxHealth*.3f?GuardRed:SignalYellow;
            if(motion&&tick-pursuit.DamagedAt<12)armorColor=Cream;
            armorEcho=motion?Mathf.Max(health,Mathf.MoveTowards(armorEcho,health,dt*.29f)):health;
            armorAfterimage.rectTransform.sizeDelta=new Vector2(198f*armorEcho,8);
            armorFill.color=armorColor;
            armorFill.rectTransform.sizeDelta=new Vector2(198f*health,8);
        }

        public void TownUpgrade(TownLoadout loadout,bool raisesGrade)
        {
            var sheet=UpgradeSheet("装備を選ぶ",loadout.ChoiceCount,raisesGrade?"装着で解体力も上がります":"",
                "",out float firstRow);
            for(int i=0;i<loadout.ChoiceCount;i++)
            {
                var item=loadout.Choices[i];
                int old=loadout.Rank(item),rank=old+1;
                string level=old==0?"新規   LV.1":$"LV.{old} → {rank}";
                UpgradeRow(sheet,i,firstRow,TownLoadout.Name(item),TownLoadout.UpgradeText(item,rank),
                    TownLoadout.Emblem(item),TownLoadout.ColorOf(item),level,rank is 5 or TownLoadout.MaxRank);
            }
        }

        private RectTransform UpgradeSheet(string heading,int count,string context,string condition,out float firstRow)
        {
            ResetMenu(new Color32(8,13,20,172));
            firstRow=157+(context.Length>0?32:0)+(condition.Length>0?29:0);
            float height=firstRow+count*100+76;
            var sheet=PaperSheet(screen,"Paused upgrade",434,(1080-height)*.5f,1052,height);
            Block(sheet,"Upgrade heading mark",45,34,6,64,SignalYellow);
            Label(sheet,heading,67,27,877,73,56,PaperInk).fontStyle=FontStyle.Bold;
            Label(sheet,"一時停止中",803,47,183,32,22,PaperNote,false,TextAnchor.MiddleRight);
            Block(sheet,"Upgrade header rule",45,110,962,2,PaperInk);
            if(context.Length>0)Label(sheet,context,52,120,948,32,23,PaperInk);
            if(condition.Length>0)Label(sheet,condition,52,152,948,30,19,PaperNote);
            Label(sheet,"数字キー・クリック・パッドの十字キー",49,height-56,560,30,20,PaperNote);
            Label(sheet,"選択すると走行再開",649,height-56,351,30,21,PaperInk,false,TextAnchor.MiddleRight);
            return sheet;
        }

        private void UpgradeRow(RectTransform sheet,int index,float firstRow,string name,string detail,Mods mod,Color color,
            string tag,bool breakthrough=false)
        {
            var heading=ActionButton(sheet,name,detail,45,firstRow+index*100,962,93,
                ()=>game.Pick(index),contentInset:77,chevron:false,paper:true);
            var row=(RectTransform)heading.transform.parent;
            heading.fontSize=33;
            Block(row,"Equipment paint",0,9,breakthrough?6:3,72,color);
            Glyph(row,25,24,31).Show(mod,Color.Lerp(color,PaperInk,.61f));
            if(tag.Length>0)Label(row,tag,615,5,184,44,22,PaperInk,false,TextAnchor.MiddleRight);
            KeyLegend(row,(index+1).ToString(),839,24,42,42,PaperInk);
            Label(row,"←↑→"[index].ToString(),893,24,39,42,24,PaperNote,false,TextAnchor.MiddleCenter);
            if(index==0)Focus(heading);
        }
    }
}
