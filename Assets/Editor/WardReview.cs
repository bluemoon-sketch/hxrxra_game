using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Ponyeo;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Linq;

[InitializeOnLoad]
public static class WardReview {
    const string Key="WardReview.batch";
    const string Log="Logs/Hospital/ward-check.txt";
    static WardReview(){
        EditorApplication.playModeStateChanged+=OnState;
    }
    [MenuItem("Horora/Hospital/Monster Play Check")]
    public static void CheckPlay(){
        var t=Object.FindAnyObjectByType<HospitalTour>();
        if(!Application.isPlaying||!t||t.Entered||t.reviewing)
            throw new System.InvalidOperationException("Start a fresh Haewol play session first.");
        t.StartCoroutine(Run(t));
    }
    public static void Batch(){
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Run WardReview.Batch with -batchmode.");
        EditorSceneManager.OpenScene(HaewolBuilder.Path);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void OnState(PlayModeStateChange state){
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){
            var tour=Object.FindAnyObjectByType<HospitalTour>();
            tour.StartCoroutine(Run(tour));
        }
        if(state==PlayModeStateChange.EnteredEditMode){
            SessionState.EraseBool(Key);
            EditorApplication.Exit(File.ReadAllText(Log).Contains("FAIL")?1:0);
        }
    }
    static IEnumerator Run(HospitalTour t){
        var oldRate=Time.captureFramerate;
        var background=Application.runInBackground;
        Application.runInBackground=true;t.reviewing=true;
        try{
            yield return Exercise(t);
        }finally{
            t.reviewing=false;Time.captureFramerate=oldRate;Application.runInBackground=background;
            if(Application.isBatchMode)EditorApplication.ExitPlaymode();
        }
    }
    static IEnumerator Exercise(HospitalTour t){
        Directory.CreateDirectory("Logs/Hospital");
        Time.captureFramerate=30;
        if(Application.isBatchMode)Application.targetFrameRate=-1;
        if(Keyboard.current==null)InputSystem.AddDevice<Keyboard>();
        if(Mouse.current==null)InputSystem.AddDevice<Mouse>();
        File.WriteAllText(Log,"");
        void Check(string label,bool ok)=>File.AppendAllText(Log,(ok?"PASS ":"FAIL ")+label+"\n");
        var monsters=t.floors[0].GetComponentsInChildren<WardMonster>(true);
        Check("Four distinct first-floor monsters",monsters.Length==4&&monsters.Select(x=>x.voice).Distinct().Count()==4);
        var m=monsters.Single(x=>x.voice==WardVoice.WardPatient);
        var matron=monsters.Single(x=>x.voice==WardVoice.Matron);
        var crawler=monsters.Single(x=>x.voice==WardVoice.Crawler);
        var warden=monsters.Single(x=>x.voice==WardVoice.Warden);
        var passage=t.doors.Single(d=>d.heldOpen);
        var p=t.player;
        var motions=new HashSet<string>();
        yield return null;
        while(t.InSequence)yield return null;
        yield return new WaitForSeconds(.12f);
        Check("Patient and crawler start inactive",m.tour==t&&!m.gameObject.activeSelf&&!crawler.gameObject.activeSelf&&monsters.Count(x=>x.isActiveAndEnabled)==2);
        p.Teleport(new Vector3(0,.026f,-2.28f));
        yield return new WaitForSeconds(.4f);
        t.StartCoroutine(t.Enter());
        yield return new WaitForSeconds(.42f);
        for(int i=0;i<5;i++)t.opening.Next();
        while(t.InSequence){
            if(t.opening.Active)t.opening.Next();
            yield return null;
        }
        Check("Patient absent through the reception call",!m.gameObject.activeSelf&&!m.Pursuing&&!m.GetComponent<AudioSource>());
        Check("Open link cannot be closed",passage.Open&&float.IsInfinity(passage.Distance(new Vector3(8.52f,0,39.3f))));
        Check("Matron in nurses' lounge",Vector3.Distance(matron.transform.position,new Vector3(1.22f,0,27.21f))<.15f);
        Check("Pharmacy empty after call",!crawler.gameObject.activeSelf&&!crawler.Pursuing);
        var reception=p.transform.position;
        p.Teleport(m.transform.position);
        yield return new WaitForSeconds(.5f);
        Check("Staff corridor initially clear",!m.gameObject.activeSelf&&
            !Physics.OverlapSphere(m.transform.position+Vector3.up,.45f).Contains(m.GetComponent<CharacterController>()));
        t.SetLevel(1,false);yield return null;
        Check("Patient still inactive upstairs",!m.gameObject.activeSelf);
        t.SetLevel(0,true);
        p.Teleport(reception);
        yield return new WaitForSeconds(.2f);
        Check("Stair return cannot unlock the patient",!t.PatientGimmickCleared&&!m.gameObject.activeSelf);
        t.CompletePatientGimmick();
        yield return new WaitForSeconds(.2f);
        t.CompletePatientGimmick();
        Check("Gimmick starts exactly one patient patrol",t.PatientGimmickCleared&&m.isActiveAndEnabled&&m.Motion=="Walk"&&
            t.floors[0].GetComponentsInChildren<WardMonster>().Count(x=>x.voice==WardVoice.WardPatient)==1);
        bool west=false,east=false,low=false,power=false,storage=false,back=false;
        int patrolStops=0;
        bool coiled=false,dashed=false,inside=true;
        float highSpeed=0;
        var previousNurse=matron.transform.position;
        for(int i=0;i<4800;i++){
            yield return null;
            var nurse=matron.transform.position;
            if(patrolStops<matron.patrol.Length&&Vector3.Distance(nurse,matron.patrol[patrolStops])<.27f)patrolStops++;
            coiled|=matron.WindingUp;
            dashed|=matron.Charging;
            inside&=Mathf.Abs(nurse.x)<4.55f&&nurse.z>25.25f&&nurse.z<29.8f;
            if(matron.Charging)highSpeed=Mathf.Max(highSpeed,Vector3.Distance(previousNurse,nurse)/Time.deltaTime);
            previousNurse=nurse;
            if(i%120==0)File.AppendAllText(Log,$"Nurse {i}: {nurse} {patrolStops} {matron.Motion}\n");
            var patient=m.transform.position;
            var guard=warden.transform.position;
            if(i%90==0)File.AppendAllText(Log,$"Patrol {i}: {patient} / {guard} {warden.Motion}\n");
            west|=Vector3.Distance(patient,new Vector3(-6.24f,0,26.57f))<.28f;
            east|=Vector3.Distance(patient,new Vector3(6.24f,0,27.75f))<.28f;
            power|=guard.x<7;
            storage|=power&&guard.x>12.8f;
            back|=storage&&guard.x<7;
            low|=Mathf.Abs(guard.x-10)<.16f&&warden.Motion=="DuckWalk";
            if(west&&east&&back&&Mathf.Abs(patient.x)<.08f&&patrolStops>=matron.patrol.Length)break;
        }
        Check("Office via staff corridor to injection room",west&&east);
        Check("Warden passes through the link in both directions",back&&low);
        Check("No pursuit from reception",monsters.All(x=>!x.Pursuing));
        // Start the patient encounter in the straight corridor even if the nurse takes a detour.
        for(int i=0;i<1000&&Mathf.Abs(m.transform.position.x)>.08f;i++)yield return null;
        p.Teleport(m.transform.position+m.transform.forward*4.25f);
        p.yaw=m.transform.eulerAngles.y+180;p.transform.rotation=Quaternion.Euler(0,p.yaw,0);
        bool record=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordWard")>=0||SessionState.GetBool("WardReview.record",false);
        if(record)Directory.CreateDirectory("Logs/Hospital/Encounter");
        int frame=0;
        void Capture(){
            if(record)HaewolBuilder.Capture(p.view,"Encounter/"+(frame++).ToString("D4"),1280,720);
        }
        bool hit=false;
        for(int i=0;i<390;i++){
            yield return null;
            motions.Add(m.Motion);
            if(i%15==0)File.AppendAllText(Log,$"{i} {m.Motion} {m.transform.position} {p.transform.position}\n");
            if(i<67||i>=195)Capture();
            if(p.animationPlayer.IsPlaying("Hit")){hit=true;break;}
        }
        Check("Sight, chase and melee",motions.Contains("Run")&&motions.Contains("Attack")&&hit);
        for(int i=0;i<16;i++){yield return null;Capture();}
        void Face(){
            var delta=m.transform.position-p.transform.position;
            p.yaw=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
            p.transform.rotation=Quaternion.Euler(0,p.yaw,0);
        }
        Face();p.Equip(1);p.Attack(false);
        motions.Clear();
        for(int i=0;i<57;i++){
            if(i==5||i==17)p.Attack(false);
            yield return null;
            motions.Add(m.Motion);
            Capture();
        }
        Check("Three consecutive contacts "+string.Join(",",motions)+" impacts "+p.Impacts,
            motions.Contains("HitLeft")&&motions.Contains("HitRight")&&motions.Contains("HitHeavy"));
        Face();p.Equip(1);p.Attack(false);
        yield return new WaitForSeconds(.16f);p.Attack(false);
        yield return new WaitForSeconds(.22f);
        Check("Punch interrupts",m.Motion=="HitLeft"||m.Motion=="HitRight");
        yield return new WaitForSeconds(.49f);
        Check("Kick stagger",m.Motion=="HitHeavy");
        for(int i=0;i<80&&m.Motion!="Attack";i++)yield return null;
        Check("Readies second attack",m.Motion=="Attack");
        p.Teleport(new Vector3(0,.02f,.72f));
        yield return new WaitForSeconds(.65f);
        Check("Out of reach swing misses",!p.animationPlayer.IsPlaying("Hit"));
        p.Teleport(new Vector3(0,.02f,12.6f));
        yield return new WaitForSeconds(3);
        Check("Loses target after retreat",!m.Pursuing);
        Check("Damage persists after chase",m.HP>0&&m.HP<m.maxHP);
        m.Hit(m.HP,m.transform.position);
        var grounded=m.transform.position;
        Check("Knockdown interrupts pursuit",m.Stunned&&m.HP==0&&!m.Pursuing&&m.Motion=="Fall");
        yield return new WaitForSeconds(m.GetComponent<Animation>()["Fall"].length+.2f);
        m.Hit(20,m.transform.position);
        Check("Prone, not blocking",m.Motion=="Fall"&&!m.GetComponent<CharacterController>().enabled);
        yield return new WaitForSeconds(m.stunSeconds);
        Check("Gets up in place",m.Motion=="GetUp"&&Vector3.Distance(m.transform.position,grounded)<.01f);
        yield return new WaitForSeconds(m.GetComponent<Animation>()["GetUp"].length);
        Check("Returns to patrol",!m.Stunned&&m.HP==m.maxHP&&m.GetComponent<CharacterController>().enabled);
        Check("Patient unlock leaves pharmacy dormant",!crawler.gameObject.activeSelf&&!crawler.Pursuing);
        Check($"Blind matron visits the lounge route ({patrolStops})",patrolStops>=7&&inside);
        Check($"Warned blind rush in lounge ({highSpeed:F2} m/s)",coiled&&dashed&&highSpeed>6);
        t.SetLevel(1,false);yield return null;
        Check("Not on second floor",monsters.All(x=>!x.gameObject.activeInHierarchy));
        t.SetLevel(0,true);yield return null;
        Check("Only unlocked monsters return",monsters.All(x=>x.gameObject.activeInHierarchy==(x!=crawler)&&!x.Pursuing)&&passage.Open);
        if(Application.isBatchMode){
            yield return LockerChecks(t,matron,m,warden,Check);
            yield return MatronChecks(t,matron,m,Check);
        }
        File.AppendAllText(Log,"Completed\n");
    }
    static IEnumerator MatronChecks(HospitalTour t,WardMonster matron,WardMonster patient,System.Action<string,bool> check){
        var p=t.player;
        var origin=new Vector3(0,.02f,2.3f);
        matron.gameObject.SetActive(false);
        patient.gameObject.SetActive(false);
        void Place(WardMonster actor,float distance){
            actor.gameObject.SetActive(false);
            p.Teleport(origin);
            actor.transform.SetPositionAndRotation(origin+Vector3.forward*distance,Quaternion.LookRotation(Vector3.back));
            actor.gameObject.SetActive(true);
            Physics.SyncTransforms();
        }
        Place(patient,3.4f);
        for(int i=0;i<12;i++)yield return null;
        float travel=origin.z+3.4f-patient.transform.position.z;
        patient.gameObject.SetActive(false);
        var motor=p.GetComponent<CharacterController>();
        Place(matron,3.4f);
        motor.Move(Vector3.down*.08f);
        p.enabled=false;
        p.UpdateGait(1.25f,false);
        for(int i=0;i<24;i++)yield return null;
        check("Walking in front of matron makes no sound",!matron.Pursuing&&!matron.Biting);
        Place(matron,3.4f);
        matron.transform.rotation=Quaternion.identity;
        motor.Move(Vector3.down*.08f);
        p.UpdateGait(2.75f,true);
        for(int i=0;i<20;i++)yield return null;
        check("Running behind matron turns her toward the sound",matron.Pursuing&&matron.Motion=="Run");
        float startZ=matron.transform.position.z;
        for(int i=0;i<12;i++)yield return null;
        float ratio=(startZ-matron.transform.position.z)/travel;
        check($"Matron chase speed relative to patient {ratio:F3}",travel>.7f&&Mathf.Abs(ratio-.51f)<.01f);
        p.Teleport(origin+Vector3.right*2);
        p.UpdateGait(1.25f,false);
        for(int i=0;i<80&&matron.Pursuing;i++)yield return null;
        check("Investigates last noise without tracking walking player",!matron.Pursuing&&Mathf.Abs(matron.transform.position.x)<.24f);
        p.enabled=true;
        Place(matron,1.28f);
        matron.patrol=new[]{origin};
        p.hp=100;
        for(int i=0;i<60&&!matron.Biting;i++)yield return null;
        float gap=Vector3.Distance(matron.transform.position,p.transform.position);
        check($"Patrol grabs on silent contact ({gap:F2} m)",gap<.65f&&t.BlockInput&&matron.Biting&&p.hp==100);
        for(int i=0;i<18;i++)yield return null;
        check("Bite connects once during hold",matron.Biting&&p.hp==85&&p.animationPlayer.IsPlaying("Hit"));
        var blood=Resources.Load<Shader>("MatronBlood");
        check("Blood spray at contact",t.BloodOnScreen&&blood&&!ShaderUtil.ShaderHasError(blood));
        var chest=matron.transform.Find("Hip/Chest");
        var neck=p.visual.GetComponentsInChildren<Transform>().First(x=>x.name=="Head");
        var right=p.visual.GetComponentsInChildren<Transform>().First(x=>x.name=="UpperArm.R");
        float GripDistance(string side,Transform target)=>Vector3.Distance(target.position,
            chest.Find($"Shoulder{side}/Elbow{side}/Wrist{side}").position);
        float leftGap=GripDistance("R",p.leftShoulder),rightGap=GripDistance("L",right);
        float neckGap=Vector3.Distance(chest.Find("Head").position,neck.position);
        check($"Hands reach shoulders ({leftGap:F2}, {rightGap:F2})",leftGap<.24f&&rightGap<.24f);
        check($"Head reaches neck ({neckGap:F2})",neckGap<.32f);
        var hips=p.visual.GetComponentsInChildren<Transform>().First(x=>x.name=="Hips");
        float high=0,low=10;
        for(int i=0;i<120&&matron.Biting;i++){
            yield return null;
            high=Mathf.Max(high,hips.position.y);
            low=Mathf.Min(low,hips.position.y);
        }
        float thrown=Vector3.Distance(p.transform.position,origin);
        check($"Throw, landing and recovery ({thrown:F2}m, hips {low:F2}-{high:F2})",thrown>1.5f&&low<.35f&&high>1f&&hips.position.y>.7f);
        check("Bite releases controls and restores light",!t.BlockInput&&!matron.Biting&&motor.enabled&&p.hp==85&&p.flashlight.enabled==p.lightOn);
        yield return new WaitForSeconds(.72f);
        check("Blood clears and no repeated damage",!t.BloodOnScreen&&p.hp==85&&!p.Busy);
        Place(matron,1.1f);
        var body=matron.GetComponent<CharacterController>();
        for(int n=1;n<=10;n++){
            var start=matron.transform.position;
            matron.Hit(n%2==0?1:matron.maxHP+1,start);
            bool fifth=n%5==0;
            yield return new WaitForSeconds(fifth?.48f:.09f);
            float move=matron.transform.position.z-start.z;
            check($"Matron hit {n} displacement {move:F2}",!matron.Stunned&&body.enabled&&matron.HP==matron.maxHP
                &&(fifth?move>1f:Mathf.Abs(move)<.02f));
        }
    }
    static IEnumerator LockerChecks(HospitalTour t,WardMonster matron,WardMonster patient,WardMonster warden,System.Action<string,bool> check){
        var p=t.player;
        var motor=p.GetComponent<CharacterController>();
        var unit=t.lockers.First(x=>x.gameObject.activeInHierarchy&&Mathf.Abs(x.position.x+1.99f)<.03f);
        var hinge=unit.Find("Hinge");
        bool record=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordLocker")>=0;
        if(record)Directory.CreateDirectory("Logs/Hospital/LockerShots");
        void Place(WardMonster actor,float x,float z,bool watching){
            actor.gameObject.SetActive(false);
            var at=unit.TransformPoint(x,.02f,z);
            var face=Vector3.ProjectOnPlane(p.transform.position-at,Vector3.up);
            actor.transform.SetPositionAndRotation(at,Quaternion.LookRotation(watching?face:-face));
            actor.gameObject.SetActive(true);
        }
        IEnumerator Case(string label,WardMonster actor,bool watching,bool caught,float x,float z,bool both=false){
            foreach(var a in new[]{matron,patient,warden})a.gameObject.SetActive(false);
            p.Teleport(unit.TransformPoint(0,.02f,-1.25f));
            p.transform.rotation=unit.rotation;
            p.view.transform.rotation=unit.rotation;
            Place(actor,x,z,watching);
            if(both)Place(patient,1.72f,-3.37f,true);
            Physics.SyncTransforms();
            p.hp=100;
            if(actor==matron&&caught){
                motor.Move(Vector3.down*.08f);
                p.UpdateGait(2.75f,true);
            }
            bool entered=t.TryLocker(true);
            check(label+" starts hiding",entered);
            if(!entered)yield break;
            bool hid=false,sawRun=false,sawAttack=false;
            int hiddenFrames=0,frame=0;
            for(;frame<420&&t.InSequence;frame++){
                yield return null;
                if(t.Hidden){hid=true;hiddenFrames++;}
                sawRun|=actor.Motion=="Run";
                sawAttack|=actor.voice==WardVoice.Matron?actor.Biting:actor.Motion=="Attack";
                if(record&&caught&&!both&&frame%2==0)HaewolBuilder.Capture(p.view,"LockerShots/"+label+frame.ToString("D3"),960,540);
                if(frame%30==0)File.AppendAllText(Log,$"{label} {frame}: {actor.Motion} {actor.transform.position} player {p.transform.position} hidden {t.Hidden}\n");
                if(hiddenFrames==60&&!caught)t.ExitLocker();
                if(frame>320&&t.Hidden)t.ExitLocker();
            }
            bool hit=p.hp==85;
            check(label+" detection and contact",hid&&(caught?sawRun&&sawAttack&&hit:!sawAttack&&!hit&&hiddenFrames>=60));
            check(label+" control, light and door restored",!t.Hidden&&!t.BlockInput&&motor.enabled&&p.flashlight.enabled==p.lightOn
                &&Quaternion.Angle(hinge.localRotation,Quaternion.identity)<.01f);
            if(caught)check(label+" clear of attacker",Vector3.Distance(actor.transform.position,p.transform.position)>.62f);
            if(both)check("Only nearer witness attacks",patient.Motion!="Attack");
            for(int end=frame+14;frame<end;frame++){
                yield return null;
                if(record&&caught&&!both&&frame%2==0)HaewolBuilder.Capture(p.view,"LockerShots/"+label+frame.ToString("D3"),960,540);
            }
            if(record&&caught&&!both)File.AppendAllText(Log,label+" frames "+frame+"\n");
            check(label+" no repeated impact",!p.Busy);
        }
        yield return Case("SilentMatron",matron,true,false,.15f,-3.14f);
        yield return Case("RunningMatron",matron,false,true,.15f,-3.14f);
        yield return Case("Patient",patient,true,true,.15f,-3.14f);
        yield return Case("Behind",matron,false,false,.15f,-2.6f);
        yield return Case("BehindPatient",patient,false,false,.15f,-2.6f);
        yield return Case("Wall",patient,true,false,0,2.65f);
        yield return Case("WallMatron",matron,true,false,0,2.65f);
        yield return Case("Warden",warden,true,false,.1f,-3.14f);
        yield return Case("Both",matron,true,true,.15f,-3.14f,true);
    }
}
