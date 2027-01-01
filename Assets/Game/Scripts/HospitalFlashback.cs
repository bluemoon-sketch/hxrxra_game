using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        public bool InFlashback {get; private set;}
        float blackout,cardAlpha;
        string timeCard;
        [System.NonSerialized] GUIStyle cardStyle;
        Transform bedroom;
        FlashbackRoom room;
        internal bool InBedroom=>room!=null;
        FlashbackPhone mobile;
        PromptAction? roomPrompt;
        AudioSource mobileAudio;

        void DrawFlashback(){
            if(blackout>0){
                GUI.color=new Color(0,0,0,blackout);
                GUI.DrawTexture(uiBounds,Texture2D.whiteTexture);
                if(cardAlpha>0){
                    cardStyle??=new GUIStyle(style){font=DisplayFont,fontSize=43,alignment=TextAnchor.MiddleCenter};
                    GUI.color=new Color(.99f,.96f,.89f,cardAlpha);
                    HospitalHud.Label(uiBounds,timeCard,cardStyle);
                }
                GUI.color=Color.white;
            }else if(choosingOutfit){
                DrawWardrobe();
            }else if(exploring){
                DrawSelectionOutline();
                player.DrawToolbelt(style,uiBounds);
                DrawAcquisition();
                if(roomPrompt.HasValue){
                    DrawAimDot();
                    KeyPrompt(roomPrompt.Value);
                }
            }
        }
        static IEnumerator Shot(float seconds,System.Action<float> pose){
            for(float t=0;t<seconds;t+=Time.deltaTime){
                pose(t/seconds);
                yield return null;
            }
            pose(1);
        }
        IEnumerator Caption(string text){
            timeCard=text;
            yield return Shot(2.45f,u=>cardAlpha=Mathf.SmoothStep(0,1,u*5)*Mathf.SmoothStep(0,1,(1-u)*4));
        }
        void RoomSound(string path,float gain){
            var clip=Resources.Load<AudioClip>(path);
            if(clip)mobileAudio.PlayOneShot(clip,gain);
        }
        IEnumerator Flashback(){
            InFlashback=true;
            var body=player.transform;
            var stand=body.position;
            var facing=body.rotation;
            int carried=player.Tool;
            var view=player.view;
            float fov=view.fieldOfView;
            var oldAmbient=RenderSettings.ambientLight;
            float rainVolume=weather.volume;
            float thunderVolume=detail.volume;
            yield return Shot(.7f,u=>{
                blackout=Mathf.SmoothStep(0,1,u);
                weather.volume=rainVolume*(1-blackout);
                detail.volume=thunderVolume*(1-blackout);
            });
            detail.Stop();
            player.flashlight.enabled=false;
            yield return Caption("2시간 전");

            // Keep the hospital scene and its progress intact while the same rig visits the flat.
            bedroom=new GameObject("호로라의 방").transform;
            bedroom.position=new Vector3(150,0,0);
            room=new FlashbackRoom(bedroom,view);
            FlashbackRoom.SetBedroomRenderer(view,true);
            room.LightCharacter(player.visual);
            mobileAudio=bedroom.gameObject.AddGameAudio();
            mobileAudio.spatialBlend=0;
            mobileAudio.playOnAwake=false;
            RenderSettings.fog=false;
            RenderSettings.ambientLight=new Color(.52f,.45f,.45f);
            moon.SetActive(false);
            player.Teleport(bedroom.TransformPoint(.08f,.025f,-.22f));
            StowRoomEquipment();
            cheeseCount=0;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_BaseColor",new Color(.93f,.86f,.89f));
            foreach(var r in player.visual.GetComponentsInChildren<Renderer>())r.SetPropertyBlock(tint);
            PlaceSupplies();
            Physics.SyncTransforms();
            yield return BedroomCall();
            yield return PackForHospital();
            yield return LeaveBedroom();

            FlashbackRoom.SetBedroomRenderer(view,false);
            room.RestoreCharacter();
            bedroom.gameObject.SetActive(false);
            Destroy(bedroom.gameObject);
            room=null;
            mobile=null;
            mobileAudio=null;
            player.Teleport(stand);
            body.rotation=facing;
            if(carried!=0)player.ToggleEquipment(carried);
            player.SetRoomTorch(true);
            player.flashlight.enabled=false;
            player.ShowEquipment(false);
            player.SetPlayerVisible(true);
            view.fieldOfView=fov;
            SetAtmosphere(false);
            RenderSettings.ambientLight=oldAmbient;

            var drive=new GameObject("산길").AddComponent<FlashbackDrive>();
            drive.transform.position=new Vector3(310,0,0);
            drive.Prepare(view);
            yield return Shot(FlashbackDrive.Duration,u=>{
                drive.Frame(u*FlashbackDrive.Duration);
                blackout=1-Mathf.SmoothStep(0,1,u*11)*Mathf.SmoothStep(0,1,(1-u)*11);
            });
            drive.Release();
            view.fieldOfView=fov;
            yield return Caption("11:00 PM");

            // Match the first frame of the existing entrance dialogue.
            var eye=stand+new Vector3(.44f,1.44f,-3.05f);
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(new Vector3(stand.x*.65f,1.47f,-.7f)-eye));
            yield return Shot(.85f,u=>{
                blackout=1-Mathf.SmoothStep(0,1,u);
                weather.volume=rainVolume*(1-blackout);
            });
            InFlashback=false;
        }
    }
}
