using UnityEngine;

namespace WreckRewind
{
    internal sealed class Commission
    {
        public const int FuelReserve=45;
        private readonly int contract,layout;
        public readonly Target Store;
        public int Progress { get; private set; }
        public bool Achieved => Progress>=Goal;
        public int Round => contract==0?2:3;
        public string StoreLabel => StoreName(layout);
        private int Goal => contract==0?1:contract==1?2:FuelReserve;

        public Commission(int contract,int layout,Target store)
        {
            this.contract=contract;
            this.layout=layout;
            Store=contract==0?store:null;
            if(contract==2)Progress=-1;
        }

        public static string StoreName(int layout)=>layout switch {
            0=>"染物店",1=>"機械修理",2=>"煉瓦倉庫",_=>"船具店"};

        public static string Brief(int contract,int layout)=>contract switch {
            0=>"第２ラウンド　補給線の「"+StoreName(layout)+"」を解体",
            1=>"第３ラウンド　瓦礫拡散で同じ連鎖の左右に着弾",
            _=>$"第３ラウンド　五棟目の瞬間に燃料{FuelReserve}以上"};

        public string Status => contract switch {
            0=>"補給線の「"+StoreName(layout)+"」　"+(Achieved?"解体済み":"未解体"),
            1=>$"同じ連鎖で左右に着弾　{Progress} / {Goal}",
            _=>"五棟目の燃料　"+(Progress<0?"―":Progress.ToString())+" / "+Goal};

        public bool Observe(Impact hit,Driving run)
        {
            if(run.Round!=Round||Achieved)return false;
            int value=contract switch {
                0=>hit.Target==Store?1:0,
                1=>hit.Branches,
                _=>hit.Five?Mathf.FloorToInt(run.Fuel):-1};
            if(value<=Progress)return false;
            Progress=value;
            return true;
        }
    }
}
