using UnityEngine;

namespace WreckRewind
{
    internal sealed class ScorePlacement
    {
        private readonly Rect[] occupied=new Rect[24];
        private int count;
        private Rect bounds;

        public void Reset(Rect area)
        {
            count=0;
            bounds=area;
        }

        public void Reserve(Rect area) => occupied[count++]=area;

        public bool TryPlace(Vector2 anchor,Vector2 half,Vector2 previousShift,out Vector2 center)
        {
            if(bounds.width<half.x*2||bounds.height<half.y*2)
            {
                center=anchor;
                return false;
            }

            float bestCost=float.PositiveInfinity;
            Vector2 best=anchor;
            Rect chosen=default;
            void Try(Vector2 offset)
            {
                Vector2 point=anchor+offset;
                point.x=Mathf.Clamp(point.x,bounds.xMin+half.x,bounds.xMax-half.x);
                point.y=Mathf.Clamp(point.y,bounds.yMin+half.y,bounds.yMax-half.y);
                Vector2 move=point-anchor;
                float cost=move.sqrMagnitude+(move-previousShift).sqrMagnitude*.32f;
                if(cost>=bestCost)return;
                var area=new Rect(point-half,half*2);
                for(int j=0;j<count;j++)
                    if(area.Overlaps(occupied[j]))return;
                best=point;chosen=area;bestCost=cost;
            }

            Try(Vector2.zero);
            if(bestCost<.01f)
            {
                center=best;
                Reserve(chosen);
                return true;
            }
            if(previousShift.sqrMagnitude>.5f)Try(previousShift);
            for(int row=1;row<=5;row++)
            {
                float x=row*Mathf.Clamp(half.x*.68f,47,94);
                float y=row*Mathf.Clamp(half.y*1.53f,36,65);
                Try(new Vector2(0,y));
                Try(new Vector2(-x,0));Try(new Vector2(x,0));
                Try(new Vector2(-x*.72f,y*.65f));Try(new Vector2(x*.72f,y*.65f));
                Try(new Vector2(0,-y));
                Try(new Vector2(-x*.72f,-y*.65f));Try(new Vector2(x*.72f,-y*.65f));
            }

            center=best;
            if(float.IsPositiveInfinity(bestCost))return false;
            Reserve(chosen);
            return true;
        }
    }
}
