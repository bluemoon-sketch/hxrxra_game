using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Material pulseInk;
        float pulsePhase;
        static readonly int phaseId=Shader.PropertyToID("_Phase");
        static readonly int inkId=Shader.PropertyToID("_Ink");

        void DrawPulse(){
            if(Event.current.type!=EventType.Repaint)return;
            if(!pulseInk)pulseInk=new Material(Resources.Load<Shader>("HospitalPulse"));

            float hp=player.hp;
            float bpm=hp>60?72:hp>30?96:126;
            // Integrate the change of tempo so a hit doesn't reset the trace.
            pulsePhase=Mathf.Repeat(pulsePhase+Time.deltaTime*bpm/60f,1f);
            Color tint=hp>60?new Color32(96,242,190,255):
                hp>30?new Color32(255,180,64,255):new Color32(255,64,76,255);
            pulseInk.SetFloat(phaseId,pulsePhase);
            pulseInk.SetVector(inkId,tint);
            const float margin=12, width=224, height=64;
            var area=new Rect(uiBounds.xMin+margin,uiBounds.yMax-margin-height,width,height);
            Graphics.DrawTexture(area,Texture2D.whiteTexture,pulseInk);
        }
    }
}
