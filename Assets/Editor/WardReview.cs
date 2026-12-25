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
        HospitalDoor Door(float x,float z)=>t.doors.Single(d=>d.transform.parent==t.floors[0].transform&&
            Vector3.Distance(d.transform.position,new Vector3(x,.026f,z))<.05f);
        var passage=Door(10,39.3f);
        var p=t.player;
        var motions=new HashSet<string>();
        yield return null;
        while(t.InSequence)yield return null;
        yield return new WaitForSeconds(.12f);
        Check("Patient and crawler start inactive",m.tour==t&&!m.gameObject.activeSelf&&!crawler.gameObject.activeSelf&&matron.isActiveAndEnabled);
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
        if(Application.isBatchMode&&System.Environment.GetCommandLineArgs().Contains("-recordWarden")){
            yield return WardenChecks(t,warden,passage,Check);
            File.AppendAllText(Log,"Completed\n");
            yield break;
        }
        Check("Office and linen start open and can be closed",
            new[]{Door(-8,26.57f),Door(-4.9f,34.35f)}.All(d=>d.Open&&!d.heldOpen));
        Check("Generator, electrical, storage entrance and storage link start closed",
            new[]{Door(-12.9f,34.35f),Door(6.6f,34.35f),Door(13.61f,34.35f),passage}.All(d=>!d.Open&&!d.heldOpen));
        Check("Guard office has two hiding lockers",t.lockers.Count(u=>u.parent==t.floors[0].transform&&
            u.localPosition.x< -8&&u.localPosition.z>29&&u.localPosition.z<30)==2);
        Check("Staff corridor barricade",Physics.Linecast(new Vector3(2.4f,2.4f,32.16f),new Vector3(6,2.4f,32.16f),1));
        Check("Matron in nurses' lounge",Vector3.Distance(matron.transform.position,new Vector3(1.22f,0,27.21f))<.15f);
        Check("Pharmacy empty after call",!crawler.gameObject.activeSelf&&!crawler.Pursuing);
        var reception=p.transform.position;
        p.Teleport(m.transform.position);
        yield return new WaitForSeconds(.5f);
        Check("Staff corridor initially clear",!m.gameObject.activeSelf&&
            !Physics.OverlapSphere(m.transform.position+Vector3.up,.45f).Contains(m.GetComponent<CharacterController>()));
        t.SetLevel(1,false);yield return null;
        Check("Patient still inactive upstairs",!m.gameObject.activeSelf);
        var landing=t.floors[1].transform.Find("2F - Stair landing beds");
        Check("First ascent places five patients in the six landing beds",landing&&
            landing.Cast<Transform>().Count(x=>x.name.StartsWith("Mattress "))==6&&
            landing.GetComponentsInChildren<Transform>().Count(x=>x.name.StartsWith("Bedridden "))==5);
        t.SetLevel(0,true);
        p.Teleport(reception);
        yield return new WaitForSeconds(.2f);
        Check("Stair return cannot unlock the patient",!t.PatientGimmickCleared&&!m.gameObject.activeSelf);
        t.CompletePatientGimmick();
        yield return new WaitForSeconds(.2f);
        t.CompletePatientGimmick();
        Check("Gimmick starts exactly one patient patrol",t.PatientGimmickCleared&&m.isActiveAndEnabled&&m.Motion=="Walk"&&
            t.floors[0].GetComponentsInChildren<WardMonster>().Count(x=>x.voice==WardVoice.WardPatient)==1);
        bool west=false,east=false,waiting=true;
        var guardMark=warden.transform.position;
        var guardFacing=warden.transform.rotation;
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
            east|=Vector3.Distance(patient,new Vector3(2.72f,0,32.16f))<.28f;
            waiting&=!warden.enabled&&Vector3.Distance(guard,guardMark)<.01f;
            if(west&&east&&Mathf.Abs(patient.x)<.08f&&patrolStops>=matron.patrol.Length)break;
        }
        Check("Office to the west side of the staff barricade",west&&east);
        Check("Warden waits behind the locked link",waiting&&passage.transform.InverseTransformPoint(guardMark).z<0);
        Check("No pursuit from reception",monsters.All(x=>!x.Pursuing));
        // The eastbound line crosses the staff barricade. Use the clear westbound stretch.
        for(int i=0;i<1000&&(Mathf.Abs(m.transform.position.x)>.08f||m.transform.forward.x>-.98f);i++)yield return null;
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
        Check("Only the third bar contact interrupts "+string.Join(",",motions)+" impacts "+p.Impacts,
            !motions.Contains("HitLeft")&&!motions.Contains("HitRight")&&motions.Contains("HitHeavy"));
        // The patient can now counter before a second combo finishes. Deliver the two
        // contacts during the same swing to test its armour independently of player recoil.
        p.Equip(1);
        for(int i=0;i<80&&m.Motion!="Attack";i++)yield return null;
        Check("Readies second attack",m.Motion=="Attack");
        m.Hit(20,m.transform.position);
        Check("Fourth hit does not interrupt",m.Motion=="Attack");
        m.Hit(38,m.transform.position);
        Check("Fifth hit does not interrupt",m.Motion=="Attack");
        p.Teleport(new Vector3(0,.02f,.72f));
        yield return new WaitForSeconds(.65f);
        Check("Out of reach swing misses",!p.animationPlayer.IsPlaying("Hit"));
        p.Teleport(new Vector3(0,.02f,12.6f));
        yield return new WaitForSeconds(3);
        Check("Patient keeps chasing after retreat and lost sight",m.Pursuing);
        Check("Five mixed combat contacts leave patient standing",!m.Stunned&&m.HP==Mathf.CeilToInt(m.maxHP/6f));
        m.Hit(1,m.transform.position);
        var grounded=m.transform.position;
        float fellAt=Time.time;
        Check("Sixth contact drops the patient and clears pursuit",m.Stunned&&m.HP==0&&!m.Pursuing&&m.Motion=="Fall");
        yield return new WaitForSeconds(m.GetComponent<Animation>()["Fall"].length+.2f);
        m.Hit(20,m.transform.position);
        Check("Prone, not blocking",m.Motion=="Fall"&&!m.GetComponent<CharacterController>().enabled);
        yield return new WaitForSeconds(29.4f-(Time.time-fellAt));
        Check("Gets up in place",m.Motion=="GetUp"&&Vector3.Distance(m.transform.position,grounded)<.01f);
        m.Hit(1,m.transform.position);
        yield return new WaitForSeconds(30.15f-(Time.time-fellAt));
        Check("Returns to patrol without a pursuit lock",!m.Stunned&&!m.Pursuing&&m.HP==m.maxHP&&m.GetComponent<CharacterController>().enabled);
        for(int n=1;n<=6;n++){
            m.Hit(m.maxHP+1,m.transform.position);
            Check($"After recovery even a heavy hit counts once ({n}/6)",n<6?m.Pursuing&&!m.Stunned&&m.HP>0:
                !m.Pursuing&&m.Motion=="Fall"&&m.HP==0);
        }
        Check("Patient unlock leaves pharmacy dormant",!crawler.gameObject.activeSelf&&!crawler.Pursuing);
        Check($"Blind matron visits the lounge route ({patrolStops})",patrolStops>=7&&inside);
        Check($"Warned blind rush in lounge ({highSpeed:F2} m/s)",coiled&&dashed&&highSpeed>6);
        t.SetLevel(1,false);yield return null;
        Check("Not on second floor",monsters.All(x=>!x.gameObject.activeInHierarchy));
        t.SetLevel(0,true);yield return null;
        Check("Only unlocked monsters return",monsters.All(x=>x.gameObject.activeInHierarchy==(x!=crawler)&&!x.Pursuing)&&!passage.Open);
        if(Application.isBatchMode){
            Check("Returning to floor does not bypass knockdown",m.Stunned&&m.HP==0);
            yield return new WaitForSeconds(30.2f);
            yield return CutterChecks(t,m,Check);
            if(m.Stunned)yield return new WaitForSeconds(30.2f);
            // The boss now starts with its AI disabled. Enable it for the isolated
            // shared pursuit checks only, then restore its actual entrance mark.
            warden.enabled=true;
            foreach(var pursuer in new[]{m,matron,warden})
                foreach(var exit in new[]{LockerExit.DuringSearch,LockerExit.Returning,LockerExit.AfterReturn})
                    yield return DoorEscape(t,pursuer,Door(-8,26.57f),exit,Check);
            foreach(var pursuer in new[]{m,matron,warden})
                yield return OpenEscape(t,pursuer,Door(-4.9f,34.35f),Check);
            foreach(var pursuer in new[]{m,matron})
                yield return OpenEscape(t,pursuer,Door(-4.9f,34.35f),Check,leaveOnReturn:true);
            yield return LinenPatrol(t,m,Door(-4.9f,34.35f),Check);
            foreach(var pursuer in new[]{m,matron})
                foreach(var (closed,distance) in new[]{(false,6.5f),(false,6.51f),(true,6.5f)})
                    yield return LinenSearch(t,pursuer,Door(-4.9f,34.35f),closed,distance,Check);
            yield return SideCorridor(t,m,Door(-4.9f,34.35f),Check);
            yield return DoorChain(t,matron,Door(2.92f,25.04f),Door(-4.7f,27.55f),Door(-8,26.57f),Check);
            yield return LockerChecks(t,matron,m,warden,Check);
            warden.enabled=false;
            warden.GetComponent<CharacterController>().enabled=false;
            warden.transform.SetPositionAndRotation(guardMark,guardFacing);
            yield return RoarChecks(t,matron,Door(-8,26.57f),Check);
            yield return MatronChecks(t,matron,m,Check);
            yield return WardenChecks(t,warden,passage,Check);
        }
        File.AppendAllText(Log,"Completed\n");
    }
    static IEnumerator CutterChecks(HospitalTour t,WardMonster patient,System.Action<string,bool> check){
        var p=t.player;
        patient.gameObject.SetActive(false);
        p.Teleport(new Vector3(0,.026f,2.3f));
        patient.transform.SetPositionAndRotation(p.transform.position+Vector3.forward*1.55f,Quaternion.identity);
        patient.gameObject.SetActive(true);
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.1f);
        int before=p.Impacts;
        p.Equip(2);
        p.Attack(false);
        yield return new WaitForSeconds(.38f);
        check("Cutter first hit removes two health segments",p.Impacts==before+1&&patient.HP==Mathf.CeilToInt(patient.maxHP*4/6f));
        yield return new WaitForSeconds(.55f);
        check("One press stops after one cutter strike",p.Combo==0&&p.Impacts==before+1&&patient.HP==Mathf.CeilToInt(patient.maxHP*4/6f));
        // Wait out the counterattack before testing the buffered return sweep.
        for(int i=0;i<60&&(patient.Motion=="Attack"||p.Busy);i++)yield return null;
        p.Teleport(patient.transform.position-Vector3.forward*1.28f);
        yield return new WaitForSeconds(.10f);
        p.Attack(false);
        check("Grounded and ready after the counterattack",p.Combo==1);
        yield return new WaitForSeconds(.18f);
        p.Attack(false);
        for(int i=0;i<24&&p.Combo!=2;i++)yield return null;
        check($"Second press starts the cutter return sweep ({p.Combo}, {p.Impacts-before} impacts)",p.Combo==2&&p.Impacts==before+2);
        p.Attack(false);
        yield return new WaitForSeconds(.78f);
        check("Return sweep hits once and cannot chain a third swing",p.Combo==0&&p.Impacts==before+3&&patient.Stunned);
        p.Equip(2);
    }
    static IEnumerator WardenChecks(HospitalTour t,WardMonster guard,HospitalDoor link,System.Action<string,bool> check){
        bool record=System.Environment.GetCommandLineArgs().Contains("-recordWarden");
        foreach(var m in t.floors[0].GetComponentsInChildren<WardMonster>())m.gameObject.SetActive(false);
        var p=t.player;
        var frame=link.transform;
        guard.gameObject.SetActive(true);
        p.Teleport(frame.position+frame.forward*1.04f);
        p.yaw=frame.eulerAngles.y+180;p.transform.rotation=Quaternion.Euler(0,p.yaw,0);p.PlaceCamera(1);
        Physics.SyncTransforms();
        yield return null;
        t.CheckDoors(true);
        check("Storage side opens the keypad",Time.timeScale==0&&!link.Open);
        if(Time.timeScale!=0)yield break;
        var press=typeof(HospitalTour).GetMethod("PressPowerKey",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
        foreach(char c in "4351")press.Invoke(t,new object[]{c});
        var mark=guard.transform.position;
        var local=frame.InverseTransformPoint(mark);
        check($"Warden already at the threshold before the panels slide ({local})",!link.Open&&t.InSequence&&
            local.z<-.6f&&local.z> -1.3f&&Mathf.Abs(local.x)<.08f&&Vector3.Dot(guard.transform.forward,frame.forward)>.95f);
        var exit=t.doors.First(d=>d.transform.parent==t.floors[0].transform&&Vector3.Distance(d.transform.position,new Vector3(13.61f,.026f,34.35f))<.05f);
        bool held=false;
        var hp=p.hp=100;
        for(int i=0;i<230&&t.InSequence;i++){
            yield return null;
            if(record&&i==32)HaewolBuilder.Capture(p.view,"WardenDoor");
            if(link.Open&&Vector3.Distance(guard.transform.position,mark)<.12f)held=true;
            if(record&&i is 75 or 96 or 108 or 120 or 145)HaewolBuilder.Capture(p.view,"Ambush"+i);
        }
        check("Warden holds position throughout first opening",held);
        var at=exit.transform.InverseTransformPoint(p.transform.position);
        bool Blocked()=>Physics.Linecast(exit.transform.TransformPoint(0,1,-.64f),exit.transform.TransformPoint(0,1,.64f),1);
        check($"Warden jams storage, power door stays open (player {at}, guard {guard.transform.position})",
            Mathf.Abs(at.x)<.65f&&at.z>.33f&&at.z<1.48f&&link.Open&&link.heldOpen&&!exit.Open&&Blocked()&&t.WardenBattle&&hp==p.hp);
        for(int i=0;i<20&&!guard.Pursuing;i++)yield return null;
        check("Warden sees Horora across the open threshold",guard.Pursuing);
        guard.Hit(0,mark);
        int hits=0;
        for(int attempt=0;attempt<4;attempt++){
            bool circle=attempt%2==1;
            bool dodge=attempt<2;
            // Start beyond the 4 m slam for a charge, just inside it for a slam.
            var aim=exit.transform.TransformPoint(0,0,1.25f);
            var origin=exit.transform.TransformPoint(0,0,circle?5f:5.65f);
            var body=guard.GetComponent<CharacterController>();
            body.enabled=false;
            guard.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(-exit.transform.forward));
            body.enabled=true;
            p.Teleport(aim);
            p.yaw=exit.transform.eulerAngles.y;p.pitch=23;p.transform.rotation=exit.transform.rotation;p.PlaceCamera(1);
            Physics.SyncTransforms();
            bool Warning()=>circle?guard.WindingSweep:guard.WindingCharge;
            for(int i=0;i<80&&!Warning();i++)yield return null;
            check($"Warden attack {attempt} correct shape",Warning());
            float before=p.hp;
            int count=0;
            for(;count<102&&Warning();count++){
                if(count==20){
                    guard.Hit(200,guard.transform.position);hits++;
                    check("Warden armor keeps active pattern "+attempt,Warning()&&!guard.Motion.StartsWith("Hit"));
                }
                if(count==66&&dodge)p.Teleport(exit.transform.TransformPoint(-2.11f,0,1.12f));
                if(record&&count==53)HaewolBuilder.Capture(p.view,"Warning"+attempt);
                yield return null;
            }
            check($"Warden strike {attempt} after three seconds ({count} ticks)",count>=89&&count<=91);
            check($"Warden strike {attempt} damage {before-p.hp:F2}",Mathf.Abs((before-p.hp)-(dodge?0:100f/3))<.01f&&t.InSequence!=dodge);
            var stop=guard.transform.position;
            bool resting=true;
            for(int i=0;i<89;i++){
                yield return null;
                resting&=!guard.WindingSweep&&!guard.WindingCharge&&Vector3.Distance(stop,guard.transform.position)<.01f;
            }
            check($"Warden rests after strike {attempt}",resting);
            check($"Warden strike {attempt} recovery",!t.InSequence&&p.flashlight.enabled==p.lightOn);
        }
        var duel=exit.transform.TransformPoint(0,0,3.45f);
        var guardBody=guard.GetComponent<CharacterController>();
        guardBody.enabled=false;
        guard.transform.SetPositionAndRotation(duel,Quaternion.LookRotation(-exit.transform.forward));
        guardBody.enabled=true;
        p.Teleport(duel-exit.transform.forward*1.55f);
        p.yaw=exit.transform.eulerAngles.y;p.transform.rotation=exit.transform.rotation;p.PlaceCamera(1);
        Physics.SyncTransforms();
        p.GetComponent<CharacterController>().Move(Vector3.down*.1f);
        yield return null;
        mark=guard.transform.position;
        guard.Hit(64,mark,2);
        hits+=2;
        const int segments=52;
        check("Warden loses two segments to one cutter hit",Mathf.Abs(guard.WardenHealth-(1-hits/(float)segments))<.001f);
        for(int i=hits+1;i<segments;i++){
            guard.Hit(i%2==0?1:guard.maxHP+1,mark);
            check($"Warden withstands hit {i}/{segments}",Mathf.Abs(guard.WardenHealth-(1-i/(float)segments))<.001f&&!guard.Stunned&&!t.InSequence&&!guard.Motion.StartsWith("Hit"));
        }
        var start=p.transform.position;
        var hips=p.visual.GetComponentsInChildren<Transform>().First(b=>b.name=="Hips");
        float peak=0,low=10,retreat=0;
        bool ran=false,fell=false;
        if(p.Tool!=1)p.Equip(1);
        p.Attack(false);
        for(int i=0;i<35&&!t.InSequence;i++)yield return null;
        check($"Depleting segment {segments} starts the counter throw (HP {guard.HP}, player {p.transform.position}, guard {guard.transform.position})",t.InSequence&&guard.HP==0&&guard.WardenHealth==0&&!guard.Pursuing);
        guard.Hit(20,mark);
        for(int i=0;i<310&&t.InSequence;i++){
            yield return null;
            peak=Mathf.Max(peak,hips.position.y);
            if(record&&i is 33 or 50 or 119 or 133 or 146 or 155 or 165 or 184)
                HaewolBuilder.Capture(p.view,"Warden"+i);
            low=Mathf.Min(low,hips.position.y);
            fell|=guard.Stunned;
            ran|=guard.Motion is "Run" or "DuckWalk";
            retreat=Mathf.Max(retreat,Vector3.Distance(mark,guard.transform.position));
        }
        var distance=Vector3.Distance(start,p.transform.position);
        check($"Warden lifts, throws and lands Horora ({peak:F2}/{low:F2} m, travel {distance:F2} m)",peak>1.33f&&low<.38f&&distance>1);
        float outside=exit.transform.InverseTransformPoint(guard.transform.position).z;
        check($"Warden retreats through storage ({retreat:F2} m, exit {outside:F2} m)",!fell&&ran&&outside<-.9f&&!guard.gameObject.activeSelf);
        check("Both doors open after breakthrough",link.Open&&link.heldOpen&&exit.Open&&!Blocked()&&!t.WardenBattle);
        var expected=new[]{"와나 깜짝이야... 무섭습니다.","문 앞에서 기다리고 있는 건 반칙이라구.",
            "일단 괴물이 튀었으니깐 전원 스위치를 가동해볼까..."};
        for(int i=0;i<expected.Length;i++){
            var text=t.opening.canvas.GetComponentsInChildren<UnityEngine.UI.Text>();
            check($"Warden dialogue line {i+1} after disappearance",t.opening.Active&&t.opening.Current==ArrivalDialogue.Scene.WardenEscape&&
                t.opening.Line==i&&!guard.isActiveAndEnabled&&t.BlockInput&&text.Any(x=>x.text.Replace('\n',' ')==expected[i]));
            t.opening.Next();
        }
        yield return null;
        check("Warden scene releases player and light",!t.BlockInput&&p.flashlight.enabled==p.lightOn&&p.GetComponent<CharacterController>().enabled);
        t.SetLevel(1,false);yield return null;
        t.SetLevel(0,true);yield return null;
        check("Escaped Warden stays gone across floor changes",!guard.gameObject.activeInHierarchy);
    }
    // The patient and Horora are on the same side of the door plane, separated by a wall.
    static IEnumerator SideCorridor(HospitalTour t,WardMonster patient,HospitalDoor linen,System.Action<string,bool> check){
        var p=t.player;
        bool open=linen.Open;
        float side=linen.Side;
        linen.Swing(0,-1);
        patient.gameObject.SetActive(false);
        patient.transform.position=new Vector3(-.8f,.025f,38.78f);
        patient.gameObject.SetActive(true);
        p.Teleport(new Vector3(-4.62f,.025f,38.67f));
        Physics.SyncTransforms();
        patient.Hit(1,patient.transform.position);
        bool Entered()=>linen.Open&&patient.transform.position.x< -2&&patient.transform.position.z>35.2f;
        for(int i=0;i<440&&!Entered();i++)yield return null;
        check("Patient routes around the linen wall through an already closed door",Entered()&&patient.Pursuing);
        patient.gameObject.SetActive(false);
        linen.Swing(open?1:0,side);
    }

    static IEnumerator DoorChain(HospitalTour t,WardMonster matron,HospitalDoor south,HospitalDoor lounge,HospitalDoor office,System.Action<string,bool> check){
        var p=t.player;
        var start=new Vector3(2.96f,.026f,23.52f);
        matron.transform.SetPositionAndRotation(start,Quaternion.identity);
        matron.gameObject.SetActive(true);
        matron.Hit(1,start);
        var route=new[]{south,lounge,office};
        var original=route.Select(d=>(door:d,open:d.Open,side:d.Side)).ToArray();
        foreach(var door in route){
            door.Swing(1,door==south?1:-1);
            p.Teleport(door.transform.position+(door==south?Vector3.forward:Vector3.left)*1.28f);
            p.yaw=door==south?180:90;p.transform.rotation=Quaternion.Euler(0,p.yaw,0);p.PlaceCamera(1);
            Physics.SyncTransforms();
            t.CheckDoors(true);
            for(int i=0;i<60&&t.InSequence;i++)yield return null;
            check("Closed door on multi-room route "+door.transform.position,!door.Open&&matron.Pursuing);
        }
        var unit=t.lockers.First(l=>l.gameObject.activeInHierarchy&&Mathf.Abs(l.position.x+9.45f)<.02f);
        p.Teleport(unit.TransformPoint(0,.025f,-1.05f));
        p.yaw=unit.eulerAngles.y;p.transform.rotation=unit.rotation;p.PlaceCamera(1);
        Physics.SyncTransforms();
        bool entered=t.TryLocker(true);
        check("Multi-room hiding releases target",entered&&!matron.Pursuing);
        if(entered){
            // The first door was already being forced when the player hid.
            for(int i=0;i<90&&!south.Open;i++)yield return null;
            check("Pending door opens and the route turns west",south.Open&&!matron.Pursuing);
            foreach(var door in new[]{lounge,office}){
                float expected=door==office?3:.5f;
                var audio=matron.GetComponents<AudioSource>();
                int frames=0;
                while(!door.Open&&frames++<360&&!audio.Any(a=>a.loop&&a.clip&&a.clip.name=="PharmacyKnocks"))yield return null;
                float begin=Time.time;
                while(!door.Open&&Time.time-begin<5)yield return null;
                float elapsed=Time.time-begin;
                check($"Hidden route door {expected:F1}s opened in {elapsed:F2}s",door.Open&&Mathf.Abs(elapsed-expected)<.15f&&!matron.Pursuing);
            }
            float inside=0,peakReturn=0;
            for(int i=0;i<1500&&Vector3.Distance(start,matron.transform.position)>.3f;i++){
                var previous=matron.transform.position;
                if(previous.x< -8)inside+=Time.deltaTime;
                yield return null;
                if(inside>=7&&previous.x> -8){
                    var move=Vector3.ProjectOnPlane(matron.transform.position-previous,Vector3.up);
                    peakReturn=Mathf.Max(peakReturn,move.magnitude/Time.deltaTime);
                }
            }
            float ratio=peakReturn/(p.walkSpeed*.7f);
            check($"Matron return speed {ratio:F2}x",Mathf.Abs(ratio-2f)<.03f);
            check($"Multi-room search and return ({inside:F1}s in office)",inside>=7&&t.Hidden&&!matron.Pursuing&&Vector3.Distance(start,matron.transform.position)<=.3f);
            matron.gameObject.SetActive(false);
            t.ExitLocker();
            for(int i=0;i<120&&t.InSequence;i++)yield return null;
        }
        foreach(var saved in original)saved.door.Swing(saved.open?1:0,saved.side);
        matron.gameObject.SetActive(false);
    }
    static IEnumerator RoarChecks(HospitalTour t,WardMonster matron,HospitalDoor office,System.Action<string,bool> check){
        var p=t.player;
        bool wasOpen=office.Open;
        float side=office.Side;
        foreach(var actor in t.floors[0].GetComponentsInChildren<WardMonster>())actor.gameObject.SetActive(false);
        void Place(float x,float z=26.57f){
            p.Teleport(new Vector3(x,.026f,z));
            Physics.SyncTransforms();
        }
        office.Swing(0,1);
        Place(-9.2f);
        matron.transform.SetPositionAndRotation(new Vector3(-6.8f,.026f,26.57f),Quaternion.LookRotation(Vector3.left));
        matron.gameObject.SetActive(true);
        Physics.SyncTransforms();
        p.enabled=false;
        p.GetComponent<CharacterController>().Move(Vector3.down*.08f);
        p.UpdateGait(2.75f,true);
        for(int i=0;i<8;i++)yield return null;
        check("Closed office blocks sprint detection",!matron.Pursuing);
        office.Swing(1,1);Physics.SyncTransforms();
        yield return null;
        check("Open office passes sprint sound",matron.Pursuing);
        p.UpdateGait(0,false);
        p.enabled=true;
        matron.gameObject.SetActive(false);
        office.Swing(0,1);
        matron.transform.SetPositionAndRotation(new Vector3(-6.8f,.026f,26.57f),Quaternion.LookRotation(Vector3.left));
        matron.gameObject.SetActive(true);
        Physics.SyncTransforms();
        matron.Hit(1,matron.transform.position);
        var voice=matron.GetComponents<AudioSource>().FirstOrDefault(a=>a.clip&&a.clip.name=="MatronRoarA");
        check("Closed unlocked office door blocks first roar",voice&&voice.mute);
        if(voice){
            office.Swing(1,1);Physics.SyncTransforms();yield return null;
            float near=voice.volume;
            check($"Opening door restores nearby roar ({near:F3})",!voice.mute&&near>.54f&&near<.65f);
            Place(-11.8f);yield return null;
            float middle=voice.volume;
            check($"Open door attenuates roar at 5m ({middle:F3})",!voice.mute&&middle<near&&middle>.10f);
            Place(-13.8f);yield return null;
            check($"Open door faint roar at 7m ({voice.volume:F3})",!voice.mute&&voice.volume>0&&voice.volume<near*.055f);
            Place(-9.2f);office.Swing(0,1);Physics.SyncTransforms();yield return null;
            check("Closing the door silences a playing roar",voice.mute);
            Place(-9.2f,28.98f);yield return null;
            check("Closed office also blocks roar off axis",voice.mute);
            office.Swing(1,1);Physics.SyncTransforms();yield return null;
            check("Reopening office restores off-axis roar",!voice.mute&&voice.volume>0);
        }
        matron.gameObject.SetActive(false);
        office.Swing(wasOpen?1:0,side);
        Physics.SyncTransforms();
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
        float ratio=(startZ-matron.transform.position.z)/(.4f*p.runSpeed);
        check($"Matron speed relative to Horora {ratio:F3}",Mathf.Abs(ratio-.7f)<.01f);
        var roar=matron.GetComponents<AudioSource>().FirstOrDefault(a=>a.clip&&a.clip.name=="MatronRoarA");
        check("Nearby recognition roar below full volume",roar&&!roar.mute&&roar.volume>.4f&&roar.volume<=.61f&&!roar.loop);
        p.Teleport(origin+Vector3.right*1.3f);
        p.UpdateGait(1.25f,false);
        yield return new WaitForSeconds(.45f);
        check("Tracks walking target while alerted and in sight",matron.Pursuing&&matron.transform.position.x>.2f);
        p.Teleport(new Vector3(-13,.02f,3));
        for(int i=0;i<145;i++)yield return null;
        check("Keeps chasing beyond the hearing radius",matron.Pursuing);
        for(int i=0;i<8;i++)yield return null;
        check("Matron follows the new target beyond five seconds",matron.Pursuing&&matron.transform.position.x< -1f);
        p.enabled=true;
        Place(matron,2f);
        matron.transform.SetPositionAndRotation(new Vector3(2.25f,.02f,27.3f),Quaternion.LookRotation(Vector3.right));
        p.Teleport(new Vector3(.3f,.02f,25.89f));
        p.transform.rotation=Quaternion.LookRotation(Vector3.back);
        p.yaw=180;
        motor.Move(Vector3.down*.1f);
        Physics.SyncTransforms();
        yield return null;
        p.Attack(false);
        yield return new WaitForSeconds(.45f);
        check("Real strike on the lounge wall alerts blind matron",matron.Pursuing);
        yield return new WaitForSeconds(.24f);
        p.Teleport(new Vector3(.3f,.02f,23.52f));
        bool answered=false;
        for(int i=0;i<228;i++){
            yield return null;
            answered|=i>85&&roar&&roar.clip.name=="MatronRoarB";
        }
        check("Nearby quiet player behind wall remains targeted past five seconds",matron.Pursuing&&!matron.Biting);
        check("Pursuit uses the shorter answering roar",answered);
        p.Teleport(new Vector3(-13,.02f,3));
        yield return new WaitForSeconds(3.8f);
        p.Teleport(new Vector3(.3f,.02f,23.52f));
        yield return null;
        p.Teleport(new Vector3(-13,.02f,3));
        yield return new WaitForSeconds(2f);
        check("Crossing the hearing radius repeatedly preserves pursuit",matron.Pursuing);
        yield return new WaitForSeconds(3.3f);
        check("Leaving the room without shutting a door cannot end pursuit",matron.Pursuing);
        var door=t.doors.Single(d=>d.gameObject.activeInHierarchy&&
            Vector3.Distance(d.transform.position,new Vector3(2.92f,.026f,25.04f))<.05f);
        var entrance=door.transform.position-Vector3.forward*.94f;
        check("Lounge foley imported",new[]{"LoungeGasp","BottleRoll","SqueakyDuck","SqueakyPig","SqueakyFrog","SqueakyWhale","SqueakyBunny","SqueakyTurtle","LoungeYelp"}
            .All(name=>Resources.Load<AudioClip>("Foley/"+name)));
        p.Teleport(entrance);
        p.PlaceCamera(1);
        door.Swing(0,-1);
        Physics.SyncTransforms();
        t.CheckDoors(true);
        int introFrames=0,swings=0,escapeLines=0;
        float hpBefore=p.hp;
        int toolBefore=p.Tool;
        bool guard=false,dodged=false,flinched=false;
        var arcs=new[]{"ArcIn","ArcOut","ArcDown"};
        bool turnedAway=false,firstLine=false,secondLine=false,charged=false,earlyAlert=false;
        while(t.InSequence&&introFrames<1100){
            yield return null;
            introFrames++;
            if(introFrames==63)turnedAway=Vector3.Dot(matron.transform.forward,Vector3.forward)>.9f;
            if(introFrames>60&&!t.LoungeSeen)earlyAlert|=matron.Pursuing;
            charged|=matron.Motion=="Run"&&matron.transform.forward.x>.95f;
            if(t.opening.Active&&t.opening.Current==ArrivalDialogue.Scene.Matron){
                firstLine|=t.opening.Line==0;
                secondLine|=t.opening.Line==1;
            }
            if(!t.LoungeSeen&&p.crowbar.gameObject.activeSelf){
                float spacing=Vector3.Distance(p.transform.position,matron.transform.position);
                guard|=spacing<.95f&&Mathf.Abs(p.crowbar.up.y)<.4f&&p.crowbar.position.y>1.2f;
                dodged|=guard&&spacing>1.14f&&swings==0;
                if(dodged&&swings<arcs.Length&&p.animationPlayer.IsPlaying(arcs[swings]))swings++;
                flinched|=matron.Stunned||matron.Motion.StartsWith("Hit");
            }
            if(t.opening.Active&&t.opening.Current==ArrivalDialogue.Scene.MatronEscape&&
                swings==3&&t.opening.Line==escapeLines)escapeLines++;
        }
        check($"Lounge opening and automatic sequence ({introFrames} frames)",introFrames>=1000&&introFrames<=1050&&door.Open&&t.LoungeSeen);
        check("Nurse faces away, charges the bottle and does not alert early",turnedAway&&charged&&!earlyAlert);
        check("Both thoughts advance before the toy squeaks",firstLine&&secondLine&&!t.opening.Active);
        check("Bar blocks the bite, then Horora retreats and counters",guard&&dodged&&swings==3&&hpBefore==p.hp);
        check("Matron ignores the combo before the two escape lines",!flinched&&matron.HP==matron.maxHP&&escapeLines==2);
        check("Restores selected equipment",p.Tool==toolBefore&&p.crowbar.gameObject.activeSelf==(toolBefore==1)
            &&p.cutters.gameObject.activeSelf==(toolBefore==2)&&!p.streak.emitting);
        check("Lounge releases controls into a live pursuit",!t.BlockInput&&matron.Pursuing&&motor.enabled&&
            matron.GetComponent<CharacterController>().enabled&&p.lightOn==p.flashlight.enabled);
        for(int i=0;i<8;i++)yield return null;
        check("Pursuit survives scripted handoff",matron.Pursuing&&matron.Motion=="Run");
        p.Teleport(entrance);
        p.PlaceCamera(1);
        door.Swing(0,-1);
        Physics.SyncTransforms();
        t.CheckDoors(true);
        for(int i=0;i<40&&t.InSequence;i++)yield return null;
        check("Opening the lounge again skips the encounter",door.Open&&!t.InSequence&&t.LoungeSeen);
        Place(matron,2f);
        var frame=door.transform;
        door.Swing(1,-1);
        matron.transform.SetPositionAndRotation(frame.position+frame.forward*1.96f,Quaternion.LookRotation(-frame.forward));
        p.Teleport(frame.position-frame.forward*1.16f);
        p.yaw=frame.eulerAngles.y;
        p.PlaceCamera(1);
        Physics.SyncTransforms();
        matron.Hit(1,matron.transform.position);
        t.CheckDoors(true);
        check("Player closes the lounge door during pursuit",t.InSequence&&matron.Pursuing);
        for(int i=0;i<90&&t.InSequence;i++)yield return null;
        p.Teleport(frame.position-frame.forward*2.22f);
        AudioSource Knocks()=>matron.GetComponents<AudioSource>().FirstOrDefault(a=>a.loop&&a.clip&&a.clip.name=="PharmacyKnocks");
        for(int i=0;i<120&&!Knocks();i++)yield return null;
        var source=Knocks();
        check("Pounds only at the door without blocking player input",!door.Open&&!t.BlockInput&&
            door.Distance(matron.transform.position)<.75f&&source&&source.loop&&Mathf.Abs(2*source.clip.length/source.pitch-4.5f)<.01f&&
            matron.GetComponents<AudioSource>().Any(a=>a.clip&&a.clip.name.StartsWith("MatronAttack")));
        var shut=door.hinges[0].localRotation;
        int ticks=0;
        while(ticks<150&&Quaternion.Angle(door.hinges[0].localRotation,shut)<.1f){ticks++;yield return null;}
        check($"Door stays shut through 4.5 seconds of blows ({ticks} frames)",ticks>=135&&ticks<=138);
        for(int i=0;i<48&&frame.InverseTransformPoint(matron.transform.position).z>-.2f;i++)yield return null;
        check("Matron opens and crosses the threshold in pursuit",door.Open&&matron.Pursuing&&
            frame.InverseTransformPoint(matron.transform.position).z<-.2f);
        // Close from the opposite side and let Horora reopen it during the first pair.
        Place(matron,2f);
        matron.transform.SetPositionAndRotation(frame.position-frame.forward*1.31f,Quaternion.LookRotation(frame.forward));
        p.Teleport(frame.position+frame.forward*1.15f);
        p.yaw=frame.eulerAngles.y+180;
        p.PlaceCamera(1);
        Physics.SyncTransforms();
        matron.Hit(1,matron.transform.position);
        t.CheckDoors(true);
        for(int i=0;i<90&&t.InSequence;i++)yield return null;
        yield return new WaitForSeconds(.68f);
        check("Matron pounds from the other side too",!door.Open&&door.Distance(matron.transform.position)<.75f&&
            source&&source.loop&&Mathf.Abs(2*source.clip.length/source.pitch-4.5f)<.01f);
        t.CheckDoors(true);
        for(int i=0;i<90&&t.InSequence;i++)yield return null;
        check("Player can interrupt pounding by reopening the door",door.Open&&door.Side>0&&!source.isPlaying);
        door.Swing(0,1);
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
        var still=matron.transform.position;
        p.Teleport(still+matron.transform.forward*2f);
        yield return new WaitForSeconds(.72f);
        check("Blood clears and no repeated damage",!t.BloodOnScreen&&p.hp==85&&!p.Busy);
        for(int i=0;i<122;i++)yield return null;
        check("No movement for five seconds after throwing",matron.Pursuing&&Vector3.Distance(still,matron.transform.position)<.03f);
        for(int i=0;i<11;i++)yield return null;
        check("Resumes pursuit after throw",matron.Pursuing&&Vector3.Distance(still,matron.transform.position)>.12f);
        Place(matron,2f);
        var body=matron.GetComponent<CharacterController>();
        for(int n=1;n<=6;n++){
            var start=matron.transform.position;
            matron.Hit(n%2==0?1:matron.maxHP+1,start);
            bool third=n%3==0;
            yield return new WaitForSeconds(third?.48f:.09f);
            float move=matron.transform.position.z-start.z;
            check($"Matron hit {n} displacement {move:F2}",matron.Pursuing&&!matron.Stunned&&body.enabled&&matron.HP==matron.maxHP
                &&(third?move>1f:Mathf.Abs(move)<.02f));
            if(third){
                var pushed=matron.transform.position;
                for(int i=0;i<54;i++)yield return null;
                check($"Two-second stop after hit {n}",Vector3.Distance(pushed,matron.transform.position)<.02f);
                for(int i=0;i<10;i++)yield return null;
                check($"Walks again after hit {n}",Vector3.Distance(pushed,matron.transform.position)>.08f);
            }
        }
        Place(matron,3.4f);
        matron.Hit(20,matron.transform.position);
        matron.Hit(20,matron.transform.position);
        int frames=0;
        // Keep separation constant until the charge starts.
        for(;frames<258&&!matron.WindingUp;frames++){
            yield return null;
            body.Move(Vector3.forward*(origin.z+3.4f-matron.transform.position.z));
        }
        check($"Eight second wind-up cadence ({frames} frames)",matron.WindingUp&&frames>=239&&frames<=242);
        matron.Hit(20,matron.transform.position);
        check("Invulnerable from first wind-up frame",matron.WindingUp&&!matron.Motion.StartsWith("Hit"));
        for(int i=0;i<30&&!matron.Charging;i++)yield return null;
        matron.Hit(20,matron.transform.position);
        check("Charge ignores knockback hit",matron.Charging&&matron.Motion=="Run");
        for(int i=0;i<28&&!matron.Biting;i++)yield return null;
        matron.Hit(20,matron.transform.position);
        check("Charge contact enters invulnerable bite",matron.Biting&&!matron.Motion.StartsWith("Hit"));
        for(int i=0;i<132&&matron.Biting;i++)yield return null;
        var before=matron.transform.position;
        matron.Hit(20,before);
        yield return new WaitForSeconds(.5f);
        check("Only the next valid hit triggers third-hit push",Vector3.Distance(before,matron.transform.position)>1f);
    }
    static IEnumerator LinenSearch(HospitalTour t,WardMonster actor,HospitalDoor linen,bool closed,float distance,System.Action<string,bool> check){
        var p=t.player;
        var locker=t.lockers.First(l=>l.gameObject.activeInHierarchy&&l.position.x< -2&&l.position.x> -7.9f&&l.position.z>40);
        bool open=linen.Open;
        float side=linen.Side;
        linen.Swing(closed?0:1,-1);
        p.hp=100;
        // Leave clearance for the monster's collider against a closed door.
        p.Teleport(locker.TransformPoint(-.08f,.02f,closed?-1.50f:-1.07f));
        p.yaw=locker.eulerAngles.y;p.transform.rotation=locker.rotation;p.PlaceCamera(1);
        // Hold the monster on the corridor side, directly in line with the door centre.
        var start=new Vector3(-6.11f,.02f,30.77f);
        actor.transform.position=start;
        actor.gameObject.SetActive(true);
        actor.Hit(1,start);
        float x=linen.transform.position.x,dx=p.transform.position.x-x;
        float z=p.transform.position.z-Mathf.Sqrt(distance*distance-dx*dx);
        actor.transform.SetPositionAndRotation(new Vector3(x,.02f,z),Quaternion.LookRotation(Vector3.back));
        Physics.SyncTransforms();
        bool entered=actor.Pursuing&&t.TryLocker(true);
        string label=$"{actor.voice} linen door {(closed?"closed":"open")} {distance:F2}m";
        bool caught=!closed&&distance<=6.5f;
        check(label+" detection on input",entered&&actor.Pursuing==caught);
        if(entered&&caught){
            bool hidden=false;
            for(int i=0;i<540&&t.InSequence;i++){
                yield return null;
                hidden|=t.Hidden;
            }
            check(label+" pulls and attacks",hidden&&!t.InSequence&&!t.Hidden&&p.hp==85);
            actor.gameObject.SetActive(false);
            if(t.Hidden)t.ExitLocker();
            for(int i=0;i<120&&t.InSequence;i++)yield return null;
        }else if(entered){
            bool back=false;
            var state=typeof(WardMonster).GetField("sweep",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            float searchSeconds=0;
            bool walked=false;
            for(int i=0;i<900&&t.InSequence;i++){
                yield return null;
                if(!t.Hidden||actor.Pursuing)continue;
                if(state.GetValue(actor).ToString()=="Search"){
                    searchSeconds+=Time.deltaTime;
                    walked|=actor.Motion=="Walk";
                }
                if(Vector3.Distance(start,actor.transform.position)<.25f){back=true;break;}
            }
            check($"{label} searches for {searchSeconds:F2}s",walked&&Mathf.Abs(searchSeconds-(closed?7:9))<.1f);
            check(label+" returns to corridor",back&&t.Hidden&&!actor.Pursuing&&p.hp==100);
            actor.gameObject.SetActive(false);
            t.ExitLocker();
            for(int i=0;i<120&&t.InSequence;i++)yield return null;
        }
        actor.gameObject.SetActive(false);
        linen.Swing(open?1:0,side);
    }
    static IEnumerator LinenPatrol(HospitalTour t,WardMonster patient,HospitalDoor linen,System.Action<string,bool> check){
        var p=t.player;
        var locker=t.lockers.First(l=>l.gameObject.activeInHierarchy&&l.position.x< -2&&l.position.x> -7.9f&&l.position.z>40);
        bool open=linen.Open;
        float side=linen.Side;
        foreach(bool chasing in new[]{false,true}){
            linen.Swing(chasing?0:1,-1);
            // Start at the linen entrance, looking away for the unwitnessed hide.
            var start=linen.transform.position+Vector3.back*.92f;
            patient.transform.SetPositionAndRotation(start,Quaternion.LookRotation(chasing?Vector3.forward:Vector3.back));
            patient.gameObject.SetActive(true);
            p.Teleport(locker.TransformPoint(0,.025f,-1.05f));
            p.yaw=locker.eulerAngles.y;p.transform.rotation=locker.rotation;p.PlaceCamera(1);
            Physics.SyncTransforms();
            if(chasing)patient.Hit(1,start);
            bool entered=t.TryLocker(true);
            string label=chasing?"after closed-door search":"after unnoticed hide";
            check($"Linen locker {label} accepts entry",entered&&!patient.Pursuing);
            if(entered){
                float inside=0;
                bool resumed=false;
                for(int i=0;i<(chasing?1050:360);i++){
                    yield return null;
                    var at=patient.transform.position;
                    if(at.z>35)inside+=Time.deltaTime;
                    if(t.Hidden&&at.z<32.6f&&Vector3.Distance(start,at)>2.5f&&patient.Motion=="Walk"){
                        resumed=true;break;
                    }
                }
                check($"Patient resumes patrol {label} at {patient.transform.position} ({inside:F1}s inside)",
                    resumed&&t.Hidden&&linen.Open&&!patient.Pursuing&&(!chasing||inside>=7));
                patient.gameObject.SetActive(false);
                t.ExitLocker();
                for(int i=0;i<120&&t.InSequence;i++)yield return null;
            }
            patient.gameObject.SetActive(false);
        }
        linen.Swing(open?1:0,side);
    }
    static IEnumerator OpenEscape(HospitalTour t,WardMonster actor,HospitalDoor linen,System.Action<string,bool> check,bool leaveOnReturn=false){
        foreach(var other in t.floors[0].GetComponentsInChildren<WardMonster>())other.gameObject.SetActive(false);
        var p=t.player;
        var unit=t.lockers.First(l=>l.gameObject.activeInHierarchy&&l.position.x< -2&&l.position.x> -7.9f&&l.position.z>40);
        bool open=linen.Open;
        float side=linen.Side;
        linen.Swing(1,-1);
        var start=new Vector3(-6.24f,.026f,26.57f);
        actor.transform.SetPositionAndRotation(start,Quaternion.identity);
        actor.gameObject.SetActive(true);
        p.Teleport(unit.TransformPoint(0,.025f,-1.05f));
        p.yaw=unit.eulerAngles.y;p.transform.rotation=unit.rotation;p.PlaceCamera(1);
        Physics.SyncTransforms();
        p.hp=100;
        actor.Hit(1,start);
        bool entered=actor.Pursuing&&t.TryLocker(true);
        check($"{actor.voice} distant hide without closing a door",entered&&!actor.Pursuing);
        if(entered&&leaveOnReturn){
            // Exit on the first frame of the return, while the monster is still in the room.
            var returning=typeof(WardMonster).GetProperty("ReturningToPatrol",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            for(int i=0;i<1200&&!(bool)returning.GetValue(actor);i++)yield return null;
            check($"{actor.voice} starts returning inside linen room",t.Hidden&&!actor.Pursuing&&(bool)returning.GetValue(actor)&&actor.transform.position.z>34.35f);
            t.ExitLocker();
            yield return VerifyQuietReturn(t,actor,start,check);
        }else if(entered){
            float inside=0,peak=0;
            bool back=false;
            for(int i=0;i<1500;i++){
                var previous=actor.transform.position;
                yield return null;
                if(actor.transform.position.z>35)inside+=Time.deltaTime;
                if(inside>=9&&previous.z<33){
                    peak=Mathf.Max(peak,Vector3.ProjectOnPlane(actor.transform.position-previous,Vector3.up).magnitude/Time.deltaTime);
                    if(Vector3.Distance(actor.transform.position,start)<.25f){back=true;break;}
                }
            }
            float ratio=peak/(actor.voice==WardVoice.Matron?p.walkSpeed*.7f:.92f);
            check($"{actor.voice} open room search and return ({inside:F1}s in room, {ratio:F2}x)",
                back&&inside>=9&&Mathf.Abs(ratio-2)<.04f&&!actor.Pursuing&&t.Hidden&&p.hp==100);
            if(actor.voice==WardVoice.WardPatient&&back){
                yield return new WaitForSeconds(4);
                check("Patient continues patrol while Horora stays hidden after open room search",
                    t.Hidden&&!actor.Pursuing&&Vector3.Distance(start,actor.transform.position)>1.5f);
            }
            actor.gameObject.SetActive(false);
            t.ExitLocker();
            for(int i=0;i<120&&t.InSequence;i++)yield return null;
        }
        actor.gameObject.SetActive(false);
        linen.Swing(open?1:0,side);
    }
    enum LockerExit { DuringSearch, Returning, AfterReturn }
    static IEnumerator VerifyQuietReturn(HospitalTour t,WardMonster actor,Vector3 start,System.Action<string,bool> check){
        for(int i=0;i<600&&!actor.Pursuing;i++){
            if(!t.InSequence&&Vector3.Distance(start,actor.transform.position)<.25f)break;
            yield return null;
        }
        check($"{actor.voice} finishes return to {start} without detecting quiet locker exit",
            !t.InSequence&&!t.Hidden&&!actor.Pursuing&&Vector3.Distance(start,actor.transform.position)<.25f);
    }
    static IEnumerator DoorEscape(HospitalTour t,WardMonster pursuer,HospitalDoor door,LockerExit exit,System.Action<string,bool> check){
        foreach(var actor in t.floors[0].GetComponentsInChildren<WardMonster>())actor.gameObject.SetActive(false);
        var p=t.player;
        p.hp=100;
        var frame=door.transform;
        var start=frame.position+frame.forward*2.26f;
        pursuer.transform.SetPositionAndRotation(start,Quaternion.LookRotation(-frame.forward));
        pursuer.gameObject.SetActive(true);
        p.Teleport(frame.position-frame.forward*1.28f);
        p.yaw=frame.eulerAngles.y;p.transform.rotation=frame.rotation;p.PlaceCamera(1);
        Physics.SyncTransforms();
        pursuer.Hit(1,start);
        t.CheckDoors(true);
        for(int i=0;i<150&&!pursuer.GetComponents<AudioSource>().Any(a=>a.loop&&a.clip&&a.clip.name=="PharmacyKnocks");i++)yield return null;
        yield return new WaitForSeconds(4.3f);
        check($"{pursuer.voice} keeps chasing at the closed office door",!door.Open&&pursuer.Pursuing);
        var unit=t.lockers.First(l=>l.gameObject.activeInHierarchy&&Mathf.Abs(l.position.x+9.45f)<.02f);
        p.Teleport(unit.TransformPoint(0,.025f,-1.05f));
        p.yaw=unit.eulerAngles.y;p.transform.rotation=unit.rotation;p.PlaceCamera(1);
        Physics.SyncTransforms();
        bool entered=t.TryLocker(true);
        check($"{pursuer.voice} locker input accepted before the opening",entered);
        if(!entered)yield break;
        float inside=0;
        bool back=false,returning=false;
        float search=pursuer.voice==WardVoice.Warden?10:7;
        for(int i=0;i<810;i++){
            yield return null;
            if(frame.InverseTransformPoint(pursuer.transform.position).z<0)inside+=Time.deltaTime;
            else if(inside>=search)returning=true;
            if(exit==LockerExit.DuringSearch&&inside>=5)break;
            if(exit==LockerExit.Returning&&returning)break;
            if(inside>0&&Vector3.Distance(start,pursuer.transform.position)<.25f){back=true;break;}
        }
        bool early=exit==LockerExit.DuringSearch;
        bool timing=exit switch{
            LockerExit.DuringSearch=>inside>=5&&inside<search,
            LockerExit.Returning=>returning&&Vector3.Distance(start,pursuer.transform.position)>.25f,
            _=>back&&inside>=search
        };
        check($"{pursuer.voice} stays unaware until locker exit {exit} ({inside:F1}s inside)",
            door.Open&&timing&&!pursuer.Pursuing&&t.Hidden&&p.hp==100);
        if(exit==LockerExit.AfterReturn)pursuer.gameObject.SetActive(false);
        t.ExitLocker();
        for(int i=0;i<5&&t.Hidden;i++)yield return null;
        if(exit!=LockerExit.AfterReturn)
            check($"{pursuer.voice} immediate locker exit detection {exit}",!t.Hidden&&t.InSequence&&pursuer.Pursuing==early);
        for(int i=0;i<120&&t.InSequence;i++)yield return null;
        if(exit!=LockerExit.AfterReturn){
            yield return null;
            check($"{pursuer.voice} pursuit after exit animation {exit}",!t.InSequence&&pursuer.Pursuing==early);
            if(exit==LockerExit.Returning&&pursuer.voice!=WardVoice.Warden)
                yield return VerifyQuietReturn(t,pursuer,start,check);
            pursuer.gameObject.SetActive(false);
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
        IEnumerator Case(string label,WardMonster actor,bool watching,bool caught,float x,float z,bool both=false,bool alerted=false){
            foreach(var a in new[]{matron,patient,warden})a.gameObject.SetActive(false);
            p.Teleport(unit.TransformPoint(0,.02f,-1.25f));
            p.transform.rotation=unit.rotation;
            p.view.transform.rotation=unit.rotation;
            Place(actor,x,z,watching);
            if(both)Place(patient,1.72f,-3.37f,true);
            Physics.SyncTransforms();
            p.hp=100;
            if(alerted)actor.Hit(1,actor.transform.position);
            else if(label=="RunningMatron"||both){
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
            if(alerted&&!caught)check(label+" pursuing after early locker exit",actor.Pursuing);
            check(label+" control, light and door restored",!t.Hidden&&!t.BlockInput&&motor.enabled&&p.flashlight.enabled==p.lightOn
                &&Quaternion.Angle(hinge.localRotation,Quaternion.identity)<.01f);
            if(caught)check(label+" clear of attacker",Vector3.Distance(actor.transform.position,p.transform.position)>.62f);
            if(both)check("Only nearer witness attacks",patient.Motion!="Attack");
            if(alerted&&!caught){
                // Active hunters can catch the player immediately after the exit animation.
                actor.gameObject.SetActive(false);
                yield break;
            }
            for(int end=frame+14;frame<end;frame++){
                yield return null;
                if(record&&caught&&!both&&frame%2==0)HaewolBuilder.Capture(p.view,"LockerShots/"+label+frame.ToString("D3"),960,540);
            }
            if(record&&caught&&!both)File.AppendAllText(Log,label+" frames "+frame+"\n");
            check(label+" no repeated impact",!p.Busy);
        }
        yield return Case("MatronHearsLocker",matron,false,true,.15f,-3.14f);
        yield return Case("AlertBehind",matron,false,true,.15f,-3.14f,alerted:true);
        yield return Case("AlertPatient",patient,false,true,.15f,-3.14f,alerted:true);
        yield return Case("AlertWarden",warden,false,false,.15f,-3.14f,alerted:true);
        yield return Case("AlertInFront",matron,true,true,.15f,-3.14f,alerted:true);
        yield return Case("RunningMatron",matron,false,true,.15f,-3.14f);
        yield return Case("Patient",patient,true,true,.15f,-3.14f);
        yield return Case("BehindPatient",patient,false,false,.15f,-2.6f);
        yield return Case("Wall",patient,true,false,0,2.65f);
        yield return Case("WallMatron",matron,true,false,0,2.65f);
        yield return Case("Warden",warden,true,false,.1f,-3.14f);
        yield return Case("Both",matron,true,true,.15f,-3.14f,true);
        unit=t.lockers.First(l=>l.gameObject.activeInHierarchy&&l.position.x< -2&&l.position.x> -7.9f&&l.position.z>40);
        hinge=unit.Find("Hinge");
        yield return Case("LinenPatient",patient,false,true,-1.34f,-1.5f,alerted:true);
        yield return Case("LinenMatron",matron,false,true,-1.34f,-1.5f,alerted:true);
    }
}
