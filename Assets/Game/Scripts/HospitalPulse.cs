using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    internal sealed class HospitalPulse {
        const float criticalHp=30;
        Material pulseInk,lowHealthInk;
        float pulsePhase,lowHealthStrength;
        float lastHp=100,fullSince=-10,healedAt=-10;
        string healText;
        [System.NonSerialized] GUIStyle healLabel;
        internal void Track(float hp){
            float target=hp>0&&hp<=criticalHp ? .29f+.71f*Mathf.Sqrt(1-hp/criticalHp) : 0;
            lowHealthStrength=Mathf.MoveTowards(lowHealthStrength,target,Time.deltaTime*(target>lowHealthStrength?4f:2f));
            if(hp>lastHp){
                healedAt=Time.time;
                healText="+"+Mathf.RoundToInt(hp-lastHp);
                if(hp>=100)fullSince=Time.time;
            }else if(hp<lastHp){
                fullSince=healedAt=-10;
            }
            lastHp=hp;
        }
        float PulseOpacity(float hp){
            if(hp<100)return 1;
            float t=Time.time-fullSince-5;
            if(t<=0)return 1;
            if(t>=1)return 0;
            // Two soft blinks, then fade out.
            return (.55f+.45f*Mathf.Cos(t*Mathf.PI*5))*(1-Mathf.SmoothStep(0,1,(t-.74f)/.26f));
        }
        static readonly int phaseId=Shader.PropertyToID("_Phase");
        static readonly int inkId=Shader.PropertyToID("_Ink");
        static readonly int bloomId=Shader.PropertyToID("_Bloom");

        void DrawLowHealth(float hp,Rect uiBounds,HospitalSceneAssets sceneAssets){
            if(lowHealthStrength<=0||hp<=0)return;
            if(!lowHealthInk)lowHealthInk=sceneAssets.Own(new Material(Resources.Load<Shader>("HospitalLowHealth")));
            // The ECG spike crosses the tip at phase zero. Follow it with a softer second beat.
            float first=Mathf.Min(pulsePhase,1-pulsePhase);
            float second=pulsePhase-.195f;
            float beat=Mathf.Exp(-65*first*first)+.36f*Mathf.Exp(-100*second*second);
            lowHealthInk.SetVector(bloomId,new Vector4(lowHealthStrength,beat,Time.time,uiBounds.width/uiBounds.height));
            Graphics.DrawTexture(uiBounds,Texture2D.whiteTexture,lowHealthInk);
        }

        readonly List<WardMonster> woundedPatients=new();
        internal void ShowPatientHealth(WardMonster patient){
            if(!woundedPatients.Contains(patient))woundedPatients.Add(patient);
        }
        internal void DrawPatientHealth(Camera camera,Rect uiBounds,FluoroSpider filmLeft,FluoroSpider filmRight){
            if(Event.current.type!=EventType.Repaint)return;
            void SpiderBar(FluoroSpider spider){
                if(spider&&!spider.Dead)
                    DrawHealthBar(camera,uiBounds,spider.transform.position+Vector3.up*.85f,spider.Remaining,FluoroSpider.MaxHits,FluoroSpider.MaxHits);
            }
            SpiderBar(filmLeft);
            SpiderBar(filmRight);
            for(int i=woundedPatients.Count-1;i>=0;i--){
                var patient=woundedPatients[i];
                if(!patient||!patient.isActiveAndEnabled||Time.time>=patient.HealthVisibleUntil){
                    woundedPatients.RemoveAt(i);
                    continue;
                }
                DrawHealthBar(camera,uiBounds,patient.PatientHealthAnchor,patient.HP,patient.maxHP,patient.HealthDivisions);
            }
        }
        static void DrawHealthBar(Camera camera,Rect uiBounds,Vector3 anchor,float hp,float maximum,int divisions){
            var point=camera.WorldToViewportPoint(anchor);
            if(point.z<=0||point.x<0||point.x>1||point.y<0||point.y>1||
                Physics.Linecast(camera.transform.position,anchor,1,QueryTriggerInteraction.Ignore))return;
            float x=uiBounds.xMin+uiBounds.width*point.x-48;
            float y=uiBounds.yMax-uiBounds.height*point.y-4;
            float fill=96f*hp/maximum;
            HospitalHud.Fill(new Rect(x-2,y-2,100,10),new Color(.025f,.018f,.018f,.9f));
            HospitalHud.Fill(new Rect(x,y,96,6),new Color32(74,51,49,255));
            if(fill>0)HospitalHud.Fill(new Rect(x,y,fill,6),new Color32(230,74,76,255));
            for(int j=1;j<divisions;j++)HospitalHud.Fill(new Rect(x+96f*j/divisions,y,1,6),new Color(0,0,0,.65f));
        }

        internal void DrawPulse(float hp,HospitalHud hud,HospitalSceneAssets sceneAssets){
            if(Event.current.type!=EventType.Repaint)return;
            float opacity=PulseOpacity(hp);
            if(opacity<=0)return;
            if(!pulseInk)pulseInk=sceneAssets.Own(new Material(Resources.Load<Shader>("HospitalPulse")));

            var uiBounds=hud.Bounds;
            float bpm=hp>60?72:hp>criticalHp?96:126;
            // Integrate the change of tempo so a hit doesn't reset the trace.
            pulsePhase=Mathf.Repeat(pulsePhase+Time.deltaTime*bpm/60f,1f);
            DrawLowHealth(hp,uiBounds,sceneAssets);
            Color tint=hp>60?new Color32(96,242,190,255):
                hp>criticalHp?new Color32(255,180,64,255):new Color32(255,64,76,255);
            float healing=Mathf.Clamp01((Time.time-healedAt)/.95f);
            tint=Color.Lerp(tint,new Color(.67f,1,.89f),1-Mathf.SmoothStep(0,1,healing*2));
            tint.a=opacity;
            pulseInk.SetFloat(phaseId,pulsePhase);
            pulseInk.SetVector(inkId,tint);
            const float margin=12, width=224, height=64;
            var area=new Rect(uiBounds.xMin+margin,uiBounds.yMax-margin-height,width,height);
            Graphics.DrawTexture(area,Texture2D.whiteTexture,pulseInk);
            if(healing<1){
                healLabel??=new GUIStyle(hud.Style){fontSize=20,fontStyle=FontStyle.Bold};
                var label=new Rect(area.xMax-62,area.y-23*Mathf.Sqrt(healing),70,27);
                float alpha=1-Mathf.SmoothStep(0,1,(healing-.52f)/.48f);
                HospitalHud.OptionText(label,healText,healLabel,new Color(.5f,1,.8f,alpha));
            }
        }
    }
}
