using System.Collections.Generic;
using UnityEngine;

namespace WreckRewind
{
    internal sealed class CascadeFraming
    {
        private struct Collapse
        {
            public Vector3 Center;
            public float Remaining;
        }

        private readonly Collapse[] collapses=new Collapse[12];
        private int next;
        private Vector3 shift;

        public void Clear()
        {
            System.Array.Clear(collapses,0,collapses.Length);
            next=0;shift=Vector3.zero;
        }

        public void Hit(Impact impact)
        {
            if(impact.Buildings==0)return;
            collapses[next]=new Collapse
            {
                Center=CityWorld.XYZ(impact.Target.Position,Mathf.Min(3.8f,impact.Target.Height*.52f)),
                Remaining=1.10f
            };
            next=(next+1)%collapses.Length;
        }

        public float Follow(Camera camera,Vector3 car,Vector3 ahead,ref Vector3 center,float baseSize,float dt,
            IReadOnlyList<Driving.Carrier> carriers,bool reduced)
        {
            Vector3 right=camera.transform.right,up=camera.transform.up;
            Vector3 floorUp=Vector3.ProjectOnPlane(up,Vector3.up);
            Vector3 referenceCenter=center;
            Vector2 Project(Vector3 point)
            {
                Vector3 offset=point-referenceCenter;
                return new Vector2(Vector3.Dot(offset,right),Vector3.Dot(offset,up));
            }

            Vector2 minimum=Vector2.Min(Project(car),Project(ahead));
            Vector2 maximum=Vector2.Max(Project(car),Project(ahead));
            int visible=0;
            for(int i=0;i<collapses.Length;i++)
            {
                ref var collapse=ref collapses[i];
                if(collapse.Remaining<=0)continue;
                collapse.Remaining-=dt;
                if(collapse.Remaining<=0||(collapse.Center-car).sqrMagnitude>46f*46f)continue;
                var point=Project(collapse.Center);
                minimum=Vector2.Min(minimum,point);
                maximum=Vector2.Max(maximum,point);
                visible++;
            }

            Vector3 desiredShift=Vector3.zero;
            float size=baseSize;
            if(!reduced&&visible>=3)
            {
                foreach(var carrier in carriers)
                {
                    var aheadOfDebris=CityWorld.XYZ(carrier.Position+carrier.Direction*4f,1.4f);
                    if((aheadOfDebris-car).sqrMagnitude>46f*46f)continue;
                    var point=Project(aheadOfDebris);
                    minimum=Vector2.Min(minimum,point);
                    maximum=Vector2.Max(maximum,point);
                }
                Vector2 mid=(minimum+maximum)*.5f;
                var track=new Vector2(Mathf.Clamp(mid.x,-6.5f,6.5f),Mathf.Clamp(mid.y,-3.6f,3.6f));
                desiredShift=right*track.x+floorUp*(track.y/Mathf.Max(.1f,floorUp.sqrMagnitude));
                Vector2 bounds=Vector2.Max(maximum-track,track-minimum);
                float fit=Mathf.Max((bounds.x+6f)/camera.aspect,bounds.y+6f);
                float expansion=Mathf.Clamp01((visible-2)/7f)*5.8f;
                size=Mathf.Clamp(Mathf.Max(fit,baseSize+expansion),baseSize,baseSize+8f);
            }
            shift=Vector3.Lerp(shift,desiredShift,1f-Mathf.Exp(-dt*(visible>=3?6.5f:3.2f)));
            center+=shift;
            return size;
        }
    }
}
