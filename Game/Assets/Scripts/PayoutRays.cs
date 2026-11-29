using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed class PayoutRays : Graphic
    {
        private readonly Vector2[] directions=new Vector2[76];
        private readonly float[] shapes=new float[76];
        private float phase;
        private bool jackpot;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget=false;
            var random=new System.Random(4229);
            for(int i=0;i<directions.Length;i++)
            {
                float angle=(i+(float)random.NextDouble()*.78f)*Mathf.PI*2f/directions.Length;
                directions[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                shapes[i]=(float)random.NextDouble();
            }
        }

        public void Show(float progress,bool large)
        {
            phase=progress;
            jackpot=large;
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect rect=rectTransform.rect;
            Vector2 focus=rect.center+new Vector2(rect.width*.007f,-rect.height*.053f);
            float life=1-Mathf.SmoothStep(0f,1f,phase);
            float strike=Mathf.Lerp(.94f,1.14f,Mathf.SmoothStep(0f,1f,phase));
            for(int i=0;i<directions.Length;i++)
            {
                Vector2 outward=directions[i],cross=new(-outward.y,outward.x);
                float shape=shapes[i];
                float side=outward.x>0?rect.xMax-focus.x:focus.x-rect.xMin;
                float top=outward.y>0?rect.yMax-focus.y:focus.y-rect.yMin;
                float edge=Mathf.Min(side/Mathf.Max(.01f,Mathf.Abs(outward.x)),top/Mathf.Max(.01f,Mathf.Abs(outward.y)));
                float start=edge*Mathf.Clamp((.36f+shape*.48f)*strike,.36f,.91f);
                float width=Mathf.Lerp(2f,i%6==0?44f:24f,shape);
                Vector2 tip=focus+outward*start,tail=focus+outward*(edge+80f);
                bool ink=i%3==0||i%7==0;
                Color32 tone=ink?new Color32(10,12,19,255):
                    i%8==0?new Color32(251,113,110,255):
                    i%5==0?new Color32(125,245,226,255):new Color32(255,216,109,255);
                tone.a=(byte)((ink?184f:220f)*life*(jackpot?1f:.82f));
                var fade=tone;
                fade.a=0;
                int index=vertices.currentVertCount;
                vertices.AddVert(tip,fade,Vector2.zero);
                vertices.AddVert(tip+outward*edge*.17f-cross*width*.44f,tone,Vector2.zero);
                vertices.AddVert(tail-cross*width*.70f,tone,Vector2.zero);
                vertices.AddVert(tail+cross*width,tone,Vector2.zero);
                vertices.AddVert(tip+outward*edge*.17f+cross*width*.38f,tone,Vector2.zero);
                vertices.AddTriangle(index,index+1,index+4);
                vertices.AddTriangle(index+1,index+2,index+3);
                vertices.AddTriangle(index+1,index+3,index+4);
            }
        }
    }
}
