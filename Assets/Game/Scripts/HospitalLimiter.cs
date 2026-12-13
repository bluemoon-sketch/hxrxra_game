using System;
using UnityEngine;

namespace Ponyeo {
    // On the listener, after effects, music and rain have been mixed.
    [DisallowMultipleComponent,RequireComponent(typeof(AudioListener))]
    public sealed class HospitalLimiter : MonoBehaviour {
        const int Frames=64;
        const float Ceiling=.90f;
        readonly float[] pending=new float[Frames*8];
        float gain=1,previousLimit=1;

        // Look ahead one short block (1.33 ms at 48 kHz). Both channels follow
        // the same gain ramp, so a loud transient never moves the stereo image.
        void OnAudioFilterRead(float[] data,int channels){
            if(channels<=0||channels>8||data.Length%channels!=0)return;
            int frames=Frames;
            while(data.Length%(frames*channels)!=0)frames/=2;
            int block=frames*channels;
            for(int start=0;start<data.Length;start+=block){
                float peak=Ceiling;
                for(int i=0;i<block;i++)peak=Math.Max(peak,Math.Abs(data[start+i]));
                float limit=Ceiling/peak;
                // The ramp must be safe for the pending block at both ends.
                float target=Math.Min(Math.Min(previousLimit,limit),gain+frames/4096f);
                float step=(target-gain)/frames;
                for(int i=0;i<block;i+=channels){
                    gain+=step;
                    for(int c=0;c<channels;c++){
                        int j=i+c;
                        float input=data[start+j];
                        data[start+j]=pending[j]*gain;
                        pending[j]=input;
                    }
                }
                gain=target;
                previousLimit=limit;
            }
        }
    }
}
