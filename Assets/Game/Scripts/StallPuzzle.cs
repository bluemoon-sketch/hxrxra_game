using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Each painted number is a position in the blood draw safe combination.
        const string BloodCode="5715";
        AudioClip stallKnock,stallReply;

        void PrepareStallPuzzle(){
            var floor=floors[1].transform;
            var stalls=doors.Where(d=>d&&d.stall&&d.transform.parent==floor&&d.transform.localPosition.x< -8)
                .OrderBy(d=>d.transform.localPosition.x);
            int women=1,men=2;
            foreach(var door in stalls){
                float z=door.transform.localPosition.z;
                if(z<0||z>10)continue;
                bool knock=z>5;
                if(!knock&&men>BloodCode.Length)continue;
                if(knock&&women>BloodCode.Length){
                    // The fallen panel stays wedged behind the original blocked threshold.
                    door.Braced=true;
                    var block=door.gameObject.AddComponent<BoxCollider>();
                    block.center=Vector3.up*.78f;
                    block.size=new Vector3(door.span,1.82f,.10f);
                    var leaf=door.hinges[0];
                    leaf.localPosition+=new Vector3(.025f,-.13f,.06f);
                    leaf.localRotation=Quaternion.Euler(21,-4,3);
                    foreach(bool upper in new[]{false,true}){
                        var plank=Instantiate(Resources.Load<GameObject>("Dispensary/Plank"+(upper?"A":"B")),door.transform,false).transform;
                        plank.localPosition=new Vector3(0,upper?1.04f:.68f,-.065f);
                        plank.localRotation=Quaternion.Euler(0,180,upper?12:-17);
                        plank.localScale=new Vector3(.54f,.77f,1);
                    }
                    continue;
                }
                int n=door.StallNumber=knock?women:men;
                PaintStallNumber(door);
                if(knock)women+=2;
                else{
                    PlaceStallPatient(door,n==2);
                    men+=2;
                }
            }
            stallKnock=Resources.Load<AudioClip>("WardAudio/StallKnock");
            stallReply=Resources.Load<AudioClip>("WardAudio/StallReply");
        }

        static void PaintStallNumber(HospitalDoor door){
            if(door.StallNumber is 1 or 3){
                var leaf=door.hinges[0].GetComponentInChildren<MeshRenderer>(true);
                var paint=new MaterialPropertyBlock();
                leaf.GetPropertyBlock(paint);
                paint.SetTexture("_StallPaint",Resources.Load<Texture2D>("WardClutter/StallPaint"+door.StallNumber));
                // Keep the brush strokes in the moving leaf's local frame, including the knock.
                var tilt=Quaternion.Euler(0,0,-3);
                var stamp=Matrix4x4.TRS(new Vector3(.26f,1.66f,0),tilt,Vector3.one*.226f);
                paint.SetMatrix("_LeafToPaint",stamp.inverse*door.transform.worldToLocalMatrix*leaf.localToWorldMatrix);
                paint.SetFloat("_PaintedStall",1);
                leaf.SetPropertyBlock(paint);
                return;
            }
            var canvas=new GameObject("Cubicle number",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            var panel=(RectTransform)canvas.transform;
            panel.SetParent(door.transform,false);
            panel.localPosition=new Vector3(.26f,1.66f,-.036f);
            panel.localRotation=Quaternion.Euler(0,0,door.StallNumber%2==0?2:-3);
            panel.localScale=Vector3.one*.002f;
            panel.sizeDelta=new Vector2(160,180);
            var label=new GameObject("Paint",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(panel,false);
            label.rectTransform.sizeDelta=panel.sizeDelta;
            label.font=GameFonts.Current;
            label.fontSize=110;
            label.fontStyle=FontStyle.Bold;
            label.alignment=TextAnchor.MiddleCenter;
            label.color=new Color(.82f,.72f,.58f,.78f);
            label.text=door.StallNumber.ToString();
            label.raycastTarget=false;
        }

        void PlaceStallPatient(HospitalDoor door,bool first){
            var patient=Instantiate(Resources.Load<GameObject>("LandingPatients/"+(first?"Jaw":"Ribs")),door.transform,false);
            patient.transform.localPosition=new Vector3(0,-door.transform.localPosition.y,first?.46f:.49f);
            var skin=patient.GetComponent<SkinnedMeshRenderer>();
            var band=sceneAssets.Own(new Material(Resources.Load<Shader>("PatientBand")));
            band.SetTexture("_Print",Resources.Load<Texture2D>("WardClutter/PatientBand"+BloodCode[door.StallNumber-1]));
            // Project the worn ID strip onto the patient's actual ankle, including the back.
            band.SetVector("_Ankle",patient.transform.TransformPoint(first?new Vector3(-.219f,.107f,0):new Vector3(.201f,.108f,0)));
            skin.sharedMaterials=skin.sharedMaterials.Append(band).ToArray();
        }

        IEnumerator InspectStall(HospitalDoor door){
            InSequence=true;
            player.ShowEquipment(false);
            var hinge=door.hinges[0];
            var rest=hinge.localRotation;
            try{
                if(door.StallNumber%2==0){
                    yield return LookUnderStall(door);
                    yield break;
                }
                yield return KnockTwice();
                yield return new WaitForSeconds(.795f);
                int count=BloodCode[door.StallNumber-1]-'0';
                for(int i=0;i<count;i++){
                    cues.PlayOneShot(stallReply,1.4f);
                    // Let the final knock ring out before returning control.
                    float duration=count==5 && i<count-1 ? .30f : .44f;
                    for(float t=0;t<duration;t+=Time.deltaTime){
                        float kick=Mathf.Sin(54*t)*Mathf.Exp(-18*t);
                        hinge.localRotation=rest*Quaternion.Euler(0,kick*.95f,0);
                        yield return null;
                    }
                }
            }finally{
                hinge.localRotation=rest;
                player.UpdateGait(0,false);
                player.ShowEquipment(true);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }

        IEnumerator KnockTwice(){
            const float contact=.23f, gap=.29f;
            player.Animate("Interact",.06f);
            var reach=player.animationPlayer["Interact"];
            float speed=reach.speed;
            try{
                // Retrace just the reach so the hand pulls back between impacts.
                reach.speed=0;
                for(float t=0;t<contact;t+=Time.deltaTime){
                    reach.time=t;
                    yield return null;
                }
                reach.time=contact;
                cues.PlayOneShot(stallKnock,1.4f);
                for(float t=0;t<gap;t+=Time.deltaTime){
                    reach.time=contact-.125f*Mathf.Sin(Mathf.PI*t/gap);
                    yield return null;
                }
                reach.time=contact;
                cues.PlayOneShot(stallKnock,1.4f);
                yield return null;
            }finally{
                reach.speed=speed;
            }
        }

        IEnumerator LookUnderStall(HospitalDoor door){
            var cam=player.view;
            var lamp=player.flashlight;
            var start=cam.transform.position;
            var facing=cam.transform.rotation;
            float fov=cam.fieldOfView,beam=lamp.intensity,cone=lamp.spotAngle,inner=lamp.innerSpotAngle;
            var frame=door.transform;
            var eye=frame.TransformPoint(0,-.083f,-.38f);
            var target=frame.TransformPoint(0,-.078f,.38f);
            void Bend(float u){
                var pos=Vector3.Lerp(start,eye,u);
                var rot=Quaternion.Slerp(facing,Quaternion.LookRotation(target-pos),Mathf.Clamp01(u*2));
                cam.transform.SetPositionAndRotation(pos,rot);
                cam.fieldOfView=Mathf.Lerp(fov,27,u);
                lamp.transform.SetPositionAndRotation(pos,rot);
                lamp.intensity=Mathf.Lerp(beam,.96f,u);
            }
            player.SetPlayerVisible(false);
            lamp.enabled=true;lamp.spotAngle=74;lamp.innerSpotAngle=46;
            try{
                for(float t=0;t<.76f;t+=Time.deltaTime){
                    Bend(Mathf.SmoothStep(0,1,t/.76f));
                    yield return null;
                }
                Bend(1);
                for(float t=0;t<4;t+=Time.deltaTime){
                    yield return null;
                    if(!paused&&Keyboard.current!=null&&(Down(Key.E)||BackPressed(Keyboard.current)))break;
                }
                for(float t=0;t<.43f;t+=Time.deltaTime){
                    Bend(Mathf.SmoothStep(1,0,t/.43f));
                    yield return null;
                }
            }finally{
                cam.fieldOfView=fov;
                lamp.intensity=beam;lamp.spotAngle=cone;lamp.innerSpotAngle=inner;lamp.enabled=player.lightOn;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
            }
        }
    }
}
