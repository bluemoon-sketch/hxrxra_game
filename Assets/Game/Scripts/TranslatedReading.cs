using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        // Same view for discovery and inventory. Only the caller handles collection and closing.
        static bool HasReading(RecordId id)=>GameText.Language!=0&&id is
            RecordId.Letter or RecordId.TrialReport or RecordId.Appeal or RecordId.DutyLog or
            RecordId.SurgeonNotice or RecordId.TrialRecruitment or RecordId.VisitingNotice or
            RecordId.ParkJournal or RecordId.RoomOrder or RecordId.LeeDraft or RecordId.Reagents or RecordId.Study;

        float readingLimit;
        [System.NonSerialized] GUIStyle readingInk;
        readonly List<(string text,int size,Color color,float top,float height)> readingLines=new();
        RecordId readingId;
        string readingLanguage;
        float readingHeight;
        void LayoutReading(RecordId id,float width){
            readingId=id;
            readingLanguage=GameText.Tag;
            readingLines.Clear();
            readingInk=new GUIStyle(GUI.skin.label){
                font=GameFonts.Current,wordWrap=true,richText=false,alignment=TextAnchor.UpperLeft,
                padding=new RectOffset(),normal={textColor=Color.white},hover={textColor=Color.white}
            };
            Color ink=new Color32(31,40,54,255),accent=new Color32(19,83,78,255),red=new Color32(149,39,30,255);
            float y=0;
            void Add(string text,int size=21,Color? color=null){
                readingInk.fontSize=size;
                float height=Mathf.Ceil(readingInk.CalcHeight(new GUIContent(text),width))+3;
                readingLines.Add((text,size,color??ink,y,height));
                y+=height+13;
            }
            void Section(string key,int length,int annotation=-1){
                for(int i=0;i<length;i++)
                    Add(GameText.Get($"book.{key}.{i:00}"),21,i==annotation?red:ink);
            }
            Add(RecordName(id),29,accent);
            switch(id){
                case RecordId.Letter:Section("letter",5);break;
                case RecordId.TrialReport:Section("report",18,1);break;
                case RecordId.Appeal:Section("appeal",11,10);break;
                case RecordId.DutyLog:Section("duty",7);break;
                case RecordId.SurgeonNotice:Section("kang",7);y+=24;Section("profile",7);break;
                case RecordId.TrialRecruitment:Section("recruit",8);break;
                case RecordId.VisitingNotice:Section("visit",7);break;
                case RecordId.ParkJournal:
                    Add(GameText.T("명숙 종합병원 흉부외과"),19,accent);
                    Section("journal",6);break;
                case RecordId.RoomOrder:
                case RecordId.LeeDraft:
                    bool draft=id==RecordId.LeeDraft;
                    Add(GameText.T("명숙 종합병원")+" · "+GameText.T(draft?"내과 전문의 이승민":"내과 전문의 서형철"),19,accent);
                    if(draft){
                        Section("draft",4);
                        if(!leeDraftDoodle)leeDraftDoodle=Resources.Load<Texture2D>("WardClutter/LeeDraftDoodle");
                        readingLines.Add((null,0,Color.white,y,400));
                        y+=400;
                        Add(GameText.Get("sketch.play"),24,red);
                    }else{
                        Section("order",7);
                        for(int i=0;i<orderRooms.Length;i++)Add($"{i+1}.  {GameText.T(orderRooms[i])}",23,accent);
                    }
                    break;
                case RecordId.Reagents:
                    Add(GameText.T("명숙 종합병원     약제과"),19,accent);
                    for(int i=0;i<reagents.Length;i++){
                        var drug=reagents[i];
                        Add($"{i+1:00}    {GameText.T(drug.name)}"+(GameText.Tag=="en"?"":"  ("+drug.english+")"),23,accent);
                        Add(GameText.T(drug.description));
                    }
                    break;
                case RecordId.Study:
                    Add(GameText.T("명숙 종합병원     약제과"),19,accent);
                    Add(GameText.T("01    결론"),23,accent);
                    Add(string.Join("  +  ",System.Array.ConvertAll(study,e=>GameText.T(reagents[(int)e.id].name))),24,red);
                    Add(GameText.Get("lab.conclusion"));
                    Add(GameText.T("02    세 가지 약품의 역할"),23,accent);
                    foreach(var entry in study){
                        Add(GameText.T(reagents[(int)entry.id].name),21,red);
                        Add(GameText.T(entry.role));
                    }
                    Add(GameText.T("03    실험 결과"),23,accent);
                    Add(GameText.Get("lab.results"));
                    Add(GameText.Get("lab.corrosion"));
                    break;
            }
            readingHeight=y;
        }

        bool DrawTranslatedRecord(RecordId id){
            if(!HasReading(id))return false;
            var art=id==RecordId.Letter?letter:SheetArt(id);
            if(id==RecordId.SurgeonNotice){
                GUI.DrawTexture(new Rect(42,22,423,331),art,ScaleMode.ScaleToFit);
                GUI.DrawTexture(new Rect(42,367,423,331),SurgeonProfile,ScaleMode.ScaleToFit);
            }else if(art)GUI.DrawTexture(new Rect(28,30,456,660),art,ScaleMode.ScaleToFit);
            Rect page=art?new Rect(502,91,734,589):new Rect(222,42,836,636);
            SafeRect(page,new Color32(244,240,222,255));
            SafeRect(new Rect(page.x,page.y,page.width,5),new Color32(38,103,94,255));
            Rect view=new Rect(page.x+31,page.y+24,page.width-76,page.height-48);
            if(readingInk==null||readingId!=id||readingLanguage!=GameText.Tag)LayoutReading(id,view.width);
            readingLimit=Mathf.Max(0,readingHeight-view.height);
            var e=Event.current;
            if(e.type==EventType.ScrollWheel){
                pageScroll+=e.delta.y*31;
                e.Use();
            }
            pageScroll=DrawPageScroll(new Rect(view.xMax+7,view.y,30,view.height),pageScroll,readingHeight);
            GUI.BeginGroup(view);
            foreach(var row in readingLines){
                float y=row.top-pageScroll;
                if(y>view.height||y+row.height<0)continue;
                Rect r=new Rect(0,y,view.width,row.height);
                if(row.text==null)GUI.DrawTexture(r,leeDraftDoodle,ScaleMode.ScaleToFit);
                else{
                    readingInk.fontSize=row.size;
                    GUI.color=row.color;
                    GUI.Label(r,row.text,readingInk);
                    GUI.color=Color.white;
                }
            }
            GUI.EndGroup();
            return true;
        }

        void DrawSketchCaption(string text){
            if(GameText.Language==0)return;
            var box=new Rect(298,628,684,57);
            SafeRect(box,new Color(0,0,0,.85f));
            SafeText(box,text,26,Color.white);
        }
    }
}
