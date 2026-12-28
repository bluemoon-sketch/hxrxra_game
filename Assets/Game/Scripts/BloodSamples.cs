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
            var syringe=EmptySyringe(room);
            syringe.localPosition=sampleRack.localPosition+new Vector3(.12f,.018f,-.155f);
            syringe.localRotation=Quaternion.Euler(0,63,0);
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
            if(!InventoryOpen){
                player.StopLocomotion();
                Resume(true);
            }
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
            if(BackPressed(k)||InventoryOpen&&InventoryPressed(k)){
                viewingSamples=false;
                resumeFrame=Time.frameCount;
                if(!InventoryOpen)Resume(false);
                else if(InventoryPressed(k))CloseInventory();
                return;
            }
            if(InventoryOpen)return;
            bool hover=OnSealedSample;
            sampleLift=Mathf.MoveTowards(sampleLift,hover?1:0,Time.unscaledDeltaTime*7);
            if(!hover||!(Down(Key.E)||Mouse.current?.leftButton.wasPressedThisFrame==true))return;
            viewingSamples=false;
            resumeFrame=Time.frameCount;
            Resume(false);
            progress.ponyeoBloodSample=true;
            rackGlint.SetActive(false);
            MarkProgressChanged();
            FlushProgress();
            PlayItemPickup(ItemView.BloodSample);
            opening.Begin(player,ArrivalDialogue.Scene.BloodSample);
        }

        void DrawSealedSample(Vector2 center,float size,bool focused=false){
            if(focused&&Event.current.type==EventType.Repaint&&SampleArt){
                var rect=new Rect(0,0,size*218/1024,size){center=center};
                Graphics.DrawTexture(rect,SampleArt,GoodSampleUV,0,0,0,0,Color.white,SelectionInk,4);
            }
            DrawPickupIcon(SampleArt,GoodSampleUV,false,center,size);
        }

        void DrawBloodSamples(){
            if(InventoryOpen){
                DrawMenuBackground("");
                DrawInventoryInfo();
                DrawSealedSample(new Vector2(393,360),536);
                DrawSafeExit();
                return;
            }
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
