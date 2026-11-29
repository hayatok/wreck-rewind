using System;
using UnityEngine;

namespace WreckRewind
{
    internal enum TownItem { Coil, Cutters, Arc, Armor, Magnet, Reserve }

    internal sealed class TownLoadout
    {
        public const int MaxRank=10;
        public const int ItemCount=6;
        public readonly TownItem[] Choices=new TownItem[3];
        private readonly int[] ranks=new int[ItemCount];
        private readonly TownItem[] candidates=new TownItem[ItemCount];
        public int ChoiceCount { get; private set; }
        public int InstalledCount { get; private set; }
        public int ExtraGoal { get; private set; }
        public int Rank(TownItem item)=>ranks[(int)item];

        public void Offer(System.Random random,bool armorNeeded)
        {
            ChoiceCount=0;
            int count=0;
            for(int i=0;i<ranks.Length;i++)
                if(ranks[i]<MaxRank&&(InstalledCount!=0||i<3))candidates[count++]=(TownItem)i;
            int limit=Mathf.Min(Choices.Length,count);
            if(InstalledCount>0)
            {
                if(armorNeeded&&Rank(TownItem.Armor)<MaxRank)
                    Take(0,Array.IndexOf(candidates,TownItem.Armor,0,count));

                // Keep one upgrade in the draft whenever a fitted item can still grow.
                int ownedCount=0;
                int first=ChoiceCount;
                for(int i=first;i<count;i++)
                {
                    if(Rank(candidates[i])==0)continue;
                    int end=first+ownedCount;
                    (candidates[end],candidates[i])=(candidates[i],candidates[end]);
                    ownedCount++;
                }
                if(ownedCount>0)Take(first,random.Next(first,first+ownedCount));

                if(ChoiceCount<limit&&ChoiceCount>0)
                {
                    bool main=Weapon(Choices[0]);
                    bool mixed=ChoiceCount==2&&Weapon(Choices[1])!=main;
                    if(!mixed)
                    {
                        int viable=0;
                        for(int i=ChoiceCount;i<count;i++)
                        {
                            if(Weapon(candidates[i])==main)continue;
                            int slot=ChoiceCount+viable++;
                            (candidates[slot],candidates[i])=(candidates[i],candidates[slot]);
                        }
                        if(viable>0)Take(ChoiceCount,random.Next(ChoiceCount,ChoiceCount+viable));
                    }
                }
            }
            for(int i=ChoiceCount;i<limit;i++)Take(i,random.Next(i,count));

            void Take(int slot,int index)
            {
                (candidates[slot],candidates[index])=(candidates[index],candidates[slot]);
                Choices[ChoiceCount++]=candidates[slot];
            }
        }

        private static bool Weapon(TownItem item)=>item is TownItem.Coil or TownItem.Cutters or TownItem.Arc;

        public void Install(TownItem item,int grade,int threshold)
        {
            ranks[(int)item]++;
            InstalledCount++;
            ChoiceCount=0;
            if(grade>=6)
                ExtraGoal=threshold+Mathf.Min(325,65+Mathf.Max(0,InstalledCount-5)*14)+
                    Mathf.Max(0,InstalledCount-18)*34;
        }

        public static string Name(TownItem item)=>item switch {
            TownItem.Coil=>"パルスコイル",TownItem.Cutters=>"回転カッター",TownItem.Arc=>"誘導スパーク",
            TownItem.Armor=>"装甲プレート",TownItem.Magnet=>"回収マグネット",_=>"予備タンク"};

        public static Mods Emblem(TownItem item)=>item switch {
            TownItem.Coil=>Mods.Spread,TownItem.Cutters=>Mods.Wide,TownItem.Arc=>Mods.Fork,
            TownItem.Armor=>Mods.Steer,TownItem.Magnet=>Mods.Reclaim,_=>Mods.Tank};

        public static Color ColorOf(TownItem item)=>item switch {
            TownItem.Coil=>Screens.Cyan,TownItem.Cutters=>Screens.Gold,TownItem.Arc=>new Color32(182,164,242,255),
            TownItem.Armor=>new Color32(236,157,122,255),TownItem.Magnet=>new Color32(139,221,173,255),_=>Screens.Cream};

        public static int Evolution(int rank)=>rank>=10?2:rank>=5?1:0;
        public static float CoilRadius(int rank)=>6.2f+rank*1.62f;
        public static int CoilDamage(int rank)=>1+rank+rank*rank/4;
        public static int CutterCount(int rank)=>rank>=5?rank:1+(rank-1)/2;
        public static float CutterRadius(int rank)=>2.3f+rank*.36f;
        public static int CutterDamage(int rank)=>1+rank/2+rank*rank/10;
        public static int ArcCount(int rank)=>rank>=5?3+rank/2:rank;
        public static int ArcDamage(int rank)=>2+rank+rank*rank/7;
        public static int ArmorBonus(int rank)=>rank*(9+rank);
        public static float ArmorReduction(int rank)=>rank*.035f;
        public static float PickupRadius(int rank)=>3.8f+rank*1.10f;
        public static int FuelBonus(int rank)=>rank==1?25:12+rank*2;
        public static string UpgradeText(TownItem item,int rank)=>item switch {
            TownItem.Coil=>$"半径 {CoilRadius(rank):0.#}m・放電 {1+Evolution(rank)} 段",
            TownItem.Cutters=>Evolution(rank)>0?$"二重軌道に刃 {CutterCount(rank)} 枚・威力 {CutterDamage(rank)}":
                $"回転刃 {CutterCount(rank)} 枚・威力 {CutterDamage(rank)}",
            TownItem.Arc=>$"電撃 {1+Evolution(rank)} 系統 × 最大 {ArcCount(rank)} 機",
            TownItem.Armor=>$"耐久上限 ＋{ArmorBonus(rank)}・被害 {Mathf.RoundToInt(ArmorReduction(rank)*100)}％軽減",
            TownItem.Magnet=>$"素材を半径 {PickupRadius(rank):0.#}m から回収",
            _=>$"燃料上限と残量 ＋{FuelBonus(rank)}"
        };
    }
}
