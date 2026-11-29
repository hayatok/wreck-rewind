using UnityEngine;

namespace WreckRewind
{
    internal sealed class MusicDirector
    {
        private static readonly string[] Layers={"Bed","Drive","Chain"};
        private const string Title="title";
        private const float FadeSeconds=.46f;
        private const double LeadSeconds=.22;
        private readonly Deck[] decks;
        private int foreground=-1;

        private sealed class Deck
        {
            public readonly AudioSource[] Sources=new AudioSource[Layers.Length];
            public string Track;
            public double StartsAt;
            public float Gain;

            public Deck(Transform parent,int index)
            {
                var root=new GameObject("Score "+(index+1));
                root.transform.SetParent(parent,false);
                for(int i=0;i<Layers.Length;i++)
                {
                    var source=root.AddComponent<AudioSource>();
                    source.playOnAwake=false;
                    source.loop=true;
                    source.spatialBlend=0;
                    source.priority=48;
                    source.volume=0;
                    Sources[i]=source;
                }
            }

            public bool Load(string track)
            {
                int samples=0,rate=0;
                int count=track==Title?1:Sources.Length;
                for(int i=0;i<count;i++)
                {
                    var clip=Resources.Load<AudioClip>("Audio/Score/"+track+"-"+Layers[i]);
                    Sources[i].clip=clip;
                    if(clip==null||clip.channels!=2||
                        i>0&&(clip.samples!=samples||clip.frequency!=rate))
                    {
                        Release();
                        return false;
                    }
                    samples=clip.samples;rate=clip.frequency;
                }
                Track=track;
                StartsAt=AudioSettings.dspTime+LeadSeconds;
                for(int i=0;i<count;i++)Sources[i].PlayScheduled(StartsAt);
                return true;
            }

            public void Release()
            {
                foreach(var source in Sources)
                {
                    var clip=source.clip;
                    if(clip==null)continue;
                    source.Stop();
                    source.clip=null;
                    source.volume=0;
                    Resources.UnloadAsset(clip);
                }
                Track=null;
                Gain=0;
            }

            public bool IsSilent()
            {
                foreach(var source in Sources)
                    if(source.volume>.0025f)return false;
                return true;
            }
        }

        public MusicDirector(Transform root)
        {
            decks=new[]{new Deck(root,0),new Deck(root,1)};
        }

        public void Select(string track)
        {
            track??=Title;
            if(foreground>=0&&decks[foreground].Track==track)return;
            int next=foreground==0?1:0;
            // Replace the quieter deck when another selection interrupts a fade.
            if(foreground>=0&&decks[next].Track!=track&&decks[next].Gain>decks[foreground].Gain)
                next=foreground;
            var deck=decks[next];
            if(deck.Track!=track)
            {
                deck.Release();
                if(!deck.Load(track))
                {
                    if(foreground==next)
                        foreground=decks[1-next].Track==null?-1:1-next;
                    Debug.LogWarning("Score could not be loaded: "+track);
                    if(foreground<0&&track!=Title)Select(Title);
                    return;
                }
            }
            foreground=next;
        }

        public void Mix(float dt,float gain,float drive,float chain)
        {
            if(foreground<0)return;
            bool armed=AudioSettings.dspTime>=decks[foreground].StartsAt;
            for(int i=0;i<decks.Length;i++)
            {
                var deck=decks[i];
                if(deck.Track==null)continue;
                bool active=i==foreground;
                if(armed)deck.Gain=Mathf.MoveTowards(deck.Gain,active?1f:0f,dt/FadeSeconds);
                if(!active&&armed&&deck.Gain<=0&&deck.IsSilent())
                {
                    deck.Release();
                    continue;
                }
                float level=gain*deck.Gain;
                SetGain(deck.Sources[0],level*.84f,dt);
                SetGain(deck.Sources[1],level*drive*.82f,dt);
                SetGain(deck.Sources[2],level*chain*.85f,dt);
            }
        }

        private static void SetGain(AudioSource source,float level,float dt)
        {
            if(source.clip==null)return;
            float rate=level<source.volume?23f:8f;
            source.volume=Mathf.Lerp(source.volume,level,1-Mathf.Exp(-dt*rate));
        }
    }
}
