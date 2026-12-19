using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class WardMonster {
        bool draining;
        internal Vector3 DrainHead=>headJoint.position;
        float drainTime,drainSide,drainRelease;
        readonly Transform[] thighs=new Transform[2];
        internal void BeginDrain(float side){
            draining=true;
            drainTime=drainRelease=0;
            drainSide=side;
            path.Reset();
            thighs[0]=hip.Find("LegR0");
            thighs[1]=hip.Find("LegL0");
            var delta=Flat(tour.player.transform.position-transform.position);
            if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(delta);
            clips["AttackLatch"].speed=0;
        }
        internal void DrainFrame(float t,float release){
            drainTime=t;
            drainRelease=release;
            var target=tour.player.transform.position;
            var delta=Flat(target-transform.position);
            float distance=Mathf.Lerp(.66f,1.37f,Mathf.Clamp01(release*1.8f));
            if(delta.magnitude>distance||release>0)
                body.Move(Vector3.ClampMagnitude(delta-transform.forward*distance,Time.deltaTime*3.75f));
            // Keep the flight and landing from the clip. Scrub the clamp section while attached.
            float phase=Mathf.Lerp(.40f,.53f,Mathf.SmoothStep(0,1,t/.24f))
                +.038f*Mathf.Sin(t*8);
            var state=clips["AttackLatch"];
            state.normalizedTime=Mathf.Lerp(phase,.955f,release);
            attackTime=state.time;
        }
        internal void EndDrain(){
            draining=attacking=false;
            clips["AttackLatch"].speed=1;
            if(partitions)partitions.DrainPulse(Vector3.zero,0);
            cooldown=1.12f;
            if(isActiveAndEnabled&&HP>0)Play("Idle",.12f,true);
        }

        void PoseDrain(){
            clips.Sample();
            float grip=Mathf.SmoothStep(0,1,drainTime/.24f)*(1-drainRelease);
            var target=tour.player.transform.position;
            var right=transform.right;
            var forward=transform.forward;
            float pulse=Mathf.Sin(8*drainTime);
            // Shift the pelvis towards the victim and fold both knees out around the waist.
            var seat=target-forward*(.683f+.52f*drainRelease)+Vector3.up*(1.04f+.023f*pulse);
            hip.position=Vector3.Lerp(hip.position,seat,grip);
            var chest=chestJoint.rotation;
            hip.rotation=Quaternion.AngleAxis(-37*grip,right)*hip.rotation;
            chestJoint.rotation=Quaternion.AngleAxis((-19+3*pulse)*grip,right)*chest;
            headJoint.rotation=Quaternion.AngleAxis(22*grip,right)*headJoint.rotation;
            for(int i=0;i<2;i++){
                var side=right*(i==0?1:-1);
                Grip(i,target+side*.165f+forward*.115f+Vector3.up*1.25f,grip);
                var thigh=thighs[i];
                var knee=thigh.GetChild(0);
                var ankle=knee.GetChild(0);
                float pull=Mathf.Clamp01(drainRelease*2.6f);
                var goal=target+forward*(.15f-.46f*pull)+side*(.186f+.19f*pull)+Vector3.up*(i==0?.73f:.8f);
                float a=knee.localPosition.magnitude,b=ankle.localPosition.magnitude;
                var delta=goal-thigh.position;
                var dir=delta.normalized;
                float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                float along=(a*a-b*b+d*d)/(2*d);
                var bend=Vector3.ProjectOnPlane(side*.53f+Vector3.up,dir).normalized;
                var upper=dir*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var lower=d*dir-upper;
                // Carry the original knee plane through the solve, including the roll of the shin.
                // The two legs have different rest angles. Keep the ankle relative to its own shin.
                var restUpper=knee.localPosition;
                var restLower=ankle.localPosition;
                var restBend=Vector3.ProjectOnPlane(restUpper,restUpper+restLower);
                var thighPose=Quaternion.LookRotation(upper,bend)*Quaternion.Inverse(Quaternion.LookRotation(restUpper,restBend));
                var shinPose=Quaternion.LookRotation(lower,bend)*Quaternion.Inverse(Quaternion.LookRotation(restLower,restBend));
                thigh.rotation=Quaternion.Slerp(thigh.rotation,thighPose,grip);
                knee.localRotation=Quaternion.Slerp(knee.localRotation,Quaternion.Inverse(thighPose)*shinPose,grip);
                ankle.localRotation=Quaternion.Slerp(ankle.localRotation,Quaternion.Euler(8,i==0?-18:23,0),grip);
            }
        }
        void WrapDrainHose(){
            float wrap=Mathf.SmoothStep(0,1,(drainTime-.065f)/.36f)*(1-Mathf.Clamp01(drainRelease*2.6f));
            var spot=hose.Wrap(tour.player.transform.position,drainSide,wrap,drainTime);
            if(partitions)partitions.DrainPulse(spot,wrap);
        }
    }

    public sealed partial class HospitalTour {
        const int EscapeTaps=8;
        const float PierceTime=.43f,DrainLimit=5f;
        bool oxygenSequence;
        int struggleTaps,lastTap;
        float pressedAt;
        void TapEscape(bool left,bool right){
            if(left==right||struggleTaps>=EscapeTaps)return;
            int tap=left?-1:1;
            if(lastTap==tap)return;
            lastTap=tap;
            pressedAt=Time.time;
            struggleTaps++;
        }

        void ReadEscape(){
            if(!ReadControls||Time.deltaTime<=0||Keyboard.current==null)return;
            var k=Keyboard.current;
            TapEscape(Down(Key.A)||(k.leftArrowKey.wasPressedThisFrame&&System.Array.IndexOf(keys,Key.LeftArrow)<0),
                Down(Key.D)||(k.rightArrowKey.wasPressedThisFrame&&System.Array.IndexOf(keys,Key.RightArrow)<0));
        }
        internal IEnumerator OxygenDrain(WardMonster hunter,float rate,AudioClip impact){
            if(InSequence||oxygenSequence)yield break;
            InSequence=oxygenSequence=true;
            struggleTaps=lastTap=0;
            pressedAt=-10;
            player.PrepareForBite();
            var victim=player.transform;
            var from=victim.rotation;
            var forward=(victim.position-hunter.transform.position);
            forward.y=0;
            forward=forward.sqrMagnitude>.01f?forward.normalized:hunter.transform.forward;
            var face=Quaternion.LookRotation(-forward);
            var side=Vector3.Cross(Vector3.up,forward);
            var focus=victim.position-forward*.23f+Vector3.up*1.07f;
            float Room(Vector3 dir)=>Physics.SphereCast(focus,.18f,dir,out var hit,2.05f,1,QueryTriggerInteraction.Ignore)
                ?Mathf.Max(.14f,hit.distance-.05f):2.05f;
            var angle=Vector3.up*.12f-forward*.44f;
            float sign=Room((side+angle).normalized)>=Room((-side+angle).normalized)?1:-1;
            var offset=(sign*side+angle).normalized;
            float room=Room(offset);
            var view=player.view.transform;
            var fill=new GameObject("Latch fill").AddComponent<Light>();
            fill.color=new Color(.69f,.78f,.9f);
            fill.range=3.5f;
            fill.intensity=3.6f;
            if(!biteInk)biteInk=new Material(Resources.Load<Shader>("MatronBlood"));
            var prompt=new DrainPrompt(player.view,biteInk,hidePrompt,Binding(Key.A),Binding(Key.D));
            hunter.BeginDrain(sign);
            float t=0,nextBeat=PierceTime;
            int beat=0;
            try{
                while(hunter&&hunter.isActiveAndEnabled&&hunter.HP>0&&!ending&&player.hp>0){
                    float elapsed=Mathf.Clamp(t-PierceTime,0,DrainLimit);
                    hunter.DrainFrame(t,0);
                    victim.rotation=Quaternion.Slerp(from,face,Mathf.SmoothStep(0,1,t/.16f));
                    if(t>=PierceTime)ReadEscape();
                    if(t>=nextBeat){
                        player.Struggle();
                        if(beat%2==0)bloodAt=Time.time;
                        cues.PlayOneShot(impact,beat==0?.68f:.33f);
                        nextBeat+=.78f;
                        beat++;
                    }
                    if(t>=PierceTime){
                        biteInk.SetFloat("_Age",Time.time-bloodAt);
                        biteInk.SetFloat("_Aspect",player.view.aspect);
                        biteInk.SetFloat("_Seed",Mathf.Repeat(bloodAt,1));
                    }
                    float kick=Mathf.Exp(-14*Mathf.Max(0,t-nextBeat+.78f));
                    view.position=focus+offset*(room-.09f*Mathf.Min(1,room)*Mathf.Sin(t*4));
                    view.LookAt(focus+Vector3.up*(beat>0?.034f*kick*Mathf.Sin(t*87):0));
                    view.Rotate(0,0,lastTap*2.4f*Mathf.Exp(-10*(Time.time-pressedAt)));
                    fill.transform.position=Vector3.Lerp(view.position,focus,.38f)+Vector3.up*.46f;
                    if(t>=PierceTime)prompt.Update(head.position,hunter.DrainHead,t-PierceTime,lastTap,Time.time-pressedAt);
                    if(struggleTaps==EscapeTaps||elapsed>=DrainLimit)break;
                    yield return null;
                    t+=Time.deltaTime;
                    float contact=Mathf.Clamp(t-PierceTime,0,DrainLimit)-elapsed;
                    if(contact>0&&hunter&&hunter.isActiveAndEnabled&&hunter.HP>0&&!ending)
                        player.WardDamage(null,contact*rate);
                }
                if(player.hp>0&&!ending){
                    player.Animate("Idle",.14f);
                    for(float r=0;r<.42f&&hunter&&hunter.isActiveAndEnabled;r+=Time.deltaTime){
                        float release=Mathf.SmoothStep(0,1,r/.42f);
                        biteInk.SetFloat("_Age",Time.time-bloodAt);
                        if(r>=.12f||struggleTaps!=EscapeTaps)prompt.HideKeys();
                        hunter.DrainFrame(t,release);
                        view.LookAt(focus-forward*(.28f*release));
                        view.Rotate(0,0,lastTap*2.4f*(1-release));
                        yield return null;
                    }
                }
            }finally{
                if(hunter)hunter.EndDrain();
                prompt.Dispose();
                Destroy(fill.gameObject);
                oxygenSequence=false;
                if(!ending&&player.hp>0){
                    InSequence=false;
                    player.ShowEquipment(true);
                    player.flashlight.enabled=player.lightOn;
                    player.PlaceCamera(1);
                }
            }
        }

        // A camera canvas keeps the blood behind the keycaps even at wide aspect ratios.
        sealed class DrainPrompt {
            const float KeyScale=.8f;
            readonly GameObject root;
            readonly RectTransform row;
            readonly RectTransform[] keys=new RectTransform[2];
            readonly Camera camera;
            readonly Font font;
            readonly float halfWidth;
            static T Widget<T>(Transform parent,string name,float x,float y,float width,float height) where T:Graphic{
                var item=new GameObject(name,typeof(RectTransform),typeof(T)).GetComponent<T>();
                var r=item.rectTransform;
                r.SetParent(parent,false);
                r.sizeDelta=new Vector2(width,height);
                r.anchoredPosition=new Vector2(x,y);
                item.raycastTarget=false;
                return item;
            }
            // Sample the same HidePrompt key as DrawInteractionKey. Keep its curved
            // edges and stretch a blank strip of the face to replace the printed E.
            RectTransform Keycap(Texture2D art,string label,float x,float width){
                var key=new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
                key.SetParent(row,false);
                key.sizeDelta=new Vector2(width,50);
                key.anchoredPosition=Vector2.right*x;
                void Slice(float center,float w,float u,float span){
                    var part=Widget<RawImage>(key,"Keycap",center,0,w,50);
                    part.texture=art;
                    part.uvRect=new Rect(u,.243f,span,.457f);
                }
                Slice(7-width*.5f,14,.303f,.044f);
                Slice(0,width-28,.34f,.006f);
                Slice(width*.5f-7,14,.417f,.044f);
                var text=Widget<Text>(key,label,0,5,width-5,42);
                text.font=font;
                text.text=label;
                text.alignment=TextAnchor.MiddleCenter;
                text.fontSize=label.Length==1?29:20;
                text.fontStyle=FontStyle.Bold;
                return key;
            }
            public DrainPrompt(Camera camera,Material blood,Texture2D art,string left,string right){
                this.camera=camera;
                root=new GameObject("Latch escape",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
                var canvas=root.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=camera.nearClipPlane+.02f;
                canvas.sortingOrder=48;
                var scale=root.GetComponent<CanvasScaler>();
                scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution=new Vector2(1280,720);
                scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
                var splashes=Widget<RawImage>(root.transform,"Blood",0,0,0,0);
                splashes.rectTransform.anchorMin=Vector2.zero;
                splashes.rectTransform.anchorMax=Vector2.one;
                splashes.material=blood;
                font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Noto Sans CJK KR","Apple SD Gothic Neo","Arial"},32);
                row=new GameObject("Escape",typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(root.transform,false);
                row.localScale=Vector3.one*KeyScale;
                float width=Mathf.Max(50,20+Mathf.Max(left.Length,right.Length)*15);
                halfWidth=(width+4)*KeyScale;
                keys[0]=Keycap(art,left,-(width*.5f+4),width);
                keys[1]=Keycap(art,right,width*.5f+4,width);
                root.SetActive(false);
            }
            public void Update(Vector3 head,Vector3 monsterHead,float elapsed,int last,float age){
                if(!root.activeSelf)root.SetActive(true);
                var size=((RectTransform)root.transform).rect.size;
                var pos=camera.WorldToViewportPoint(head+Vector3.up*.285f);
                // Centre on Horora, reserving room for a fully depressed key above the patient.
                float crown=camera.WorldToViewportPoint(monsterHead+Vector3.up*.20f).y;
                float height=Mathf.Max((pos.y-.5f)*size.y+104,(crown-.5f)*size.y+40);
                float edge=halfWidth+10;
                var target=new Vector2(
                    Mathf.Clamp((pos.x-.5f)*size.x,edge-size.x*.5f,size.x*.5f-edge),
                    Mathf.Clamp(height,50-size.y*.5f,size.y*.5f-32));
                row.anchoredPosition=elapsed<.06f?target:Vector2.Lerp(row.anchoredPosition,target,1-Mathf.Exp(-16*Time.deltaTime));

                // Demonstrate alternating presses when idle. A real tap takes over immediately.
                float clock=last==0?elapsed:age;
                for(int i=0;i<2;i++){
                    bool first=i==(last==1?1:0);
                    float phase=Mathf.Repeat(clock+(first?0:.25f),.5f);
                    float down=Mathf.SmoothStep(0,1,phase/.065f)*(1-Mathf.SmoothStep(0,1,(phase-.105f)/.115f));
                    if(first&&last!=0&&age<.065f)down=1;
                    var key=keys[i];
                    key.anchoredPosition=new Vector2(key.anchoredPosition.x,-10*down);
                    key.localScale=new Vector3(1-.08f*down,1-.16f*down,1);
                }
            }
            public void HideKeys()=>row.gameObject.SetActive(false);
            public void Dispose(){Destroy(root);Destroy(font);}
        }
    }
}
