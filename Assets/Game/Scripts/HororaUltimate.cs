using UnityEngine;

namespace Ponyeo {
    public partial class HororaPlayer {
        const float UltimateDuration=5;
        static readonly float[] fistBeats={.52f,1.05f,1.78f,2.40f,2.82f,3.20f,4.24f};
        static readonly float[] barBeats={.55f,1.16f,1.72f,2.24f,2.72f,3.16f,3.56f,4.43f};
        static readonly float[] cutterBeats={3.81f};
        float[] beats;
        bool ultimate;
        int nextBeat;
        float ultimateStart;
        Quaternion visualRest;
        Material ultimateInk;
        Light ultimateLight;
        AudioSource ultimateSound;

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        bool KickBeat(int i)=>Tool==0&&i is 2 or 6;
        bool StrongBeat(int i)=>KickBeat(i)||i==beats.Length-1;

        bool BeginUltimate(){
            if(Busy||TurningBack||Crouched||tour.EatingCheese||!motor.isGrounded||hp<=0||!animationPlayer)return false;
            StopLocomotion();
            ResetCombo();
            travelYaw=lensBlend=0;
            transform.rotation=Quaternion.Euler(0,yaw,0);
            visualRest=visual.localRotation;
            Animate("Idle",.06f);
            ultimate=true;
            ultimateStart=Time.time;
            nextBeat=0;
            beats=Tool==0?fistBeats:Tool==1?barBeats:cutterBeats;
            strikes.Begin(Tool,StrongBeat(0));
            if(!ultimateInk){
                ultimateInk=new Material(Resources.Load<Shader>("HororaUltimate"));
                ultimateLight=new GameObject("Horora • Ultimate").AddComponent<Light>();
                ultimateLight.transform.SetParent(transform,false);
                ultimateLight.type=LightType.Point;
                ultimateLight.shadows=LightShadows.None;
                ultimateSound=ultimateLight.gameObject.AddGameAudio();
                ultimateSound.playOnAwake=false;
                ultimateSound.volume=.38f;
            }
            ultimateLight.color=Tool==0?new Color(.24f,.76f,1):Tool==1?new Color(1,.43f,.11f):new Color(1,.13f,.42f);
            ultimateLight.range=UsingCutters?4.2f:3.3f;
            ultimateSound.clip=Resources.Load<AudioClip>("Foley/"+(Tool==0?"PulseCombo":Tool==1?"SteelCyclone":"RiftCharge"));
            ultimateSound.Play();
            return true;
        }

        void EndUltimate(){
            if(!ultimate)return;
            ultimate=false;
            if(visual)visual.localRotation=visualRest;
            if(ultimateLight)ultimateLight.enabled=false;
            if(ultimateSound)ultimateSound.Stop();
            ClearStrikeFX();
        }
        void ReleaseUltimate(){
            EndUltimate();
            if(ultimateLight)Destroy(ultimateLight.gameObject);
            if(ultimateInk)Destroy(ultimateInk);
        }

        // Sample contact poses on the same clock as the hits. Hold extension briefly,
        // then spend the rest of the beat on recoil and the next windup.
        void SampleUltimate(float t){
            float phase,turn=0;
            string clip;
            if(Tool==0){
                int i=0;
                while(i<beats.Length-1&&t>(beats[i]+beats[i+1])*.5f)i++;
                float a=i==0?0:(beats[i-1]+beats[i])*.5f;
                float b=i==beats.Length-1?UltimateDuration:(beats[i]+beats[i+1])*.5f;
                float contact=beats[i];
                bool kick=KickBeat(i);
                clip=kick?"FlyKick":"Punch";
                float pose=kick?.5f:.42f;
                phase=t<contact ? pose*Mathf.InverseLerp(a,contact,t)
                    : Mathf.Lerp(pose,1,Mathf.InverseLerp(contact+(i==6?.12f:.025f),b,t));
                float side=i%2==0?1:-1;
                turn=side*(18*Ease(0,.2f,phase)-22*Ease(.2f,.42f,phase)+4*Ease(.5f,1,phase));
                if(i==6)turn-=360*Ease(0,.49f,phase);
            }else if(Tool==1&&t<3.94f){
                clip="ArcIn";
                // Keep the bar extended, dipping between passes. Only the rig spins.
                if(t<beats[0]){
                    phase=.46f*Mathf.InverseLerp(0,beats[0],t);
                    turn=38*Ease(0,.31f,t)-52*Ease(.31f,beats[0],t);
                }else if(t<beats[6]){
                    int i=0;
                    while(t>=beats[i+1])i++;
                    float u=Mathf.InverseLerp(beats[i],beats[i+1],t);
                    turn=-14-360*(i+u);
                    phase=.46f+.073f*Mathf.Sin(u*2*Mathf.PI);
                }else{
                    phase=Mathf.Lerp(.46f,1,Mathf.InverseLerp(beats[6],3.94f,t));
                    turn=-14*(1-Ease(beats[6],3.94f,t));
                }
            }else{
                clip="ArcDown";
                float hit=beats[^1];
                float start=UsingCutters?0:3.94f;
                float lift=UsingCutters?.74f:4.13f;
                float release=hit-.22f;
                phase=.14f*Ease(start,lift,t)+.105f*Ease(lift,release,t)
                     +.295f*Mathf.InverseLerp(release,hit,t)+.12f*Ease(hit,hit+.12f,t)
                     +.34f*Ease(hit+.12f,UltimateDuration,t);
                turn=27*Ease(start,release,t)-39*Ease(release,hit,t)+12*Ease(hit+.15f,UltimateDuration,t);
            }
            var action=animationPlayer[clip].clip;
            action.SampleAnimation(visual.gameObject,phase*action.length);
            visual.localRotation=Quaternion.AngleAxis(turn,Vector3.up)*visualRest;
        }

        void PoseUltimate(){
            float t=Time.time-ultimateStart;
            if(Time.timeScale==0)ultimateSound.Pause();
            else if(!ultimateSound.isPlaying)ultimateSound.UnPause();
            SampleUltimate(t);
            if(TorchEquipped)SupportTorch();
            else PoseFreeArm();
            var grip=FitToolToHand();
            if(!tour.BlockInput){
                // Cross every marker once even when a frame skips a contact.
                while(nextBeat<beats.Length){
                    strikes.Swing(tour.cues,beats[nextBeat]-t);
                    if(t<beats[nextBeat])break;
                    int i=nextBeat++;
                    heavy=StrongBeat(i);
                    bool finish=nextBeat==beats.Length;
                    Impacts++;
                    var center=transform.position+Vector3.up*(Bar?1.03f:1.14f);
                    if(UsingCutters)ResolveSwing(center,.83f,2.1f,352,10);
                    else if(Bar)ResolveSwing(center,finish?1.92f:1.57f,.001f,finish?66:32,finish?2:1,true);
                    else ResolveSwing(center,heavy?.48f:.36f,heavy?1.47f:1.10f,finish?80:heavy?42:25,finish?2:1);
                    if(tour.InSequence||!ultimate){EndUltimate();return;}
                    if(!finish)strikes.Begin(Tool,StrongBeat(nextBeat));
                }
            }

            int beat=Mathf.Max(0,nextBeat-1);
            if(nextBeat<beats.Length&&beats[nextBeat]-t<.18f)beat=nextBeat;
            var tip=UsingCutters?cutters.TransformPoint(0,.514f,0):Bar?crowbar.TransformPoint(.014f,.649f,0)
                :KickBeat(beat)?ankle.position+visual.forward*.105f:grip;
            if(slashCount>0&&t-beats[beat]<slashPath[0].w)slashCount=0;
            heavy=StrongBeat(beat);
            DrawSwing(tip,grip,t-beats[beat]);
            DrawStrikeBursts();
            DrawUltimate(t,tip);
            PlaceCamera(Time.deltaTime);
            if(t>=UltimateDuration)EndUltimate();
        }

        // Blend into an offset tracking shot before the normal wall sweep. A compressed
        // camera still points down the attack lane rather than spinning with the rig.
        void FrameUltimate(ref Vector3 arm,ref Quaternion aim){
            float t=Time.time-ultimateStart;
            float blend=Ease(0,.62f,t)*(1-Ease(4.41f,UltimateDuration,t));
            float end=beats[^1];
            float kick=nextBeat==0?0:1-Ease(beats[nextBeat-1],beats[nextBeat-1]+.23f,t);
            float pull=Ease(end-.045f,end+.21f,t);
            float side,height,back;
            if(Tool==0){
                side=1.32f+.46f*Mathf.Sin(1.95f*t);
                height=.26f+.31f*Mathf.Cos(1.72f*t);
                back=1.48f+.48f*pull;
            }else if(Tool==1){
                side=1.08f+.5f*Ease(1,3,t);
                height=.56f+1.06f*Mathf.Sin(.73f*t);
                back=2.36f;
            }else{
                float gather=Ease(.35f,3.58f,t);
                side=1.72f-.64f*gather;
                height=.66f-1.12f*gather+.89f*pull;
                back=1.57f-.38f*gather+1.15f*pull;
            }
            var shot=transform.TransformDirection(side,height+.036f*kick,-back-.09f*kick);
            arm=Vector3.Slerp(arm,shot,blend);
            var look=transform.forward*.65f-Vector3.up*(UsingCutters?.32f*pull:.34f);
            aim=Quaternion.Slerp(aim,Quaternion.LookRotation(look-shot),blend);
        }

        void DrawUltimate(float t,Vector3 tip){
            float age=nextBeat==0?10:t-beats[nextBeat-1];
            bool finish=nextBeat==beats.Length;
            float pulse=1-Ease(0,finish?.48f:.23f,age);
            float power=Ease(0,.42f,t)*(1-Ease(beats[^1],beats[^1]+.48f,t));
            var center=transform.position;
            var impact=center+transform.forward*(UsingCutters?1.4f:Bar?0:1.06f)+Vector3.up*(UsingCutters?.72f:1.12f);
            ultimateLight.enabled=power+pulse>.01f;
            ultimateLight.transform.position=Vector3.Lerp(tip,impact,pulse);
            ultimateLight.intensity=power*(UsingCutters?1+3*Ease(1,3.7f,t):1.3f)+pulse*(finish?6:2);
            ultimateInk.SetVector("_Origin",center);
            ultimateInk.SetVector("_Forward",transform.forward);
            ultimateInk.SetVector("_Tip",tip);
            ultimateInk.SetVector("_Impact",impact);
            ultimateInk.SetVector("_Clock",new Vector4(t,age,power,finish?1:0));
            ultimateInk.SetFloat("_Tool",Tool);
            var draw=new RenderParams(ultimateInk){
                camera=view,layer=gameObject.layer,worldBounds=new Bounds(center,Vector3.one*10),
                receiveShadows=false
            };
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*(4*48+80));
        }
    }
}
