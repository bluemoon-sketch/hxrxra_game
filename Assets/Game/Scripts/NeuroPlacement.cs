using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string neuroKey=checkpoint+".neurology";
        int neuroSave;
        sealed class Place {
            public readonly Transform root;
            public readonly MeshFilter mesh;
            public readonly Renderer renderer;
            public readonly Vector3[] spots;
            public readonly Quaternion[] turns;
            public readonly string[] labels;
            public readonly string title;
            public readonly int home;
            public int current;
            public Place(Transform obj,string name,int correct,int initial,string names,Vector3 a,Vector3 b,float yawA=0,float yawB=0){
                root=obj;
                title=name;
                mesh=root.GetComponentInChildren<MeshFilter>();
                renderer=mesh.GetComponent<Renderer>();
                labels=names.Split('|');
                home=correct;
                current=initial;
                spots=new Vector3[3];
                turns=new Quaternion[3];
                spots[home]=obj.position;
                turns[home]=obj.rotation;
                spots[(home+1)%3]=a;
                turns[(home+1)%3]=Quaternion.Euler(0,yawA,0)*obj.rotation;
                spots[(home+2)%3]=b;
                turns[(home+2)%3]=Quaternion.Euler(0,yawB,0)*obj.rotation;
            }
            public void Show(int index)=>root.SetPositionAndRotation(spots[index],turns[index]);
        }
        Place[] places;
        Place neuroTarget,neuroPick;
        int preview;
        float savedTorchPower;

        void PreparePlaces(Transform room){
            var parts=room.GetComponentsInChildren<Transform>(true);
            Transform Find(string name)=>parts.First(o=>o.name==name);
            places=new[]{
                new Place(Find("Anatomy"),"인체 모형",1,2,"책상과 휴지통 사이|대기 의자 옆|선풍기 옆",
                    new Vector3(5.79f,0,36.29f),new Vector3(9.90f,0,37.57f),67,-35),
                new Place(Find("SpinalModel"),"척추 모형",2,0,"대기 의자 앞|선풍기와 가림막 사이|사물함 옆",
                    new Vector3(8.24f,0,37.16f),new Vector3(5.14f,0,37.27f)),
                new Place(Find("GuardClock"),"벽시계",0,1,"뇌파계 위|사물함 위|필름 옆",
                    new Vector3(8.85f,2.19f,41.85f),new Vector3(6.54f,2.19f,41.85f)),
                new Place(Find("Waste"),"휴지통",2,0,"서류함 앞|책상 뒤|대기 의자와 책상 사이",
                    new Vector3(7.98f,0,40.53f),new Vector3(9.83f,0,39.95f)),
                new Place(Find("SonoStool"),"회전 의자",1,0,"컴퓨터 뒤|진료 의자 앞|가림막 앞",
                    new Vector3(6.21f,0,37.09f),new Vector3(9.05f,0,40.24f)),
                new Place(Find("VisitorSeat"),"환자 의자",0,0,"책상 가운데|컴퓨터 옆|대기 의자 앞",
                    new Vector3(8.30f,0,39.59f),new Vector3(9.09f,0,37.33f),0,90),
                new Place(Find("FilmBox"),"엑스레이 필름",1,1,"진료 의자 옆 벽|머리 모형 위|검사 장비 위",
                    new Vector3(4.65f,1.52f,38.58f),new Vector3(4.65f,1.52f,40.51f),-90,-90),
                new Place(Find("BrainChart"),"뇌 구조도",2,2,"대기 의자 옆 벽|척추 모형 옆 벽|책상 옆 벽",
                    new Vector3(10.38f,1.98f,36.62f),new Vector3(10.38f,1.98f,40.55f))
            };
            if(neuroSave>0){
                int code=neuroSave-1;
                foreach(var p in places){p.current=code%3;code/=3;}
            }
        }
        void SaveNeuroLayout(){
            // Zero is a fresh room, -1 is cleared. The eight base-3 digits only store the playable layout.
            int code=0;
            for(int i=places.Length-1;i>=0;i--)code=3*code+places[i].current;
            neuroSave=neuroPhase==NeuroPhase.Clear?-1:code+1;
            if(!ReadControls)return;
            PlayerPrefs.SetInt(neuroKey,neuroSave);
            PlayerPrefs.Save();
        }
        void ApplyPlaces(bool original){
            originalView=original;
            foreach(var p in places)p.Show(original?p.home:p.current);
            Physics.SyncTransforms();
            // Leave the aisle clear if a new chair would materialise around the player.
            foreach(var p in places){
                if(p.root.position.y>.1f)continue;
                var point=player.transform.position+Vector3.up*.35f;
                if(p.renderer.bounds.SqrDistance(point)>.29f*.29f)continue;
                var yaw=player.yaw;
                var pitch=player.pitch;
                var facing=player.transform.rotation;
                player.Teleport(new Vector3(7.17f,.02f,38.26f));
                player.yaw=yaw;player.pitch=pitch;
                player.transform.rotation=facing;
                player.PlaceCamera(1);
                break;
            }
        }
        bool SelectNeuroItem(bool use){
            neuroTarget=null;
            if(neuroPhase!=NeuroPhase.Puzzle||level!=1||originalView||!player.lightOn||BlockInput)return false;
            float best=.17f;
            var cam=player.view;
            foreach(var item in places){
                var bounds=item.renderer.bounds;
                var spot=bounds.center;
                if(bounds.SqrDistance(player.transform.position+Vector3.up*1.15f)>4.45f*4.45f)continue;
                var v=cam.WorldToViewportPoint(spot);
                if(v.z<.05f)continue;
                float score=new Vector2((v.x-.5f)*cam.aspect,v.y-.5f).magnitude;
                if(score>=best)continue;
                if(Physics.Linecast(cam.transform.position,spot,out var hit,1,QueryTriggerInteraction.Ignore)
                   &&!hit.transform.IsChildOf(item.root)&&!hit.transform.IsChildOf(player.transform))continue;
                best=score;
                neuroTarget=item;
            }
            if(neuroTarget==null)return false;
            if(use)BeginChoice(neuroTarget);
            return true;
        }
        void BeginChoice(Place item){
            neuroTarget=null;
            neuroPick=item;
            InSequence=true;
            player.Animate("Idle");
            player.SetPlayerVisible(false);
            savedTorchPower=player.flashlight.intensity;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            PreviewSpot(item.current);
        }
        void PreviewSpot(int index){
            preview=(index+3)%3;
            neuroPick.Show(preview);
            var at=neuroPick.renderer.bounds.center;
            var toward=new Vector3(7.18f,at.y,38.38f)-at;
            var eye=at+Vector3.ClampMagnitude(toward,2.31f)+Vector3.up*Mathf.Clamp(1.66f-at.y,-.36f,1.37f);
            if(at.x<6.6f&&at.z<37.67f)eye=new Vector3(7.35f,1.46f,37.32f);
            else if(at.x>9.7f&&at.z>39.6f&&at.z<40.22f)eye=new Vector3(8.22f,1.92f,40.25f);
            else if(toward.magnitude<1.25f)eye=at+new Vector3(.58f,1.37f,-1.12f);
            FrameNeuroShot(eye,Quaternion.LookRotation(at-Vector3.up*.13f-eye));
            player.flashlight.intensity=Mathf.Min(savedTorchPower,1.75f*(eye-at).sqrMagnitude);
        }
        void EndChoice(bool commit){
            if(commit&&neuroPick.current!=preview){
                neuroPick.current=preview;
                if(!places.All(p=>p.current==p.home))SaveNeuroLayout();
                cues.PlayOneShot(Resources.Load<AudioClip>("Foley/StatueTurn"),.43f);
            }
            neuroPick=null;
            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
            player.flashlight.intensity=savedTorchPower;
            player.SetPlayerVisible(true);
            ApplyPlaces(false);
            player.PlaceCamera(1);
            resumeFrame=Time.frameCount;
            if(commit&&places.All(p=>p.current==p.home))StartCoroutine(OpenNeuroDoor());
            else InSequence=false;
        }
        void NeuroChoiceInput(Keyboard k){
            var m=Mouse.current;
            float wheel=m==null?0:m.scroll.ReadValue().y;
            if(k.escapeKey.wasPressedThisFrame||m!=null&&m.rightButton.wasPressedThisFrame)EndChoice(false);
            else if(Down(Key.E)||k.enterKey.wasPressedThisFrame)EndChoice(true);
            else if(k.leftArrowKey.wasPressedThisFrame||Down(Key.A)||wheel>0)PreviewSpot(preview-1);
            else if(k.rightArrowKey.wasPressedThisFrame||Down(Key.D)||wheel<0)PreviewSpot(preview+1);
        }
        void DrawNeuroChoice(){
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)/2,(Screen.height-720*scale)/2,0),Quaternion.identity,Vector3.one*scale);
            GUI.color=GUI.contentColor=Color.white;
            var text=InteractionLabel(21);
            var rose=new Color(1,.65f,.68f);
            SafeRect(new Rect(210,486,860,210),new Color(.015f,.034f,.047f,.94f));
            SafeRect(new Rect(210,486,860,2),rose);
            OptionText(new Rect(210,499,860,39),neuroPick.title,text,Color.white);
            for(int i=0;i<3;i++){
                var box=new Rect(235+i*274,550,262,54);
                SafeRect(box,i==preview?new Color(.24f,.145f,.165f):new Color(.065f,.10f,.12f));
                if(i==preview)SafeRect(new Rect(box.x,box.yMax-3,box.width,3),rose);
                OptionText(box,neuroPick.labels[i],text,i==preview?rose:Color.white);
                if(GUI.Button(box,GUIContent.none,GUIStyle.none))PreviewSpot(i);
            }
            OptionText(new Rect(255,622,137,42),$"◀   {Binding(Key.A)}  /  {Binding(Key.D)}   ▶",InteractionLabel(16),Color.white);
            var cancel=new Rect(899,622,137,42);
            OptionText(cancel,"ESC   취소",InteractionLabel(17),Color.white);
            if(GUI.Button(cancel,GUIContent.none,GUIStyle.none))EndChoice(false);
            else if(DrawActionButton("이동한다"))EndChoice(true);
        }
    }
}
