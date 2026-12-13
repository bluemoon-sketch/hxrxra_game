using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Save stable IDs in discovery order, independently of puzzle completion.
        enum RecordId { Letter, Reagents, Study, Appeal }
        const string recordsKey=checkpoint+".records";
        readonly List<RecordId> records=new();
        bool recordsTab,recordLetterOpen;
        int selectedRecord;
        float recordScroll;
        const int visibleRecords=7;
        const float recordHeight=58;
        [System.NonSerialized] GUIStyle recordLabel;

        void SaveRecords()=>PlayerPrefs.SetString(recordsKey,string.Join(",",records));

        void RegisterRecord(RecordId id){
            if(records.Contains(id))return;
            records.Add(id);
            if(!ReadControls)return;
            SaveRecords();
            PlayerPrefs.Save();
        }

        void RestoreRecords(bool load){
            records.Clear();
            if(!load)return;
            foreach(string token in PlayerPrefs.GetString(recordsKey,"").Split(',')){
                if(System.Enum.TryParse(token,out RecordId id)&&System.Enum.IsDefined(typeof(RecordId),id)&&!records.Contains(id))
                    records.Add(id);
            }
            // Older saves only tracked the sheets that were read to the end.
            if(lab.Marked(0)&&!records.Contains(RecordId.Reagents))records.Add(RecordId.Reagents);
            if(lab.Marked(1)&&!records.Contains(RecordId.Study))records.Add(RecordId.Study);
        }

        static string RecordName(RecordId id)=>id switch{
            RecordId.Letter=>"박정호의 편지",
            RecordId.Reagents=>labTitles[0],
            RecordId.Study=>labTitles[1],
            RecordId.Appeal=>"서종현의 이메일 사본",
            _=>throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        void OpenRecord(){
            if(records.Count==0)return;
            var id=records[selectedRecord];
            if(id==RecordId.Letter)recordLetterOpen=true;
            else if(id==RecordId.Appeal)appealOpen=true;
            else ReadLabSheet(id==RecordId.Reagents?0:1);
        }

        void HandleRecords(Keyboard k){
            if(k.leftArrowKey.wasPressedThisFrame){recordsTab=false;return;}
            if(records.Count==0)return;
            int index=selectedRecord;
            if(k.upArrowKey.wasPressedThisFrame)index--;
            if(k.downArrowKey.wasPressedThisFrame)index++;
            if(k.pageUpKey.wasPressedThisFrame)index-=visibleRecords;
            if(k.pageDownKey.wasPressedThisFrame)index+=visibleRecords;
            if(k.homeKey.wasPressedThisFrame)index=0;
            if(k.endKey.wasPressedThisFrame)index=records.Count-1;
            if(index!=selectedRecord){
                selectedRecord=Mathf.Clamp(index,0,records.Count-1);
                recordScroll=Mathf.Clamp(recordScroll,(selectedRecord+1-visibleRecords)*recordHeight,selectedRecord*recordHeight);
            }
            if(k.eKey.wasPressedThisFrame||Down(Key.E))OpenRecord();
        }

        void DrawInventoryTabs(){
            void Tab(float x,float width,string label,bool forRecords){
                var rect=new Rect(x,103,width,58);
                bool active=recordsTab==forRecords;
                GUI.color=active?Color.white:rect.Contains(Event.current.mousePosition)?rose:new Color(.59f,.66f,.69f);
                GUI.Label(rect,label,title);
                GUI.color=Color.white;
                if(active)SafeRect(new Rect(x+3,162,width-6,3),rose);
                if(GUI.Button(rect,GUIContent.none,GUIStyle.none))recordsTab=forRecords;
            }
            Tab(86,162,"인벤토리",false);
            Tab(281,86,"기록",true);
        }

        void DrawRecords(){
            if(records.Count==0){
                SafeText(new Rect(86,182,570,recordHeight),"기록 없음",21,new Color(.69f,.76f,.81f));
                return;
            }
            var list=new Rect(87,184,580,visibleRecords*recordHeight);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                recordScroll+=e.delta.y*recordHeight/3;
                e.Use();
            }
            recordScroll=DrawPageScroll(new Rect(list.xMax+6,list.y,30,list.height),recordScroll,records.Count*recordHeight);
            recordLabel??=new GUIStyle(menuText){fontSize=23,wordWrap=false,clipping=TextClipping.Clip};
            // Snap to whole titles so both the text and its click area stay fully visible.
            int first=Mathf.RoundToInt(recordScroll/recordHeight);
            for(int i=first;i<records.Count&&i<first+visibleRecords;i++){
                var row=new Rect(list.x,list.y+(i-first)*recordHeight,list.width,recordHeight-2);
                bool active=selectedRecord==i;
                bool hover=row.Contains(e.mousePosition);
                if(active||hover){
                    GUI.color=active?new Color(1,.78f,.75f):new Color(.84f,.91f,.98f,.68f);
                    GUI.DrawTexture(row,actionPlate);
                    GUI.color=Color.white;
                }
                if(active)SafeRect(new Rect(row.x,row.y,4,row.height),rose);
                else SafeRect(new Rect(row.x,row.yMax,list.width,1),new Color(.69f,.76f,.81f,.22f));
                GUI.color=active?rose:Color.white;
                GUI.Label(row,RecordName(records[i]),recordLabel);
                GUI.color=Color.white;
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))selectedRecord=i;
            }

            var preview=new Rect(773,125,348,348*pageHeight/800);
            if(GUI.Button(preview,GUIContent.none,GUIStyle.none)||DrawActionButton("상세보기"))OpenRecord();
            if(e.type!=EventType.Repaint)return;
            var id=records[selectedRecord];
            if(id==RecordId.Letter)GUI.DrawTexture(preview,letter,ScaleMode.ScaleToFit);
            else if(id==RecordId.Appeal)GUI.DrawTexture(preview,appealArt,ScaleMode.ScaleToFit);
            else{
                var previous=GUI.matrix;
                GUI.matrix=previous*Matrix4x4.TRS(preview.position,Quaternion.identity,Vector3.one*(preview.width/800));
                DrawLabPage(id==RecordId.Reagents?0:1,0);
                GUI.matrix=previous;
            }
        }
    }
}
