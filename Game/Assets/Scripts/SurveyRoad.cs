using System;
using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed class SurveyRoad
    {
        [Serializable]
        private sealed class Data
        {
            public string name;
            public float width;
            public int streetFirst,streetLast;
            public float[] points;
        }

        private static readonly Dictionary<string,SurveyRoad> Maps=new();
        public readonly string Name;
        public readonly string Hint;
        public readonly float Width;
        public readonly Vector2[] Points;
        private readonly float[] stations;
        public readonly int First,Last;
        public Vector2 Entrance=>Points[0];
        public float FirstStation=>stations[First];
        public float LastStation=>stations[Last];
        public float Length=>stations[stations.Length-1];

        private SurveyRoad(Data data)
        {
            Name=data.name;Width=data.width;
            Hint=Name+"　青緑の矢印をたどると別の補給先へ";
            First=data.streetFirst;Last=data.streetLast;
            Points=new Vector2[data.points.Length/2];
            stations=new float[Points.Length];
            for(int i=0;i<Points.Length;i++)
            {
                Points[i]=new Vector2(data.points[i*2],data.points[i*2+1]);
                if(i>0)stations[i]=stations[i-1]+Vector2.Distance(Points[i-1],Points[i]);
            }
        }

        public static SurveyRoad Load(string map)
        {
            if(Maps.TryGetValue(map,out var cached))return cached;
            var source=Resources.Load<TextAsset>("Maps/"+map+"-street");
            if(source==null)return null;
            var data=JsonUtility.FromJson<Data>(source.text);
            if(data?.points==null||data.points.Length<6||data.points.Length%2!=0||
                data.streetFirst<=0||data.streetLast<=data.streetFirst||data.streetLast>=data.points.Length/2-1||
                data.width<3.2f)return null;
            var route=new SurveyRoad(data);
            Maps.Add(map,route);
            return route;
        }

        public Vector2 Sample(float station,out Vector2 axis)
        {
            int segment=1;
            while(segment<stations.Length-1&&stations[segment]<station)segment++;
            Vector2 delta=Points[segment]-Points[segment-1];
            axis=delta.normalized;
            return Vector2.Lerp(Points[segment-1],Points[segment],
                Mathf.InverseLerp(stations[segment-1],stations[segment],station));
        }

        public bool Within(Vector2 p,float distance)
        {
            float threshold=distance*distance;
            for(int i=1;i<Points.Length;i++)
            {
                Vector2 from=Points[i-1],edge=Points[i]-from;
                if(edge.sqrMagnitude<.0001f)continue;
                float position=Mathf.Clamp01(Vector2.Dot(p-from,edge)/edge.sqrMagnitude);
                if((p-from-edge*position).sqrMagnitude<threshold)return true;
            }
            return false;
        }
    }
}
