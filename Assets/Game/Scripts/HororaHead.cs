using UnityEngine;

namespace Ponyeo {
    // One skin shared by every costume. The source FBXs stay usable on their own.
    public sealed class HororaHead : ScriptableObject {
        public Mesh head,uniform,trim,forest,rain,hands;
        public Shader shader;
        public Texture2D albedo,tailAlbedo;
        public string[] joints;

        // Each 16.3 cm of the FBX has four guides near the tie and eight
        // further down. Keep distances consistent across skinning and physics.
        public const int TailCount=36;
        public const int FringeStart=2+2*TailCount,LocksPerSide=6,FringeRows=4;
        public const int FringeCount=(1+2*LocksPerSide)*FringeRows;
        public Vector3[] fringePivots;
        public const int CurlStart=FringeStart+FringeCount,CurlRows=3,CurlCount=4*CurlRows;
        public Vector3[] curlPivots;
        // Each tail has a thin lower point and a broader upturned one.
        public static int CurlAnchor(int branch)=>2+(branch/2)*TailCount+TailCount-2-branch%2;
        const float Section=.163f;
        public static float TailIndex(float metres){
            float section=metres/Section;
            return section<=1 ? section*4 : 4+(section-1)*8;
        }
        static float TailSection(int k)=>k<=4 ? k*.25f : 1+(k-4)*.125f;
        // The FBX uses centimetres with a further 100x scale on the armature.
        public static readonly Vector3 TipStep=Vector3.up*(Section/8*.01f);

        // Drive only this skin, leaving the shared outfit animation untouched.
        internal sealed class TailDrape {
            struct Spring {
                Vector3 last,travel,offset,velocity;
                public Vector3 swing;

                public void Move(Vector3 guide,Vector3 outward,Vector3 up,float t,float dt,int steps,bool reset) {
                    // Follow the animation at this point along the tail. The curl
                    // keeps moving even when the tie has come to a stop.
                    var delta=guide-last;
                    last=guide;
                    if(reset){
                        travel=offset=velocity=swing=Vector3.zero;
                        return;
                    }
                    var next=delta/dt;
                    var impulse=Vector3.ClampMagnitude(next-travel,4f);
                    travel=next;
                    // A little of the vertical bounce fans the locks out over
                    // the shoulders. Leave room for the jacket in front.
                    var drive=.46f*Vector3.ProjectOnPlane(impulse,up)
                        +outward*(.54f*Vector3.Dot(impulse,outward)+.18f*Vector3.Dot(impulse,up));
                    float omega=Mathf.Lerp(22f,10.5f,t*(1.6f-.6f*t));
                    float h=dt/steps;
                    for(int j=0;j<steps;j++){
                        velocity-=drive/steps+h*omega*(omega*offset+.81f*velocity);
                        offset+=h*velocity;
                    }
                    const float reach=.094f;
                    swing=offset*(Mathf.SmoothStep(0,1,t)/Mathf.Sqrt(1+offset.sqrMagnitude/(reach*reach)));
                }
            }

            readonly Transform[] guides;
            readonly int count;
            readonly Spring[] springs=new Spring[2*TailCount];
            readonly Vector3[] lastTie=new Vector3[2];
            readonly Vector3[] path=new Vector3[TailCount];
            readonly float[] coatLift=new float[2];
            int tailFrame=-1;
            bool tilted;
            public readonly Transform[] bones=new Transform[CurlStart+CurlCount];
            readonly CurlSpring[] curls=new CurlSpring[CurlCount];
            readonly Vector3[] lastFork=new Vector3[4],forkVelocity=new Vector3[4];

            struct CurlSpring {
                Vector3 angle,speed;

                public void Step(Vector3 torque,bool fine,int row,float dt,int steps){
                    // The narrow lower point flexes more and settles later.
                    float t=(row+1f)/CurlRows;
                    float omega=fine?Mathf.Lerp(22f,10f,t):Mathf.Lerp(36f,22f,t);
                    float damping=fine?.72f:.86f;
                    float h=dt/steps;
                    for(int k=0;k<steps;k++){
                        speed+=torque/steps-h*omega*(omega*angle+damping*speed);
                        angle+=h*speed;
                    }
                }

                public Quaternion Bend(bool fine,float response){
                    float length=angle.magnitude;
                    if(length<.00001f)return Quaternion.identity;
                    float ratio=length/(fine?.53f:.34f);
                    float bend=length/Mathf.Sqrt(1+ratio*ratio);
                    return Quaternion.AngleAxis(bend*response*Mathf.Rad2Deg/CurlRows,angle/length);
                }
            }

            void FitCurl(int branch,Vector3 outward,Vector3 up,bool advance,bool reset,float dt,int steps,float response){
                bool fine=(branch&1)==0;
                int first=branch*CurlRows;
                var torque=Vector3.zero;
                if(advance){
                    var fork=bones[CurlStart+first].position;
                    var velocity=reset?Vector3.zero:(fork-lastFork[branch])/dt;
                    lastFork[branch]=fork;
                    var impulse=Vector3.ClampMagnitude(velocity-forkVelocity[branch],3);
                    forkVelocity[branch]=velocity;
                    var tangent=-outward+(fine?-.16f:.38f)*up;
                    torque=Vector3.Cross(impulse,tangent.normalized)*(fine?15f:8f);
                }
                for(int row=0;row<CurlRows;row++){
                    int i=first+row;
                    if(reset)curls[i]=default;
                    else if(advance)curls[i].Step(torque,fine,row,dt,steps);
                    var joint=bones[CurlStart+i];
                    joint.rotation=curls[i].Bend(fine,response)*joint.parent.rotation;
                }
            }
            readonly FringeSpring[] fringe=new FringeSpring[FringeCount];
            readonly Vector3[] pivots;
            int fringeFrame=-1;

            struct FringeSpring {
                Vector3 last,travel;
                float angle,angularSpeed;

                public float Step(Transform head,Vector3 pivot,int strip,float t,float dt,bool reset){
                    // Swing around the skull's up axis. The bind weights pin
                    // the roots and every weighted vertex keeps its height.
                    var anchor=head.TransformPoint(pivot);
                    var distance=anchor-last;
                    last=anchor;
                    if(reset||distance.sqrMagnitude>.09f){
                        travel=Vector3.zero;
                        angle=angularSpeed=0;
                        return 0;
                    }
                    var next=distance/dt;
                    var tangent=head.rotation*new Vector3(pivot.z,0,-pivot.x).normalized;
                    float lateral=Mathf.Clamp(Vector3.Dot(next-travel,tangent),-2.8f,2.8f);
                    travel=next;
                    // A softer end lags the upper links. Neighbouring wisps
                    // differ slightly in stiffness and follow the curved cheek.
                    const float radius=.117f;
                    bool temple=strip>=3;
                    angularSpeed-=(temple?.66f:.85f)*lateral/radius;
                    float tip=temple?18f-(strip-3)*1.25f:18f+strip*1.6f;
                    float omega=Mathf.Lerp(34,tip,t);
                    float pull=.52f*Vector3.Dot(Physics.gravity,tangent)/radius;
                    angularSpeed=(angularSpeed+(pull-angle*omega*omega)*dt)/(1+dt*omega*(1.16f+dt*omega));
                    angle+=angularSpeed*dt;
                    // Amplify small steps, easing into the limit on sharp turns.
                    float limit=temple?.146f:.128f;
                    float ratio=angle/limit;
                    return t*angle*Mathf.Rad2Deg/Mathf.Sqrt(1+ratio*ratio);
                }
            }

            void FitFringe(float dt){
                if(fringeFrame==Time.frameCount||dt<=0)return;
                bool reset=fringeFrame<0||Time.frameCount!=fringeFrame+1||dt>.1f||!Application.isPlaying;
                fringeFrame=Time.frameCount;
                var head=bones[0];
                float parentYaw=0;
                for(int i=0;i<FringeCount;i++){
                    int strand=i/FringeRows,row=i%FringeRows;
                    int strip=strand>LocksPerSide?strand-LocksPerSide:strand;
                    float yaw=fringe[i].Step(head,pivots[i],strip,(row+1f)/FringeRows,dt,reset);
                    var bone=bones[FringeStart+i];
                    // Convert each absolute yaw to the preceding joint's space.
                    // Rotate about the skull axis, keeping every row at bind height.
                    var local=Quaternion.AngleAxis(row==0?yaw:yaw-parentYaw,Vector3.up);
                    bone.SetLocalPositionAndRotation(local*pivots[i]-(row==0?Vector3.zero:pivots[i-1]),local);
                    parentYaw=yaw;
                }
            }

            public TailDrape(Transform[] rig,Vector3[] fringePivots,Vector3[] curlPivots){
                guides=rig;
                pivots=fringePivots;
                count=(rig.Length-2)/2;
                bones[0]=rig[0];
                bones[1]=rig[1];
                for(int i=0;i<FringeCount;i++){
                    int row=i%FringeRows;
                    var lockBone=new GameObject($"Fringe {i/FringeRows:00}.{row+1}").transform;
                    lockBone.SetParent(row==0?rig[0]:bones[FringeStart+i-1],false);
                    lockBone.localPosition=pivots[i]-(row==0?Vector3.zero:pivots[i-1]);
                    bones[FringeStart+i]=lockBone;
                }
                for(int side=0;side<2;side++){
                    int first=2+side*count;
                    int start=2+side*TailCount;
                    bones[start]=rig[first];
                    for(int k=1;k<TailCount;k++){
                        var link=new GameObject($"Tail {(side==0?"L":"R")} {k:00}").transform;
                        link.SetParent(rig[first+Mathf.Min(k,count-1)],false);
                        link.localPosition=TipStep*Mathf.Max(0,k-count+1);
                        bones[start+k]=link;
                    }
                }
                for(int i=0;i<CurlCount;i++){
                    int branch=i/CurlRows,row=i%CurlRows;
                    var joint=new GameObject($"Tail curl {branch}.{row+1}").transform;
                    joint.SetParent(bones[row==0?CurlAnchor(branch):CurlStart+i-1],false);
                    joint.localPosition=curlPivots[i]-(row==0?Vector3.zero:curlPivots[i-1]);
                    bones[CurlStart+i]=joint;
                }
            }

            public void Fit(Transform player,bool cape)=>FitPose(player,cape,0);

            public void FitPose(Transform player,bool cape,float reading,bool longCoat=false){
                // Looking down at the phone moves the ties forward without bending the torso.
                var ties=player.InverseTransformPoint((guides[2].position+guides[2+count].position)*.5f);
                float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.49f,1.29f,ties.y));
                float lean=Mathf.Max(low,(1-reading)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.056f,.004f,ties.z)));
                float shift=Mathf.Clamp(Mathf.Abs(ties.x)-.035f,0,.165f);
                float turn=Mathf.SmoothStep(0,1,shift/.115f);
                var back=player.TransformVector(Vector3.back);
                var center=player.TransformVector(Vector3.left)*(Mathf.Sign(ties.x)*shift*.30f);
                // Interpolate the existing outfit clearance along the denser rig.
                var depth=new Vector4(.026f*lean+(cape ? .037f:0),
                    .106f*lean+.022f*reading+.073f*turn+(cape ? .110f:0),
                    .101f*lean+.026f*reading+.034f*low+.102f*turn+(cape ? .135f:0),
                    .065f*lean+.156f*low+.115f*turn+(cape ? .084f:0));

                Simulate(player,new Drape{
                    back=back,depth=depth,center=center,gravity=.68f*reading,response=1-.32f*reading,longCoat=longCoat
                });
            }

            // At the desk and in the treatment corridor, low ties mean a bent
            // torso, not a crouching gait. Use gravity and sleeve clearance only.
            public void Hang(Transform player,bool atDesk,bool flaredSkirt){
                var ties=player.InverseTransformPoint((guides[2].position+guides[2+count].position)*.5f);
                float upright=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.49f,1.56f,ties.y));
                float width=Mathf.Lerp(.09f,.065f,upright);
                var outside=player.TransformVector(Vector3.right)*width;
                // The chair rolls past the outside lock as the hips shift off the seat.
                float turn=atDesk?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.054f,.092f,-ties.x)):0;
                Simulate(player,new Drape{
                    outside=flaredSkirt ? outside*(1+.28f*turn):outside,upright=upright,
                    // Keep the lower curl outside the flared hem when leaning over the cart.
                    flare=flaredSkirt && !atDesk ? 1-upright:0,
                    slide=player.TransformVector(Vector3.forward)*(.033f*turn),
                    gravity=.83f+.10f*upright,response=.45f
                });
            }

            struct Drape {
                public Vector3 back,center,outside,slide;
                public Vector4 depth;
                public float upright,gravity,response,flare;
                public bool longCoat;

                public Vector3 Clearance(int side,float section){
                    float sample=Mathf.Min(section,4);
                    float lower=Mathf.Max(0,sample-1);
                    if(outside.sqrMagnitude>0){
                        // Ease around the shoulders, then let the ends settle back in.
                        float spread=Mathf.SmoothStep(0,1,section/1.95f);
                        float tip=Mathf.SmoothStep(0,1,(section-2.6f)/1.8f);
                        spread*=1+tip*(flare-.70f*upright);
                        return side==0 ? slide*lower-outside*spread : outside*spread;
                    }
                    int j=Mathf.Min((int)sample,3);
                    float clearance=Mathf.Lerp(j==0?0:depth[j-1],depth[j],sample-j);
                    return back*clearance+center*lower;
                }
            }

            void Simulate(Transform player,Drape drape){
                float gravity=drape.gravity;
                float dt=Time.deltaTime;
                FitFringe(dt);
                bool advance=tailFrame!=Time.frameCount && dt>0;
                bool reset=tailFrame<0 || Time.frameCount>tailFrame+1 || !Application.isPlaying || dt>.1f;
                int steps=Mathf.CeilToInt(dt*120f);
                if(advance)tailFrame=Time.frameCount;
                var up=player.up;
                for(int side=0;side<2;side++){
                    int start=2+side*TailCount;
                    var root=bones[start].position;
                    // Reset the whole lock together across cuts and teleports.
                    bool restart=reset||(root-lastTie[side]).sqrMagnitude>.16f;
                    if(advance)lastTie[side]=root;
                    var outward=side==0?-player.right:player.right;
                    // Keep the tie pinned. Redirect the long axis of the animated strand
                    // toward gravity in world space, on the skin proxies only.
                    var hang=Quaternion.identity;
                    if(gravity>0){
                        var axis=guides[2+(side+1)*count-1].position-root;
                        hang=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,Vector3.down),gravity);
                    }
                    const int tip=TailCount-1;
                    for(int k=1;k<TailCount;k++){
                        path[k]=bones[start+k].parent.TransformPoint(TipStep*Mathf.Max(0,k-count+1));
                        if(advance)springs[side*TailCount+k].Move(path[k],outward,up,
                            TailSection(k)/TailSection(tip),dt,steps,restart);
                    }
                    // When the curl swings in, spread the coat clearance over
                    // the lower half so the tip can slide across the back.
                    var coat=Vector3.zero;
                    if(drape.longCoat){
                        var end=path[tip]+drape.Clearance(side,TailSection(tip))
                            +springs[side*TailCount+tip].swing*drape.response;
                        var local=player.InverseTransformPoint(end);
                        float depth=Mathf.SmoothStep(0,.345f,Mathf.InverseLerp(.285f,.11f,Mathf.Abs(local.x)));
                        float lift=Mathf.Max(0,depth+local.z);
                        // Follow contact immediately, release gradually on the way out.
                        if(advance)coatLift[side]=restart?lift:Mathf.Max(lift,coatLift[side]*Mathf.Exp(-12*dt));
                        coat=drape.back*coatLift[side];
                    }else coatLift[side]=0;
                    var previous=root;
                    var fitted=root;
                    var lastSwing=Vector3.zero;
                    for(int k=1;k<TailCount;k++){
                        int i=side*TailCount+k;
                        float section=TailSection(k);
                        var offset=drape.Clearance(side,section);
                        var link=bones[start+k];
                        var driver=link.parent;
                        var guide=path[k];
                        var swing=springs[i].swing*drape.response+coat*Mathf.SmoothStep(0,1,(section-1.65f)/3);
                        if(gravity>0){
                            var radius=guide-root;
                            offset+=hang*radius-radius;
                            var r=driver.rotation;
                            link.localRotation=Quaternion.Inverse(r)*hang*r;
                        }else if(tilted)link.localRotation=Quaternion.identity;
                        // Bend the animated curve without stretching its links.
                        var target=guide+offset;
                        var segment=target-previous;
                        fitted+=(segment+swing-lastSwing).normalized*segment.magnitude;
                        link.position=fitted;
                        previous=target;
                        lastSwing=swing;
                    }
                    for(int branch=side*2;branch<side*2+2;branch++)
                        FitCurl(branch,outward,up,advance,restart,dt,steps,drape.response);
                }
                tilted=gravity>0;
            }
        }

        internal SkinnedMeshRenderer Attach(Transform visual,out TailDrape drape){
            var body=visual.Find("Twins_Body").GetComponent<SkinnedMeshRenderer>();
            var tailoring=visual.Find("Skin_L").GetComponent<SkinnedMeshRenderer>();
            var rig=visual.GetComponentsInChildren<Transform>(true);
            var bones=System.Array.ConvertAll(joints,name=>System.Array.Find(rig,b=>b&&b.name==name));
            if(System.Array.Exists(bones,b=>!b))throw new System.InvalidOperationException("Horora head rig mismatch");

            var go=new GameObject("HororaHead"){layer=body.gameObject.layer};
            go.SetActive(false);
            go.transform.SetParent(visual,false);
            go.transform.SetLocalPositionAndRotation(body.transform.localPosition,body.transform.localRotation);
            go.transform.localScale=body.transform.localScale;
            var skin=go.AddComponent<SkinnedMeshRenderer>();
            skin.rootBone=body.rootBone;
            drape=new TailDrape(bones,fringePivots,curlPivots);
            skin.bones=drape.bones;
            skin.sharedMesh=head;
            skin.sharedMaterials=new[]{new Material(shader){mainTexture=albedo},new Material(shader){mainTexture=tailAlbedo}};
            skin.quality=SkinQuality.Bone4;
            var bounds=body.localBounds;
            bounds.Expand(.42f/body.rootBone.lossyScale.x);
            skin.localBounds=bounds;
            skin.renderingLayerMask=body.renderingLayerMask;
            skin.shadowCastingMode=body.shadowCastingMode;
            var properties=new MaterialPropertyBlock();
            body.GetPropertyBlock(properties);
            skin.SetPropertyBlock(properties);
            body.sharedMesh=uniform;
            tailoring.sharedMesh=trim;
            visual.Find("Tail_L").GetComponent<Renderer>().forceRenderingOff=true;
            visual.Find("Tail_R").GetComponent<Renderer>().forceRenderingOff=true;
            go.SetActive(true);
            return skin;
        }
    }
}
