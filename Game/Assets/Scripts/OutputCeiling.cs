using UnityEngine;

namespace WreckRewind
{
    internal sealed class OutputCeiling : MonoBehaviour
    {
        private const float Knee=.92f;
        private const float Headroom=.06f;

        internal static float Shape(float value)
        {
            float magnitude=value<0?-value:value;
            if(magnitude<=Knee)return value;
            float excess=magnitude-Knee;
            float peak=Knee+Headroom*excess/(Headroom+excess);
            return value<0?-peak:peak;
        }

        private void OnAudioFilterRead(float[] samples,int channels)
        {
            for(int i=0;i<samples.Length;i++)samples[i]=Shape(samples[i]);
        }
    }
}
