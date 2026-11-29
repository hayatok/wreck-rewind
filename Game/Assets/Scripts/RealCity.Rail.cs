using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed partial class RealCity
    {
        internal enum RailMode { Rail, Tram, Monorail }

        internal sealed class Track
        {
            public long Id;
            public long[] Nodes;
            public Vector2[] Points;
            public RailMode Mode;
            public string Name;
            public int Layer;
            public float Gauge;
            public bool Viaduct, Service, Overhead;
        }

        public readonly List<Track> Tracks=new();
        public readonly List<Pin> RailStops=new(), RailCrossings=new();

        private void ReadRailPin(Pin pin)
        {
            string kind=Get(pin.Tags,"railway");
            if(kind is "station" or "halt" or "tram_stop" or "stop")RailStops.Add(pin);
            if(kind is "level_crossing" or "tram_level_crossing" or "crossing")RailCrossings.Add(pin);
        }

        private void ReadRailTrack(Way way)
        {
            string kind=Get(way.Tags,"railway");
            if(kind is not ("rail" or "tram" or "light_rail" or "subway" or "narrow_gauge" or "monorail"))return;
            string tunnel=Get(way.Tags,"tunnel"), location=Get(way.Tags,"location");
            int layer=Mathf.Clamp(Mathf.RoundToInt(Number(Get(way.Tags,"layer"),0)),-5,4);
            if(tunnel is not ("" or "no" or "building_passage")||location is "underground" or "underwater"||layer<0)return;
            string bridge=Get(way.Tags,"bridge");
            bool viaduct=bridge is not ("" or "no")||layer>0||location=="elevated"||kind=="monorail";
            string gauge=Get(way.Tags,"gauge");
            int multiple=gauge.IndexOf(';');
            if(multiple>=0)gauge=gauge[..multiple];
            Tracks.Add(new Track
            {
                Id=way.Id,Nodes=way.Nodes,Points=way.Points,Name=Label(way.Tags),
                Mode=kind=="tram"?RailMode.Tram:kind=="monorail"?RailMode.Monorail:RailMode.Rail,
                Gauge=Mathf.Clamp(Number(gauge,kind=="narrow_gauge"?1067:1435)*.001f,.65f,1.77f),
                Layer=layer,Viaduct=viaduct,Service=Get(way.Tags,"service") is "siding" or "yard" or "spur" or "crossover",
                Overhead=Get(way.Tags,"electrified")=="contact_line"
            });
        }
    }
}
