using System;
using UnityEngine;

namespace WreckRewind
{
    internal sealed class Soundtrack
    {
        private enum HitMaterial { Metal, Vendor, Building, Timber, Vehicle }
        private const int Rate = 44100;
        private static readonly float[] GoalNotes = {587.33f,698.46f,880f,1174.66f};
        private static readonly float[] CascadeNotes = {293.66f,349.23f,440f,523.25f,587.33f,880f};
        private static readonly float[] InstallNotes = {440f,587.33f,698.46f};
        private static readonly float[] StepNotes = {392f,440f,523.25f,587.33f,659.25f,783.99f,880f,1046.50f};
        private static readonly float[] FeverNotes = {261.63f,392f,523.25f,659.25f,783.99f,1046.50f,1318.51f};
        private readonly AudioSource[] voices = new AudioSource[18];
        private readonly int[] priorities = new int[18];
        private readonly AudioClip[] calls = new AudioClip[Enum.GetValues(typeof(Cue)).Length];
        private readonly AudioClip[,] hits = new AudioClip[5,3];
        private readonly AudioSource idle, wind;
        private readonly MusicDirector music;
        private readonly AudioClip blade, fly, landmark;
        private readonly AudioClip trafficGlass,chainTick,chainRise,buildingBeat,buildingApproach,tallyRoll;
        private readonly AudioClip chainPaid,grandPayout,grandTail,upgradeQueued,upgradeOpen,shortSalvo;
        private static readonly float[] TallyClicks={0,.093f,.173f,.239f,.295f,.341f,.379f,.405f};
        private readonly AudioClip[,] foley=new AudioClip[6,2];
        private float lastRemote, lastThud, lastChainTick, duckTime, duckAmount, cascadeTime, scorePitch=1f;
        private readonly AudioClip amplifyHit,reclaimHit,spreadHit;
        private int sample;
        public float EffectsVolume { get; set; } = .8f;
        public float MusicVolume { get; set; } = .7f;
        public bool Mute { get; set; }

        public Soundtrack(GameObject root)
        {
            idle=Loop(root,LoopTone("Diesel idle",1, (t,n)=>.45f*Mathf.Sin(2*Mathf.PI*44*t)+.14f*Mathf.Sin(2*Mathf.PI*88*t)+n*.11f));
            wind=Loop(root,LoopTone("Turbine rush",1, (t,n)=>n*.56f+Mathf.Sin(2*Mathf.PI*101*t)*.10f));
            music=new MusicDirector(root.transform);
            for(int i=0;i<voices.Length;i++)
            {
                var child=new GameObject("Voice "+(i+1));
                child.transform.SetParent(root.transform,false);
                voices[i]=child.AddComponent<AudioSource>();
                voices[i].spatialBlend=0;voices[i].playOnAwake=false;
            }
            for(int material=0;material<hits.GetLength(0);material++) for(int variation=0;variation<3;variation++)
            {
                int v=variation;
                var surface=(HitMaterial)material;
                float duration=surface switch {HitMaterial.Building=>.85f,HitMaterial.Vendor=>.59f,HitMaterial.Vehicle=>.57f,_=>.34f};
                hits[material,v]=Make(surface+" impact "+v,duration,136+material*4+v,
                    (t,n)=>Transient(t,n,surface,v));
            }
            string[] materials={"sign","vendor","masonry",null,"car","glass"};
            for(int material=0;material<materials.Length;material++)
            {
                if(materials[material]==null)continue;
                for(int variation=0;variation<foley.GetLength(1);variation++)
                    foley[material,variation]=Resources.Load<AudioClip>($"Audio/Impacts/{materials[material]}-{variation+1}");
            }
            blade=Make("Blade strike",.105f,91,(t,n)=>
                Mathf.Exp(-t*50)*(.46f*Wave(235-360*t,t)+n*.33f));
            trafficGlass=Make("Traffic glass and hubcaps",.75f,181,(t,n)=>
                Glass(t-.018f,n,2)*1.24f+Glass(t-.091f,n,4)*.87f+Glass(t-.23f,n,6)*.57f+
                MetalRattle(t-.080f,n)+MetalRattle(t-.193f,n)*.61f+MetalRattle(t-.335f,n)*.35f);
            chainTick=Make("Chain counter",.155f,201,(t,n)=>
                (.41f*Wave(523.25f,t)+.22f*Wave(1046.5f,t)+.08f*Wave(1569.75f,t))*Mathf.Exp(-t*23f)+
                .20f*n*Mathf.Exp(-t*74f));
            chainRise=Make("Chain threshold rise",.28f,202,(t,n)=>
                Mathf.Exp(-t*8f)*(.23f*Wave(1000f+660f*t,t)+.40f*Sweep(230f,640f,10f,t))+
                .24f*Arp(t,.052f,FeverNotes));
            buildingBeat=Make("Building beat",.22f,204,(t,n)=>
            {
                float key=Mathf.Max(0,t-.018f);
                return Mathf.Exp(-t*28f)*(.69f*Sweep(63,143,30,t)+.31f*n)+
                    Mathf.Min(key*230,1f)*Mathf.Exp(-key*16f)*
                    (.46f*Wave(523.25f,key)+.34f*Wave(1046.5f,key)+.19f*Wave(1569.75f,key))+
                    MetalRattle(t-.044f,n)*.48f;
            });
            buildingApproach=Make("Debris anticipation",.14f,205,(t,n)=>
                Mathf.Sin(Mathf.PI*t/.14f)*(.21f*n+.31f*Sweep(1010f,-740f,19f,t)));
            tallyRoll=Make("Tally ratchet",Screens.TallySeconds,206,(t,n)=>
            {
                int index=0;
                while(index+1<TallyClicks.Length&&t>=TallyClicks[index+1])index++;
                float key=t-TallyClicks[index];
                float drive=Mathf.Exp(-key*88f)*(.45f*n+.42f*Wave(580f+115f*index,key));
                float anticipation=Mathf.Clamp01(t*2.6f)*Mathf.Clamp01((Screens.TallySeconds-t)*57);
                return drive+anticipation*(.18f*Wave(1f,230f*t+1270f*t*t)+.13f*Arp(t,.064f,FeverNotes));
            });
            chainPaid=Make("Cabinet payout",1.13f,207,(t,n)=>CabinetPayout(t,n,false));
            grandPayout=Make("Grand cabinet payout",1.64f,208,(t,n)=>CabinetPayout(t,n,true));
            grandTail=Make("Cabinet stereo glints",.92f,210,(t,n)=>t<.15f?0:
                Mathf.Exp(-(t-.15f)*4.5f)*Arp(t-.15f,.072f,StepNotes)*.51f);
            shortSalvo=Make("Machine parts counter",.24f,213,(t,n)=>
                Mathf.Exp(-t*27f)*(.51f*Sweep(98,220,42,t)+.15f*n)+
                CabinetChord(t-.027f,523.25f)*.49f+CabinetChord(t-.087f,783.99f)*.36f);
            upgradeQueued=Make("Parts ready",.19f,211,(t,n)=>
                CabinetChord(t,659.25f)*.39f+CabinetChord(t-.084f,880)*.45f);
            upgradeOpen=Make("Part selection latch",.36f,212,(t,n)=>
                CabinetChord(t,392)*.35f+CabinetChord(t-.088f,523.25f)*.46f+
                Mathf.Exp(-t*34f)*(.34f*n+.36f*Sweep(80,115,26,t)));
            fly=Make("Incoming debris",.16f,92,(t,n)=>Mathf.Sin(t/.16f*Mathf.PI)*Mathf.Exp(-t*14)*(.21f*Wave(360-990*t,t)+n*.17f));
            landmark=Make("Landmark collapse",1.14f,279,(t,n)=>
            {
                float second=Mathf.Max(0,t-.16f);
                float echo=t>.16f?.25f*Mathf.Exp(-second*6f)*Sweep(52,49,14,second):0;
                return Mathf.Exp(-t*9f)*(.78f*Sweep(56,100,19,t)+n*.37f)+echo+
                    Mathf.Exp(-t*3.6f-(t%.101f)*34f)*n*.26f;
            });
            amplifyHit=Make("Chain amplifier",.18f,104,(t,n)=>
                Mathf.Exp(-t*20)*(.29f*Wave(t<.063f?576:864,t)+.09f*Wave(1152,t)));
            reclaimHit=Make("Recovered fuel",.12f,105,(t,n)=>
                Mathf.Exp(-t*29)*(.29f*Wave(340+1300*t,t)+n*.08f));
            spreadHit=Make("Side discharge",.22f,106,(t,n)=>
                Mathf.Exp(-t*14)*(n*.26f+.19f*Wave(227-310*t,t)));
            calls[(int)Cue.Boost]=Make("Turbo ignition",.22f,26,(t,n)=>
                Mathf.Exp(-t*8)*(.40f*Wave(97+t*730,t)+.16f*n));
            calls[(int)Cue.Power]=Make("Blade ready",.15f,4,(t,n)=>
                Mathf.Exp(-t*17)*(.39f*Wave(t<.052f?640:955,t)+n*.055f));
            calls[(int)Cue.Coast]=Make("Turbo release",.14f,24,(t,n)=>
                Mathf.Exp(-t*20)*(.30f*Wave(310-t*1200,t)+n*.20f));
            calls[(int)Cue.LowFuel]=Make("Reserve",.36f,11,(t,n)=>
            {
                float pulse=t<.143f?t:t-.143f;
                float note=t<.143f?739.99f:493.88f;
                if(pulse>.092f)return 0;
                float shape=Mathf.Sin(Mathf.PI*pulse/.092f)*Mathf.Exp(-pulse*9);
                return shape*(.44f*Wave(note,pulse)+.18f*Wave(note*2,pulse));
            });
            calls[(int)Cue.Empty]=Make("Stall",.22f,35,(t,n)=>Mathf.Exp(-t*14)*(.44f*Wave(142-t*400,t)+n*.14f));
            calls[(int)Cue.Blocked]=Make("Blade kicks back",.23f,16,(t,n)=>
                Mathf.Exp(-t*23)*(.55f*Wave(124-210*t,t)+.22f*n));
            calls[(int)Cue.Goal]=Make("Quota locked",.42f,22,(t,n)=>Arp(t,.098f,GoalNotes)*.42f);
            calls[(int)Cue.Click]=Make("Confirm",.13f,24,(t,n)=>Mathf.Exp(-t*34)*(.42f*Wave(680+t*900,t)+n*.18f));
            calls[(int)Cue.Install]=Make("Modification locked",.29f,101,(t,n)=>
                .21f*n*Mathf.Exp(-t*95)+Arp(t,.068f,InstallNotes)*.4f);
            calls[(int)Cue.Rewind]=Make("Tape rewind",.92f,36,(t,n)=>
                Mathf.Sin(t/.92f*Mathf.PI)*(.23f*Wave(165+t*1240,t)+n*.26f));
            calls[(int)Cue.Refueled]=Make("Boost available",.20f,49,(t,n)=>
                Mathf.Exp(-t*18)*(.30f*Wave(t<.074f?441:662,t)+n*.055f));
            calls[(int)Cue.Commission]=Make("Commission stamp",.32f,37,(t,n)=>
                Mathf.Exp(-t*31)*(.39f*Wave(154,t)+n*.22f)+
                .30f*Mathf.Exp(-Mathf.Max(0,t-.07f)*15)*Wave(t<.07f?523:784,t));
            calls[(int)Cue.SiteLink]=Make("Two yards linked",.52f,17,(t,n)=>
                Mathf.Exp(-t*12)*(.46f*Sweep(92,128,21,t)+.16f*n)+Arp(t,.095f,CascadeNotes)*.32f);
            calls[(int)Cue.OrderClear]=Make("Work order cleared",1.22f,326,(t,n)=>
                Mathf.Exp(-t*13)*(.62f*Sweep(51,138,23,t)+.21f*n)+Arp(t,.095f,GoalNotes)*.31f+
                CabinetChord(t-.26f,523.25f)*.93f+CabinetChord(t-.55f,783.99f)*.38f);
            calls[(int)Cue.OrderLate]=Make("Work order overdue",.59f,327,(t,n)=>
                Mathf.Exp(-t*10f)*(.36f*Sweep(58,82,17,t)+.16f*n)+
                (t<.20f?.29f*Wave(369.99f,t):.36f*Wave(246.94f,t-.20f)*Mathf.Exp(-(t-.20f)*11f)));
            calls[(int)Cue.Pursuit]=Make("Security siren",.80f,421,(t,n)=>
                Mathf.Min(1,t*26)*Mathf.Exp(-t*3.1f)*(.51f*Sweep(t<.34f?342:259,245,6,t)+.09f*n));
            calls[(int)Cue.ArmorHit]=Make("Armor strike",.24f,422,(t,n)=>
                Mathf.Exp(-t*23)*(.61f*Sweep(46,142,31,t)+.36f*n+.12f*Wave(481,t)));
            calls[(int)Cue.StrikeWarning]=Make("Ground strike lock",.69f,431,(t,n)=>
            {
                float beat=t%.205f;
                return Mathf.Min(1,beat*240)*Mathf.Exp(-beat*24)*
                    (.56f*Wave(660+Mathf.Floor(t/.205f)*183,beat)+.18f*Wave(329,beat)+.10f*n);
            });
            calls[(int)Cue.StrikeImpact]=Make("Ground strike impact",.27f,432,(t,n)=>
                Mathf.Exp(-t*18)*(.54f*Sweep(45,109,42,t)+.30f*n+
                    .13f*Mathf.Sin(2*Mathf.PI*343*t)));
            calls[(int)Cue.Pulse]=Make("Coil discharge",.30f,423,(t,n)=>
                Mathf.Exp(-t*12)*(.62f*Sweep(55,531,23,t)+.19f*n+.10f*Wave(652,t)));
            calls[(int)Cue.Arc]=Make("Guided arc",.22f,424,(t,n)=>
                Mathf.Exp(-t*20)*(.38f*Sweep(87,1200,26,t)+.26f*n)+.18f*Mathf.Exp(-(t%.031f)*152f)*n);
            calls[(int)Cue.UnitBreak]=Make("Security chassis breaks",.21f,425,(t,n)=>
                Mathf.Exp(-t*27)*(.42f*n+.29f*Wave(177,t))+.16f*Mathf.Exp(-(t%.049f)*114f)*Wave(1129,t));
            calls[(int)Cue.Pickup]=Make("Salvage collected",.13f,426,(t,n)=>
                Mathf.Exp(-t*34)*.27f*Wave(t<.039f?744:1118,t));
            calls[(int)Cue.Repair]=Make("Armor restored",.36f,427,(t,n)=>Arp(t,.059f,InstallNotes)*.47f);
            calls[(int)Cue.StreetBump]=Make("Light street contact",.19f,428,(t,n)=>
                Mathf.Exp(-t*28)*(.51f*Sweep(98,132,23,t)+.14f*n)+.13f*Mathf.Exp(-t*29)*Sweep(310,239,12,t));
            calls[(int)Cue.Evolution]=Make("Equipment breakthrough",.94f,429,(t,n)=>
                Mathf.Exp(-t*15f)*(.65f*Sweep(54,163,23,t)+.28f*n)+
                Arp(t,.066f,FeverNotes)*.48f+CabinetChord(t-.28f,783.99f)*.74f);
            calls[(int)Cue.Salvo]=Make("Machine clear payout",.57f,430,(t,n)=>
                Mathf.Exp(-t*16f)*(.72f*Sweep(45,151,26,t)+.26f*n)+
                Arp(t,.063f,GoalNotes)*.36f+CabinetChord(t-.16f,659.25f)*.38f);
        }

        public void SelectScore(string track)
        {
            int semitones=track switch {"matsumoto"=>2,"hakodate"=>-5,"onomichi"=>-4,_=>0};
            scorePitch=Mathf.Pow(2,semitones/12f);
            music.Select(track);
        }

        public void Move(float speed,bool dash,bool power,bool running,bool suspended,int combo)
        {
            float engineLevel=Mute?0:EffectsVolume;
            float dt=Time.unscaledDeltaTime;
            duckTime=Mathf.Max(0,duckTime-dt);
            cascadeTime=Mathf.Max(0,cascadeTime-dt);
            idle.pitch=.63f+speed/33f;
            Fade(idle,running?(.075f+speed*.0019f)*engineLevel:0,dt,12);
            wind.pitch=.91f+speed*.009f;
            Fade(wind,dash&&running?.18f*engineLevel:0,dt,dash?9:19);

            float musicLevel=Mute?0:MusicVolume*(suspended?.69f:1f);
            musicLevel*=1f-duckAmount*Mathf.Clamp01(duckTime/.21f);
            float motion=running?Mathf.Clamp01((speed-4)/18f):0;
            float chain=running?Mathf.Clamp01(Mathf.Max((combo-3)/8f,cascadeTime)):0;
            music.Mix(dt,musicLevel,motion*(power?1f:dash?.72f:.44f),chain);
        }

        public void Hit(Impact impact,float pan)
        {
            if(impact.Amplification>1&&!impact.Five)
                Play(amplifyHit,.34f,pan,3,scorePitch*(.93f+impact.Amplification*.13f));
            if(impact.Recovered>=.5f)Play(reclaimHit,.25f,pan*.5f,2,1+.04f*impact.Recovered);
            if(impact.Spread)
            {
                Play(spreadHit,.31f,Mathf.Clamp(pan-.64f,-1,1),3,.87f);
                Play(spreadHit,.27f,Mathf.Clamp(pan+.64f,-1,1),3,1.17f);
            }
            var material=impact.Target.Building?HitMaterial.Building:impact.Target.Kind switch {
                Kind.Vendor=>HitMaterial.Vendor,
                Kind.Cone or Kind.Crate or Kind.Barricade or Kind.Tree=>HitMaterial.Timber,
                Kind.TrafficCar or Kind.TrafficVan or Kind.ParkedCar or Kind.Handcart or Kind.Truck or Kind.Railcar or Kind.Scooter=>HitMaterial.Vehicle,
                _=>HitMaterial.Metal
            };
            float pitch=(impact.Split?1.10f:.91f)+(sample%5)*.047f;
            if(impact.Direct)Play(blade,impact.Target.LightProp?.29f:.42f,0,2,1);
            if(impact.Direct||impact.Target.Building||impact.Split||Time.unscaledTime-lastRemote>=.045f)
            {
                if(!impact.Direct)lastRemote=Time.unscaledTime;
                int priority=impact.Target.Building||impact.Target.IsTraffic||material==HitMaterial.Vendor?4:impact.Direct?3:2;
                float volume=impact.Target.Building?.70f:impact.Target.IsTraffic?.97f:material==HitMaterial.Vendor?.83f:
                    impact.Target.LightProp?.40f:.66f;
                int take=sample++;
                var recording=material==HitMaterial.Metal&&impact.Target.Kind is not (Kind.Sign or Kind.Lamp)?
                    null:foley[(int)material,take%2];
                float balance=impact.Direct?pan*.33f:pan;
                if(recording!=null)Play(recording,volume*.82f,balance,priority,Mathf.Lerp(1f,pitch,.38f));
                Play(hits[(int)material,take%3],volume*(recording==null?1f:.60f),balance,priority,pitch);
                if(impact.Target.IsTraffic)
                {
                    var glass=foley[5,take%2];
                    Play(glass??trafficGlass,glass==null?.64f:.52f,pan,3,pitch*(impact.Target.Kind==Kind.TrafficVan?.88f:1.08f));
                    Duck(.30f,.29f);
                }
            }
            if(impact.Target.Building||impact.Combo<2||
                Time.unscaledTime-lastChainTick<.057f)return;
            lastChainTick=Time.unscaledTime;
            int scaleIndex=(impact.Combo-2)%StepNotes.Length;
            bool anticipation=impact.Combo is 6 or 7 or 13 or 14 or 15;
            float step=StepNotes[scaleIndex]/523.25f;
            Play(anticipation?chainRise:chainTick,anticipation?.52f:.35f,pan*.58f,anticipation?4:2,step*scorePitch);
        }

        public void BuildingBeat(int count,float pan)
        {
            float step=StepNotes[Mathf.Clamp(count-1,0,StepNotes.Length-1)]/523.25f;
            if(count>8)step*=1+Mathf.Min(8,count-8)*.022f;
            Duck(Mathf.Min(.62f,.25f+count*.044f),.28f);
            Play(buildingBeat,Mathf.Min(.82f,.54f+count*.038f),pan*.72f,4,step*scorePitch);
            if(count is 3 or 5 or 8)
                Play(chainRise,.46f,-pan*.50f,4,step*.83f);
        }

        public void BuildingApproach(float pan)=>Play(buildingApproach,.32f,pan,3,1);

        public void BeginTally(int tier)
        {
            float duration=Screens.TallyDuration(tier);
            Duck(tier>=3?.81f:.48f,duration+.045f);
            Play(tallyRoll,tier>=3?.79f:.56f,0,5,Screens.TallySeconds/duration);
        }

        public void ConfirmTally(int tier)
        {
            bool big=tier>=3;
            Duck(big?.89f:.49f,big?.99f:.42f);
            cascadeTime=Mathf.Max(cascadeTime,big?1.85f:.75f);
            Play(big?grandPayout:chainPaid,big?.94f:.70f,0,6,scorePitch);
            if(big)
            {
                Play(grandTail,.22f,-.83f,4,scorePitch);
                Play(grandTail,.18f,.82f,4,scorePitch*1.18f);
            }
        }

        public void UpgradeQueued()=>Play(upgradeQueued,.41f,0,3,1);

        public void UpgradeOpen()=>Play(upgradeOpen,.58f,0,5,1);

        private void Duck(float amount,float duration)
        {
            float current=duckAmount*Mathf.Clamp01(duckTime/.21f);
            if(amount>=current)duckAmount=amount;
            duckTime=Mathf.Max(duckTime,duration);
        }

        public void Carrier(float pan) => Play(fly,.22f,pan,1,1.03f);
        public void Landmark()
        {
            duckAmount=.71f;duckTime=.62f;cascadeTime=3.1f;
            Play(landmark,.89f,0,5,1);
        }
        public void Signal(Cue cue,float pan)
        {
            bool milestone=cue is Cue.Goal or Cue.OrderClear;
            bool reserve=cue==Cue.LowFuel||cue==Cue.Empty;
            if(cue==Cue.Blocked)
            {
                if(Time.unscaledTime-lastThud<.16f)return;
                lastThud=Time.unscaledTime;
            }
            if(reserve||milestone)Duck(reserve?.51f:.43f,reserve?.31f:.26f);
            int priority=reserve||milestone||cue is Cue.SiteLink or Cue.OrderLate or Cue.Pursuit or Cue.ArmorHit or Cue.StrikeWarning?5:
                cue is Cue.Install or Cue.Commission or Cue.Repair?4:cue is Cue.UnitBreak or Cue.Pickup or Cue.StreetBump?2:3;
            float pitch=milestone||cue==Cue.Install||cue==Cue.SiteLink?scorePitch:1f;
            if(cue is Cue.Pursuit or Cue.ArmorHit)Duck(.38f,.31f);
            if(cue==Cue.StrikeWarning)Duck(.26f,.64f);
            float level=cue is Cue.UnitBreak or Cue.Pickup?.34f:milestone?.76f:reserve?.67f:.49f;
            Play(calls[(int)cue],level,pan,priority,pitch);
        }

        public void StopEffects()
        {
            foreach(var voice in voices) voice.Stop();
            lastRemote=lastThud=lastChainTick=float.NegativeInfinity;
            duckTime=duckAmount=cascadeTime=0f;
        }

        public void Armament(Cue cue,int power,int beat)
        {
            if(cue==Cue.Salvo&&power<16)
            {
                Play(shortSalvo,.47f,0,3,1+power*.018f);
                return;
            }
            bool milestone=cue==Cue.Evolution||cue==Cue.Salvo&&power>=16;
            if(milestone)Duck(.49f,.34f);
            float level=Mathf.Lerp(.39f,.77f,Mathf.Clamp01(power/10f));
            float pitch=cue==Cue.Evolution?(power==10?1.20f:.93f):
                cue==Cue.Pulse?1f+beat*.18f-Mathf.Min(10,power)*.024f:1f;
            Play(calls[(int)cue],level,0,milestone?5:4,pitch);
        }

        private void Play(AudioClip clip,float volume,float pan,int priority,float pitch)
        {
            if(Mute||EffectsVolume<=0||clip==null)return;
            int index=-1;
            int lowest=priority;
            int end=priority switch {>=5=>voices.Length,4=>16,3=>14,_=>11};
            for(int i=0;i<end;i++)
            {
                if(!voices[i].isPlaying) { index=i;break; }
                if(priorities[i]<lowest) { index=i;lowest=priorities[i]; }
            }
            if(index<0) return;
            var voice=voices[index];
            priorities[index]=priority;
            voice.clip=clip;voice.panStereo=Mathf.Clamp(pan,-.72f,.72f);voice.pitch=pitch;
            voice.volume=EffectsVolume*volume;voice.Play();
        }

        private static void Fade(AudioSource source,float target,float dt,float rate)
        {
            source.volume=Mathf.Lerp(source.volume,target,1f-Mathf.Exp(-dt*rate));
        }
        private static AudioSource Loop(GameObject root,AudioClip clip)
        {
            var source=root.AddComponent<AudioSource>();
            source.clip=clip;source.loop=true;source.playOnAwake=false;source.volume=0;
            source.Play();
            return source;
        }
        private static float Wave(float hz,float time) => Mathf.Sin(2*Mathf.PI*hz*time);
        private static float Sweep(float bottom,float bend,float fall,float t) =>
            Wave(1f,bottom*t+bend*(1-Mathf.Exp(-fall*t))/fall);
        private static float Arp(float t,float pace,float[] frequencies)
        {
            int index=Mathf.Min(frequencies.Length-1,(int)(t/pace));
            float beat=t-index*pace;
            return Mathf.Exp(-beat*22)*(Wave(frequencies[index],beat)+.18f*Wave(frequencies[index]*2,beat));
        }
        private static float CabinetFanfare(float t,float noise,int tier)
        {
            float pace=tier>=3?.060f:tier==2?.049f:.045f;
            float release=tier==1?.134f:pace*(tier+2);
            float held=t-release;
            float attack=Mathf.Exp(-t*31f)*(.29f*noise+.64f*Sweep(60f,172f,33f,t));
            float charge=t<release+.05f?Arp(t,pace,FeverNotes)*.53f:0;
            float crown=CabinetChord(held,tier>=3?523.25f:392f)*(tier>=2?.72f:.48f);
            float sub=held<0?0:Mathf.Exp(-held*9f)*.48f*Sweep(tier>=3?46f:71f,124f,22f,held);
            float shimmer=tier>=3&&held>0?.19f*Mathf.Exp(-held*6f)*Arp(held,.045f,StepNotes):0;
            float second=tier==4?CabinetChord(t-.48f,659.25f)*.67f:0;
            return attack+charge+crown+sub+shimmer+second;
        }

        private static float CabinetPayout(float t,float noise,bool grand)
        {
            float stomp=Mathf.Exp(-t*10.3f)*(.74f*Sweep(43f,156f,23f,t)+.28f*noise);
            float kick=t-.133f;
            if(grand&&kick>0)stomp+=Mathf.Exp(-kick*17f)*(.42f*Sweep(52,96,26,kick)+.13f*noise);
            float note=grand?261.63f:329.63f;
            float crown=CabinetChord(t-.012f,note)*.89f+CabinetChord(t-.047f,note*2)*.56f;
            float melody=CabinetChord(t-.15f,note*1.5f)*.53f+CabinetChord(t-.27f,note*2f)*.62f;
            if(grand)
            {
                melody+=CabinetChord(t-.42f,note*3)*.61f+CabinetChord(t-.59f,note*4)*.42f;
                if(t>.18f)melody+=Mathf.Exp(-(t-.18f)*4.1f)*Arp(t-.18f,.044f,FeverNotes)*.21f;
            }
            return stomp+crown+melody;
        }

        private static float CabinetChord(float t,float note)
        {
            if(t<0)return 0f;
            float envelope=Mathf.Min(t*170f,1f)*Mathf.Exp(-t*5.7f);
            return envelope*(.47f*Wave(note,t)+.28f*Wave(note*1.25f,t)+.25f*Wave(note*1.5f,t)+
                .24f*Wave(note*2f,t)+.15f*Wave(note*3f,t));
        }

        private static float MetalRattle(float t,float noise)
        {
            if(t<0)return 0f;
            return Mathf.Min(t*720f,1f)*Mathf.Exp(-t*36f)*(.32f*noise+.32f*Wave(586f,t)+.19f*Wave(975f,t));
        }
        private static float Transient(float t,float n,HitMaterial material,int variation)
        {
            if(material==HitMaterial.Metal)
                return .52f*Mathf.Exp(-t*35)*Sweep(172f,281f+variation*21f,46f,t)+
                    .39f*Mathf.Exp(-t*14)*Wave(1283+variation*103,t)+.34f*n*Mathf.Exp(-t*59)+
                    MetalRattle(t-.091f,n)*.43f;
            if(material==HitMaterial.Vendor)
            {
                float body=.73f*Mathf.Exp(-t*16)*Sweep(91,142+variation*6,37,t)+.32f*n*Mathf.Exp(-t*39);
                return body+Glass(t-.029f,n,variation)*1.25f+Glass(t-.112f,n,variation+2)*.72f+
                    MetalRattle(t-.170f,n)*.65f;
            }
            if(material==HitMaterial.Timber)
                return .34f*Mathf.Exp(-t*28)*Wave(146+variation*21,t)+
                    .30f*Mathf.Exp(-t*68)*n+.15f*Mathf.Exp(-t*37)*Wave(332,t);
            if(material==HitMaterial.Vehicle)
                return .81f*Mathf.Exp(-t*15)*Sweep(55f,146f,26f,t)+.43f*n*Mathf.Exp(-t*38)+
                    .29f*Mathf.Exp(-t*14)*Sweep(234+30*variation,378,31,t)+
                    MetalRattle(t-.057f,n)*.84f+MetalRattle(t-.132f,n)*.59f;
            float rubble=t%.079f;
            return .55f*Mathf.Exp(-t*10)*Sweep(58,102,27,t)+.33f*Mathf.Exp(-t*6-rubble*34)*n+
                .13f*Mathf.Exp(-t*13)*Wave(306+variation*41,t);
        }
        private static float Glass(float t,float noise,int variation)
        {
            if(t<=0)return 0;
            float chatter=t%.039f;
            float window=Mathf.Min(t*1300,1f)*Mathf.Exp(-t*21-chatter*49);
            return window*(.24f*noise+.14f*Wave(1980+variation*113,t)+.08f*Wave(3240+variation*173,t));
        }
        private static AudioClip LoopTone(string name,int seconds,Func<float,float,float> fn) => Make(name,seconds,54,fn);
        private static AudioClip Make(string name,float seconds,int seed,Func<float,float,float> fn)
        {
            int count=(int)(seconds*Rate);
            var signal=new float[count];
            var rng=new System.Random(seed);
            float noise=0;
            for(int i=0;i<count;i++)
            {
                float source=(float)rng.NextDouble()*2-1;
                noise=noise*.68f+source*.32f;
                float t=(float)i/Rate;
                float edge=Mathf.Clamp01(Mathf.Min(i,count-1-i)/(Rate*.004f));
                signal[i]=(float)Math.Tanh(fn(t,source*.58f+noise*.42f))*edge;
            }
            var clip=AudioClip.Create(name,count,1,Rate,false);
            clip.SetData(signal,0);
            return clip;
        }
    }
}
