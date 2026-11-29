using System;
using UnityEngine;

namespace WreckRewind
{
    internal enum PatrolGoal { Points, Five, North, Fuel, Sides, Linked }

    internal readonly struct PatrolStop
    {
        public readonly int District, Contract, Power, Quota;
        public readonly PatrolGoal Goal;

        public PatrolStop(int district,int contract,int power,int quota,PatrolGoal goal=PatrolGoal.Points)
        {
            District=district;Contract=contract;Power=power;Quota=quota;Goal=goal;
        }

        public string Name=>WreckRewind.District.All[District].Name+" ／ "+WreckRewind.Contract.All[Contract].Name;
        public string Instruction=>Goal switch {
            PatrolGoal.Five=>"五棟連鎖を起こす",
            PatrolGoal.North=>"北資材区で五棟連鎖",
            PatrolGoal.Fuel=>"五棟目の燃料を45以上",
            PatrolGoal.Sides=>"瓦礫拡散で同じ連鎖の左右に着弾",
            PatrolGoal.Linked=>"中央と北で五棟連鎖",
            _=>"目標点に到達する"};

        public bool Satisfied(Driving run,Commission commission)=>Goal switch {
            PatrolGoal.Five=>run.BestBuildings>=5,
            PatrolGoal.North=>(run.CompletedSites&2)!=0,
            PatrolGoal.Fuel or PatrolGoal.Sides=>commission?.Achieved==true,
            PatrolGoal.Linked=>run.CompletedSites==3,
            _=>true};
    }

    [Serializable]
    internal sealed class PatrolRun
    {
        internal static readonly PatrolStop[] Stops={
            new(0,0,1,7200),new(1,2,2,26000),new(2,1,3,67300,PatrolGoal.Five),new(3,0,3,65000,PatrolGoal.North),
            new(0,2,3,105000,PatrolGoal.Fuel),new(1,1,3,125000,PatrolGoal.Sides),
            new(2,0,3,160000,PatrolGoal.Linked),new(3,1,3,205000,PatrolGoal.Linked)
        };
        internal static readonly Mods[] Parts={Mods.Sweep,Mods.Tank,Mods.Wide,Mods.Fork,Mods.Steer,Mods.Restart,
            Mods.Reclaim,Mods.Amplify,Mods.Spread};
        private const string Checkpoint="patrol_checkpoint_v1";
        internal const string Best="patrol_best_v1", Farthest="patrol_farthest_v1";
        public int Index,Seed,Gear;
        public int[] Scores=new int[Stops.Length];

        public PatrolStop Current=>Stops[Index];
        public bool Last=>Index==Stops.Length-1;
        public Mods Installed=>(Mods)Gear;
        public Mods Loan=>Current.Goal==PatrolGoal.Sides&&(Installed&Mods.Spread)==0?Mods.Spread:Mods.None;
        public int Total
        {
            get {int score=0;foreach(int points in Scores)score+=points;return score;}
        }
        public Mods Suggested=>Index switch {3=>Mods.Reclaim,4 or 5=>Mods.Spread,_=>Mods.None};

        public void Offers(Mods[] options)
        {
            var random=new System.Random(unchecked(Seed+Index*9973));
            if(Index==0)
            {
                options[0]=random.Next(2)==0?Mods.Sweep:Mods.Tank;
                options[1]=random.Next(2)==0?Mods.Wide:Mods.Fork;
                options[2]=random.Next(2)==0?Mods.Steer:Mods.Restart;
                return;
            }
            var pool=new Mods[Parts.Length];
            int available=0;
            foreach(var mod in Parts)if((Installed&mod)==0)pool[available++]=mod;
            Mods suggested=Suggested;
            if(suggested!=Mods.None&&(Installed&suggested)==0)
            {
                int at=Array.IndexOf(pool,suggested);
                (pool[0],pool[at])=(pool[at],pool[0]);
                options[0]=suggested;
            }
            int begin=suggested!=Mods.None&&(Installed&suggested)==0?1:0;
            for(int i=begin;i<options.Length;i++)
            {
                int pick=random.Next(i,available);
                (pool[i],pool[pick])=(pool[pick],pool[i]);
                options[i]=pool[i];
            }
        }

        public void Advance(int score,Mods gear)
        {
            Scores[Index++]=score;
            Gear=(int)gear;
            Save();
        }

        public void Finish(int score,Mods gear,bool success)
        {
            Scores[Index]=score;
            Gear=(int)gear;
            PlayerPrefs.SetInt(Best,Mathf.Max(PlayerPrefs.GetInt(Best,0),Total));
            PlayerPrefs.SetInt(Farthest,Mathf.Max(PlayerPrefs.GetInt(Farthest,0),Index+(success?1:0)));
            PlayerPrefs.DeleteKey(Checkpoint);
            PlayerPrefs.Save();
        }

        public void Save()
        {
            PlayerPrefs.SetString(Checkpoint,JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static PatrolRun Load()
        {
            string data=PlayerPrefs.GetString(Checkpoint,"");
            if(data.Length==0)return null;
            PatrolRun saved;
            try{saved=JsonUtility.FromJson<PatrolRun>(data);}
            catch(ArgumentException){return null;}
            if(saved==null||saved.Index<0||saved.Index>=Stops.Length||saved.Scores?.Length!=Stops.Length||
                (saved.Gear&~((int)Mods.Spread*2-1))!=0)return null;
            int parts=0;
            foreach(var mod in Parts)if((saved.Installed&mod)!=0)parts++;
            if(parts!=saved.Index)return null;
            for(int i=0;i<Stops.Length;i++)
                if(i<saved.Index?saved.Scores[i]<Stops[i].Quota:saved.Scores[i]!=0)return null;
            return saved;
        }
    }
}
