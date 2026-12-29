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
                Vector3 offset,velocity;

                public Vector3 Move(Vector3 impulse,float t,float dt) {
                    // Softer toward the tip. Stable implicit damped spring in world space.
                    float omega=Mathf.Lerp(26,11,t);
                    float strength=.18f*t*t;
                    velocity-=impulse*strength;
                    velocity=(velocity-offset*(dt*omega*omega))/(1+dt*omega*(1.35f+dt*omega));
                    offset=Vector3.ClampMagnitude(offset+dt*velocity,.037f*t*t);
                    return offset;
                }
            }

            readonly Transform[] guides;
            readonly int count;
            readonly Spring[] springs=new Spring[2*TailCount];
            readonly Vector3[] previous=new Vector3[2],speed=new Vector3[2];
            bool initialized,tilted;
            public readonly Transform[] bones=new Transform[2+2*TailCount];

            public TailDrape(Transform[] rig){
                guides=rig;
                count=(rig.Length-2)/2;
                bones[0]=rig[0];
                bones[1]=rig[1];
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
            }

            public void Fit(Transform player,bool cape)=>FitPose(player,cape,0);

            public void FitPose(Transform player,bool cape,float reading){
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
                    back=back,depth=depth,center=center,gravity=.68f*reading,response=1-.32f*reading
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
                for(int side=0;side<2;side++){
                    int start=2+side*TailCount;
                    var root=bones[start].position;
                    var travel=root-previous[side];
                    bool reset=!initialized || !Application.isPlaying || dt>.1f || travel.sqrMagnitude>.16f;
                    Vector3 impulse=Vector3.zero;
                    if(reset)speed[side]=Vector3.zero;
                    else if(dt>0){
                        var next=Vector3.ProjectOnPlane(travel/dt,player.up);
                        impulse=Vector3.ClampMagnitude(next-speed[side],3);
                        speed[side]=next;
                    }
                    previous[side]=root;
                    // Keep the tie pinned. Redirect the long axis of the animated strand
                    // toward gravity in world space, on the skin proxies only.
                    var hang=Quaternion.identity;
                    if(gravity>0){
                        var axis=guides[2+(side+1)*count-1].position-root;
                        hang=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(axis,Vector3.down),gravity);
                    }
                    for(int k=1;k<TailCount;k++){
                        int i=side*TailCount+k;
                        if(reset)springs[i]=default;
                        float section=TailSection(k);
                        var swing=springs[i].Move(impulse,section/TailSection(TailCount-1),reset?0:dt);
                        var offset=drape.Clearance(side,section)+swing*drape.response;
                        var link=bones[start+k];
                        var driver=link.parent;
                        var rest=TipStep*Mathf.Max(0,k-count+1);
                        if(gravity>0){
                            var radius=driver.TransformPoint(rest)-root;
                            offset+=hang*radius-radius;
                            var r=driver.rotation;
                            link.localRotation=Quaternion.Inverse(r)*hang*r;
                        }else if(tilted)link.localRotation=Quaternion.identity;
                        link.localPosition=rest+driver.InverseTransformVector(offset);
                    }
                }
                tilted=gravity>0;
                initialized=true;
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
            drape=new TailDrape(bones);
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