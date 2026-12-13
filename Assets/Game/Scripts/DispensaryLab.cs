using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string labSave=checkpoint+".dispensaryLab";
        const DoorLock examKeyDoors=DoorLock.ExamWest|DoorLock.ExamNorth;
        const int firstBottle=2,basin=8;
        enum Reagent { Citrate, Glycerin, Water, Glucose, Starch, Edta }

        // Low two bits track the papers, the next six the temporary tray.
        // A restored key supersedes the tray and retains both papers.
        struct LabProgress {
            const int restored=1<<8;
            public static LabProgress KeyRestored=>new LabProgress{Save=restored|3};
            public int Save {get;private set;}
            public bool Complete=>(Save&restored)!=0;
            public bool Filed=>(Save&3)==3;
            public bool Marked(int slot)=>(Save&(1<<slot))!=0;
            public bool Has(Reagent id)=>Marked(firstBottle+(int)id);
            public int Count {
                get {
                    int count=0;
                    for(int i=firstBottle;i<basin;i++)if(Marked(i))count++;
                    return count;
                }
            }
            public bool Correct=>Count==3&&Has(Reagent.Citrate)&&Has(Reagent.Water)&&Has(Reagent.Edta);
            public static LabProgress Restore(int data,bool rusty){
                if((data&restored)!=0)return KeyRestored;
                if(!rusty)return default;
                var result=new LabProgress{Save=data&255};
                if(!result.Filed||result.Count>3)result.Save&=3;
                return result;
            }
            public bool Available(int slot,bool rusty){
                if(!rusty||Complete)return false;
                if(!Filed)return slot<firstBottle&&!Marked(slot);
                if(Count==3)return slot==basin;
                return slot>=firstBottle&&slot<basin&&!Marked(slot);
            }
            public void Select(int slot,bool rusty){
                if(!Available(slot,rusty))return;
                if(slot==basin)Save=Correct?KeyRestored.Save:3;
                else Save|=1<<slot;
            }
        }

        LabProgress lab;
        readonly Transform[] labProps=new Transform[basin+1];
        readonly GameObject[] labGlints=new GameObject[basin+1];
        bool nearLab;
        int labSlot;
        Texture2D labPaper;
        float labNoticeUntil;

        void PrepareDispensaryLab(){
            labPaper=Resources.Load<Texture2D>("Dispensary/LabSheet");
            var floor=floors[0].transform;
            // The counter is vertically stretched. Keep paper thickness in floor space.
            labProps[0]=WardProp.Place(floor,"LabPapers",new Vector3(11.27f,1.4867f,10.31f),174,1,false,Vector3.zero);
            labProps[1]=WardProp.Place(floor,"LabPapers",new Vector3(12.37f,1.4867f,10.30f),-9,.95f,false,Vector3.zero);
            foreach(Transform table in floor){
                if(table.name!="Compound")continue;
                bool north=table.localPosition.z>12;
                int slot=north?firstBottle:firstBottle+3;
                void Bottle(int index,float x,float z,float yaw){
                    var id=(Reagent)(index-firstBottle);
                    labProps[index]=WardProp.Place(table,"Lab"+id,new Vector3(x,1.016f,z),yaw,1,false,Vector3.zero);
                }
                Bottle(slot,-.894f,-.126f,-8);
                Bottle(slot+1,-.238f,-.11f,6);
                Bottle(slot+2,.897f,-.19f,-5);
                if(north)labProps[basin]=WardProp.Place(table,"LabBasin",new Vector3(.13f,1.016f,-.056f),0,1,false,Vector3.zero);
            }
            for(int i=0;i<labProps.Length;i++){
                var prop=labProps[i];
                var top=prop.position;
                top.y=prop.GetComponentInChildren<MeshRenderer>().bounds.max.y;
                labGlints[i]=PickupSparkle(prop,top,false);
            }
        }
        void RefreshLab(){
            nearLab=false;
            for(int i=0;i<labProps.Length;i++){
                bool visible=i==basin||!lab.Marked(i);
                labProps[i].gameObject.SetActive(visible);
                labGlints[i].SetActive(lab.Available(i,HasRustyExamKey)&&!lab.Marked(i));
            }
        }
        void SaveLab(){
            RefreshLab();
            if(!ReadControls)return;
            PlayerPrefs.SetInt(labSave,lab.Save);
            PlayerPrefs.SetInt(examKeySave,HasRustyExamKey?1:0);
            PlayerPrefs.Save();
        }

        bool TryLab(bool use){
            if(!Entered||level!=0||!HasRustyExamKey||BlockInput||player.Busy)return false;
            var eye=player.transform.position+Vector3.up*1.45f;
            var facing=Vector3.ProjectOnPlane(player.view.transform.forward,Vector3.up).normalized;
            int best=-1;
            float score=float.NegativeInfinity;
            for(int i=0;i<labProps.Length;i++){
                if(!lab.Available(i,HasRustyExamKey))continue;
                var target=labGlints[i].transform.position;
                var delta=Vector3.ProjectOnPlane(target-eye,Vector3.up);
                float alignment=Vector3.Dot(facing,delta.normalized);
                if(delta.sqrMagnitude>1.38f*1.38f||alignment<.48f)continue;
                float value=alignment-.35f*delta.sqrMagnitude;
                if(value<=score||Physics.Linecast(eye,target,1,QueryTriggerInteraction.Ignore))continue;
                best=i;score=value;
            }
            if(best<0)return false;
            nearLab=!use;
            if(use){
                labSlot=best;
                Resume(true);
                player.StopLocomotion();
                if(best<firstBottle)ReadLabSheet(best);
                else labView=best==basin?LabView.Mix:LabView.Bottle;
            }
            return true;
        }

        IEnumerator DipExamKey(){
            InSequence=true;
            player.UpdateGait(0,false);
            player.SetPlayerVisible(false);
            player.ShowEquipment(false);
            var cam=player.view.transform;
            bool torchOn=player.flashlight.enabled;
            player.flashlight.enabled=false;
            float fov=player.view.fieldOfView;
            var dish=labProps[basin];
            labGlints[basin].SetActive(false);
            var key=Instantiate(Resources.Load<GameObject>("ExamKey/Rusted"),dish,false);
            var renderer=key.GetComponentInChildren<MeshRenderer>();
            var clean=Resources.Load<GameObject>("ExamKey/Clean").GetComponentInChildren<MeshRenderer>();
            // Light from above the dish, independent of the flashlight and of the key's motion.
            var lightRig=new GameObject("Lab task light");
            var lamp=lightRig.AddComponent<Light>();
            lamp.range=1.12f;
            lamp.color=new Color(1,.91f,.75f);
            lamp.transform.position=dish.position+new Vector3(-.16f,.51f,-.17f);
            lamp.intensity=.21f;
            try{
                cam.position=dish.position+new Vector3(.014f,.493f,-.317f);
                cam.LookAt(dish.position+Vector3.up*.09f);
                player.view.fieldOfView=42;
                // The liquid surface is baked into the Rodin basin at 59 mm.
                for(float time=0;time<3.8f;time+=Time.deltaTime){
                    float down=Mathf.SmoothStep(0,1,(time-.45f)/1.04f);
                    float up=Mathf.SmoothStep(0,1,(time-2.15f)/.97f);
                    key.transform.localPosition=Vector3.up*(.182f-.149f*down+.136f*up);
                    key.transform.localRotation=Quaternion.Euler(-90+12*(1-down)-5*up,125+23*down+18*up,0);
                    if(time>=1.75f&&renderer.sharedMaterial!=clean.sharedMaterial)renderer.sharedMaterial=clean.sharedMaterial;
                    yield return null;
                }
                lab.Select(basin,HasRustyExamKey);
                SetRustyExamKey(false);
                SaveLab();
                ReleaseDoor(examKeyDoors);
                labNoticeUntil=Time.time+2.7f;
                PlayItemPickup();
            }finally{
                Destroy(key);
                Destroy(lightRig);
                player.view.fieldOfView=fov;
                player.flashlight.enabled=torchOn;
                player.SetPlayerVisible(true);
                player.ShowEquipment(true);
                player.PlaceCamera(1);
                resumeFrame=Time.frameCount;
                InSequence=false;
            }
        }
    }
}
