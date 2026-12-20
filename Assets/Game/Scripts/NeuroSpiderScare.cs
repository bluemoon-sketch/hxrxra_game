using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    // A single, scripted attack. Never change the rig or the Throat morph used in Orthopedics.
    internal sealed class NeuroSpiderScare : System.IDisposable {
        internal const float Duration=3.32f;
        const float Contact=1.93f, ClimbStart=2.34f, PullSeconds=.145f, Stride=.37f;
        static readonly Vector3 up=Vector3.up;
        static readonly Vector3 lips=new(-.0577f,.0732f,.149f);
        internal static readonly Quaternion faceFrame=Quaternion.LookRotation(new Vector3(-.48f,.43f,.81f),up);
        readonly Transform actor,skull,webRoot;
        readonly Transform[] tips=new Transform[10];
        readonly HororaTumble.Limb[] limbs=new HororaTumble.Limb[10];
        readonly HororaTumble defender;
        readonly HororaPlayer hero;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh mask;
        readonly int firstGrip;
        readonly Material teeth,silk;
        readonly SilkLayer cable;
        readonly AudioSource voice;
        readonly AudioClip grab,swish,impact,silkRush;
        readonly Vector3 start,axis,side,anchor,hole;
        readonly float lens,power,flank,range;
        float previous=-1;
        internal Vector3 Focus { get; private set; }

        internal NeuroSpiderScare(Transform monster,HororaPlayer player,AudioSource audio,Vector3 breach){
            hole=breach;
            actor=monster;hero=player;voice=audio;
            lens=hero.view.fieldOfView;power=hero.flashlight.intensity;range=hero.flashlight.range;
            start=hero.transform.position;
            var delta=Vector3.ProjectOnPlane(hole-start,up);
            axis=delta.sqrMagnitude>.16f?delta.normalized:Vector3.forward;
            side=Vector3.Cross(up,axis);
            // Keep the camera on the open side of the aisle.
            float Room(float sign){
                var dir=side*sign-axis*.22f;
                return Physics.SphereCast(start+up*1.42f,.13f,dir,out var hit,2.25f,1,QueryTriggerInteraction.Ignore)?hit.distance:2.25f;
            }
            flank=Room(1)>=Room(-1)?1:-1;
            anchor=hole+axis*Clamp(1.32f-delta.magnitude,-.32f,.65f);
            hero.PrepareForBite();
            hero.transform.rotation=Quaternion.LookRotation(axis);
            hero.yaw=hero.transform.eulerAngles.y;
            hero.SetPlayerVisible(false);
            defender=new HororaTumble(hero);
            var anim=actor.GetComponent<Animation>();
            anim.cullingType=AnimationCullingType.AlwaysAnimate;
            anim.Play("Idle");
            actor.localScale=Vector3.one*.90f;
            skull=actor.Find("Hip/Chest/Neck/Head");
            var left=skull.parent.parent.Find("ArmL");
            var right=skull.parent.parent.Find("ArmR");
            var hip=skull.parent.parent.parent;
            for(int i=0;i<limbs.Length;i++){
                var root=i<2?(i==0?left:right):hip.Find((i%2==0?"LegL":"LegR")+(i/2-1));
                var mid=root.GetChild(0);
                tips[i]=mid.GetChild(0);
                limbs[i]=new HororaTumble.Limb(root,mid,tips[i]);
            }
            skin=actor.GetComponent<SkinnedMeshRenderer>();
            mask=Object.Instantiate(skin.sharedMesh);
            firstGrip=mask.blendShapeCount;
            AddGrip(mask,System.Array.IndexOf(skin.bones,tips[0]),.145f,"Left grip");
            AddGrip(mask,System.Array.IndexOf(skin.bones,tips[1]),.11f,"Right grip");
            ShapeJaw(mask,System.Array.IndexOf(skin.bones,skull));
            skin.sharedMesh=mask;
            teeth=new Material(Resources.Load<Shader>("SpiderThroat")){
                mainTexture=Resources.Load<Texture2D>("SpiderFangs")
            };
            skin.sharedMaterials=new[]{skin.sharedMaterial,teeth};
            silk=new Material(Resources.Load<Shader>("SpiderSilk"));
            webRoot=new GameObject("Neurology thread").transform;
            cable=new SilkLayer(webRoot,silk,"Suspension silk");
            grab=Resources.Load<AudioClip>("WardAudio/SpiderClamp");
            swish=Resources.Load<AudioClip>("Foley/KickAirA");
            impact=Resources.Load<AudioClip>("Foley/KickHitA");
            silkRush=Resources.Load<AudioClip>("WardAudio/SpiderSilkRush");
        }

        // This rig ends at the wrist. Bend only the distal fingers of the
        // ambush mesh around a small cylinder as each hand closes on the silk.
        static void AddGrip(Mesh mesh,int wrist,float knuckle,string name){
            var toHand=mesh.bindposes[wrist];
            var toMesh=toHand.inverse;
            var v=mesh.vertices;
            var weights=mesh.boneWeights;
            var offsets=new Vector3[v.Length];
            for(int i=0;i<v.Length;i++){
                if(weights[i].boneIndex0!=wrist)continue;
                var p=toHand.MultiplyPoint3x4(v[i]);
                float length=-p.y-knuckle;
                if(length<=0)continue;
                const float radius=.046f;
                float angle=Min(2.78f,length/radius);
                float depth=radius-(p.z-.02f)*.53f;
                var bent=new Vector3(p.x,-knuckle-depth*Sin(angle),.02f+radius-depth*Cos(angle));
                offsets[i]=toMesh.MultiplyVector((bent-p)*SmoothStep(0,1,length/.043f));
            }
            mesh.AddBlendShapeFrame(name,100,offsets,null,null);
        }

        internal static void ShapeJaw(Mesh mesh,int bone){
            // Fit the opening in head-local coordinates. The lips, chin and lower cheeks
            // move together, with zero displacement at the nose, ears and neck.
            var toFace=Matrix4x4.TRS(lips,faceFrame,Vector3.one).inverse*mesh.bindposes[bone];
            var toMesh=toFace.inverse;
            var vertices=mesh.vertices;
            var delta=new Vector3[vertices.Length];
            var uv=new Vector3[vertices.Length];
            for(int i=0;i<vertices.Length;i++){
                var p=toFace.MultiplyPoint3x4(vertices[i]);
                if(Abs(p.x)>.118f||Abs(p.y)>.105f||p.z<-.095f||p.z>.055f){
                    uv[i]=new Vector3(0,0,-3);
                    continue;
                }
                float y=p.y-.14f*p.x;
                float front=SmoothStep(0,1,InverseLerp(-.078f,-.033f,p.z));
                float cheek=SmoothStep(0,1,InverseLerp(.09f,.028f,Abs(p.x)));
                float drop=SmoothStep(0,1,InverseLerp(.009f,-.009f,y))*front*cheek;
                var shift=new Vector3(.39f*p.x,-.068f,-.022f)*drop;
                delta[i]=toMesh.MultiplyVector(shift);
                uv[i]=new Vector3((p.x+shift.x-.006f)/.057f,(y+shift.y+.033f)/.046f,front);
            }
            mesh.SetUVs(2,uv);
            mesh.AddBlendShapeFrame("Scream",100,delta,null,null);
        }

        internal void Tick(float t){
            bool Beat(float at)=>previous<at&&t>=at;
            if(Beat(.78f))voice.PlayOneShot(grab,.5f);
            if(Beat(Contact-.166f))voice.PlayOneShot(swish,.52f);
            if(Beat(Contact)){
                voice.PlayOneShot(impact,.91f);
                actor.GetComponent<Animation>().CrossFade("HitHeavy",.06f);
            }
            if(Beat(ClimbStart)){
                var anim=actor.GetComponent<Animation>();
                anim.CrossFade("Idle",.16f);
                voice.PlayOneShot(silkRush,.74f);
            }
            previous=t;
        }

        internal void Pose(float t){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float press=E(.73f,.92f)*(1-E(1.77f,Contact));
            float push=E(1.04f,1.29f)*(1-E(1.31f,1.48f))+.86f*E(1.48f,1.78f)*(1-E(1.81f,Contact));
            float kick=E(1.77f,Contact)*(1-E(1.995f,2.25f));
            float gaze=E(2.18f,2.79f);
            defender.RepelSpider(t,press,push,kick,gaze);
            float shiver=Sin(36*t)*press;
            float recoil=E(Contact,ClimbStart);
            // Accelerate up the strand without stalling between pulls.
            float elapsed=Max(0,t-ClimbStart);
            float step=elapsed*(.81f+.45f*elapsed)/PullSeconds;
            float rise=Stride*step;
            float sway=Sin(PI*step);
            var face=start+up*(1.52f-.22f*press-.39f*kick+.023f*shiver)+
                axis*(.64f+.37f*E(.38f,.74f)-.73f*E(.74f,.91f)+.18f*push+.65f*kick)+side*(.046f*shiver+.065f*kick);
            var hang=anchor-up*1.86f+axis*.14f;
            face=Vector3.Lerp(face,hang,recoil)+up*(rise+.46f*Sin(PI*recoil))+
                side*(.15f*Sin(PI*recoil)+.023f*sway);
            float scream=(.32f+.68f*E(0,.092f))*(1-.69f*E(.56f,.76f)+.58f*E(.79f,.93f))*(1-E(Contact,2.17f));
            float gape=Clamp01(scream*(.96f+.04f*Sin(47*t)));
            skin.SetBlendShapeWeight(mask.blendShapeCount-1,100*gape);
            teeth.SetFloat("_Open",gape);
            // Fold the abdomen in behind the head as the legs take the load.
            var inverted=Quaternion.LookRotation(-axis,-up);
            actor.rotation=inverted*Quaternion.Euler(-8-13*press-6*recoil,-4*sway,4*shiver+3*sway);
            // The imported head is tilted in bind pose. Align the face itself with the lens.
            var facing=inverted*Quaternion.Euler(6*press-15*recoil,
                -7*shiver-5*sway,3*Sin(t*35)*scream+4*sway);
            skull.rotation=facing*Quaternion.Inverse(faceFrame);
            actor.position+=face-skull.TransformPoint(lips);
            ClimbSilk(t,face,step,press);

            float widen=E(.38f,.71f),follow=E(2.22f,2.94f);
            float jolt=Exp(-13*Max(0,t-Contact))*E(Contact-.025f,Contact)+.53f*Exp(-14*Max(0,t-.9f))*E(.86f,.9f);
            var cam=hero.view;
            var lamp=hero.flashlight;
            lamp.enabled=true;
            hero.SetPlayerVisible(t>.54f);
            var close=face-axis*(.32f+.012f*Sin(51*t))+up*.006f;
            var wide=start+axis*.035f+side*flank*1.91f+up*(1.48f-.20f*E(1.41f,Contact));
            var eye=Vector3.Lerp(close,wide,widen);
            eye=Vector3.Lerp(eye,start+up*1.43f+side*flank*.64f-axis*.76f,follow);
            eye+=up*(.059f*jolt*Sin(76*t))+side*(.006f*Sin(53*t)*scream+.04f*jolt*Cos(79*t));
            var mid=start+axis*(.58f-.22f*press)+up*(1.46f-.22f*E(.74f,.98f));
            var center=Vector3.Lerp(face,mid,widen*(1-recoil*.92f));
            center+=up*(.43f*E(2.06f,2.39f));
            center=Vector3.Lerp(center,hole+up*.29f,E(2.76f,3.18f));
            Focus=face;
            float shock=1-E(.065f,.37f)+.77f*E(.475f,.515f)*(1-E(.55f,.79f));
            var aim=Quaternion.LookRotation(center-eye)*Quaternion.Euler(1.65f*shock*Cos(82*t),2*shock*Sin(67*t),
                5*shock*Sin(53*t-.5f)+2*scream*Sin(t*43)+6*jolt*Cos(57*t));
            cam.transform.SetPositionAndRotation(eye,aim);
            lamp.transform.SetPositionAndRotation(eye,aim);
            cam.fieldOfView=Lerp(32,56,widen)+6*jolt-6*E(2.2f,2.7f)+(lens-50)*follow;
            lamp.intensity=Lerp(.215f,power,widen);
            // The light falls off inside the unlit shaft before the rig is removed.
            if(t>2.92f)lamp.range=Lerp(range,3.44f,E(2.92f,3.25f));
        }

        void ClimbSilk(float t,Vector3 face,float step,float press){
            float E(float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
            float reach=E(2.04f,2.31f);
            var line=anchor-axis*.085f-side*.048f;
            // The two shorter hind pairs brace against a second strand behind the abdomen.
            var rear=line+axis*.54f;
            cable.Begin();
            var tint=new Color(.64f,.70f,.68f,.84f*(1-E(3.02f,3.27f)));
            var chest=skull.parent.parent;
            var top=line+up*4.4f;
            var bottom=Vector3.Lerp(chest.position,line+up*(face.y-line.y+.11f),reach);
            cable.Line(top,bottom,.014f,tint);
            for(int i=-1;i<=1;i+=2){
                var wisp=side*(.011f*i);
                cable.Thread(top+wisp*3,bottom+wisp,.023f,.004f,tint);
            }
            var knot=rear+up*(face.y-rear.y+.91f);
            var backTint=tint;
            backTint.a*=E(1.98f,2.24f);
            cable.Line(rear+up*4.4f,knot,.011f,backTint);
            cable.Line(knot,chest.parent.position,.009f,backTint);

            for(int i=0;i<limbs.Length;i++){
                int pair=i/2;
                int sign=(i&1)==0?-1:1;
                bool hand=pair==0;
                var strand=pair<3?line:rear;
                // A planted grip stays in world space as the body rises. Only the
                // returning limb opens out to pass its partner and catch higher up.
                float phase=Repeat(step+(sign>0?1:0)+pair*.57f,2);
                float release=Max(0,phase-1);
                float open=Sin(PI*release);
                float baseHeight=pair switch {0=>.27f,1=>1.09f,2=>1.57f,3=>1.156f,_=>1.67f};
                float height=baseHeight+Stride*(1-phase+2*SmoothStep(0,1,release));
                var outward=side*sign;
                var grip=strand+up*(face.y-strand.y+height)+outward*(.012f+.121f*open);
                var tip=tips[i];
                var dir=(-outward*(hand?.78f:.64f)-axis*(hand?.64f:.75f)+up*(hand?.32f:.48f)).normalized;
                var rotation=hand?Quaternion.LookRotation(Vector3.Cross(dir,up)*sign,-dir):
                    Quaternion.FromToRotation(actor.rotation*Vector3.down,dir)*actor.rotation;
                if(hand)skin.SetBlendShapeWeight(firstGrip+i,100*reach*(1-.77f*open));
                // Tip bones pivot at the wrist/ankle. Offset to the grasping surface
                // in the imported mesh, including its asymmetric hand lengths.
                var pad=pair switch {
                    0=>sign<0?new Vector3(.017f,-.145f,.052f):new Vector3(-.018f,-.11f,.052f),
                    1=>new Vector3(0,-.108f,.077f),
                    2=>new Vector3(.016f,-.081f,.014f),
                    _=>new Vector3(.016f,-.096f,-.023f)
                };
                var target=grip-rotation*(pad*actor.localScale.x);
                var pole=outward+axis*(pair<2?.32f:.56f)-up*(hand?.46f:.65f);
                float weight=hand?reach:E(1.95f+.035f*pair,2.25f+.024f*pair);
                if(hand){
                    var palm=start+axis*.055f+up*(1.30f+.07f*sign)+side*.21f*sign;
                    target=Vector3.Lerp(palm,target,reach);
                    pole=Vector3.Lerp(outward+axis*.45f,pole,reach);
                }
                if(weight<=0&&(!hand||press<=0))continue;
                limbs[i].Reach(actor,actor.InverseTransformPoint(target),actor.InverseTransformDirection(pole),
                    hand?Max(press,weight):weight);
                tip.rotation=Quaternion.Slerp(tip.rotation,rotation,weight);
            }
            cable.Submit();
        }

        public void Dispose(){
            cable.Dispose();
            Object.Destroy(webRoot.gameObject);
            Object.Destroy(silk);
            Object.Destroy(teeth);
            Object.Destroy(mask);
        }
    }
}
