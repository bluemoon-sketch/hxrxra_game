using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Keep the photograph with this save, without changing the respawn point.
        Texture2D symbolsPhoto;
        bool photoOpen;
        float photoZoom;
        Vector2 photoPan;

        HospitalDoor medicineDoor;
        Transform drawingFrame;
        Texture2D childDrawingArt;
        Texture2D ChildDrawing=>WardArt(ref childDrawingArt,"ChildCheckup");
        const string drawingTitle="아이의 그림";

        IEnumerator RevealChildDrawing(){
            while(opening.Active)yield return null;
            // Snap shut off camera, bypassing the normal door animation and its audio.
            medicineDoor.Swing(0,1);
            HangChildDrawing();
        }

        void HangChildDrawing(){
            if(drawingFrame||progress.childDrawing)return;
            drawingFrame=PlaceSheet(medicineDoor.hinges[0],"Child's drawing",ChildDrawing,0);
            drawingFrame.localPosition=new Vector3(.354f,1.29f,.038f);
            drawingFrame.localRotation=Quaternion.Euler(0,180,0);
            drawingFrame.localScale=new Vector3(.63f/.084f,.42f/.126f,1);
        }

        void CollectChildDrawing(){
            if(progress.childDrawing)return;
            progress.childDrawing=true;
            drawingFrame.gameObject.SetActive(false);
            ClearMannequinPassage();
            MarkProgressChanged();
            NotifyAcquisition(drawingTitle,ChildDrawing,new Rect(0,0,1,1));
            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/ChildLaughD"),.78f);
            StartCoroutine(HearDrawingMelody());
        }

        IEnumerator HearDrawingMelody(){
            // Count only walking time beyond the internal medicine threshold.
            float walked=0;
            var previous=player.transform.position;
            while(walked<.5f){
                yield return null;
                if(level!=1||pediatricScare!=PediatricStage.Fresh)yield break;
                var here=player.transform.position;
                var travel=Vector3.ProjectOnPlane(here-previous,Vector3.up);
                previous=here;
                if(here.z>=medicineDoor.transform.position.z){walked=0;continue;}
                if(BlockInput||travel.magnitude<=.12f*Time.deltaTime)continue;
                walked+=Time.deltaTime;
            }
            ResumePediatricMusic();
        }

        void ResumePediatricMusic(){
            if(level!=1||!musicBox||!musicBox.isActiveAndEnabled)return;
            if(pediatricScare==PediatricStage.Wound&&!musicBox.Winding)musicBox.WindUp();
            else if(pediatricScare==PediatricStage.Fresh&&progress.childDrawing)musicBox.PlayFromHall();
        }

        void RestoreGallery(bool load,bool seedSymbols){
            if(!seedSymbols&&!load)return;
            // The F2 preset always starts with its own clean capture.
            var jpg=seedSymbols?Resources.Load<TextAsset>("ScopeSymbols.jpg").bytes:saveStore.ReadPhoto(progress);
            if(jpg==null||jpg.Length==0)return;
            var photo=new Texture2D(2,2,TextureFormat.RGB24,false);
            if(!photo.LoadImage(jpg,true)){Destroy(photo);return;}
            symbolsPhoto=sceneAssets.Own(photo);
            if(seedSymbols)progress.pendingPhoto=jpg;
        }

        void StorePhoto(Texture2D photo,System.Threading.Tasks.Task<byte[]> encoding,RenderTexture frame){
            symbolsPhoto=photo;
            if(!ReadControls)return;
            byte[] jpg=null;
            try{jpg=encoding.GetAwaiter().GetResult();}
            catch(System.Exception e){Debug.LogWarning("Photo encoding failed, retrying: "+e.Message);}
            if(jpg==null||jpg.Length==0){
                // The viewfinder still holds the exact frame, even if encoding failed.
                var retry=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);
                try{
                    ReadPhotoPixels(frame,retry);
                    jpg=retry.EncodeToJPG(94);
                }finally{Destroy(retry);}
            }
            progress.pendingPhoto=jpg;
            MarkProgressChanged();
        }

        int PhotoCount=>(progress.childDrawing?1:0)+(symbolsPhoto?1:0)+(records.Contains(RecordId.GuardPhoto)?1:0);
        Texture2D Photo(int index){
            if(progress.childDrawing&&index--==0)return ChildDrawing;
            return index==0&&symbolsPhoto?symbolsPhoto:localizedPrint.Read(rosterArt);
        }

        void ViewPhoto(int index){
            selectedItem=index;
            photoOpen=true;
            photoZoom=1;
            photoPan=Vector2.zero;
        }

        void HandleGallery(Keyboard k){
            int count=PhotoCount;
            int dx=k.leftArrowKey.wasPressedThisFrame?-1:k.rightArrowKey.wasPressedThisFrame?1:0;
            if(!photoOpen&&dx<0&&selectedItem==0){SelectInventoryTab(InventoryTab.Keys);return;}
            if(count==0)return;
            if(dx!=0){
                int index=Mathf.Clamp(selectedItem+dx,0,count-1);
                if(index!=selectedItem){
                    if(photoOpen)ViewPhoto(index);
                    else selectedItem=index;
                }
            }
            if(photoOpen){
                if(k.equalsKey.wasPressedThisFrame||k.numpadPlusKey.wasPressedThisFrame)ZoomPhoto(photoZoom*1.5f,Vector2.zero);
                if(k.minusKey.wasPressedThisFrame||k.numpadMinusKey.wasPressedThisFrame)ZoomPhoto(photoZoom/1.5f,Vector2.zero);
            }
            if(k.eKey.wasPressedThisFrame||Down(Key.E)||k.enterKey.wasPressedThisFrame){
                if(photoOpen)photoOpen=false;
                else ViewPhoto(selectedItem);
            }
        }

        void DrawGallery(){
            int count=PhotoCount;
            if(count==0){
                DrawEmptyInventory("사진 없음");
                return;
            }
            var mouse=Event.current.mousePosition;
            bool moved=mouse!=inventoryPointer;
            inventoryPointer=mouse;
            for(int i=0;i<count;i++){
                var tile=new Rect(89+i%4*278,189+i/4*190,264,176);
                if(moved&&tile.Contains(mouse))selectedItem=i;
                bool selected=i==selectedItem;
                if(selected)SafeRect(new Rect(tile.x-3,tile.y-3,270,182),rose);
                GUI.DrawTexture(tile,Photo(i),ScaleMode.ScaleAndCrop);
                if(GUI.Button(tile,GUIContent.none,GUIStyle.none))ViewPhoto(i);
            }
            if(DrawActionButton(GameText.Get("ui.details")))ViewPhoto(selectedItem);
        }

        void ZoomPhoto(float value,Vector2 focus){
            float zoom=Mathf.Clamp(value,1,4);
            photoPan=focus+(photoPan-focus)*(zoom/photoZoom);
            photoZoom=zoom;
        }

        void DrawPhoto(){
            PreparePauseArt();
            DrawHospitalBackdrop();
            SafeRect(uiBounds,new Color(.006f,.011f,.018f,.48f));
            float left=uiBounds.xMin+38,right=uiBounds.xMax-38,top=uiBounds.yMin+32;
            float bottom=uiBounds.yMax-37;
            var e=Event.current;
            var mouse=e.mousePosition;
            if(!hospitalMark)hospitalMark=Resources.Load<Texture2D>("HospitalMark");
            GUI.DrawTexture(new Rect(left,top-17,34,34),hospitalMark);
            float extra=GameText.Language==0?0:60;
            OptionText(new Rect(left+47,top-20,85+extra,40),GameText.Get("ui.gallery"),pauseLabel,Color.white);
            SafeRect(new Rect(left+132+extra,top-10,1,20),silverRule);
            var photo=Photo(selectedItem);
            var label=photo==childDrawingArt?drawingTitle:photo==symbolsPhoto?"벽에 남은 문양":GameText.Language==0?"경비실 당직표":GameText.Get("record.guard.title");
            OptionText(new Rect(left+152+extra,top-20,360,40),label,controlLabel,quietText);
            float closeWidth=GameText.Language==0?113:194;
            var exit=new Rect(right-closeWidth,top-23,closeWidth,46);
            DrawEscapeKey(new Rect(exit.x,top-18,60,36));
            OptionText(new Rect(exit.x+73,top-20,closeWidth-63,40),GameText.Get("ui.close"),optionLabel,exit.Contains(mouse)?rose:Color.white);
            if(GUI.Button(exit,GUIContent.none,GUIStyle.none))photoOpen=false;

            var frame=Rect.MinMaxRect(left,top+40,right,bottom-51);
            var size=new Vector2(photo.width,photo.height);
            size*=Mathf.Min(frame.width/size.x,frame.height/size.y);
            Rect VisibleArea()=>new Rect(Vector2.zero,Vector2.Min(frame.size,size*photoZoom)){center=frame.center};
            if(GUIUtility.hotControl==0&&VisibleArea().Contains(mouse)){
                var offset=mouse-frame.center;
                if(e.type==EventType.ScrollWheel){
                    ZoomPhoto(photoZoom*Mathf.Pow(1.1f,-e.delta.y),offset);
                    e.Use();
                }else if(e.type==EventType.MouseDown&&e.button==0&&e.clickCount==2){
                    ZoomPhoto(photoZoom>1?1:2,offset);
                    e.Use();
                }else if(e.type==EventType.MouseDrag&&e.button==0){
                    photoPan+=e.delta;
                    e.Use();
                }
            }

            // Keep the framing marks on the actual edge of the photo at every zoom level.
            var visible=VisibleArea();
            var scaled=size*photoZoom;
            var maxPan=(scaled-visible.size)*.5f;
            photoPan=Vector2.Min(maxPan,Vector2.Max(-maxPan,photoPan));
            var uv=new Rect((maxPan.x-photoPan.x)/scaled.x,(maxPan.y+photoPan.y)/scaled.y,
                visible.width/scaled.x,visible.height/scaled.y);
            SafeRect(new Rect(visible.x-5,visible.y-2,visible.width+10,visible.height+11),new Color(0,0,0,.5f));
            SafeRect(new Rect(visible.x-2,visible.y-2,visible.width+4,visible.height+4),silverRule);
            GUI.DrawTextureWithTexCoords(visible,photo,uv);
            PhotoCorners(visible,7,22,rose);

            SafeRect(new Rect(uiBounds.xMin,bottom-36,uiBounds.width,73),new Color(.005f,.012f,.02f,.6f));
            SafeRect(new Rect(left,bottom-36,right-left,1),silverRule);
            DrawPhotoNavigation(left,bottom);
            DrawPhotoZoom(right,bottom);
        }

        static void PhotoCorners(Rect r,float gap,float length,Color ink){
            for(int i=0;i<4;i++){
                bool left=i%2==0,top=i<2;
                float x=left?r.xMin-gap:r.xMax+gap-2;
                float y=top?r.yMin-gap:r.yMax+gap-2;
                SafeRect(new Rect(left?x:x+2-length,y,length,2),ink);
                SafeRect(new Rect(x,top?y:y+2-length,2,length),ink);
            }
        }

        void DrawPhotoNavigation(float left,float y){
            int count=PhotoCount;
            var mouse=Event.current.mousePosition;
            void Arrow(float x,int step){
                var area=new Rect(x-6,y-23,46,46);
                int next=selectedItem+step;
                bool available=next>=0&&next<count;
                DrawControlKey(x+34,y,step<0?"←":"→");
                if(!available)SafeRect(new Rect(x,y-16,34,32),new Color(.025f,.04f,.055f,.7f));
                else{
                    if(area.Contains(mouse))SafeRect(new Rect(x,y+20,34,2),rose);
                    if(GUI.Button(area,GUIContent.none,GUIStyle.none))ViewPhoto(next);
                }
            }
            if(count>1){
                Arrow(left,-1);
                Arrow(left+146,1);
            }
            float start=count>1?left+45:left;
            OptionText(new Rect(start,y-20,36,40),(selectedItem+1).ToString("00"),optionValue,rose);
            OptionText(new Rect(start+36,y-20,18,40),"/",optionChoice,quietText);
            OptionText(new Rect(start+54,y-20,36,40),count.ToString("00"),optionChoice,quietText);

            for(int i=0;i<count;i++){
                float x=uiBounds.center.x+(i-(count-1)*.5f)*82;
                var tile=new Rect(x-33,y-22,66,44);
                bool active=i==selectedItem,hover=tile.Contains(mouse);
                var border=new Rect(tile.x-3,tile.y-3,tile.width+6,tile.height+6);
                GUI.DrawTexture(border,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    active?rose:hover?Color.white:silverRule,active?2:1,0);
                GUI.DrawTexture(tile,Photo(i),ScaleMode.ScaleAndCrop);
                if(!active&&!hover)SafeRect(tile,new Color(0,0,0,.35f));
                if(GUI.Button(tile,GUIContent.none,GUIStyle.none)&&!active)ViewPhoto(i);
            }
        }

        void DrawPhotoZoom(float right,float y){
            var mouse=Event.current.mousePosition;
            void Step(float x,bool plus){
                var hit=new Rect(x-21,y-22,42,44);
                bool enabled=plus?photoZoom<4:photoZoom>1;
                var ink=!enabled?new Color(.36f,.42f,.46f):hit.Contains(mouse)?rose:Color.white;
                SafeRect(new Rect(x-9,y-1,18,2),ink);
                if(plus)SafeRect(new Rect(x-1,y-9,2,18),ink);
                if(GUI.Button(hit,GUIContent.none,GUIStyle.none)&&enabled)
                    ZoomPhoto(plus?photoZoom*1.5f:photoZoom/1.5f,Vector2.zero);
            }
            Step(right-372,false);
            Step(right-180,true);
            float start=right-340;
            var slider=new Rect(start-10,y-19,148,38);
            float zoom=GUI.HorizontalSlider(slider,photoZoom,1,4,GUIStyle.none,optionThumb);
            if(zoom!=photoZoom)ZoomPhoto(zoom,Vector2.zero);
            float fill=128*Mathf.InverseLerp(1,4,photoZoom);
            SafeRect(new Rect(start,y-1,128,2),new Color(.29f,.35f,.39f));
            SafeRect(new Rect(start,y-1,fill,2),rose);
            OptionIcon(8,start+fill,y,19,slider.Contains(mouse)?Color.white:rose);
            OptionText(new Rect(right-158,y-20,68,40),Mathf.RoundToInt(photoZoom*100)+"%",optionChoice,Color.white);
            SafeRect(new Rect(right-86,y-11,1,22),silverRule);
            var fit=new Rect(right-76,y-22,80,44);
            var tint=fit.Contains(mouse)?rose:quietText;
            PhotoCorners(new Rect(right-66,y-9,22,18),0,7,tint);
            OptionText(new Rect(right-36,y-20,72,40),GameText.Get("ui.fit"),controlLabel,tint);
            if(GUI.Button(fit,GUIContent.none,GUIStyle.none))ZoomPhoto(1,Vector2.zero);
        }
    }
}
