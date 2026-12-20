using Ponyeo;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
public static class HaewolReview {
    const string folder="Logs/Hospital/";
    static readonly List<string> rows=new();
    [MenuItem("Horora/Hospital/Play Check")]
    static void Test(){
        if(!EditorApplication.isPlaying)throw new Exception("Play mode only");
        var t=UnityEngine.Object.FindAnyObjectByType<HospitalTour>();
        if(!t||t.Entered)throw new InvalidOperationException("Start Play Check in a fresh Haewol session.");
        if(!t.reviewing)t.StartCoroutine(Isolated(t));
    }
    static System.Collections.IEnumerator Isolated(HospitalTour t){
        t.reviewing=true;
        bool background=Application.runInBackground;
        try{
            Application.runInBackground=true;
            while(t.InSequence)yield return null;
            yield return Exercise(t);
        }finally{
            t.reviewing=false;t.player.enabled=true;Application.runInBackground=background;
        }
    }
    static System.Collections.IEnumerator Exercise(HospitalTour t){
        var p=t.player;var motor=p.GetComponent<CharacterController>();
        var log=new List<string>();
        void Check(string msg,bool ok){
            log.Add((ok?"PASS ":"FAIL ")+msg);
            File.WriteAllLines(folder+"play.txt",log);
        }
        Check("Run multiplier",Mathf.Abs(p.runSpeed/p.walkSpeed-2.2f)<.001f);
        Check("19 Blender clips",p.animationPlayer.GetClipCount()==19);
        Check("No dialogue on spawn",!t.opening.Active&&!t.BlockInput&&!t.Entered);
        Check("Map present but locked before call",t.mapPickup.activeInHierarchy&&!t.mapSparkle.activeSelf&&!t.HasMap&&!t.TryMapPickup(true));
        var lamps=t.grounds.GetComponentsInChildren<FailingLamp>();
        Check("Two independent failing lamps",lamps.Length==2);
        foreach(var l in lamps){
            l.Level(0);Check("Light off "+l.circuit,l.pool.intensity==0&&l.halo.intensity==0);l.Level(1);
        }
        p.yaw=180;p.transform.rotation=Quaternion.Euler(0,180,0);
        motor.Move(p.LimitDrive(Vector3.back*2));
        Check("Room to turn around at spawn",!t.opening.Active&&p.transform.position.z>HospitalTour.ReturnLine+1);
        motor.Move(p.LimitDrive(Vector3.back*4));
        Check("Portrait boundary",t.opening.Active&&t.BlockInput&&(p.view.cullingMask&(1<<9))!=0&&p.CameraFade==0);
        yield return new WaitForSeconds(.45f);
        t.opening.Next();
        yield return new WaitForSeconds(1);
        Check("Road boundary returns view",p.transform.position.z>=HospitalTour.ReturnLine-.002f&&!p.TurningBack&&p.transform.forward.z>.98f&&p.view.transform.forward.z>.97f);
        p.SetCrouch(true);yield return new WaitForSeconds(.44f);
        Check("Crouch stance",p.Crouched&&motor.height<1.4f&&p.animationPlayer.IsPlaying("Crouch"));
        HaewolBuilder.Capture(p.view,"Crouch");
        p.UpdateGait(.7f,false);Check("Crouch locomotion",p.animationPlayer.IsPlaying("Sneak"));
        p.SetCrouch(false);yield return new WaitForSeconds(.35f);
        Check("Stand up",!p.Crouched&&motor.height>1.6f);
        p.Teleport(new Vector3(0,.026f,-2.28f));
        yield return new WaitForSeconds(.4f);
        Check("Closed door collision",Physics.Raycast(new Vector3(0,1,-2.2f),Vector3.forward,2,1));
        Check("Entrance out of reach",!t.AtEntrance());
        p.Teleport(new Vector3(0,.026f,-1.36f));yield return new WaitForSeconds(.28f);
        Check("Entrance proximity",t.AtEntrance());
        t.StartCoroutine(t.Enter());
        yield return new WaitForSeconds(.51f);
        Check("Opening dialogue active",t.opening.sheet&&t.opening.Active&&t.BlockInput);
        var canvas=t.opening.canvas;
        var portrait=canvas.GetComponentsInChildren<UnityEngine.UI.RawImage>().Single(image=>image.texture==t.opening.sheet);
        var previousFace=portrait.uvRect;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=p.view;canvas.planeDistance=.5f;
        for(int i=0;i<5;i++){
            Check("Opening "+(i+1),t.opening.Line==i&&t.BlockInput&&(p.view.cullingMask&(1<<9))!=0&&p.CameraFade==0);
            // Hold the smile across the vlog joke and the serious look across the last two lines.
            if(i>0)Check("Opening expression "+(i+1),portrait.texture==t.opening.sheet&&
                (portrait.uvRect!=previousFace)==(i==1||i==3));
            previousFace=portrait.uvRect;
            Canvas.ForceUpdateCanvases();yield return null;
            HaewolBuilder.Capture(p.view,"Dialogue"+(i+1),1440,810);
            t.opening.Next();
        }
        yield return null;
        float error=0;int samples=0;bool captured=false;
        var cradle=t.receiver.position;
        float wide=p.view.fieldOfView;
        int ringLines=0,callLines=0,barricadeLines=0;
        string[] callers={"호로라","???","호로라","포녀",
            "포녀","포녀","포녀","호로라","포녀","포녀","호로라","포녀","호로라","포녀","포녀"};
        float reactionStart=0;
        while(t.InSequence){
            if(t.opening.Active){
                var panel=t.opening;
                if(panel.Current==ArrivalDialogue.Scene.Ring){
                    Check("Ring "+(++ringLines),t.Ringing&&t.BlockInput&&p.transform.position.z<3&&panel.speaker.text=="호로라");
                }else if(panel.Current==ArrivalDialogue.Scene.Barricade){
                    Check("Barricade "+(++barricadeLines),callLines==callers.Length&&t.blocker.activeSelf&&
                        !t.mapSparkle.activeInHierarchy&&t.BlockInput&&panel.speaker.text=="호로라");
                }else{
                    if(callLines==4){
                        float pause=Time.time-reactionStart;
                        Check("Loracar reaction",panel.Current==ArrivalDialogue.Scene.CallContinued&&panel.Line==0&&
                            pause>=2.95f&&pause<3.25f);
                    }
                    Check("Call "+(callLines+1),!t.Ringing&&!t.phoneRing.isPlaying&&t.BlockInput&&
                        callLines<callers.Length&&panel.speaker.text==callers[callLines]&&Vector3.Distance(t.receiver.position,cradle)>.35f);
                    if(++callLines==4)reactionStart=Time.time;
                }
                if(panel.Line==0||panel.Current==ArrivalDialogue.Scene.CallContinued&&panel.Line==9){
                    yield return new WaitForSeconds(.45f);
                    HaewolBuilder.Capture(p.view,panel.Current.ToString()+panel.Line);
                }
                panel.Next();
            }
            if(t.Reach>.995f){
                error=Mathf.Max(error,t.ContactError);samples++;
                if(!captured&&t.leaves[1].localEulerAngles.y>8){
                    HaewolBuilder.Capture(p.view,"Push");captured=true;
                }
            }
            yield return null;
        }
        Check($"Handle error {error} over {samples} frames",samples>0&&error<.023f);
        Check("Phone replaced and camera restored",ringLines==3&&callLines==callers.Length&&t.receiver.position==cradle&&
            t.phoneCord.enabled&&t.phoneCord.positionCount>200&&!t.phoneLamp.enabled&&p.view.fieldOfView==wide&&t.Entered&&!t.AtEntrance());
        yield return new WaitForSeconds(.45f);
        Check("Control returned",!t.BlockInput&&!t.opening.Active);
        Check("Entrance sealed after the call",barricadeLines==3&&t.blocker.activeSelf&&
            Quaternion.Angle(t.leaves[1].localRotation,Quaternion.identity)<.01f&&p.transform.position.z>1.8f);
        HaewolBuilder.Capture(p.view,"InGame");
        Check("Map ready at the phone",t.mapSparkle.activeInHierarchy&&!t.HasMap&&t.TryMapPickup(false));
        var paper=t.mapPickup.transform;
        var desk=paper.position;
        var mapWrist=p.visual.GetComponentsInChildren<Transform>().First(b=>b.name=="Hand.R");
        Check("Reach before collecting",t.TryMapPickup(true)&&t.InSequence&&t.BlockInput&&
            !t.HasMap&&t.mapPickup.activeSelf&&!t.TryMapPickup(true));
        bool lifted=false;
        int mapLines=0;
        while(t.InSequence){
            if(!t.HasMap&&paper.position.y>desk.y+.16f&&Vector3.Distance(mapWrist.position,paper.position)<.29f)
                lifted=true;
            if(t.opening.Active){
                Check("Map reaction "+mapLines,t.HasMap&&!t.mapPickup.activeSelf&&t.BlockInput&&
                    t.opening.Current==ArrivalDialogue.Scene.MapPickup&&t.opening.Line==mapLines&&t.opening.speaker.text=="호로라");
                mapLines++;
                t.opening.Next();
            }
            yield return null;
        }
        Check("Two map lines",mapLines==2);
        Check("Map lifted by hand, view restored",lifted&&paper.position==desk&&p.view.fieldOfView==wide&&!t.BlockInput);
        Check("Collect map exactly once",t.HasMap&&!t.mapPickup.activeSelf&&
            !t.mapSparkle.activeInHierarchy&&!t.TryMapPickup(true));
        foreach(var axes in new[]{Vector2.left,Vector2.right,Vector2.zero,Vector2.up,Vector2.down}){
            p.Teleport(new Vector3(.50f,.013f,2.23f));
            yield return new WaitForSeconds(.1f);
            Vector3 start=p.transform.position;float top=start.y;
            p.StartStep(axes);
            float health=p.hp;
            p.WardImpact(start+Vector3.forward,null);
            bool evade=axes!=Vector2.up;
            Check("Step damage "+axes,p.Dodging==evade&&p.hp==(evade?health:health-15));
            p.hp=health;
            if(!evade){
                p.Teleport(start);
                yield return new WaitForSeconds(.1f);
                p.StartStep(axes);
            }
            Check("Dodge pose "+axes,p.animationPlayer.IsPlaying("Dodge"));
            float end=Time.time+.66f;
            while(Time.time<end){top=Mathf.Max(top,p.transform.position.y);yield return null;}
            var delta=p.transform.position-start;
            var dir=axes==Vector2.zero?Vector3.back:new Vector3(axes.x,0,axes.y);
            Check("Ground step "+axes+" "+delta,top-start.y<.15f&&motor.isGrounded&&!p.Busy&&Vector3.Dot(dir,delta)>.65f);
        }
        var clinic=t.doors.Single(d=>d.gameObject.activeInHierarchy&&
            Vector3.Distance(d.transform.position,new Vector3(-8,.026f,12.65f))<.05f);
        p.Teleport(clinic.transform.position+Vector3.right*.95f);p.yaw=-90;p.PlaceCamera(1);
        foreach(var line in new[]{ArrivalDialogue.Scene.ClinicBlocked,ArrivalDialogue.Scene.ClinicRetry}){
            t.CheckDoors(true);
            yield return new WaitForSeconds(.42f);
            Check("Clinic obstruction "+line,!clinic.Open&&t.opening.Active&&t.opening.Current==line);
            t.opening.Next();
            while(t.InSequence)yield return null;
        }
        p.Teleport(new Vector3(6.91f,.025f,3.32f));p.yaw=90;p.transform.rotation=Quaternion.Euler(0,90,0);
        yield return new WaitForSeconds(.28f);
        var pharmacy=t.doors.First(d=>d.gameObject.activeInHierarchy&&Mathf.Abs(d.transform.position.x-8)<.02f&&Mathf.Abs(d.transform.position.z-3.3f)<.02f);
        Check("Pharmacy starts wide open",pharmacy.Open&&!t.PharmacyBroken&&!Physics.Raycast(p.transform.position+Vector3.up,Vector3.right,1.5f,1));
        var attacker=t.floors[0].GetComponentsInChildren<WardMonster>(true).Single(m=>m.voice==WardVoice.Crawler);
        Check("Empty before entry",!attacker.gameObject.activeSelf);
        p.Teleport(new Vector3(7.6f,.025f,3.32f));p.yaw=90;p.transform.rotation=Quaternion.Euler(0,90,0);
        t.CheckDoors(false);
        Check("Approach starts ambush without E",t.InSequence);
        bool roared=false;
        while(t.InSequence){
            if(attacker.gameObject.activeSelf&&attacker.Motion=="Idle"&&attacker.transform.position.x<9.3f&&pharmacy.Open)roared=true;
            yield return null;
        }
        p.Teleport(new Vector3(6.91f,.025f,3.32f));p.yaw=90;p.transform.rotation=Quaternion.Euler(0,90,0);
        yield return new WaitForSeconds(.18f);
        Check("Crawler roars, slams and jams the door",roared&&!attacker.gameObject.activeSelf&&t.PharmacyBroken&&!pharmacy.Open&&
            Physics.Raycast(p.transform.position+Vector3.up,Vector3.right,1.5f,1)&&!t.BlockInput);
        Check("Clinic opens inward after pharmacy",clinic.Open&&
            !Physics.Raycast(clinic.transform.position+Vector3.right*.9f+Vector3.up,Vector3.left,1.8f,1));
        motor.Move(p.LimitTorchApproach(Vector3.right*.94f));
        yield return new WaitForSeconds(.31f);
        Check("Torch blocks forward approach "+p.transform.position+" lens "+p.torchLens.position,
              p.transform.position.x<7.54f&&p.transform.position.x>7.16f&&p.torchLens.position.x<7.92f);
        Check("Back and slide allowed",p.LimitTorchApproach(Vector3.left*.1f).x<-.099f&&p.LimitTorchApproach(Vector3.forward*.1f).z>.099f);
        p.Teleport(new Vector3(7.44f,.025f,3.32f));p.yaw=90;p.transform.rotation=Quaternion.Euler(0,90,0);
        yield return new WaitForSeconds(.44f);
        var light=p.flashlight;
        float power=light.intensity,cone=light.spotAngle;
        bool SteadyBeam()=>light.enabled&&Mathf.Approximately(light.intensity,power)&&Mathf.Approximately(light.spotAngle,cone);
        Check("Close beam "+cone,SteadyBeam()&&cone>40&&cone<60&&power>0&&light.shadowNormalBias==0);
        HaewolBuilder.Capture(p.view,"CloseLight");
        float WristAngle()=>Vector3.Angle(p.leftPalm.position-p.leftElbow.position,(p.leftIndex.position+p.leftLittle.position)*.5f-p.leftPalm.position);
        var bounds=p.torchParts[0].bounds;
        Check("Rodin torch fit "+bounds.size,bounds.size.magnitude>.16f&&bounds.size.magnitude<.3f&&bounds.Contains(p.torchLens.position-(p.torchAim.position-p.torchLens.position).normalized*.08f));
        Check("Held wrist "+WristAngle(),WristAngle()<12);
        // Straight joint positions can still hide a twisted, pinched wrist.
        var sleeve=p.visual.GetComponentsInChildren<SkinnedMeshRenderer>()
            .First(s=>s.bones.Contains(p.leftElbow)&&s.bones.Contains(p.leftPalm));
        var bind=sleeve.sharedMesh.bindposes;
        var bones=sleeve.bones;
        var neutral=(bind[Array.IndexOf(bones,p.leftElbow)]*bind[Array.IndexOf(bones,p.leftPalm)].inverse).rotation;
        float wristRotation=Quaternion.Angle(neutral,p.leftPalm.localRotation);
        Check($"Torch wrist rotation from bind {wristRotation:F1}",wristRotation<15);
        p.Teleport(new Vector3(7.7f,.025f,3.32f));p.yaw=90;p.transform.rotation=Quaternion.Euler(0,90,0);
        yield return new WaitForSeconds(.42f);
        Check("Contact beam "+light.spotAngle+" intensity "+light.intensity,SteadyBeam()&&light.transform.position.x<7.62f);
        Check("Turn against door retracts hand "+p.torchLens.position,p.torchLens.position.x<7.93f&&p.leftPalm.position.x<7.91f);
        HaewolBuilder.Capture(p.view,"ContactLight");
        t.CheckDoors(true);
        yield return new WaitForSeconds(.55f);
        Check("Broken handle on E",t.opening.Active&&t.opening.Current==ArrivalDialogue.Scene.BrokenHandle);
        t.opening.Next();
        while(t.InSequence)yield return null;
        Check("Broken pharmacy cannot reopen",!pharmacy.Open&&!t.InSequence);
        foreach(var at in new[]{new Vector3(-10.2f,.026f,17),new Vector3(-2.85f,.026f,15.75f)}){
            var locked=t.doors.First(d=>Vector3.Distance(d.transform.position,at)<.05f);
            p.Teleport(at-Vector3.forward*.61f);
            yield return new WaitForSeconds(.16f);
            for(int attempt=0;attempt<2;attempt++){
                t.CheckDoors(true);
                yield return new WaitForSeconds(.42f);
                Check("Locked door "+at+" attempt "+attempt,!locked.Open&&t.opening.Active&&
                    t.opening.Current==ArrivalDialogue.Scene.LockedDoor&&t.opening.speaker.text=="호로라");
                t.opening.Next();
                while(t.InSequence)yield return null;
            }
        }
        p.Teleport(new Vector3(7.33f,.02f,40.21f));yield return new WaitForSeconds(.33f);
        Check("Electrical equipment is not a locker",!t.TryLocker(false));
        foreach(float offset in new[]{0f,5f}){
            p.Teleport(new Vector3(-13.55f,.026f,1.267f+offset));
            p.transform.rotation=Quaternion.Euler(0,180,0);p.yaw=180;p.pitch=1;
            yield return new WaitForSeconds(.48f);
            HaewolBuilder.Capture(p.view,offset==0?"Mirror":"MirrorWomen");
        }
        p.Teleport(new Vector3(-13.55f,.026f,.89f));p.yaw=180;p.pitch=50;p.transform.rotation=Quaternion.Euler(0,180,0);
        yield return new WaitForSeconds(.44f);
        HaewolBuilder.Capture(p.view,"SinkLight");
        Check("Sink beam "+light.intensity,SteadyBeam());
        p.Teleport(new Vector3(-4.09f,.485f,3.13f));
        yield return new WaitForSeconds(.56f);
        var feet=p.visual.GetComponentsInChildren<Transform>().Where(b=>b.name.StartsWith("Foot.")).ToArray();
        Check("Bench seat height "+p.transform.position.y+" feet "+string.Join(",",feet.Select(b=>b.position.y)),motor.isGrounded&&p.transform.position.y<.48f&&p.transform.position.y>.36f);
        p.Teleport(new Vector3(0,.026f,4.1f));yield return new WaitForSeconds(.35f);
        Check("Far beam",SteadyBeam());
        p.Teleport(new Vector3(12.2f,.025f,4.65f));p.yaw=84;p.transform.rotation=Quaternion.Euler(0,84,0);
        bool stable=true;
        for(int i=0;i<=18;i++){
            p.pitch=10+i*2;p.yaw=68+i*2;
            yield return null;
            stable&=SteadyBeam();
        }
        Check("Pharmacy cart edge sweep",stable);
        // A small pan beside the drug shelf used to swap shoulders. Measure
        // the beam on a fixed plane so changes in the hit surface don't count.
        p.Teleport(new Vector3(12,.025f,5.95f));p.pitch=30;p.yaw=-90;
        p.PlaceCamera(1);
        var lamp=light.transform;
        Vector3 BeamSpot()=>lamp.position+lamp.forward*((10-lamp.position.x)/lamp.forward.x);
        var previousSpot=BeamSpot();
        float maxStep=0;
        bool aligned=true;
        for(int i=1;i<=180;i++){
            p.yaw=-90+4*Mathf.Sin(i*4f/60);
            p.PlaceCamera(1f/60);
            var spot=BeamSpot();
            maxStep=Mathf.Max(maxStep,Vector3.Distance(previousSpot,spot));
            previousSpot=spot;
            aligned&=SteadyBeam()&&lamp.forward==p.view.transform.forward&&lamp.position==p.view.transform.position;
        }
        Check($"Pharmacy shelf pan, max beam step {maxStep:F3} m",aligned&&maxStep<.025f);
        p.Teleport(new Vector3(0,.026f,4.1f));yield return new WaitForSeconds(.35f);
        Check("Torch starts on",p.TorchEquipped&&p.lightOn&&p.flashlight.enabled);
        p.Equip(0);
        yield return new WaitForEndOfFrame();
        Check("Unlit torch stays in grip",p.TorchEquipped&&!p.lightOn&&!p.flashlight.enabled&&p.torchParts.Length>0&&p.torchParts.All(r=>r.enabled)&&WristAngle()<12);
        p.Equip(1);p.Equip(0);
        yield return new WaitForEndOfFrame();
        Check("Torch power restored",p.TorchEquipped&&p.lightOn&&p.flashlight.enabled);
        p.view.transform.position=p.transform.position+new Vector3(1.7f,1.1f,.45f);p.view.transform.LookAt(p.rightPalm.position);
        HaewolBuilder.Capture(p.view,"Grip");
        p.view.transform.position=p.leftPalm.position+new Vector3(-.54f,.094f,.193f);p.view.transform.LookAt(p.leftPalm.position);
        HaewolBuilder.Capture(p.view,"TorchGrip");
        Check("Independent hands",p.Tool==1&&p.TorchEquipped&&p.crowbar.gameObject.activeSelf);
        p.Attack(true);yield return new WaitForSeconds(.63f);
        Check("Single swing only",p.Impacts==1&&p.Combo==0);
        p.Attack(false);
        yield return new WaitForSeconds(.16f);p.Attack(false);
        while(p.Combo==1)yield return null;
        Check("Reverse swing",p.Combo==2&&p.animationPlayer.IsPlaying("ArcOut"));
        yield return new WaitForSeconds(.17f);p.Attack(true);
        while(p.Combo==2)yield return null;
        Check("Overhead swing",p.Combo==3&&p.animationPlayer.IsPlaying("ArcDown"));
        yield return new WaitForSeconds(.41f);
        HaewolBuilder.Capture(p.view,"Swing");
        yield return new WaitForSeconds(.49f);
        Check("Three hits then reset",p.Impacts==4&&p.Combo==0&&!p.flash.enabled);
        p.Equip(2);Check("Cutter replaces bar",!p.crowbar.gameObject.activeSelf&&p.cutters.gameObject.activeSelf);
        p.Attack(false);
        yield return new WaitForSeconds(.18f);p.Attack(false);
        while(p.Combo==1)yield return null;
        Check("Buffered cutter return sweep",p.Combo==2&&p.animationPlayer.IsPlaying("ArcOut"));
        yield return new WaitForSeconds(.30f);HaewolBuilder.Capture(p.view,"CutterSwing");
        p.Attack(false);
        yield return new WaitForSeconds(.58f);
        Check("Cutters stop at two hits",p.Impacts==6&&p.Combo==0);
        p.Equip(2);p.Attack(false);
        yield return new WaitForSeconds(.142f);p.Attack(false);
        while(p.Combo==1)yield return null;
        Check("Punch into kick",p.Combo==2&&p.animationPlayer.IsPlaying("FlyKick"));
        yield return new WaitForSeconds(.41f);
        HaewolBuilder.Capture(p.view,"Kick");
        yield return new WaitForSeconds(.48f);
        Check("Two unarmed hits",p.Impacts==8&&p.Combo==0);
        var locker=t.lockers.First(a=>a.position.x>14&&a.position.z<7.2f);
        p.Teleport(locker.TransformPoint(0,.025f,-1.38f));yield return new WaitForSeconds(.3f);
        Check("Pharmacy locker prompt",t.TryLocker(false)&&t.hidePrompt&&t.CanHide);
        HaewolBuilder.Capture(p.view,"Locker");
        t.TryLocker(true);yield return new WaitForSeconds(1.36f);HaewolBuilder.Capture(p.view,"LockerOpen");
        yield return new WaitForSeconds(1.81f);
        Check("Concealed",t.Hidden&&!motor.enabled&&!p.flashlight.enabled&&t.BlockInput);
        t.ExitLocker();
        yield return new WaitForSeconds(2.2f);
        Check("Leave locker",!t.Hidden&&motor.enabled&&p.flashlight.enabled&&!t.BlockInput&&motor.isGrounded);
        for(int i=1;i<4;i++){
            t.SetLevel(i,false);yield return new WaitForSeconds(.32f);
            Check("Floor "+(i+1),motor.isGrounded&&t.floors[i].activeSelf);
        }
        for(int i=2;i>=0;i--){
            t.SetLevel(i,true);yield return new WaitForSeconds(.35f);
            Check("Back to "+(i+1),motor.isGrounded&&t.floors[i].activeSelf);
        }
        Check("Map still collected on return",t.HasMap&&!t.mapPickup.activeInHierarchy);
        p.animationPlayer.Stop();
        yield return new WaitForSeconds(.23f);
        Check("Recover interrupted idle",p.animationPlayer.IsPlaying("Idle"));
        p.enabled=false;
        foreach(bool running in new[]{false,true}){
            float speed=running?p.runSpeed:p.walkSpeed;
            string name=running?"Run":"Walk";
            p.UpdateGait(speed,running);
            yield return new WaitForSeconds(.24f);
            p.animationPlayer.Stop();
            p.UpdateGait(speed,running);
            yield return new WaitForSeconds(.29f);
            var anim=p.animationPlayer;
            float marker=anim[name].time;
            yield return new WaitForSeconds(.18f);
            Check("Resume "+name+" after forced stop",anim.IsPlaying(name)&&Mathf.Abs(anim[name].time-marker)>.025f);
        }
        p.enabled=true;
        p.Teleport(new Vector3(1,.025f,41.54f));
        yield return new WaitForSeconds(.2f);
        int blocked=0,near=0,leaks=0;
        var bodyMesh=p.visual.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="Twins_Body");
        Check("Character dither shader",bodyMesh.sharedMaterials.All(m=>m.shader.name=="Horora/Character"&&m.shader.isSupported));
        var gear=p.torchParts.Concat(p.crowbar.GetComponentsInChildren<Renderer>(true))
            .Concat(p.cutters.GetComponentsInChildren<Renderer>(true)).ToArray();
        Check("Held items share the character fade",gear.Length>=3&&gear.SelectMany(r=>r.sharedMaterials)
            .All(m=>m.shader.name=="Horora/Equipment"&&m.shader.isSupported));
        foreach(int tilt in new[]{0,45,-24}){
            p.pitch=tilt;
            for(int angle=0;angle<360;angle+=5){
                p.yaw=angle;p.PlaceCamera(1f/60);
                var pos=p.view.transform.position;
                if(Physics.CheckSphere(pos,.11f,1,QueryTriggerInteraction.Ignore))blocked++;
                float distance=Vector3.Distance(pos,p.transform.position+Vector3.up*1.42f);
                if(distance<.39f||(p.view.cullingMask&(1<<9))==0)leaks++;
                if(distance<.85f){
                    near++;
                    if(p.CameraFade<=0||p.CameraFade>=1)leaks++;
                }
            }
        }
        Check($"Wall orbit 216 samples, blocked {blocked}, close {near}, fade or clearance errors {leaks}",blocked==0&&near>0&&leaks==0);
        p.pitch=5;p.yaw=180;yield return new WaitForSeconds(.3f);
        HaewolBuilder.Capture(p.view,"Wall");
        p.Teleport(new Vector3(0,.025f,5.8f));yield return new WaitForSeconds(.34f);
        Check("Player opaque again",(p.view.cullingMask&(1<<9))!=0&&p.CameraFade==0);
        Check("Completed",true);
    }
    [MenuItem("Horora/Hospital/Review")]
    public static void Review(){
        if(EditorApplication.isPlaying||EditorSceneManager.GetActiveScene().isDirty)throw new Exception("Save first");
        var tour=UnityEngine.Object.FindAnyObjectByType<HospitalTour>();
        if(!tour)throw new Exception("Open Haewol scene");
        var p=tour.player;var c=p.view;var beam=p.flashlight;
        rows.Clear();
        void Shot(string name,Vector3 from,Vector3 to,bool use=true){
            c.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from));beam.enabled=use;
            HororaPlayer.ConfigureHospitalBeam(beam);
            beam.transform.SetPositionAndRotation(from,c.transform.rotation);
            HaewolBuilder.Capture(c,name,960,540);
        }
        try{
            HaewolBuilder.Capture(c,"Arrival");
            p.transform.position=new Vector3(0,0,-28);
            Shot("Road",new Vector3(.45f,2.98f,-19.82f),new Vector3(0,0,-17.5f),false);
            Shot("Forest",new Vector3(-.59f,1.67f,-17.52f),new Vector3(-4.54f,1.94f,-11.23f),false);
            Shot("Lamp",new Vector3(-1.02f,1.47f,-16.41f),new Vector3(-3.04f,3.18f,-13.2f),false);
            Shot("Asphalt",new Vector3(-.24f,2.76f,-16.22f),new Vector3(-1,0,-13.36f),false);
            Shot("Canopy",new Vector3(.14f,1.23f,-3.76f),new Vector3(-1.45f,2.6f,-.6f),false);
            Shot("Verge",new Vector3(2.98f,1.38f,-17.28f),new Vector3(3.92f,0,-16.53f));
            p.transform.position=new Vector3(0,0,-14);
            Shot("Behind",new Vector3(0,1.56f,-23),new Vector3(0,1.88f,-36),false);
            Shot("BehindLit",new Vector3(0,1.56f,-23),new Vector3(0,1.33f,-34));
            p.transform.position=new Vector3(0,0,-28);
            Shot("Hills",new Vector3(-1f,1.82f,-18),new Vector3(-19,3.7f,-26),false);
            Shot("Sign",new Vector3(0,1.62f,-8),new Vector3(0,3.36f,-3.2f),false);
            Shot("Broken",new Vector3(-1.93f,3.12f,-5.45f),new Vector3(-2.43f,4.56f,-4.2f),false);
            Shot("Entrance",new Vector3(.5f,1.52f,-6),new Vector3(0,1.6f,-.8f),false);
            tour.SetDoor(1);
            Shot("Threshold",new Vector3(.32f,1.5f,-3.31f),new Vector3(0,1.25f,6));
            tour.SetAtmosphere(true);
            foreach(var door in tour.doors)door.Swing(1,door.stall?1:-1);
            Shot("Lobby",new Vector3(.45f,1.55f,1.15f),new Vector3(0,1.54f,9));
            Shot("Blackout",new Vector3(.45f,1.55f,1.15f),new Vector3(0,1.54f,9),false);
            Shot("Nurses",new Vector3(3.8f,1.65f,25.59f),new Vector3(-1.42f,1.15f,29.45f));
            Shot("Emergency",new Vector3(-9.14f,1.6f,18.5f),new Vector3(-12.8f,1.21f,21.3f));
            Shot("Pharmacy",new Vector3(9.05f,1.6f,2.4f),new Vector3(11.5f,1.23f,5.45f));
            Shot("StoreLink",new Vector3(10.52f,1.45f,39.3f),new Vector3(14.51f,1.16f,39.1f));
            Shot("Stock",new Vector3(-5,1.55f,34.55f),new Vector3(-5.3f,1.14f,39.63f));
            Shot("Window",new Vector3(13.97f,1.56f,3.1f),new Vector3(16,1.93f,2.8f),false);
            Shot("Duty",new Vector3(.26f,1.52f,27.1f),new Vector3(.27f,1.69f,25.22f));
            Shot("Fuses",new Vector3(7.18f,1.49f,40.32f),new Vector3(7.1f,1.49f,41.63f));
            Shot("Ceiling",new Vector3(6.19f,1.52f,10.83f),new Vector3(6.42f,3.56f,12.15f));
            Shot("Shards",new Vector3(-1.72f,1.69f,3.7f),new Vector3(-1.9f,.01f,4.33f));
            Shot("Electric",new Vector3(4.22f,1.57f,35.27f),new Vector3(6.83f,1.32f,38.54f));
            Shot("WC",new Vector3(-10.72f,1.58f,3.61f),new Vector3(-14.75f,1.25f,2.35f));
            Shot("Urinals",new Vector3(-14.05f,1.13f,1.27f),new Vector3(-15.6f,.67f,1.81f));
            Shot("Stalls",new Vector3(-14.54f,1.55f,1.32f),new Vector3(-13.81f,1.04f,4.45f));
            Shot("Women",new Vector3(-11.21f,1.56f,6.58f),new Vector3(-13.69f,1.21f,9.45f));
            Shot("Reception",new Vector3(.58f,1.55f,5.54f),new Vector3(.06f,1.52f,9));
            Shot("Desk",new Vector3(3.45f,1.67f,12.35f),new Vector3(.61f,1.1f,9.62f));
            Shot("Seats",new Vector3(1.68f,1.46f,1.15f),new Vector3(4.13f,.7f,3.35f));
            Shot("Tiles",new Vector3(-1.41f,2.5f,3.52f),new Vector3(-.43f,0,4.82f));
            p.transform.position=new Vector3(0,0,6);
            Shot("Exit",new Vector3(.04f,1.46f,3.44f),new Vector3(0,1.41f,-.42f));
            p.transform.position=new Vector3(0,0,-28);
            Shot("WCDoor",new Vector3(-4.95f,1.57f,1.4f),new Vector3(-8,1.94f,1.65f));
            Shot("Dispensary",new Vector3(10.55f,1.61f,11.22f),new Vector3(12.82f,1.18f,14.38f));
            Shot("Screen",new Vector3(-12.896f,1.25f,2.254f),new Vector3(-15.96f,1.33f,1.96f));
            Shot("Hinge",new Vector3(.038f,1.62f,.256f),new Vector3(1.405f,1.26f,.081f));
            Shot("Clinical",new Vector3(-6.31f,1.52f,8.53f),new Vector3(-7.24f,1.55f,13.5f));
            foreach(var door in tour.doors)door.Swing(1,door.stall?1:-1);
            Physics.SyncTransforms();
            var motor=p.GetComponent<CharacterController>();
            for(int f=0;f<4;f++){
                for(int k=0;k<4;k++)tour.floors[k].SetActive(k==f);
                tour.grounds.SetActive(f==0);Physics.SyncTransforms();
                Grid(f,motor);
            }
        } finally {
            File.WriteAllLines(folder+"walk.txt",rows);
            EditorSceneManager.OpenScene(HaewolBuilder.Path);
        }
    }
    static void Grid(int level,CharacterController m){
        var plan=HaewolBuilder.Plan(level);const int w=161,h=316;
        int start=level==1?85+302*w:80+(level==0?5:115)*w;
        Vector3 P(int id)=>new((id%w-80)*.2f,.02f,(id/w-105)*.2f);
        int[] prev=new int[w*h];Array.Fill(prev,-1);
        Queue<int> q=new();q.Enqueue(start);prev[start]=start;
        int[] offsets={1,-1,w,-w};
        while(q.Count>0){
            int a=q.Dequeue();
            foreach(int d in offsets){
                int b=a+d;if(b<0||b>=prev.Length||prev[b]!=-1||b%w==0||b%w==w-1)continue;
                Vector3 p=P(b);
                if(Physics.CheckCapsule(p+Vector3.up*.35f,p+Vector3.up*1.4f,.31f,1,QueryTriggerInteraction.Ignore)){prev[b]=-2;continue;}
                prev[b]=a;q.Enqueue(b);
            }
        }
        void Walk(float x,float z,string name,float limit){
            Vector3 target=new(x,.02f,z);int best=-1;float dist=100;
            for(int i=0;i<prev.Length;i++)if(prev[i]>=0){
                float dd=(P(i)-target).sqrMagnitude;if(dd<dist){dist=dd;best=i;}
            }
            List<int> path=new();for(int id=best;id!=start;id=prev[id])path.Add(id);
            path.Reverse();m.enabled=false;m.transform.position=P(start);m.enabled=true;Physics.SyncTransforms();
            foreach(int id in path){
                var delta=P(id)-m.transform.position;delta.y=-.04f;m.Move(Vector3.ClampMagnitude(delta,.23f));
            }
            var err=Vector2.Distance(new Vector2(x,z),new Vector2(m.transform.position.x,m.transform.position.z));
            rows.Add((err<=limit?"PASS ":"FAIL ")+(level+1)+"F "+name+" target "+target+" actual "+m.transform.position+" distance "+(path.Count*.2f).ToString("F1"));
        }
        foreach(var l in plan.fixtures.Where(it=>it.name=="HideLocker"))Walk(l.x,l.z-1.02f,"locker",.38f);
        foreach(var r in plan.rooms)Walk(r.x,r.z,r.name,1.02f);
        foreach(var d in plan.doors.Where(x=>x.z>0&&x.z<42)){
            Walk(d.x,d.z,"threshold",.32f);
        }
        if(level<3)Walk(1,40.7f,"stairs",.35f);
    }
}
