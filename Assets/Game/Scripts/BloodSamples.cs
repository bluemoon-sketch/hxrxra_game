using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform sampleRack;
        GameObject rackGlint;
        Texture2D sampleArt;
        Texture2D SampleArt=>WardArt(ref sampleArt,"PonyeoSamples");
        bool viewingSamples;
        float samplesAt,sampleLift;

        // The third tube is the only sealed specimen. Keep its label intact in the inventory.
        static readonly Rect GoodSampleUV=new(829f/1536,0,218f/1536,1);
        static readonly int[] tubeCenters={234,596,938,1310};
        const float rackTubeHeight=540;
        float SealedHeight=>rackTubeHeight*(1+.11f*sampleLift);
        Vector2 SealedCenter=>new(743,336-sampleLift*10);

        void PrepareBloodSamples(){
            var room=southSuite.transform.Find("Blood draw");
            sampleRack=room.Find("TubeCaddy");
            room.Find("LabPapers").gameObject.SetActive(false);
            var bounds=sampleRack.GetComponentInChildren<MeshRenderer>().bounds;
            rackGlint=PickupSparkle(sampleRack,bounds.center+Vector3.up*bounds.extents.y,!progress.ponyeoBloodSample);
            rackGlint.transform.localScale*=.58f;
        }

        void FindBloodSamples(){
            if(level!=1||!sampleRack||progress.ponyeoBloodSample)return;
            var from=player.transform.position+Vector3.up*1.36f;
            var to=sampleRack.position+Vector3.up*.12f;
            if((to-from).sqrMagnitude<1.55f*1.55f&&!Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.BloodSamples,sampleRack);
        }

        void InspectBloodSamples(){
            Resume(true);
            BeginItemView(ItemView.BloodSample);
            badgeAngles.x=8;
            samplesAt=Time.unscaledTime;
            sampleLift=0;
            viewingSamples=true;
        }

        bool OnSealedSample{
            get{
                if(Time.unscaledTime-samplesAt<.24f||progress.ponyeoBloodSample)return false;
                // Track the cap and the rounded base as the selected tube lifts toward the player.
                var hit=new Rect(0,0,SealedHeight*.205f,SealedHeight*.92f){center=SealedCenter};
                return hit.Contains(PadPointer());
            }
        }

        void UpdateBloodSamples(Keyboard k){
            if(BackPressed(k)){
                viewingSamples=inspectingItem=false;
                ReleaseBadgeImage();
                resumeFrame=Time.frameCount;
                Resume(false);
                return;
            }
            bool hover=OnSealedSample;
            float lift=Mathf.MoveTowards(sampleLift,hover?1:0,Time.unscaledDeltaTime*7);
            if(lift!=sampleLift){
                sampleLift=lift;
                badgeAngles.x=8*(1-lift);
                badgeDirty=true;
            }
            // Keep the same live model for the draggable inspection. Only closing it grants the item.
            if(!hover||!(Down(Key.E)||Mouse.current?.leftButton.wasPressedThisFrame==true))return;
            viewingSamples=false;
            badgeAngles=Vector2.zero;
            badgeDirty=true;
        }

        void DrawSealedSample(Vector2 center,float size,bool focused){
            if(!badgeImage)return;
            var rect=new Rect(0,0,size*1.04f,size*1.04f){center=center};
            if(focused&&Event.current.type==EventType.Repaint)
                Graphics.DrawTexture(rect,badgeImage,new Rect(0,0,1,1),0,0,0,0,Color.white,SelectionInk,4);
            GUI.DrawTexture(rect,badgeImage);
        }

        void DrawBloodSamples(){
            float zoom=Mathf.SmoothStep(0,1,(Time.unscaledTime-samplesAt)/.24f);
            if(!worktop)worktop=Resources.Load<Texture2D>("Dispensary/Worktop");
            GUI.DrawTexture(uiBounds,worktop,ScaleMode.ScaleAndCrop);
            SafeRect(uiBounds,new Color(.002f,.01f,.014f,.62f));
            float scale=Mathf.Lerp(.58f,1,zoom);
            bool focused=OnSealedSample;
            for(int i=0;i<tubeCenters.Length;i++){
                bool intact=i==2;
                var center=intact&&zoom>=1?SealedCenter:new Vector2(640+(i-1.5f)*206*scale,336);
                float size=(intact?SealedHeight:rackTubeHeight)*scale;
                GUI.color=intact?Color.white:Color.Lerp(Color.white,new Color(.55f,.59f,.59f),sampleLift);
                if(intact)DrawSealedSample(center,size,focused);
                else DrawPickupIcon(SampleArt,new Rect((tubeCenters[i]-111f)/1536,0,222f/1536,1),false,center,size);
            }
            GUI.color=focused?Color.white:new Color(1,1,1,.36f);
            KeyPrompt(PromptAction.Inspect,635);
            GUI.color=Color.white;
            DrawSafeExit();
        }
    }
}
