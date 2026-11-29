using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private static readonly Color AmberLed=new Color32(255,209,111,255);
        private static readonly Color MintLed=new Color32(131,238,207,255);
        private static readonly Color Paper=new Color32(229,220,192,255);
        private static readonly Color PaperInk=new Color32(32,34,30,255);
        private static readonly Color PaperNote=new Color32(79,74,62,255);
        private static readonly Color InkRule=new Color32(232,223,194,75);
        private static readonly Color SignalYellow=new Color32(246,193,63,255);
        private readonly Image[] fuelSegments=new Image[12];
        private readonly Font condensed;
        private readonly Texture2D fadeInk,paperGrain;
        private readonly RawImage menuShade;
        private Text gaugeNumber;
        private int lastFuelNumber=-1;

        private static Texture2D MakeInkFade(bool vertical=false)
        {
            const int samples=128;
            var fade=new Texture2D(vertical?1:samples,vertical?samples:1,TextureFormat.RGBA32,false)
                {name="Ink fade",wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<samples;i++)
            {
                float t=i/(float)(samples-1);
                float opacity=vertical?Mathf.SmoothStep(0,1,t):1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.87f,t));
                fade.SetPixel(vertical?0:i,vertical?i:0,new Color(1,1,1,opacity));
            }
            fade.Apply(false,true);
            return fade;
        }

        private RawImage InkFade(RectTransform plate,Color color,bool vertical=false)
        {
            var tint=Full(plate,"Ink fade").gameObject.AddComponent<RawImage>();
            tint.texture=vertical?MakeInkFade(true):fadeInk;
            tint.color=color;
            tint.raycastTarget=false;
            return tint;
        }

        private static Texture2D MakePaperGrain()
        {
            const int side=128;
            var stock=new Texture2D(side,side,TextureFormat.RGBA32,false)
                {name="Laid paper grain",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            var fibers=new Color32[side*side];
            var random=new System.Random(14621);
            for(int y=0;y<side;y++)
                for(int x=0;x<side;x++)
                {
                    int trace=(y*7+x/17)%31==0?10:0;
                    fibers[y*side+x]=new Color32(89,73,45,(byte)(random.Next(0,15)+trace));
                }
            stock.SetPixels32(fibers);
            stock.Apply(false,true);
            return stock;
        }

        private RectTransform PaperSheet(RectTransform parent,string name,float x,float y,float width,float height)
        {
            Block(parent,"Paper shadow",x+9,y+11,width,height,new Color32(0,0,0,130));
            var sheet=Block(parent,name,x,y,width,height,Paper).rectTransform;
            var fibers=Full(sheet,"Paper grain").gameObject.AddComponent<RawImage>();
            fibers.texture=paperGrain;
            fibers.uvRect=new Rect(0,0,width/180f,height/180f);
            fibers.raycastTarget=false;
            Block(sheet,"Paper lower edge",0,height-3,width,3,new Color32(159,143,109,255));
            return sheet;
        }

        private Text Figures(RectTransform p,string value,float x,float y,float w,float h,int size,Color color,
            TextAnchor align=TextAnchor.MiddleLeft)
        {
            var label=Label(p,value,x,y,w,h,size,color,true,align);
            label.font=condensed;
            return label;
        }

        private Text KeyLegend(RectTransform parent,string key,float x,float y,float width,float height,Color accent)
        {
            var label=Figures(parent,key,x,y,width,height,Mathf.RoundToInt(height*.75f),accent,TextAnchor.MiddleCenter);
            label.horizontalOverflow=HorizontalWrapMode.Overflow;
            return label;
        }

        private void BuildFuel(RectTransform bottom)
        {
            var label=Label(bottom,"燃料",749,1002,64,35,21,Cream);
            Outline(label,Ink,1.5f);
            Block(bottom,"Fuel track",815,1006,239,24,new Color32(11,14,16,221));
            for(int i=0;i<fuelSegments.Length;i++)
            {
                fuelSegments[i]=Block(bottom,"Fuel cell",820+i*19,1009,16,17,SignalYellow);
                fuelSegments[i].rectTransform.localRotation=Quaternion.Euler(0,0,-8);
            }
            gaugeNumber=Figures(bottom,"100",1068,991,76,50,36,Cream);
            gaugeNumber.font=impactFigures;
            gaugeNumber.fontSize=42;
            gaugeNumber.horizontalOverflow=HorizontalWrapMode.Overflow;
            Outline(gaugeNumber,Ink,2.2f);
        }

        private void DrawFuel(Driving d)
        {
            float value=Mathf.Clamp01(d.Fuel/d.Tank);
            Color active=d.Fuel<15?new Color32(255,103,65,255):d.Power?Cyan:SignalYellow;
            float sweep=d.Power&&!game.ReducedEffects?d.Tick%34/34f:-1f;
            for(int i=0;i<fuelSegments.Length;i++)
            {
                float fill=Mathf.Clamp01(value*fuelSegments.Length-i);
                float glint=sweep<0?0:Mathf.Max(0,1-Mathf.Abs(i-sweep*(fuelSegments.Length-1))*.42f);
                Color charge=Color.Lerp(active,Cream,glint*.8f);
                fuelSegments[i].color=Color.Lerp(new Color32(62,58,55,255),charge,fill);
            }
            int amount=Mathf.RoundToInt(d.Fuel);
            if(amount!=lastFuelNumber)
            {
                lastFuelNumber=amount;
                gaugeNumber.text=amount.ToString("00");
            }
            gaugeNumber.color=active;
        }
    }
}
