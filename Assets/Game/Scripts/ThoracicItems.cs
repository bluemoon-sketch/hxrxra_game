using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string pediatricKeyName="소아청소년과 열쇠";
        Transform pediatricKey,parkJournal;
        GameObject journalGlow;

        void PrepareThoracicItems(Transform window){
            // The FBX origin is the small suspension loop, just inside the lower edge of the transom.
            pediatricKey=WardProp.Place(window,"PediatricKey",new Vector3(.39f,1.206f,.019f),180,1,false,Vector3.zero);
            pediatricKey.localRotation*=Quaternion.Euler(9,0,0);
            var glint=PickupSparkle(pediatricKey,pediatricKey.position);
            glint.transform.localPosition=new Vector3(-.031f,-.093f,.013f);
            glint.transform.localScale*=.47f;
            var light=glint.GetComponentInChildren<Light>();
            light.transform.localPosition=Vector3.forward*.95f;
            light.intensity*=.10f;
            pediatricKey.gameObject.SetActive(!releasedDoors.Contains(DoorId.Pediatrics));

            PrepareCrawlerRewards();
            parkJournal=thoracic.transform.Find("Radiography/LabPapers");
            journalGlow=PickupSparkle(parkJournal,parkJournal.position,!records.Contains(RecordId.ParkJournal));
            journalGlow.transform.localScale*=.72f;
            journalGlow.transform.localPosition=Vector3.up*.064f;
        }

        void FindThoracicItems(){
            if(level!=1||!Entered||!thoracic||thoracicHunter)return;
            FindCrawlerRewards();
            var from=player.transform.position+Vector3.up*1.4f;
            var to=pediatricKey.position+Vector3.down*.1f;
            if(pediatricKey.gameObject.activeInHierarchy&&from.x<to.x&&(to-from).sqrMagnitude<1.85f*1.85f&&
               !Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.PediatricKey,pediatricKey);
            var paper=parkJournal.position+Vector3.up*.04f;
            if(!records.Contains(RecordId.ParkJournal)&&(paper-from).sqrMagnitude<1.5f*1.5f&&
               !Physics.Linecast(from,paper,1,QueryTriggerInteraction.Ignore))
                Offer(FocusKind.Sheet,parkJournal,(int)RecordId.ParkJournal);
        }

        const string journalText=
            "남궁후 이사장, 그 인간은 선을 넘었다.\n\n"+
            "정체 모를 외부 연구기관과 결탁해\n"+
            "재생의학 관련 임상시험을 명목으로\n"+
            "비윤리적인 인체 실험을 자행하고 있다.\n\n"+
            "내가 입수한 연구 자료에 따르면,\n"+
            "성체에서 유생 단계로 회귀하는 일부 자포동물의\n"+
            "세포 분화전환 현상과, 절단된 신체의 일부만으로도\n"+
            "완전한 개체를 재생할 수 있는 환형동물의\n"+
            "조직 재생 기전을 연구하고 있는 것으로 보인다.\n\n"+
            "문제는 이들이 이러한 생물학적 특성을\n"+
            "인간에게 발현시키기 위해 이종 간 세포 융합을\n"+
            "시도하고 있다는 것이다.\n\n"+
            "이종 세포에 대한 면역 거부반응은 물론,\n"+
            "세포의 비정상적인 증식과 분화 과정에서\n"+
            "어떠한 조직학적 변이가 발생할지 예측조차 할 수 없다.\n\n"+
            "대체 그들은 무엇을 만들길 원하는 건가.\n"+
            "신이라도 되었다고 생각하는걸까?\n"+
            "어떻게 되었든 미친 자식이 틀림없다.";
        static readonly string[] journalLines=journalText.Split('\n');
        [System.NonSerialized] GUIStyle journalInk;

        void DrawParkJournal(float scroll){
            journalInk??=new GUIStyle(style){alignment=TextAnchor.UpperLeft,wordWrap=false,padding=new RectOffset()};
            GUI.DrawTexture(new Rect(0,-scroll,800,pageHeight),labPaper);
            GUI.color=new Color(.07f,.24f,.22f);
            journalInk.fontSize=19;
            GUI.Label(new Rect(86,24-scroll,600,42),"명숙 종합병원     흉부외과",journalInk);
            journalInk.fontSize=32;
            journalInk.fontStyle=FontStyle.Bold;
            GUI.Label(new Rect(62,100-scroll,680,55),RecordName(RecordId.ParkJournal),journalInk);
            journalInk.fontSize=23;
            journalInk.fontStyle=FontStyle.Normal;
            GUI.color=new Color(.12f,.13f,.16f);
            float y=178-scroll;
            foreach(var line in journalLines){
                if(line.Length==0){y+=24;continue;}
                if(y>-48&&y<pageHeight)GUI.Label(new Rect(62,y,683,46),line,journalInk);
                y+=38;
            }
            GUI.color=Color.white;
        }
    }
}
