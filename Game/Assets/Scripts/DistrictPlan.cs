using UnityEngine;

namespace WreckRewind
{
    internal readonly struct DistrictPlan
    {
        public readonly float Left, Right, Crossing, Upper;
        public readonly Vector2 Entry, Heading;
        public readonly string Landmark;
        public Vector2 Approach => Entry-Heading*15;
        public Vector2 Junction => new(0,Crossing);
        public Vector2 WorkTurn => new(Approach.x,Crossing);
        public Vector2 SupplyTurn => new(Approach.x<0?Right:Left,Crossing);
        public readonly Vector2 NorthAccess,NorthDirection;
        public Vector2 NorthEntry => NorthAccess+NorthDirection*20;

        public DistrictPlan(int layout)
        {
            Left=-38-layout*3;
            Right=36+layout*3;
            Crossing=-4+layout*2;
            Upper=96+layout*3;
            NorthDirection=(layout%2==0?1:-1)*Vector2.right;
            NorthAccess=new Vector2(NorthDirection.x>0?Left:Right,112f+layout*.65f);
            Entry=layout switch {
                0=>new Vector2(-13,14),1=>new Vector2(15,13),
                2=>new Vector2(3,12),_=>new Vector2(-3,14)
            };
            Heading=layout switch {
                2=>new Vector2(-1,1).normalized,
                3=>new Vector2(1,1).normalized,_=>Vector2.up
            };
            Landmark=layout switch {0=>"商店街のアーチ",1=>"排気塔",2=>"荷役クレーン",_=>"石段"};
        }
    }
}
