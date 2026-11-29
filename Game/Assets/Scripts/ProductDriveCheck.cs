#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    public static class ProductDriveCheck
    {
        public static void Run()
        {
            bool stock=Array.IndexOf(Environment.GetCommandLineArgs(),"-nomods")>=0;
            var material=new Material(Resources.Load<Shader>("City"));
            foreach(var district in District.All)
            {
                for(int contract=0;contract<Contract.All.Length;contract++)
                {
                    var city=new CityWorld(district,contract,false,material);
                    var run=new Driving(city.Targets);
                    if(contract==0) CheckSplit(city,run);
                    for(int round=1;round<=3;round++)
                    {
                        var mods=stock||round==1?Mods.None:round==2?Mods.Wide:Mods.Wide|Mods.Steer;
                        run.Reset(round,mods,Contract.All[contract],city.Start,city.Heading);
                        for(int i=0;i<3600;i++)run.Step(city.Heading,true,true);
                        int straight=run.Score;
                        int best=0;
                        int route=0;
                        int bestChain=0;
                        int leftOpening=0,rightOpening=0;
                        int variants=round==2?15:round==1?17:9;
                        for(int variant=0;variant<variants;variant++)
                        {
                            run.Reset(round,mods,Contract.All[contract],city.Start,city.Heading);
                            Drive(city,run,variant);
                            if(round==1&&(variant<2||variant>=9))
                            {
                                if(variant%2==0)rightOpening=Mathf.Max(rightOpening,run.Score);
                                else leftOpening=Mathf.Max(leftOpening,run.Score);
                            }
                            bestChain=Mathf.Max(bestChain,run.BestBuildings);
                            if(run.Score>best){best=run.Score;route=variant;}
                        }
                        if(city.Survey!=null&&round<3)
                            for(int mode=0;mode<10;mode++)
                            {
                                run.Reset(round,mods,Contract.All[contract],city.Start,city.Heading);
                                ReachStreet(city,run,mode);
                                FollowStreet(city,run,mode%5);
                                if(run.Score>best){best=run.Score;route=100+mode;}
                                bestChain=Mathf.Max(bestChain,run.BestBuildings);
                            }
                        Debug.Log($"PRODUCT ROUTE {district.Name} rule={contract} round={round} straight={straight} planned={best} route={route} target={run.Quota} peak={bestChain}");
                        if(contract==0&&round==1)
                            Debug.Log($"PRODUCT OPENING {district.Name} left={leftOpening} right={rightOpening} target={run.Quota}");
                    }
                    city.Dispose();
                }
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        public static void SurveyRoutes()
        {
            var material=new Material(Resources.Load<Shader>("City"));
            foreach(var district in District.All)
            {
                using var city=new CityWorld(district,0,false,material);
                var road=city.Survey;
                if(road==null||city.SurveyCargo.Count<3)
                    throw new InvalidOperationException("Missing survey cargo: "+district.Name);
                var run=new Driving(city.Targets);
                int points=0;
                run.Hit+=hit=>{if(city.SurveyCargo.Contains(hit.Target))points+=hit.Score;};
                Vector2 approach=road.Points[1]-road.Entrance;
                Vector2 start=city.To(road.Entrance-approach.normalized*5.5f);
                Vector2 heading=city.To(approach.normalized);
                run.Reset(1,Mods.None,Contract.All[0],start,heading);
                for(int i=0;i<900;i++)run.Step(heading,true,true);
                int straight=points,best=0,fromSpawn=0;
                float furthest=0;
                string obstruction="";
                for(int mode=0;mode<5;mode++)
                {
                    points=0;
                    run.Reset(1,Mods.None,Contract.All[0],start,heading);
                    float covered=FollowStreet(city,run,mode);
                    if(covered>=road.Length-3.5f)best=Mathf.Max(best,points);
                    if(covered>furthest)
                    {
                        furthest=covered;
                        var blocked=run.Preview(out Obstruction issue,out _);
                        obstruction=$"at={city.From(run.Position):F1} fuel={run.Fuel:F1} near={blocked?.Kind}/{issue} {(blocked==null?"":city.From(blocked.Position).ToString("F1"))}";
                    }
                }
                float fromSpawnDistance=0;
                string fromSpawnStop="";
                for(int mode=0;mode<10;mode++)
                {
                    points=0;
                    run.Reset(1,Mods.None,Contract.All[0],city.Start,city.Heading);
                    ReachStreet(city,run,mode);
                    float distance=FollowStreet(city,run,mode%5);
                    if(distance>=road.Length-3.5f)
                        fromSpawn=Mathf.Max(fromSpawn,run.Score);
                    if(distance>=fromSpawnDistance)
                    {
                        fromSpawnDistance=distance;
                        var obstacle=run.Preview(out var issue,out _);
                        fromSpawnStop=$"spawnStop={city.From(run.Position):F1} {obstacle?.Kind}/{issue} fuel={run.Fuel:F1}";
                    }
                }
                Debug.Log($"SURVEY DRIVE {district.Name} targets={city.SurveyCargo.Count} straight={straight} steered={best} covered={furthest:F1}/{road.Length:F1} fromSpawn={fromSpawn}/{run.Quota} spawnDistance={fromSpawnDistance:F1} {obstruction} {fromSpawnStop}");
                int keys=0;
                float keyDistance=0;
                string keyStop="";
                for(int mode=0;mode<5;mode++)
                {
                    points=0;
                    run.Reset(1,Mods.None,Contract.All[0],start,heading);
                    float distance=FollowStreet(city,run,mode,true);
                    if(distance>=road.Length-3.5f)keys=Mathf.Max(keys,points);
                    if(distance<keyDistance)continue;
                    keyDistance=distance;
                    var target=run.Preview(out var reason,out _);
                    keyStop=$"stop={city.From(run.Position):F1} near={target?.Kind}/{reason}";
                }
                Debug.Log($"SURVEY KEYS {district.Name} steered={keys} covered={keyDistance:F1}/{road.Length:F1} {keyStop}");
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        public static void FinalUpgradeComparison()
        {
            var material=new Material(Resources.Load<Shader>("City"));
            foreach (bool lab in new[]{true,false})
            foreach (var district in lab?new[]{District.All[0]}:District.All)
            {
                using var city=new CityWorld(district,0,lab,material);
                var run=new Driving(city.Targets);
                Vector2 start=lab?city.DemoStart:city.To(city.WorksiteEntry-city.WorksiteDirection*12f);
                Vector2 heading=city.To(city.WorksiteDirection);
                int baseline=0;
                float baseFuel=0;
                foreach(var mod in new[]{Mods.None,Mods.Reclaim,Mods.Amplify,Mods.Spread})
                {
                    run.Reset(3,mod,Contract.All[0],start,heading);
                    int splitHits=0,boostedHits=0;
                    float recovered=0;
                    void Observe(Impact hit)
                    {
                        if(hit.Split)splitHits++;
                        if(hit.Amplification>1)boostedHits++;
                        recovered+=hit.Recovered;
                    }
                    run.Hit+=Observe;
                    for(int i=0;i<195;i++)run.Step(heading,true,true);
                    run.Hit-=Observe;
                    if(mod==Mods.None){baseline=run.Score;baseFuel=run.Fuel;}
                    if(lab&&(run.BestBuildings<5||
                        mod==Mods.Amplify&&(run.Score<=baseline||boostedHits!=3)||
                        mod==Mods.Reclaim&&(run.Fuel<=baseFuel||recovered<=0)||
                        mod==Mods.Spread&&splitHits<2))
                        throw new InvalidOperationException($"Final lab comparison failed: {mod}, score {run.Score}, " +
                            $"buildings {run.BestBuildings}, fuel {run.Fuel:F1}/{baseFuel:F1}, branches {splitHits}, boosted {boostedHits}");
                    Debug.Log($"UPGRADE DRIVE {(lab?"lab":district.Map)} {mod} score={run.Score} fuel={run.Fuel:F1} " +
                        $"buildings={run.BestBuildings} objects={run.Destroyed} split={splitHits} multiplied={boostedHits} reclaimed={recovered:F1}");
                    if(!lab&&(mod==Mods.None||mod==Mods.Reclaim))
                    {
                        Vector2 before=run.Position;
                        int points=run.Score,powerTicks=0;
                        for(int tick=0;tick<60;tick++)
                        {
                            run.Step(heading,true,true);
                            if(run.Power)powerTicks++;
                        }
                        Debug.Log($"UPGRADE EXTEND {district.Map} {mod} powerTicks={powerTicks} " +
                            $"distance={Vector2.Distance(before,run.Position):F1} scoreDelta={run.Score-points}");
                    }
                }
            }
            UnityEngine.Object.DestroyImmediate(material);
        }

        private static void ReachStreet(CityWorld city,Driving run,int mode)
        {
            float cross=city.Plan.Crossing;
            var gate=city.Survey.Entrance;
            float side=Mathf.Sign(gate.x);
            if(mode>=7)
            {
                ApproachLeg(city,run,new Leg(0,cross-.3f,true),.983f,1.62f,5.7f,405);
                for(int i=0;i<8;i++)run.Step(Vector2.zero,false,true);
                ApproachLeg(city,run,new Leg(gate.x,cross,mode!=8),.983f,1.62f,5.7f,405);
                if(mode==9)
                    for(int i=0;i<8;i++)run.Step(Vector2.zero,false,true);
                if(Mathf.Abs(gate.y-cross)>2f)
                    ApproachLeg(city,run,new Leg(gate.x,gate.y,true),.978f,1.1f,3.4f,240);
                return;
            }
            ApproachLeg(city,run,new Leg(0,cross-8.1f,true),.976f,1.3f,4.2f,330);
            ApproachLeg(city,run,new Leg(0,cross+.12f,mode%2==0),.978f,1.3f,3.4f,220);
            ApproachLeg(city,run,new Leg(side*(4.0f+mode*1.5f),cross+.1f,false),.978f,1.3f,3.4f,220);
            ApproachLeg(city,run,new Leg(gate.x,cross,mode<5),.982f,1.5f,3.8f,360);
            if(Mathf.Abs(gate.y-cross)>2f)
                ApproachLeg(city,run,new Leg(gate.x,gate.y,true),.978f,1.1f,3.4f,240);
        }

        private static float FollowStreet(CityWorld city,Driving run,int mode,bool keys=false)
        {
            var road=city.Survey;
            float longest=0;
            float[] stations=new float[road.Points.Length];
            for(int i=1;i<stations.Length;i++)
                stations[i]=stations[i-1]+Vector2.Distance(road.Points[i-1],road.Points[i]);
            for(int tick=0;tick<1750&&run.Tick<3600&&longest<road.Length-2.1f;tick++)
            {
                Vector2 current=city.From(run.Position);
                float distance=float.PositiveInfinity,matchedStation=longest;
                for(int i=1;i<stations.Length;i++)
                {
                    if(stations[i]<longest-1.1f||stations[i-1]>longest+12f)continue;
                    Vector2 start=road.Points[i-1],edge=road.Points[i]-start;
                    float along=Mathf.Clamp01(Vector2.Dot(current-start,edge)/edge.sqrMagnitude);
                    float close=(current-start-edge*along).sqrMagnitude;
                    if(close>=distance)continue;
                    distance=close;
                    matchedStation=Mathf.Lerp(stations[i-1],stations[i],along);
                }
                longest=Mathf.Max(longest,matchedStation);
                float look=4.3f+mode*.45f;
                Vector2 wanted=city.To(road.Sample(longest+look,out var ahead))-run.Position;
                road.Sample(longest-.8f,out var here);
                Vector2 steer=wanted.normalized;
                if(keys)
                {
                    float angle=Mathf.Atan2(steer.y,steer.x)*Mathf.Rad2Deg;
                    steer=Driving.Rotate(Vector2.right,Mathf.Round(angle/45f)*45f);
                }
                bool boost=Vector2.Dot(run.Direction,steer)>.955f-mode*.01f&&
                    Vector2.Dot(here,ahead)>.85f-mode*.018f&&
                    (run.Dash?run.Fuel>=3.1f:run.Fuel>=15f)&&wanted.sqrMagnitude>5.4f;
                run.Step(steer,boost,true);
            }
            return longest;
        }

        private struct Leg
        {
            public Vector2 End;
            public bool Boost;
            public Leg(float x,float z,bool boost){End=new Vector2(x,z);Boost=boost;}
        }

        private static void Drive(CityWorld city,Driving run,int variant)
        {
            float east=city.Plan.Right,west=city.Plan.Left;
            float cross=city.Plan.Crossing,upper=city.Plan.Upper;
            float side=variant%2==0?east:west;
            float other=side==east?west:east;
            float inLane=side==east?27:23;
            float outLane=side==east?23:27;
            var points=new List<Leg>();
            if(run.Round==1&&variant>=9)
            {
                if(variant>=13)
                {
                    points.Add(new Leg(0,cross-6.3f,true));
                    points.Add(new Leg(0,cross,true));
                }
                else points.Add(new Leg(0,cross-.35f,true));
                if(variant>=11)
                    points.Add(new Leg(Mathf.Sign(side)*(variant>=15?9.2f:4.6f),cross+.14f,false));
                points.Add(new Leg(side,cross,true));
                points.Add(new Leg(side,inLane+1,true));
                if(variant>=13)points.Add(new Leg(side,-48,true));
                points.Add(new Leg(side,cross,false));
            }
            else if(variant>=9)
            {
                bool viaSouth=variant<13;
                float entrance=viaSouth?-54:cross;
                var from=viaSouth?new Vector2(0,-54):new Vector2(0,cross-.5f);
                points.Add(new Leg(from.x,from.y,!viaSouth));
                points.Add(new Leg(side,entrance,true));
                if(viaSouth)points.Add(new Leg(side,cross,variant<11));
                points.Add(new Leg(side,inLane-11,false));
                points.Add(new Leg(side,inLane+24,true));
                points.Add(new Leg(side,cross,false));
                points.Add(new Leg(other,cross,true));
                points.Add(new Leg(other,outLane-12,false));
                points.Add(new Leg(other,outLane+24,true));
            }
            else if(run.Round==3 || variant>=2)
            {
                Vector2 entry=city.WorksiteEntry;
                Vector2 forward=city.WorksiteDirection;
                float startDistance=variant switch {5=>12,6=>16,7=>19,8=>22,_=>17};
                var approach=entry-forward*startDistance;
                var target=entry+forward*(run.Round==3?54:run.Round==2?15:2);
                float crossing=variant>=5?approach.y:cross-.4f;
                points.Add(new Leg(0,crossing,true));
                points.Add(new Leg(approach.x,approach.y,false));
                if(variant>=5)
                {
                    var nose=entry-forward*8;
                    points.Add(new Leg(nose.x,nose.y,false));
                }
                points.Add(new Leg(target.x,target.y,true));
                points.Add(new Leg(approach.x,approach.y,false));
                points.Add(new Leg(side,cross,true));
                points.Add(new Leg(side,run.Round==3?upper:run.Round==2?inLane+21:-54,true));
            }
            else if(run.Round==2)
            {
                points.Add(new Leg(0,12,true));
                points.Add(new Leg(0,cross,false));
                points.Add(new Leg(side,cross,true));
                points.Add(new Leg(side,inLane+21,true));
                points.Add(new Leg(side,cross,false));
                points.Add(new Leg(other,cross,true));
                points.Add(new Leg(other,outLane+21,true));
                points.Add(new Leg(other,cross,false));
                points.Add(new Leg(side,cross,true));
            }
            else
            {
                points.Add(new Leg(0,cross-.3f,true));
                points.Add(new Leg(side,cross,true));
                points.Add(new Leg(side,-54,true));
                points.Add(new Leg(other,-54,true));
                points.Add(new Leg(other,cross,true));
                points.Add(new Leg(0,cross,true));
                points.Add(new Leg(0,8,true));
            }
            points.Add(new Leg(side,cross,true));
            points.Add(new Leg(side,-54,true));
            points.Add(new Leg(other,-54,true));
            points.Add(new Leg(other,cross,true));
            foreach(var leg in points)
            {
                ApproachLeg(city,run,leg,variant>=2?.991f:.983f,variant>=4?1.05f:1.62f,
                    variant>=2?4.2f:5.7f,variant>=4?300:variant>=2?340:405);
                for(int i=0;i<8&&run.Tick<3600;i++)run.Step(Vector2.zero,false,true);
                if(run.Score>=run.Quota)
                {
                    for(int settle=0;settle<84&&run.Tick<3600&&run.Carriers.Count>0;settle++)
                        run.Step(Vector2.zero,false,false);
                    break;
                }
                if(run.Tick>=3600)break;
            }
        }

        private static void ApproachLeg(CityWorld city,Driving run,Leg leg,float alignment,float stopping,float reserve,int ticks)
        {
            Vector2 p=city.To(leg.End);
            bool lastBoost=false;
            int standstill=0;
            Vector2 remembered=run.Position;
            for(int tick=1;tick<=ticks&&run.Tick<3600;tick++)
            {
                var gap=p-run.Position;
                float distance=gap.magnitude;
                if(distance<stopping)break;
                Vector2 heading=gap.normalized;
                bool boost=leg.Boost&&Vector2.Dot(run.Direction,heading)>alignment&&distance>reserve&&
                    (run.Dash||(!lastBoost&&run.Fuel>=15));
                run.Step(heading*Mathf.Clamp(distance*.30f,.30f,1f),boost,true);
                lastBoost=boost;
                if(tick%24!=0)continue;
                standstill=Vector2.Distance(remembered,run.Position)<.19f?standstill+1:0;
                remembered=run.Position;
                if(standstill>=2)break;
            }
        }

        private static void CheckSplit(CityWorld city,Driving run)
        {
            Target lookout=null,actual=null;
            int baseline=0,modified=0;
            void Watch(Impact hit)
            {
                if(hit.Split)actual=hit.Target;
                if(!hit.Direct&&Vector2.Distance(hit.Target.Position,city.To(new Vector2(4.72f,-21.4f)))<.30f)
                {
                    if(run.Has(Mods.Fork))modified+=hit.Score;
                    else baseline+=hit.Score;
                }
            }
            run.Hit+=Watch;
            foreach(var mod in new[]{Mods.None,Mods.Fork})
            {
                run.Reset(1,mod,Contract.All[0],city.Start,city.Heading);
                for(int i=0;i<105;i++)
                {
                    if(mod==Mods.Fork&&run.Power&&lookout==null)
                    {
                        Target source=run.Preview(out Obstruction issue,out Vector2 hit);
                        if(source!=null&&source.Kind==Kind.Vendor&&issue==Obstruction.None)
                            lookout=run.PreviewCarrier(source,hit,true,out _,out _);
                    }
                    run.Step(city.Heading,true,true);
                }
            }
            run.Hit-=Watch;
            if(lookout==null||lookout!=actual||baseline!=0||modified<=0)
                throw new InvalidOperationException($"Fork route mismatch in {city.District.Name}: {lookout?.Id}/{actual?.Id}/{baseline}/{modified}");
            Debug.Log($"PRODUCT FORK {city.District.Name} predicted={lookout.Id} actual={actual.Id} additionalPoints={modified}");
        }
    }
}
#endif
