using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private RectTransform orderHud,orderWorldPin,orderMapPin;
        private Text orderCaption,orderClock,orderGrade,orderChain,orderMapLegend;
        private Image orderStripe;
        private static readonly Color OrderRed=new Color32(248,128,101,255);

        private void MakeOrderHud()
        {
            orderHud=Pin(townPanel,"Work order progress",0,0,475,120);
            orderStripe=Block(orderHud,"Work order ink edge",0,7,4,110,SignalYellow);
            orderCaption=Label(orderHud,"解体指令",17,2,285,28,21,SignalYellow);
            orderCaption.fontStyle=FontStyle.Bold;
            Outline(Label(orderHud,"残り",303,4,62,26,16,Cream),Ink,1.4f);
            orderClock=Figures(orderHud,"18:00",331,0,112,32,30,Cream,TextAnchor.MiddleRight);
            orderClock.font=impactFigures;
            orderGrade=Label(orderHud,"",17,35,437,24,19,Cream);
            orderChain=Label(orderHud,"",17,59,490,27,19,Cream);
            foreach(var label in new[]{orderCaption,orderClock,orderGrade,orderChain})Outline(label,Ink,1.4f);
            orderHud.gameObject.SetActive(false);

            orderWorldPin=Pin(hudLayer,"Assigned site marker",0,0,56,31);
            orderWorldPin.pivot=new Vector2(.5f,.5f);
            Block(orderWorldPin,"Site marker face",0,0,56,27,SignalYellow);
            Label(orderWorldPin,"指定",0,0,56,27,16,PaperInk,false,TextAnchor.MiddleCenter).fontStyle=FontStyle.Bold;
            Block(orderWorldPin,"Site pointer",24,23,8,8,SignalYellow)
                .rectTransform.localRotation=Quaternion.Euler(0,0,45f);
            orderWorldPin.gameObject.SetActive(false);
        }

        private void MakeOrderMap()
        {
            orderMapPin=Block(townMapPanel,"Assigned site diamond",0,0,13,13,SignalYellow).rectTransform;
            orderMapPin.pivot=new Vector2(.5f,.5f);
            orderMapPin.localRotation=Quaternion.Euler(0,0,45f);
            orderMapLegend=Label(townMapPanel,"◆ 指定工区",282,523,109,23,14,SignalYellow);
            orderMapPin.gameObject.SetActive(false);
            orderMapLegend.enabled=false;
        }

        private void UpdateOrderHud(TownOrder order,Driving run,Camera camera)
        {
            bool active=order!=null;
            orderHud.gameObject.SetActive(active);
            townPanel.sizeDelta=new Vector2(518,active?132:91);
            townDestination.rectTransform.anchoredPosition=new Vector2(17,active?-86:-32);
            townMapPanel.anchoredPosition=new Vector2(28,active?-269:-224);
            if(!active)
            {
                orderWorldPin.gameObject.SetActive(false);
                return;
            }
            int left=order.SecondsLeft(run.Tick);
            orderClock.text=OrderTime(left);
            orderClock.color=left<=60?OrderRed:Cream;
            orderStripe.color=order.Authorized?SignalYellow:order.ChainReady?MintLed:InkRule;
            orderCaption.text=order.Result switch {
                OrderResult.Cleared=>"解体指令　完了",OrderResult.Late=>"作業時間終了",
                OrderResult.Disabled=>"車体大破",
                _=>order.Authorized?"指定対象の解体許可":"解体指令"};
            int grade=order.Plan.Target.Tier;
            orderGrade.text=$"解体力　LV.{run.CityGrade} / {grade}"+(run.CityGrade>=grade?"　済":"");
            int hits=run.Combo>0?run.Combo:order.BestCombo;
            int debris=run.Combo>0?order.DebrisInChain:order.DebrisInBest;
            int buildings=run.Combo>0?order.BuildingsInChain:order.BuildingsInBest;
            string building=order.Plan.BuildingGoal>0?$"　建物 {buildings}/{order.Plan.BuildingGoal}":"";
            orderChain.text=order.ChainReady?$"連鎖ノルマ　{order.BestCombo}連鎖　達成":
                $"連鎖 {hits}/{order.Plan.ComboGoal}　瓦礫 {debris}/{order.Plan.DebrisGoal}"+building;
            orderGrade.color=run.CityGrade>=grade?MintLed:Cream;
            orderChain.color=order.ChainReady?MintLed:Cream;
            var site=order.Plan.Target;
            var location=CityWorld.XYZ(site.Position,site.Height+3.3f);
            Vector2 pin=UiPoint(camera,location);
            bool visible=!site.Broken&&(site.Position-run.Position).sqrMagnitude<115*115&&
                pin.x>55&&pin.x<root.rect.width-55&&pin.y< -152&&pin.y> -root.rect.height+150;
            orderWorldPin.gameObject.SetActive(visible);
            if(visible)orderWorldPin.anchoredPosition=pin;
        }

        private void UpdateOrderMap(TownOrder order)
        {
            bool active=order!=null;
            orderMapPin.gameObject.SetActive(active);
            orderMapLegend.enabled=active;
            if(!active)return;
            Vector2 point=TownMapPoint(order.Plan.Target.Position);
            orderMapPin.anchoredPosition=new Vector2(point.x,-point.y);
            orderMapPin.GetComponent<Image>().color=order.Plan.Target.Broken?Muted:SignalYellow;
        }

        private static string OrderTime(int seconds)=>$"{seconds/60:00}:{seconds%60:00}";
    }
}
