using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WreckRewind
{
    public sealed partial class Game
    {
        private Light priorSun;

        private void SetStreetLight(Light sun,Light beforeBuild=null)
        {
            if(sun==null)
            {
                if(streetShadowAsset==null)return;
                RenderSettings.sun=priorSun;
                streetShadowAsset.shadowDistance=originalShadowDistance;
                streetShadowAsset.mainLightShadowmapResolution=originalShadowResolution;
                streetShadowAsset=null;
                return;
            }
            if(streetShadowAsset==null&&GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                priorSun=beforeBuild;
                streetShadowAsset=urp;
                originalShadowDistance=urp.shadowDistance;
                originalShadowResolution=urp.mainLightShadowmapResolution;
                urp.shadowDistance=138;
                urp.mainLightShadowmapResolution=4096;
            }
            RenderSettings.sun=sun;
        }
    }
}
