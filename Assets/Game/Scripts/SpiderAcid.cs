using UnityEngine;

namespace Ponyeo {
    // A single, seekable cutscene effect. The encounter owns both the clock and the audio.
    internal sealed class SpiderAcid {
        const float Release=.58f,Impact=1f,End=4.35f;
        const int SurfaceQuads=1+12+25+3; // burn, splash, boiling beads, vapour
        readonly PatientParticles particles;
        readonly Material acid;
        Vector3 releasePoint;
        bool released;

        internal SpiderAcid(Transform parent){
            acid=new Material(Resources.Load<Shader>("SpiderAcid"));
            particles=new PatientParticles(parent,acid,SurfaceQuads);
        }

        internal void Sample(Vector3 mouth,Vector3 floor,float seconds){
            if(!acid)return;
            if(seconds<0||seconds>=End){
                released=false;
                particles.Hide();
                return;
            }
            acid.SetVector("_Contact",new Vector4(floor.x,floor.y,floor.z,seconds-Impact));
            if(seconds>=Impact){
                particles.Draw(SurfaceQuads,floor);
                return;
            }

            // Take the release position once. The head can recoil while the drop is in flight.
            float growth=Mathf.Clamp01(seconds/Release);
            float fall=Mathf.Clamp01((seconds-Release)/(Impact-Release));
            if(!released||seconds<=Release)releasePoint=mouth-Vector3.up*(.014f+.13f*growth*growth);
            released=seconds>=Release;
            var bead=Vector3.Lerp(releasePoint,floor,fall);
            bead.y=Mathf.Lerp(releasePoint.y,floor.y,fall*fall);
            float radius=Mathf.Lerp(.009f,.027f,Mathf.Sqrt(growth));
            acid.SetVector("_Bead",new Vector4(bead.x,bead.y,bead.z,radius));
            acid.SetVector("_Mouth",mouth);
            particles.Draw(2,bead);
        }

        internal void Dispose(){
            if(!acid)return;
            particles.Release();
            Object.Destroy(acid);
        }
    }
}
