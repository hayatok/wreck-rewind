using UnityEngine;
using UnityEngine.Rendering;

namespace WreckRewind
{
    internal sealed partial class StreetEffects
    {
        private sealed class DustPuff
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Vector3 At,Velocity;
            public float Age,Lifetime,Size,Spin;
            public Color Tint;
        }

        private readonly DustPuff[] dust=new DustPuff[38];
        private readonly BuildingFall[] buildingFalls=new BuildingFall[18];
        private Mesh dustMesh;
        private Material dustMaterial;
        private int nextDust,nextBuildingFall;

        private struct BuildingFall
        {
            public Target Target;
            public Vector3 Start,Direction,Axis;
            public Quaternion Rotation;
            public float Age,Lifetime;
        }

        public void Collapse(Target target,Vector2 heading)
        {
            int index=nextBuildingFall++%buildingFalls.Length;
            ref var fall=ref buildingFalls[index];
            if(fall.Target!=null)FinishFall(ref fall,true);
            var transform=target.Model.transform;
            Vector3 direction=CityWorld.XYZ(heading.normalized);
            fall=new BuildingFall
            {
                Target=target,Start=transform.position,Rotation=transform.rotation,Direction=direction,
                Axis=Vector3.Cross(Vector3.up,direction),Lifetime=Reduced?.25f:.38f
            };
        }

        private void AdvanceFalls(float dt)
        {
            for(int i=0;i<buildingFalls.Length;i++)
            {
                ref var fall=ref buildingFalls[i];
                if(fall.Target==null)continue;
                fall.Age+=dt;
                float elapsed=fall.Age/fall.Lifetime;
                if(elapsed>=1f)
                {
                    FinishFall(ref fall,true);
                    continue;
                }
                float travel=elapsed*elapsed;
                float height=fall.Target.Height;
                fall.Target.Model.transform.SetPositionAndRotation(
                    fall.Start+fall.Direction*travel*Mathf.Min(2.7f,height*.35f)-Vector3.up*travel*height*.92f,
                    Quaternion.AngleAxis(travel*(Reduced?17f:32f),fall.Axis)*fall.Rotation);
            }
        }

        private static void FinishFall(ref BuildingFall fall,bool deactivate)
        {
            if(deactivate)fall.Target.Model.SetActive(false);
            fall.Target.Model.transform.SetPositionAndRotation(fall.Start,fall.Rotation);
            fall=default;
        }

        private void CreateDust(Transform root)
        {
            dustMesh=new Mesh {name="Dust billboard"};
            dustMesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),
                new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
            dustMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            dustMesh.triangles=new[]{0,2,1,0,3,2};
            dustMaterial=new Material(Resources.Load<Shader>("RubbleDust")){name="Rubble dust"};
            for(int i=0;i<dust.Length;i++)
            {
                var puff=new GameObject("Rubble dust",typeof(MeshFilter),typeof(MeshRenderer));
                puff.transform.SetParent(root,false);
                puff.GetComponent<MeshFilter>().sharedMesh=dustMesh;
                var renderer=puff.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=dustMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                dust[i]=new DustPuff{Transform=puff.transform,Renderer=renderer};
                puff.SetActive(false);
            }
        }

        private void DustAt(Vector3 point,Vector3 direction,Color material,float size,int count)
        {
            var surface=Color.Lerp(new Color(.43f,.36f,.29f,1f),material,.37f);
            for(int i=0;i<count;i++)
            {
                var puff=dust[nextDust++%dust.Length];
                float angle=(i+Next(-.25f,.25f))*Mathf.PI*2/count;
                Vector3 outward=new(Mathf.Sin(angle),0,Mathf.Cos(angle));
                puff.At=point+outward*size*.57f;
                puff.Velocity=(outward*.80f+direction*.28f)*Next(2.1f,5.4f)+Vector3.up*Next(.66f,2.1f);
                puff.Size=size*Next(1.1f,1.65f);
                puff.Age=0;puff.Lifetime=Next(.68f,1.22f);puff.Spin=Next(-36f,36f);
                puff.Tint=surface*(1f+Next(-.16f,.14f));
                puff.Transform.position=puff.At;
                puff.Transform.gameObject.SetActive(true);
            }
        }

        private void AdvanceDust(float dt,Quaternion faceCamera,bool rewind)
        {
            foreach(var puff in dust)
            {
                if(!puff.Transform.gameObject.activeSelf)continue;
                puff.Age+=rewind?-dt*2:dt;
                if(puff.Age>=puff.Lifetime||puff.Age<0)
                {
                    puff.Transform.gameObject.SetActive(false);
                    continue;
                }
                float age=puff.Age/puff.Lifetime;
                puff.Transform.SetPositionAndRotation(puff.At+puff.Velocity*puff.Age,
                    faceCamera*Quaternion.Euler(0,0,puff.Spin*(age+.4f)));
                float width=puff.Size*(.44f+age*1.38f);
                puff.Transform.localScale=new Vector3(width,width*.58f,1);
                var tone=puff.Tint;
                tone.a=Mathf.Min(1,age*9)*(1-age)*(1-age)*.72f;
                tint.SetColor("_Tint",tone);
                puff.Renderer.SetPropertyBlock(tint);
            }
        }
    }
}
