using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class WardMonster {
        enum Pattern { None, Circle, Lane, Exhausted }
        Pattern pattern,lastPattern;
        const float Windup=3f,Exhaustion=3f,Radius=4f,HalfWidth=1.6f,LaneLength=5f;
        Vector3 strikeOrigin,strikeForward;
        Material warning;
        Texture2D clearance;
        float[] ranges;
        const int SamplesAround=512;
        public bool WindingSweep=>pattern==Pattern.Circle;
        public bool WindingCharge=>pattern==Pattern.Lane;
        public float WardenHealth=>1-receivedHits/(float)WardenEscapeHits;

        bool TryPattern(bool seen,Vector3 delta,float distance,float dt){
            if(!Pursuing||!seen||!Clear(tour.player.transform.position,.73f))return false;
            bool circle=lastPattern==Pattern.Lane||lastPattern==Pattern.None&&distance<=Radius;
            if(distance>(circle?Radius:LaneLength))return false;
            Turn(delta,dt);
            if(cooldown>0||Vector3.Dot(transform.forward,delta.normalized)<.94f){
                Play("Idle");return true;
            }
            strikeOrigin=transform.position;
            strikeForward=delta.normalized;
            transform.rotation=Quaternion.LookRotation(strikeForward);
            attackTime=0;
            pattern=circle?Pattern.Circle:Pattern.Lane;
            path.Reset();
            BindUpperBody();
            Play("Idle",.08f);
            SampleFloor();
            return true;
        }

        // One radial visibility map for both the floor shader and the hit test.
        // Static barriers cut the warning off instead of showing damage through a wall.
        void SampleFloor(){
            ranges??=new float[SamplesAround];
            float reach=WindingSweep?Radius+.01f:Mathf.Sqrt(HalfWidth*HalfWidth+LaneLength*LaneLength)+.01f;
            for(int i=0;i<SamplesAround;i++){
                float a=(i+.5f)*Mathf.PI*2/SamplesAround;
                var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                ranges[i]=Physics.Raycast(strikeOrigin+Vector3.up*.73f,direction,out var h,reach,1,QueryTriggerInteraction.Ignore)
                    ?h.distance:reach;
            }
            if(!warning){
                warning=new Material(Resources.Load<Shader>("WardenWarning"));
                clearance=new Texture2D(SamplesAround,1,TextureFormat.RFloat,false,true){filterMode=FilterMode.Point};
                warning.SetTexture("_Clearance",clearance);
            }
            clearance.SetPixelData(ranges,0);
            clearance.Apply(false);
            var floor=strikeOrigin;
            floor.y=tour.floors[0].transform.position.y+.048f;
            warning.SetVector("_Origin",floor);
            warning.SetVector("_Forward",strikeForward);
            warning.SetVector("_Zone",new Vector4(Radius,HalfWidth,LaneLength,WindingSweep?0:1));
            warning.SetFloat("_ImpactTime",-1);
        }

        bool InsideWarning(Vector3 position){
            var offset=Flat(position-strikeOrigin);
            float along=Vector3.Dot(offset,strikeForward);
            float across=Vector3.Dot(offset,Vector3.Cross(Vector3.up,strikeForward));
            if(WindingSweep?offset.sqrMagnitude>Radius*Radius:
                along<0||along>LaneLength||Mathf.Abs(across)>HalfWidth)return false;
            float angle=Mathf.Repeat(Mathf.Atan2(offset.z,offset.x)/(2*Mathf.PI),1);
            return offset.magnitude<=ranges[(int)(angle*SamplesAround)%SamplesAround];
        }

        void AdvancePattern(float dt){
            float before=attackTime;
            attackTime+=dt;
            if(before<2.12f&&attackTime>=2.12f)Vocalize(true);
            if(WindingCharge&&attackTime>2.49f){
                Play(ducking?"DuckWalk":"Run",.06f);
                float u=Mathf.InverseLerp(2.49f,Windup,attackTime);
                clips[Motion].speed=1.55f+1.8f*u;
                float advance=u*(.45f+.55f*u)*LaneLength;
                float left=advance-Vector3.Dot(transform.position-strikeOrigin,strikeForward);
                // Stop against the first obstacle. The attack lane itself never tracks a dodge.
                if(left>0)body.Move(strikeForward*left-Vector3.up*(dt*2));
            }
            if(attackTime+.00001f<Windup)return;
            bool hit=InsideWarning(tour.player.transform.position);
            var direction=WindingSweep?Flat(tour.player.transform.position-strikeOrigin).normalized:strikeForward;
            lastPattern=pattern;
            if(WindingSweep)StartFracture();
            pattern=Pattern.Exhausted;
            attackTime=0;
            Play("Idle",.14f);
            tour.cues.PlayOneShot(Resources.Load<AudioClip>("Foley/WallHitA"),.83f);
            if(hit)tour.StartCoroutine(tour.WardenKnockback(direction,contactSound));
        }

        void PosePattern(){
            bool tired=pattern==Pattern.Exhausted;
            if(tired){
                if(Time.deltaTime>0)PoseExhausted(attackTime);
                if(lastPattern!=Pattern.Circle)return;
                DrawFragments(attackTime);
                warning.SetFloat("_ImpactTime",attackTime);
            }
            var draw=new RenderParams(warning){
                worldBounds=new Bounds(strikeOrigin,Vector3.one*13),
                camera=tour.player.view,
                receiveShadows=false
            };
            warning.SetFloat("_Progress",Mathf.Clamp01(attackTime/Windup));
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6);
            if(tired)return;
            if(Time.deltaTime>0)PoseWardenStrike(WindingSweep,attackTime);
        }

        // Continue from contact on the first frame after the warning disappears.
        void PoseExhausted(float elapsed)=>PoseWardenStrike(lastPattern==Pattern.Circle,Windup+elapsed);

        void PoseWardenStrike(bool circle,float t){
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float weight=Ease(0,.67f)*(1-Ease(Windup+Exhaustion-.58f,Windup+Exhaustion));
            float rest=Ease(Windup+(circle?.17f:0),Windup+.61f);
            float breath=Mathf.Sin((t-Windup-.34f)*7.6f);
            float drop,back,pitch,nod,roll,handPitch,plant=1;
            Vector3 hand;
            if(circle){
                // Sink, lift both arms, then drive the shoulders down just ahead of the hands.
                float lift=Ease(.8f,2.24f),swing=Ease(2.59f,2.97f),strike=Ease(2.68f,Windup);
                float rebound=Ease(Windup,Windup+.09f)*(1-Ease(Windup+.09f,Windup+.24f));
                float arch=lift*(1-swing);
                drop=.53f-(ducking?.03f:.27f)*arch+.1f*swing-.045f*rebound;
                back=.21f-.1f*arch;
                pitch=54-(ducking?1:39)*arch+21*swing-5*rebound;
                nod=-38+27*arch+5*swing;
                roll=0;
                var raised=new Vector3(.68f,ducking?1.88f:2.66f,1.04f);
                hand=Vector3.Lerp(new Vector3(.89f,.94f,.84f),raised,lift);
                // At -70 degrees the Warden's fingertips are 34 cm below the wrist.
                hand=Vector3.Lerp(hand,new Vector3(.61f,.34f,1.01f),strike);
                hand.z+=.46f*Mathf.Sin(strike*Mathf.PI);
                handPitch=Mathf.Lerp(-24-(ducking?71:88)*lift,-70,strike);
            }else{
                // Coil back against planted feet, then release the legs to the running clip.
                float brace=Ease(.81f,2.38f),launch=Ease(2.4f,2.65f);
                plant=1-launch;
                drop=.53f+.18f*brace;
                back=.21f+.19f*brace;
                pitch=53+15*brace-14*launch;
                nod=-42-13*brace+12*launch;
                roll=-6*brace+10*launch;
                hand=Vector3.Lerp(new Vector3(.75f,.82f,.76f),new Vector3(.75f,.75f,-.16f),brace);
                hand=Vector3.Lerp(hand,new Vector3(.54f,1.19f,1.35f),launch);
                handPitch=-21+32*brace-88*launch;
            }
            // Two heavy breaths. The heads hang a beat behind the rising shoulders.
            float lag=Mathf.Sin((t-Windup-.45f)*7.6f);
            WardenStance(Mathf.Lerp(drop,.51f-.037f*breath,rest),
                Mathf.Lerp(back,.2f,rest),Mathf.Lerp(plant,1,rest)*weight);
            chestJoint.localRotation=Quaternion.Slerp(chestJoint.localRotation,
                Quaternion.Euler(Mathf.Lerp(pitch,56-5*breath,rest),0,Mathf.Lerp(roll,3+2*lag,rest)),weight);
            headJoint.localRotation=Quaternion.Slerp(headJoint.localRotation,
                Quaternion.Euler(Mathf.Lerp(nod,-13-8*lag,rest),0,-6*rest),weight);
            for(int i=0;i<2;i++){
                float sign=i==0?1:-1;
                var wrist=Vector3.Lerp(hand,new Vector3(.72f,.75f+.045f*(lag+sign),.65f+.08f*sign),rest);
                if(circle)wrist.y+=.075f*Mathf.Sin(rest*Mathf.PI); // Lift before uncurling off the tiles.
                var target=transform.TransformPoint(sign*wrist.x,wrist.y,wrist.z);
                // Grip targets the palm 11 cm beyond the wrist.
                Grip(i,target+(target-shoulders[i].position).normalized*.11f,weight);
                wrists[i].rotation=Quaternion.Slerp(wrists[i].rotation,
                    transform.rotation*Quaternion.Euler(Mathf.Lerp(handPitch,-18+6*lag,rest),0,0),weight);
            }
        }

        Transform[] wardenThighs;
        void WardenStance(float drop,float back,float weight){
            if(weight<=0)return;
            var hip=chestJoint.parent;
            wardenThighs??=new[]{hip.Find("ThighR"),hip.Find("ThighL")};
            hip.localPosition=Vector3.Lerp(hip.localPosition,new Vector3(0,1.47f-drop,.05f-back),weight);
            // Same sagittal knee solve as WardRig.Legs. Keep both soles flat as the hips sink.
            foreach(var thigh in wardenThighs){
                var knee=thigh.GetChild(0);
                var foot=knee.GetChild(0);
                var a=new Vector2(-knee.localPosition.y,knee.localPosition.z);
                var b=new Vector2(-foot.localPosition.y,foot.localPosition.z);
                var end=a+b+new Vector2(-drop,back);
                float angle=Mathf.Atan2(end.y,end.x);
                float Bend(Vector2 bone,Vector2 other,float sign){
                    float cosine=(bone.sqrMagnitude+end.sqrMagnitude-other.sqrMagnitude)/(2*bone.magnitude*end.magnitude);
                    return (Mathf.Atan2(bone.y,bone.x)-angle-sign*Mathf.Acos(Mathf.Clamp(cosine,-1,1)))*Mathf.Rad2Deg;
                }
                float upper=Bend(a,b,1),lower=Bend(b,a,-1);
                thigh.localRotation=Quaternion.Slerp(thigh.localRotation,Quaternion.Euler(upper,0,0),weight);
                knee.localRotation=Quaternion.Slerp(knee.localRotation,Quaternion.Euler(lower-upper,0,0),weight);
                foot.localRotation=Quaternion.Slerp(foot.localRotation,Quaternion.Euler(-lower,0,0),weight);
            }
        }

        struct TileChip {
            public Vector3 origin,travel,spin,scale;
            public float delay,flight;
        }
        TileChip[] chips;
        Mesh fragment;
        Material fragmentMaterial;
        void StartFracture(){
            // Centre the split between the two fists. Shorten the reach at a wall.
            var floor=(Vector3)warning.GetVector("_Origin");
            float reach=1.5f;
            if(Physics.Raycast(floor+Vector3.up*.12f,strikeForward,out var wall,reach,1,QueryTriggerInteraction.Ignore))
                reach=Mathf.Max(0,wall.distance-.1f);
            warning.SetFloat("_Contact",reach);
            if(!fragment)fragment=Resources.Load<GameObject>("PatientEscape/Splinter").GetComponentInChildren<MeshFilter>().sharedMesh;
            fragmentMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fragmentMaterial.SetColor("_BaseColor",new Color(.56f,.53f,.46f));
            fragmentMaterial.SetFloat("_Smoothness",.16f);
            chips??=new TileChip[56];
            var rng=new System.Random(Time.frameCount);
            float Pick(float low,float high)=>Mathf.Lerp(low,high,(float)rng.NextDouble());
            var size=fragment.bounds.size;
            var right=Vector3.Cross(Vector3.up,strikeForward);
            for(int i=0;i<chips.Length;i++){
                var dir=Quaternion.AngleAxis(i*137.5f,Vector3.up)*strikeForward;
                var start=floor+strikeForward*reach;
                var offset=right*((i%2==0?1:-1)*Pick(.25f,.74f))+dir*Pick(0,.48f);
                if(!Physics.Linecast(start,start+offset,1,QueryTriggerInteraction.Ignore))start+=offset;
                float distance=Pick(.55f,2.55f);
                if(Physics.Raycast(start,dir,out var obstacle,distance,1,QueryTriggerInteraction.Ignore))
                    distance=Mathf.Max(0,obstacle.distance-.08f);
                float width=Pick(.042f,.17f);
                chips[i]=new TileChip{
                    origin=start,travel=dir*distance,delay=Pick(0,.09f),flight=Pick(.32f,1.01f),
                    spin=new Vector3(Pick(-650,650),Pick(-850,850),Pick(270,930)),
                    scale=width*new Vector3(1/size.x,Pick(.21f,.48f)/size.y,Pick(.5f,1.25f)/size.z)
                };
            }
        }
        void DrawFragments(float time){
            if(time>1.84f)return;
            var draw=new RenderParams(fragmentMaterial){camera=tour.player.view};
            foreach(var chip in chips){
                float u=(time-chip.delay)/chip.flight;
                if(u<0||u>=1.7f)continue;
                float t=Mathf.Min(u,1.32f);
                float lift=t<1?t*(1-t):(t-1)*(1.32f-t);
                var at=chip.origin+chip.travel*(t/1.32f)+Vector3.up*(4.905f*chip.flight*chip.flight*lift);
                float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.32f,1.7f,u));
                Graphics.RenderMesh(draw,fragment,0,Matrix4x4.TRS(at,Quaternion.Euler(chip.spin*t),chip.scale*fade));
            }
        }

        void StopPattern(){
            pattern=Pattern.None;
            if(fragmentMaterial){Destroy(fragmentMaterial);fragmentMaterial=null;}
            if(warning){Destroy(warning);warning=null;}
            if(clearance){Destroy(clearance);clearance=null;}
        }
    }

    public partial class HororaPlayer {
        internal void WardenBlow(AudioClip impact){
            Jumping=loadingJump=false;
            gravity=-2;
            landingUntil=0;
            PrepareForBite();
            // The hospital keeps a final pulse at 1 HP, like the other monsters.
            hp=Mathf.Max(1,hp-100f/3);
            tour.cues.PlayOneShot(impact,.82f);
        }
    }

    public sealed partial class HospitalTour {
        bool wardenKnockback;
        GUIStyle bossName;
        float trailingHealth=1;
        void DrawWardenHealth(){
            if(!WardenBattle||!electricalWarden||!electricalWarden.isActiveAndEnabled||!electricalWarden.Pursuing)return;
            float health=electricalWarden.WardenHealth;
            if(Event.current.type!=EventType.Repaint)return;
            trailingHealth=Mathf.MoveTowards(Mathf.Max(health,trailingHealth),health,Time.deltaTime*.075f);
            float y=uiBounds.yMin+43;
            bossName??=new GUIStyle(style){fontSize=22,fontStyle=FontStyle.Bold};
            GUI.contentColor=Color.black;
            GUI.Label(new Rect(551,y-31,180,33),"워든",bossName);
            GUI.contentColor=new Color32(249,227,194,255);
            GUI.Label(new Rect(550,y-33,180,33),"워든",bossName);
            GUI.contentColor=Color.white;
            var brass=new Color32(173,138,99,255);
            SafeRect(new Rect(312,y-4,656,21),new Color(0,0,0,.82f));
            SafeRect(new Rect(317,y-1,646,15),brass);
            SafeRect(new Rect(318,y,644,13),new Color32(35,15,17,255));
            SafeRect(new Rect(320,y+2,640*trailingHealth,9),new Color32(247,171,96,255));
            SafeRect(new Rect(320,y+2,640*health,9),new Color32(161,22,32,255));
            SafeRect(new Rect(320,y+2,640*health,3),new Color32(219,56,52,255));
            for(int i=1;i<WardMonster.WardenEscapeHits;i++){
                bool major=i%5==0;
                SafeRect(new Rect(320+i*16,y+2,major?2:1,major?9:4),new Color(0,0,0,major?.78f:.58f));
            }
            for(int i=-1;i<=1;i+=2){
                SafeRect(new Rect(640+i*324-2,y-3,4,19),brass);
                SafeRect(new Rect(640+i*336-9,y+6,18,1),brass);
            }
        }

        internal IEnumerator WardenKnockback(Vector3 away,AudioClip impact){
            InSequence=wardenKnockback=true;
            player.WardenBlow(impact);
            if(away.sqrMagnitude<.01f)away=-player.transform.forward;
            var travel=player.ThrowPath(away);
            var face=Quaternion.LookRotation(-away);
            var original=player.transform.rotation;
            var view=player.view.transform;
            tumble=new HororaTumble(player,true);
            float moved=0;
            bool landed=false;
            try{
                for(float t=0;t<2.13f;t+=Time.deltaTime){
                    float u=Mathf.Clamp01(t/.55f);
                    float progress=u*(1.35f-.35f*u);
                    if(moved<1||t<.91f)player.SlideAfterThrow(travel*(progress-moved));
                    moved=progress;
                    player.transform.rotation=Quaternion.Slerp(original,face,Phase(t,0,.17f));
                    tumbleTime=t<.48f?t:.48f+(t-.48f)*1.61f;
                    if(!landed&&t>=.44f){
                        landed=true;
                        cues.PlayOneShot(Resources.Load<AudioClip>("Foley/HororaTumble"),.88f);
                    }
                    var focus=player.transform.position+Vector3.up*(1.12f-.56f*Phase(t,0,.45f)*(1-Phase(t,1.08f,2.05f)));
                    var offset=face*new Vector3(.76f,.91f,-2.38f);
                    float dist=offset.magnitude;
                    if(Physics.SphereCast(focus,.15f,offset.normalized,out var hit,dist,1,QueryTriggerInteraction.Ignore))
                        dist=Mathf.Max(.14f,hit.distance-.04f);
                    view.position=focus+offset.normalized*dist;
                    view.LookAt(focus+Vector3.up*.23f-away*.67f);
                    view.Rotate(0,0,Mathf.Sin(63*t)*9*Mathf.Exp(-5*t));
                    player.flashlight.enabled=player.lightOn;
                    player.flashlight.transform.SetPositionAndRotation(view.position,view.rotation);
                    yield return null;
                }
            }finally{
                tumble=null;
                player.ShowEquipment(true);
                player.flashlight.enabled=player.lightOn;
                player.yaw=face.eulerAngles.y;
                InSequence=wardenKnockback=false;
                player.PlaceCamera(1);
            }
        }
    }
}
