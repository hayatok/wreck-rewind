using UnityEngine;

namespace WreckRewind
{
    internal sealed class OpeningGuide
    {
        private enum Recovery { None, MakeRoom, TurnIn, TurnBack }
        private const float RunwayStart=-41.5f;
        internal const float TurnInAlignment=.22f, ForwardAlignment=.99f;
        internal const float BrakeDistance=8.5f;
        private readonly LineRenderer target,left,right;
        private string signTip,reverseTip,returnTip,leftTip,rightTip;
        private bool active,lab;
        private Recovery recovery;
        private float turnIn;
        public bool Completed { get; private set; }

        public OpeningGuide(Transform parent,Material material)
        {
            target=Stroke(parent,"First object guide",material,.13f);
            left=Stroke(parent,"Left lane guide",material,.24f);
            right=Stroke(parent,"Right lane guide",material,.24f);
        }

        public void Begin(CityWorld city,Camera camera,bool visible,bool practice)
        {
            active=visible;lab=practice;Completed=false;recovery=Recovery.None;
            string forward=ControlsFor(city.Heading,camera);
            signTip="標識へ　"+forward;
            reverseTip="自販機から離れる　"+ControlsFor(-city.Heading,camera);
            leftTip="車線の中央へ　"+ControlsFor(city.To(Vector2.left),camera);
            rightTip="車線の中央へ　"+ControlsFor(city.To(Vector2.right),camera);
            returnTip="自販機へ向き直す　"+forward;
            Hide();
        }

        public string Update(CityWorld city,Driving run,bool running)
        {
            if(!active||!running){Hide();return "";}
            Vector2 at=city.From(run.Position);
            float crossing=city.Plan.Crossing;
            bool sign=city.OpeningRoadSign.Broken,vendor=city.OpeningVendor.Broken;
            if(Mathf.Abs(at.x)>5.2f&&Mathf.Abs(at.y-crossing)<6.5f&&!lab&&sign&&vendor)
            {
                Completed=true;active=false;
                Hide();
                return "";
            }
            if(Mathf.Abs(at.x)>7.7f||at.y>crossing+8||at.y<-62f){Hide();return "";}

            if(!sign&&at.y<-41.4f)
            {
                Mark(city.OpeningRoadSign,StreetPalette.Mint);
                return signTip;
            }
            if(!vendor&&at.y<-30.25f)
            {
                Mark(city.OpeningVendor,run.Power?StreetPalette.Mint:StreetPalette.Ochre);
                if(recovery==Recovery.None&&at.y>-35.8f&&run.Speed<7)recovery=Recovery.MakeRoom;
                if(recovery==Recovery.MakeRoom)
                {
                    if(at.y>RunwayStart)return reverseTip;
                    turnIn=at.x>0?-1:1;
                    recovery=Recovery.TurnIn;
                }
                if(recovery==Recovery.TurnIn)
                {
                    if(Vector2.Dot(run.Direction,city.To(Vector2.right*turnIn))<TurnInAlignment)
                        return turnIn<0?leftTip:rightTip;
                    recovery=Recovery.TurnBack;
                }
                if(recovery==Recovery.TurnBack)
                {
                    if(Vector2.Dot(run.Direction,city.Heading)<ForwardAlignment)return returnTip;
                    recovery=Recovery.None;
                }
                if(run.Power)return "刃が光ったら　そのまま自販機へ";
                return "自販機の手前から　Space ／ RT を長押し";
            }

            if(lab||at.y<crossing-22f){Hide();return "";}
            if(at.y<crossing-BrakeDistance)
            {
                Hide();
                return run.Dash?"ダッシュを保って交差点へ":"交差点までの道を開ける　Space ／ RT";
            }
            target.enabled=false;
            float work=Mathf.Sign(city.Plan.WorkTurn.x);
            Arrow(left,city,-1,crossing,work<0?StreetPalette.Ochre:StreetPalette.Mint);
            Arrow(right,city,1,crossing,work>0?StreetPalette.Ochre:StreetPalette.Mint);
            return run.Dash?"交差点の手前でダッシュを離す":"矢印に沿って横道へ　青緑は補給線";
        }

        public void Hide() => target.enabled=left.enabled=right.enabled=false;

        private void Mark(Target prop,Color color)
        {
            left.enabled=right.enabled=false;
            Vector3 center=CityWorld.XYZ(prop.Position,.16f);
            float width=prop.Half.x+.62f,depth=prop.Half.y+.62f;
            target.enabled=true;target.positionCount=5;
            color.a=.66f;target.startColor=target.endColor=color;
            target.SetPosition(0,center+new Vector3(-width,0,-depth));
            target.SetPosition(1,center+new Vector3(-width,0,depth));
            target.SetPosition(2,center+new Vector3(width,0,depth));
            target.SetPosition(3,center+new Vector3(width,0,-depth));
            target.SetPosition(4,center+new Vector3(-width,0,-depth));
        }

        private static void Arrow(LineRenderer line,CityWorld city,int side,float crossing,Color color)
        {
            line.enabled=true;line.positionCount=5;
            color.a=.70f;line.startColor=line.endColor=color;
            line.SetPosition(0,CityWorld.XYZ(city.To(new Vector2(side*4.1f,crossing)),.13f));
            line.SetPosition(1,CityWorld.XYZ(city.To(new Vector2(side*9.4f,crossing)),.13f));
            line.SetPosition(2,CityWorld.XYZ(city.To(new Vector2(side*7.9f,crossing+.86f)),.13f));
            line.SetPosition(3,CityWorld.XYZ(city.To(new Vector2(side*9.4f,crossing)),.13f));
            line.SetPosition(4,CityWorld.XYZ(city.To(new Vector2(side*7.9f,crossing-.86f)),.13f));
        }

        private static string ControlsFor(Vector2 heading,Camera camera)
        {
            Vector3 direction=CityWorld.XYZ(heading);
            float x=Vector3.Dot(direction,camera.transform.right),y=Vector3.Dot(direction,camera.transform.forward);
            string keys=(y>0?"W":"S")+(x>0?"＋D":"＋A");
            string stick=(x>0?"右":"左")+(y>0?"上":"下");
            return keys+" ／ 左スティック "+stick;
        }

        private static LineRenderer Stroke(Transform parent,string title,Material material,float size)
        {
            var item=new GameObject(title);item.transform.SetParent(parent,false);
            var line=item.AddComponent<LineRenderer>();
            line.sharedMaterial=material;line.widthMultiplier=size;line.alignment=LineAlignment.View;line.enabled=false;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }
    }
}
