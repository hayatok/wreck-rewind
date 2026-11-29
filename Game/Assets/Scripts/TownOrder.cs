using UnityEngine;

namespace WreckRewind
{
    internal enum OrderResult { Running, Cleared, Late, Abandoned, Disabled }

    internal sealed class TownOrderPlan
    {
        private static readonly int[] StandardGoals={4,26,82,245,690};
        private static readonly int[] SalvageByTier={1,4,9,16,29,48};
        private readonly int[] scrapGoals;
        public readonly Target Target;
        public readonly string Name;
        public readonly int ComboGoal,DebrisGoal,BuildingGoal,Seconds;
        public readonly Vector2 RunUp,Heading;

        public TownOrderPlan(Target target,string name,Vector2 runUp,Vector2 heading,int combo,int debris,int buildings,int seconds,
            int[] salvage)
        {
            Target=target;Name=name;RunUp=runUp;Heading=heading;
            ComboGoal=combo;DebrisGoal=debris;BuildingGoal=buildings;Seconds=seconds;
            scrapGoals=(int[])StandardGoals.Clone();
            int before=0;
            for(int grade=1;grade<=scrapGoals.Length;grade++)
            {
                // Keep two routes worth of salvage in small maps so one missed line cannot consume all progression.
                int available=salvage[grade];
                int reachable=Mathf.Max(before+1,(int)(available*.58f));
                scrapGoals[grade-1]=Mathf.Min(scrapGoals[grade-1],reachable);
                before=scrapGoals[grade-1];
            }
        }

        public int ScrapGoal(int grade)=>grade is >=1 and <=5?scrapGoals[grade-1]:0;
        public static int DefaultScrapGoal(int grade)=>grade is >=1 and <=5?StandardGoals[grade-1]:0;
        public static int Salvage(Target target)=>SalvageByTier[target.Tier-1]+(target.IsLandmark?64:0);
        public static int DirectSalvage(Target target)
        {
            int parts=Salvage(target);
            return target.Tier<=2?parts:(parts*3+4)/5;
        }
    }

    internal sealed class TownOrder
    {
        public readonly TownOrderPlan Plan;
        public OrderResult Result { get; private set; }
        public int BestCombo { get; private set; }
        public int DebrisInBest { get; private set; }
        public int BuildingsInBest { get; private set; }
        public int DebrisInChain { get; private set; }
        public int BuildingsInChain { get; private set; }
        public bool ChainReady { get; private set; }
        public bool Authorized { get; private set; }
        public int EndTick { get; private set; }
        private int bestProgress;

        public TownOrder(TownOrderPlan plan)
        {
            Plan=plan;
            Plan.Target.OrderLocked=true;
        }

        public int SecondsLeft(int tick)=>Mathf.Max(0,Plan.Seconds-
            (Result==OrderResult.Running?tick:EndTick)/60);

        public void Observe(Impact hit,Driving run)
        {
            if(Result!=OrderResult.Running)return;
            if(hit.Target==Plan.Target&&Authorized)
            {
                Finish(OrderResult.Cleared,run.Tick);
                return;
            }
            if(ChainReady)return;
            if(hit.Combo==1)DebrisInChain=BuildingsInChain=0;
            if(!hit.Direct)DebrisInChain++;
            if(hit.Target.Building)BuildingsInChain++;
            int progress=Mathf.Min(hit.Combo,Plan.ComboGoal)+Mathf.Min(DebrisInChain,Plan.DebrisGoal)*2+
                Mathf.Min(BuildingsInChain,Plan.BuildingGoal)*3;
            if(progress>=bestProgress)
            {
                bestProgress=progress;
                BestCombo=hit.Combo;
                DebrisInBest=DebrisInChain;
                BuildingsInBest=BuildingsInChain;
            }
            ChainReady=hit.Combo>=Plan.ComboGoal&&DebrisInChain>=Plan.DebrisGoal&&BuildingsInChain>=Plan.BuildingGoal;
            CheckAuthorization(run.CityGrade);
        }

        public void CheckAuthorization(int grade)
        {
            if(Result!=OrderResult.Running||Authorized||!ChainReady||grade<Plan.Target.Tier)return;
            Authorized=true;
            Plan.Target.OrderLocked=false;
        }

        public void Finish(OrderResult result,int tick)
        {
            if(Result!=OrderResult.Running)return;
            Result=result;
            EndTick=tick;
            // Remaining debris can score during settlement, but it cannot finish a closed work order.
            if(!Plan.Target.Broken)Plan.Target.OrderLocked=true;
        }

        public void ReleaseTarget()=>Plan.Target.OrderLocked=false;
    }
}
