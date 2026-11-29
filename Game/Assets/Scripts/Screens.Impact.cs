using UnityEngine;
using UnityEngine.UI;

namespace WreckRewind
{
    internal sealed partial class Screens
    {
        private static readonly int BurstOriginId=Shader.PropertyToID("_Origin");
        private static readonly int BurstStateId=Shader.PropertyToID("_Burst");
        private RawImage cabinetBurst;
        private Material cabinetMaterial;
        private Vector2 cabinetOrigin;
        private float cabinetAge,cabinetLength,cabinetPower;
        private float cabinetStyle;

        private void MakeCabinetBurst()
        {
            var shader=Resources.Load<Shader>("CabinetBurst");
            if(shader==null)return;
            cabinetMaterial=new Material(shader);
            cabinetBurst=Full(fxLayer,"Cabinet shockwave").gameObject.AddComponent<RawImage>();
            cabinetBurst.material=cabinetMaterial;
            cabinetBurst.raycastTarget=false;
            cabinetBurst.enabled=false;
        }

        public void ScreenBurst(Vector3 viewport,float strength,bool finale,bool electric=false)
        {
            if(cabinetBurst==null||game.ReducedEffects)return;
            if(cabinetBurst.enabled&&!finale&&cabinetPower>strength&&cabinetAge<cabinetLength*.55f)return;
            cabinetOrigin=new Vector2(Mathf.Clamp(viewport.x,.18f,.82f),Mathf.Clamp(viewport.y,.17f,.79f));
            cabinetAge=0;
            cabinetLength=finale?.80f:.39f;
            cabinetPower=strength;
            cabinetStyle=electric?2:finale?1:0;
            cabinetBurst.enabled=true;
        }

        private void UpdateCabinetBurst(float dt)
        {
            if(cabinetBurst==null||!cabinetBurst.enabled)return;
            cabinetAge+=dt;
            if(cabinetAge>=cabinetLength||game.ReducedEffects)
            {
                CloseCabinetBurst();
                return;
            }
            cabinetMaterial.SetVector(BurstOriginId,new Vector4(cabinetOrigin.x,cabinetOrigin.y,
                root.rect.width/Mathf.Max(1f,root.rect.height),0));
            cabinetMaterial.SetVector(BurstStateId,new Vector4(cabinetAge/cabinetLength,cabinetPower,cabinetStyle,0));
        }

        private void CloseCabinetBurst()
        {
            if(cabinetBurst!=null)cabinetBurst.enabled=false;
        }
    }
}
