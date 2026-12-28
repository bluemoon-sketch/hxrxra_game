using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        static readonly Vector3 treatmentStand=new(-6.24f,.016f,3.24f);

        void SealTreatmentDoor(bool torn){
            treatmentDoor.Swing(0,-1);
            treatmentDoor.Braced=true;
            SetTreatmentSeam(torn?1:0,0);
        }

        // The top inner corners part as the upper hinge pulls away. The carts hold the feet.
        void SetTreatmentSeam(float damage,float impulse){
            var hinges=treatmentDoor.hinges;
            hinges[0].localRotation=Quaternion.Euler(-.72f*damage-1.36f*impulse,
                2.1f*damage+3.2f*impulse,.86f*damage+.38f*impulse);
            hinges[1].localRotation=Quaternion.Euler(-.24f*damage-.8f*impulse,
                -1.04f*damage-2.24f*impulse,-.34f*damage-.24f*impulse);
        }

        IEnumerator BlockTreatmentExit(Vector3 sill){
            var body=player.transform;
            var pose=barricade=new BarricadePose(player);
            var origin=body.position;
            var turn=body.rotation;
            var approach=hallHamper.position+new Vector3(.71f,.016f,0);
            player.Animate("Walk",.08f);
            yield return Shot(.84f,u=>{
                pose.look=-48*Sin(PI*u);
                body.SetPositionAndRotation(Vector3.Lerp(origin,approach,Soft((u-.2f)/.8f)),
                    Quaternion.Slerp(turn,Quaternion.Euler(0,-90,0),Soft(u/.68f)));
                var gaze=Vector3.Lerp(origin,hallHamper.position,Soft(u));
                FilmShot(new(-5.07f,1.57f,5.38f),gaze+Vector3.up,61);
            });
            pose.look=0;
            yield return ShiftTreatmentCart(0);
            yield return ShiftTreatmentCart(1);
            SealTreatmentDoor(false);
            var back=body.position;
            player.Animate("Walk",.07f);
            player.animationPlayer["Walk"].speed=-1.36f;
            FilmSound("Foley/ScopeDoctorPounds",.75f);
            bool again=false,tear=false,stop=false;
            float Pulse(float dt)=>dt<0?0:Sin(46*dt)*Exp(-10*dt);
            yield return Shot(3.22f,u=>{
                float t=u*3.22f;
                if(!again&&t>=1.81f){
                    again=true;
                    FilmSound("Foley/ScopeDoctorPounds",.85f);
                }
                if(!tear&&t>=2.34f){
                    tear=true;
                    FilmSound("Foley/WardenDoorJam",.52f);
                    FilmSound("Foley/ClangB",.33f);
                }
                float beat=again?t-1.81f:t;
                float shock=Pulse(beat-.10f)+.86f*Pulse(beat-.53f)+1.20f*Pulse(beat-1.01f);
                float torn=.37f*Soft((t-2.34f)/.09f)+.63f*Soft((t-2.82f)/.1f);
                SetTreatmentSeam(torn,shock);
                RattleTreatmentProps(shock);
                body.position=Vector3.Lerp(back,treatmentStand,Soft((t-.10f)/.53f));
                if(t>.63f&&!stop){
                    stop=true;
                    player.Animate("Idle",.13f);
                }
                pose.nod=-12*Abs(shock)-7*Soft(t);
                if(t<1.64f)
                    FilmShot(sill+new Vector3(-2.73f,1.61f,-1.21f),sill+Vector3.up*1.08f,54-5*u,.91f*shock);
                else{
                    float push=Soft((t-1.64f)/1.40f);
                    FilmShot(sill+new Vector3(-1.53f+.47f*push,1.42f,.14f),sill+Vector3.up*(1.45f+.19f*push),
                        44-6*push,1.02f*shock);
                }
            });
            SetTreatmentSeam(1,0);
            RattleTreatmentProps(0);
            Physics.SyncTransforms();
            var eye=sill+new Vector3(-.86f,1.5f,-1.25f);
            var face=treatmentStand+Vector3.up*1.28f;
            FilmShot(eye,face,46);
            opening.Begin(player,ArrivalDialogue.Scene.TreatmentSealed);
            while(opening.BlocksInput){
                pose.nod=Lerp(pose.nod,opening.Line==1?16:-4,Time.deltaTime*5);
                pose.look=Lerp(pose.look,opening.Line==2?-21:3,Time.deltaTime*5);
                yield return null;
            }
        }

        IEnumerator ShiftTreatmentCart(int index){
            var body=player.transform;
            var pose=barricade;
            var cart=pose.unit=TreatmentProp(index);
            float reach=index==0?.71f:.68f;
            var facing=Quaternion.Euler(0,-90,0);
            var start=cart.position;
            player.Animate("Idle",.08f);
            body.SetPositionAndRotation(start+new Vector3(reach,.016f,0),facing);
            yield return Shot(.27f,u=>{
                pose.weight=Soft(u);
                FilmShot(start+new Vector3(.88f,1.22f,-1.15f),start+new Vector3(.35f,.84f,0),41);
            });
            FilmSound("Foley/ScopeDrawerBrace",.52f);
            player.Animate("Walk",.08f);
            player.animationPlayer["Walk"].speed=-1.23f;
            yield return Shot(.63f,u=>{
                MoveTreatmentProp(index,.32f*u);
                body.position=cart.position+new Vector3(reach,.016f,0);
                pose.drive=.18f*Sin(PI*u);
                FilmShot(start+new Vector3(1.85f,1.47f,-1.73f),cart.position+new Vector3(.31f,.89f,0),56);
            });
            // Cut on the rolling cart as Horora changes sides to push.
            player.Animate("Walk",.07f);
            player.animationPlayer["Walk"].speed=1.45f;
            FilmSound("Foley/ScopeCabinetBrace",.47f);
            bool hit=false;
            yield return Shot(.84f,u=>{
                float push=Clamp01(u/.76f);
                MoveTreatmentProp(index,.54f+.46f*push);
                body.SetPositionAndRotation(cart.position+new Vector3(-reach,.016f,0),Quaternion.Euler(0,90,0));
                pose.drive=.58f+.42f*push;
                pose.weight=1-Soft((u-.82f)/.18f);
                if(!hit&&push>=1){
                    hit=true;
                    FilmSound(index==0?"Foley/WallHitB":"Foley/WallHitA",.59f);
                    player.Animate("Idle",.08f);
                }
                var eye=new Vector3(-6.48f,1.49f,index==0?.74f:5.28f);
                FilmShot(eye,cart.position+new Vector3(-.19f,.93f,0),54,.65f*Sin(PI*Soft((u-.76f)/.24f)));
            });
            pose.unit=null;
            pose.weight=pose.drive=0;
        }
    }
}
