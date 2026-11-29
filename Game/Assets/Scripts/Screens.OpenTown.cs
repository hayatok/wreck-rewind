using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private RectTransform townPanel,townMapPanel,townCursor;
        private RectTransform mapKey;
        private Text townLandmarkCount,townPowerText,townDestination,townScrapText,townCacheText;
        private readonly Image[] townLandmarkIcons=new Image[4];
        private static readonly Color Neighborhood=new Color32(99,63,63,255);
        private static readonly Color Downtown=new Color32(47,65,89,255);
        private static readonly Color Grove=new Color32(28,72,60,255);
        private static readonly Color Dock=new Color32(41,78,94,255);

        private void MakeTownHud(RectTransform topLeft)
        {
            townScrapText=Label(topLeft,"",243,27,204,24,17,Cream,false,TextAnchor.MiddleRight);
            Outline(townScrapText,Ink,1.2f);
            townScrapText.enabled=false;
            townPanel=Pin(topLeft,"Open city status",25,130,518,91);
            InkFade(townPanel,new Color32(9,13,16,161));
            townLandmarkCount=Label(townPanel,"",17,4,180,24,17,Cream);
            townPowerText=Label(townPanel,"",165,4,274,24,17,Cream,false,TextAnchor.MiddleRight);
            townPowerText.resizeTextForBestFit=true;
            townPowerText.resizeTextMinSize=14;townPowerText.resizeTextMaxSize=17;
            townDestination=Label(townPanel,"",17,32,444,38,23,SignalYellow);
            townCacheText=Label(townPanel,"",17,122,445,26,18,SignalYellow);
            Outline(townCacheText,Ink,1.4f);
            townCacheText.enabled=false;
            Outline(townLandmarkCount,Ink,1.2f);
            Outline(townDestination,Ink,1.5f);
            Outline(townPowerText,Ink,1.2f);
            townDestination.resizeTextForBestFit=true;
            townDestination.resizeTextMinSize=16;townDestination.resizeTextMaxSize=23;
            MakeOrderHud();
            townPanel.gameObject.SetActive(false);

            townMapPanel=Pin(topLeft,"Shiomi navigation map",28,224,563,554);
            Corner(townMapPanel,0,0,563,554);
            townMapTitle=Label(townMapPanel,"街路図",19,8,315,34,24,Cream);
            Label(townMapPanel,"Tab・View　閉じる",325,10,217,32,17,Muted,false,TextAnchor.MiddleRight);
            Block(townMapPanel,"City map background",20,54,523,470,Downtown);
            Block(townMapPanel,"Enoki woods",20,54,184,470,Grove);
            Block(townMapPanel,"Port area",431,54,112,470,Dock);
            Block(townMapPanel,"Suehiro area",204,379,227,145,Neighborhood);
            foreach(float x in CityWorld.TownStreetsX)
            {
                Vector2 a=TownMapPoint(new Vector2(x,378));
                Vector2 b=TownMapPoint(new Vector2(x,-360));
                Block(townMapPanel,"Street",a.x,a.y,x==0?2.1f:1.05f,b.y-a.y,Ink*.86f);
            }
            foreach(float z in CityWorld.TownStreetsZ)
            {
                Vector2 a=TownMapPoint(new Vector2(-366,z));
                Vector2 b=TownMapPoint(new Vector2(374,z));
                Block(townMapPanel,"Street",a.x,a.y,b.x-a.x,z==42?2.05f:1.05f,Ink*.86f);
            }
            Label(townMapPanel,"榎坂の森",43,74,125,35,18,Muted);
            Label(townMapPanel,"潮見中央",259,70,142,35,18,Muted);
            Label(townMapPanel,"末広商店街",252,489,145,29,18,Muted);
            Label(townMapPanel,"東ふ頭",447,72,90,33,18,Muted);
            for(int i=0;i<townLandmarkIcons.Length;i++)
                townLandmarkIcons[i]=Block(townMapPanel,"Landmark symbol",0,0,9,9,Gold);
            importedMap=Full(townMapPanel,"OpenStreetMap roads");
            townCursor=Block(townMapPanel,"Loader position",0,0,12,12,Cyan).rectTransform;
            townCursor.localRotation=Quaternion.Euler(0,0,45);
            Block(townMapPanel,"You legend",392,533,8,8,MintLed).rectTransform.localRotation=Quaternion.Euler(0,0,45);
            Label(townMapPanel,"現在地",407,523,59,23,14,Cream);
            Block(townMapPanel,"Landmark legend",473,531,8,8,Gold);
            Label(townMapPanel,"名所",486,523,56,23,14,Cream);
            MakeOrderMap();
            townMapPanel.gameObject.SetActive(false);
        }

        private void MakeMapKey(RectTransform topRight)
        {
            var label=ActionButton(topRight,"街路図","",1690,66,187,29,()=>game.ToggleTownMap(),Cream,false,12,false);
            mapKey=(RectTransform)label.transform.parent;
            label.fontSize=18;
            Outline(label,Ink,1.3f);
            label.rectTransform.sizeDelta=new Vector2(89,29);
            label.rectTransform.anchoredPosition=new Vector2(12,0);
            Outline(KeyLegend(mapKey,"Tab",124,0,45,29,SignalYellow),Ink,1.2f);
            mapKey.gameObject.SetActive(false);
        }

        public void InitializeTownMap(CityWorld city)
        {
            RealCity current=city.RealMap;
            townMapTitle.text=current==null?"潮見市　街路図":"街路図";
            importedMap.gameObject.SetActive(current!=null);
            foreach(Transform child in importedMap)
            {
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
            importedLandmarkIcons.Clear();
            for(int i=0;i<townLandmarkIcons.Length;i++)
            {
                townLandmarkIcons[i].enabled=current==null&&i<city.TownLandmarks.Count;
                if(!townLandmarkIcons[i].enabled)continue;
                Vector2 at=TownMapPoint(city.TownLandmarks[i].Position);
                townLandmarkIcons[i].rectTransform.anchoredPosition=new Vector2(at.x-4,-at.y+4);
            }
            if(current==null)return;
            Block(importedMap,"Map background",20,54,523,470,Ink);
            var waterColor=new Color32(30,110,131,255);
            foreach(var waterway in current.Waterways)
                for(int i=1;i<waterway.Length;i++)
                    Trace("Waterway",waterway[i-1],waterway[i],4.4f,waterColor);
            foreach(var water in current.Land)
            {
                if(!RealCity.IsWater(water.Tags))continue;
                for(int i=0;i<water.Rim.Length;i++)
                    Trace("Water bank",water.Rim[i],water.Rim[(i+1)%water.Rim.Length],1.5f,waterColor);
            }
            foreach(var road in current.Roads)
                for(int i=1;i<road.Path.Length;i++)
                    Trace("Road line",road.Path[i-1],road.Path[i],road.IsWalkway?1f:Mathf.Lerp(1.40f,3f,road.Width/14),
                        road.IsWalkway?new Color32(77,102,104,255):new Color32(119,157,164,255));
            var railColor=new Color32(218,152,218,255);
            foreach(var track in current.Tracks)
                for(int i=1;i<track.Points.Length;i++)
                    Trace("Rail line",track.Points[i-1],track.Points[i],2.3f,railColor);
            if(current.Tracks.Count!=0)
            {
                Block(importedMap,"Rail legend",27,533,19,3,railColor);
                Label(importedMap,"鉄道・路面電車",51,523,152,23,14,Cream);
            }
            if(current.Waterways.Count!=0)
            {
                Block(importedMap,"Water legend",200,532,19,4,waterColor);
                Label(importedMap,"水路",224,523,88,23,14,Cream);
            }
            foreach(var landmark in city.TownLandmarks)
            {
                Vector2 point=TownMapPoint(landmark.Position);
                importedLandmarkIcons.Add(Block(importedMap,"OSM landmark",point.x-4,point.y-4,9,9,Gold));
            }
            void Trace(string name,Vector2 from,Vector2 to,float width,Color color)
            {
                if(Mathf.Min(from.x,to.x)>400||Mathf.Max(from.x,to.x)<-400||
                   Mathf.Min(from.y,to.y)>400||Mathf.Max(from.y,to.y)<-400)return;
                Vector2 a=TownMapPoint(from),axis=TownMapPoint(to)-a;
                float length=axis.magnitude;
                if(length<1.4f)return;
                var line=Block(importedMap,name,a.x,a.y-width*.5f,length,width,color);
                line.rectTransform.pivot=new Vector2(0,.5f);
                line.rectTransform.anchoredPosition=new Vector2(a.x,-a.y);
                line.rectTransform.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg);
            }
        }

        public void TownHud(Driving run,Camera camera,Target closest,int destroyed,IReadOnlyList<Target> sites,
            string strength,bool showMap,TownOrder order)
        {
            if(!townPanel.gameObject.activeSelf)townPanel.gameObject.SetActive(true);
            townScrapText.enabled=true;
            bool queued=game.TownUpgradeQueued;
            townScrapText.color=queued?SignalYellow:Cream;
            townScrapText.text=queued?"連鎖後に装備強化":game.TownScrapGoal>0?$"素材 {game.TownScrap} / {game.TownScrapGoal}":
                game.TownShowcase?"最大火力":"装備強化完了";
            townLandmarkCount.enabled=order==null;
            townLandmarkCount.text=$"名所解体　{destroyed} / {sites.Count}";
            townPowerText.text=strength;
            townPowerText.enabled=showMap&&order==null;
            UpdateOrderHud(order,run,camera);
            townCacheText.enabled=false;
            if(!showMap&&order is {Result:OrderResult.Running}&&game.TownPickup(out Vector2 cache,out int parts,out bool repair))
            {
                townCacheText.text=Destination(camera,run.Position,cache,repair?"修理部品":$"資材回収 ＋{parts}");
                townCacheText.color=repair?MintLed:SignalYellow;
                townCacheText.enabled=true;
                townPanel.sizeDelta=new Vector2(518,155);
            }
            if(order!=null)
            {
                var site=order.Plan.Target;
                townDestination.text=site.Broken?order.Plan.Name+"　解体完了":
                    Destination(camera,run.Position,site.Position,order.Plan.Name);
            }
            else if(closest==null)
                townDestination.text=sites.Count==0?"この範囲に登録された名所はありません":"全ランドマーク解体　Escから精算";
            else
                townDestination.text=Destination(camera,run.Position,closest.Position,closest.LandmarkName)+$"　LV.{closest.Tier}";
            if(townMapPanel.gameObject.activeSelf!=showMap)townMapPanel.gameObject.SetActive(showMap);
            if(!showMap)return;
            UpdateOrderMap(order);
            Vector2 point=TownMapPoint(run.Position);
            townCursor.anchoredPosition=new Vector2(point.x-6,-point.y+6);
            for(int i=0;i<sites.Count;i++)
            {
                Image icon=game.ActiveRealMap==null?townLandmarkIcons[i]:importedLandmarkIcons[i];
                icon.color=sites[i].Broken?new Color32(135,147,160,109):sites[i].Tier<=run.CityGrade?Gold:Cream;
            }
        }

        public void HideTownHud()
        {
            if(townPanel.gameObject.activeSelf)townPanel.gameObject.SetActive(false);
            townScrapText.enabled=false;
            if(townMapPanel.gameObject.activeSelf)townMapPanel.gameObject.SetActive(false);
            orderWorldPin.gameObject.SetActive(false);
        }

        private static string Destination(Camera camera,Vector2 player,Vector2 location,string name)
        {
            Vector2 offset=location-player;
            Vector3 arrow=CityWorld.XYZ(offset);
            Vector3 forward=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
            float degrees=Mathf.Atan2(Vector3.Dot(arrow,camera.transform.right),Vector3.Dot(arrow,forward))*Mathf.Rad2Deg;
            char bearing="↑↗→↘↓↙←↖"[(Mathf.RoundToInt(degrees/45f)+8)%8];
            return $"{bearing} {name}　{Mathf.RoundToInt(offset.magnitude)}m";
        }

        private static Vector2 TownMapPoint(Vector2 world)=>new(20+523*Mathf.InverseLerp(-390,390,world.x),
            54+470*Mathf.InverseLerp(390,-390,world.y));

        public void TownResult(Driving run,int best,int landmarks,int totalLandmarks,TownOrder order,int bestTime,TownPursuit pursuit)
        {
            ResetMenu(new Color32(9,13,17,146));
            hudLayer.gameObject.SetActive(false);
            var sheet=PaperSheet(screen,"Run report",98,107,860,873);
            var site=Label(sheet,game.ActiveRealMap?.Name??"潮見市",45,46,766,60,31,PaperNote);
            site.resizeTextForBestFit=true;site.resizeTextMinSize=18;site.resizeTextMaxSize=31;
            string heading=order?.Result switch {OrderResult.Cleared=>"指令完了",OrderResult.Late=>"時間切れ",
                OrderResult.Abandoned=>"指令未達成",OrderResult.Disabled=>"車体大破",
                _=>pursuit is {Active:true,Health:0}?"車体大破":"作業記録"};
            Label(sheet,heading,42,103,771,126,91,PaperInk).fontStyle=FontStyle.Bold;
            Block(sheet,"Report rule",47,246,765,3,PaperInk);
            Label(sheet,"獲得得点",45,265,380,42,26,PaperInk);
            if(order!=null)
            {
                var destination=Label(sheet,order.Plan.Name,380,264,429,46,22,PaperNote,false,TextAnchor.MiddleRight);
                destination.resizeTextForBestFit=true;destination.resizeTextMinSize=14;destination.resizeTextMaxSize=22;
            }
            Figures(sheet,Format(run.Score),42,304,770,134,119,PaperInk);
            if(order==null)
            {
                ReportRow("最高得点",Format(best),456);
                ReportRow("解体力",$"LV.{run.CityGrade}",507);
                ReportRow("破壊数",Format(run.Destroyed),558);
                ReportRow("名所解体",$"{landmarks} / {totalLandmarks}",609);
                bool stranded=pursuit is {Active:true,Health:0};
                var replay=ActionButton(sheet,"最初から走る","",45,697,stranded?358:766,72,()=>game.RestartTown(),
                    active:true,paper:true,chevron:false);
                if(stranded)ActionButton(sheet,"自由走行を続ける","",421,697,390,72,()=>game.ContinueTown(),paper:true,chevron:false);
                else KeyLegend((RectTransform)replay.transform.parent,"Enter",661,10,68,49,PaperInk);
                Focus(replay);
            }
            else
            {
                ReportRow("作業時間",OrderTime(order.EndTick/60),456);
                ReportRow("最高タイム",bestTime==0?"--:--":OrderTime(bestTime/60),507);
                ReportRow("解体力",$"LV.{run.CityGrade} / {order.Plan.Target.Tier}",558);
                string building=order.Plan.BuildingGoal>0?$"   |   {order.BuildingsInBest}/{order.Plan.BuildingGoal}":"";
                ReportRow(order.Plan.BuildingGoal>0?"連鎖・瓦礫・建物":"連鎖・瓦礫の着弾",
                    $"{order.BestCombo}/{order.Plan.ComboGoal}   |   {order.DebrisInBest}/{order.Plan.DebrisGoal}"+building,609);
                bool cleared=order.Result==OrderResult.Cleared;
                var retry=ActionButton(sheet,"もう一度挑戦","",45,697,358,72,()=>game.RestartTown(),
                    active:!cleared,paper:true,chevron:false);
                var roam=ActionButton(sheet,"自由走行を続ける","",421,697,390,72,()=>game.ContinueTown(),
                    active:cleared,paper:true,chevron:false);
                Focus(cleared?roam:retry);
            }
            if(pursuit?.Active==true)
                Label(sheet,$"警備機 {pursuit.Defeated} 機撃破　　車体耐久 {pursuit.Health} / {pursuit.MaxHealth}",
                    48,660,762,29,18,PaperNote);
            var back=ActionButton(sheet,"タイトルに戻る","",45,786,766,52,()=>game.ShowMain(),paper:true,chevron:false);
            KeyLegend((RectTransform)back.transform.parent,"Esc",667,6,57,41,PaperNote);

            void ReportRow(string label,string value,float y)
            {
                Label(sheet,label,48,y,423,46,23,PaperNote);
                Figures(sheet,value,488,y,319,46,35,PaperInk,TextAnchor.MiddleRight);
                Block(sheet,"Report entry rule",48,y+49,759,1,new Color32(136,124,98,163));
            }
        }
    }
}
