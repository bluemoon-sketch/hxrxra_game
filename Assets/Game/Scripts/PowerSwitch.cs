using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        Transform powerLever;
        MeshFilter fusePanel,switchPlate;
        MeshFilter generatorFuse;
        bool generatorFuseTaken;
        readonly Transform[] replacements=new Transform[2];
        int fuseCount,installedFuses;
        bool aimingFuses,mainOn;
        bool FusesFull=>installedFuses==replacements.Length;

        void PreparePowerSwitch(){
            var floor=floors[0].transform;
            var panel=floor.Find("FusePanel");
            fusePanel=panel.GetComponentInChildren<MeshFilter>();
            var cartridge=floor.Find("Cartridge");
            PrepareFuseCase(floor,cartridge);
            for(int i=0;i<replacements.Length;i++){
                var part=replacements[i]=Instantiate(cartridge,floor,false);
                part.name=i==0?"F2":"F5";
                part.localPosition=new Vector3(panel.localPosition.x+(i==0?-.201f:.201f),1.406f,41.594f);
                part.gameObject.SetActive(false);
            }
            var assembly=new GameObject("Main disconnect").transform;
            assembly.SetParent(floor,false);
            assembly.localPosition=new Vector3(panel.localPosition.x,.891f,41.648f);

            // Seat the Rodin terminal housing backwards against the wall, beneath F3 and F4.
            var housing=WardProp.Place(assembly,"PowerPad",new Vector3(0,-.186f,.16f),0,1,false,Vector3.one);
            housing.localScale=new Vector3(4.12f,1,3.86f);
            var legend=PlaceSheet(assembly,"Switch legend",Resources.Load<Texture2D>("WardClutter/PowerLegend"),0);
            legend.localPosition=new Vector3(0,0,.052f);
            legend.localRotation=Quaternion.identity;
            legend.localScale=new Vector3(.676f/.084f,.338f/.126f,2);
            switchPlate=legend.GetComponentInChildren<MeshFilter>();

            // The two meshes share a pivot at the retaining nut on the MAIN plate.
            var toggle=Instantiate(Resources.Load<GameObject>("FuseCase/MainSwitch"),assembly,false).transform;
            toggle.localPosition=new Vector3(0,0,-.025f);
            var finish=Resources.Load<Material>("FuseCase/MainSwitch");
            foreach(var face in toggle.GetComponentsInChildren<MeshRenderer>())face.sharedMaterial=finish;
            powerLever=new GameObject("Switch pivot").transform;
            powerLever.SetParent(assembly,false);
            powerLever.localPosition=toggle.localPosition;
            toggle.Find("Toggle").SetParent(powerLever,false);
            SetPowerLever(0);
        }

        void PrepareFuseCase(Transform floor,Transform cartridge){
            // Open spare rack to the left of the three generator cabinets.
            var rack=new GameObject("Generator fuse case").transform;
            rack.SetParent(floor,false);
            rack.localPosition=new Vector3(-14.74f,1.083f,41.788f);
            var back=rack.gameObject.AddComponent<BoxCollider>();
            back.center=new Vector3(0,.408f,-.08f);
            back.size=new Vector3(1,.816f,.18f);
            var shell=Instantiate(floor.Find("FusePanel"),rack,false);
            shell.localPosition=Vector3.back*.062f;
            shell.localScale=Vector3.Scale(shell.localScale,new Vector3(.84f,1,1.52f));
            var tint=new MaterialPropertyBlock();
            void Stain(Transform part,Color color){
                var surface=part.GetComponentInChildren<MeshRenderer>();
                surface.GetPropertyBlock(tint);
                tint.SetColor("_BaseColor",color);
                surface.SetPropertyBlock(tint);
            }
            var socket=floor.Find("FuseBase");
            for(int i=-2;i<=2;i++){
                var holder=Instantiate(socket,rack,false);
                holder.localPosition=new Vector3(i*.134f,.278f,-.137f);
                if(i==-1||i==2)continue;
                var fuse=Instantiate(cartridge,rack,false);
                fuse.localPosition=new Vector3(i*.134f,.323f,-.194f);
                if(i!=0){
                    Stain(fuse,i<0?new Color(.19f,.115f,.075f):new Color(.13f,.12f,.11f));
                    continue;
                }
                generatorFuse=fuse.GetComponentInChildren<MeshFilter>();
                var center=generatorFuse.GetComponent<MeshRenderer>().bounds.center;
                fuseGlint=PickupSparkle(generatorFuse.transform,center-Vector3.forward*.04f);
                generatorFuse.gameObject.SetActive(false);
            }
            MountCaseDoors(rack);
        }

        enum CaseState { Locked, Inspected, Open }
        CaseState fuseCaseState;
        Transform caseLeft,caseRight,caseLock,caseTool;
        SkinnedMeshRenderer caseJaws;
        MeshFilter caseBrass;
        GameObject lockGlint,fuseGlint;
        Mesh intactLock,cutLock;
        bool CanCutFuseLock=>fuseCaseState==CaseState.Inspected&&player.Tool==2;
        MeshFilter GeneratorSelection=>fuseCaseState==CaseState.Open?generatorFuse:caseBrass;

        void MountCaseDoors(Transform rack){
            var hardware=Instantiate(Resources.Load<GameObject>("FuseCase/Hardware"),rack,false).transform;
            hardware.localPosition=new Vector3(0,.408f,-.26f);
            Transform Pivot(string label,float x){
                var pivot=new GameObject(label).transform;
                pivot.SetParent(hardware,false);
                pivot.localPosition=Vector3.right*x;
                return pivot;
            }
            caseLeft=Pivot("Left hinge",-.49f);
            caseRight=Pivot("Right hinge",.49f);
            caseLock=Pivot("Shackle",0);
            caseTool=Pivot("Bolt cutters",0);
            var enamel=Resources.Load<Material>("FuseCase/Enamel");
            foreach(var leaf in new[]{"LeafA","LeafB"}){
                var door=hardware.Find(leaf);
                var surface=door.GetComponent<MeshRenderer>();
                surface.sharedMaterial=enamel;
                door.SetParent(surface.bounds.center.x<hardware.position.x?caseLeft:caseRight,true);
            }
            // Retain the original cabinet hinges and animated cutters only.
            foreach(var old in new[]{"Brass","Loop","Snipped"})
                hardware.Find(old).gameObject.SetActive(false);
            var padlock=Instantiate(Resources.Load<GameObject>("FuseCase/FuseLock"),caseLock,false);
            caseBrass=padlock.GetComponentInChildren<MeshFilter>();
            caseBrass.GetComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("FuseCase/FuseLock");
            intactLock=caseBrass.sharedMesh;
            cutLock=Resources.Load<GameObject>("FuseCase/FuseLockCut").GetComponentInChildren<MeshFilter>().sharedMesh;
            caseJaws=hardware.Find("Cut").GetComponent<SkinnedMeshRenderer>();
            caseJaws.sharedMaterial=player.cutters.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            caseJaws.transform.SetParent(caseTool,true);
            caseTool.gameObject.SetActive(false);
            lockGlint=PickupSparkle(caseLock,caseLock.TransformPoint(-.047f,-.121f,-.074f));
            SetCaseDoors(0);
        }

        void SetCaseDoors(float open){
            caseLeft.localRotation=Quaternion.Euler(0,95*open,0);
            caseRight.localRotation=Quaternion.Euler(0,-94*open,0);
        }

        void SaveCase(CaseState state){
            fuseCaseState=state;
            if(ReadControls){
                progress.fuseCase=(int)state;
                MarkProgressChanged();
            }
        }

        IEnumerator CutFuseLock(){
            InSequence=true;
            opening.Begin(player,ArrivalDialogue.Scene.CutFuseLock);
            while(opening.BlocksInput)yield return null;
            lockGlint.SetActive(false);
            yield return InspectCloseup(caseLock.position+Vector3.down*.076f,
                new Vector3(.142f,.071f,-.54f),BreakShackle());
        }

        IEnumerator BreakShackle(){
            var cam=player.view.transform;
            var eye=cam.position;
            var focus=caseLock.position;
            yield return SnipLock(caseLock,caseBrass,caseTool,caseJaws,caseLock);
            fuseGlint.SetActive(false);
            generatorFuse.gameObject.SetActive(true);
            cues.PlayOneShot(Resources.Load<AudioClip>("Doors/LockerOpen"),.57f);
            for(float t=0;t<.93f;t+=Time.deltaTime){
                float u=Mathf.SmoothStep(0,1,t/.89f);
                cam.position=Vector3.Lerp(eye,focus+new Vector3(0,.01f,-1.03f),u);
                cam.LookAt(focus+Vector3.down*(.076f*(1-u)));
                SetCaseDoors(Mathf.SmoothStep(0,1,t/.78f)+.032f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.68f)/.25f)));
                yield return null;
            }
            SetCaseDoors(1);
            SaveCase(CaseState.Open);
            fuseGlint.SetActive(true);
            yield return new WaitForSeconds(.39f);
        }

        IEnumerator SnipLock(Transform padlock,MeshFilter brass,Transform tool,SkinnedMeshRenderer jaws,
                             Transform falling,DoorId chain=DoorId.None){
            var cam=player.view.transform;
            var eye=cam.position;
            var latch=falling.localPosition;
            tool.gameObject.SetActive(true);
            // Slide the open blades over the right leg of the shackle, then squeeze.
            var contact=padlock.TransformPoint(.064f,-.046f,-.024f);
            var across=Quaternion.LookRotation(Vector3.forward, new Vector3(-1,.18f,0));
            var grip=Quaternion.AngleAxis(47,Vector3.up)*across;
            for(float t=0;t<.78f;t+=Time.deltaTime){
                float reach=Mathf.SmoothStep(0,1,t/.54f);
                float squeeze=Mathf.SmoothStep(0,1,(t-.58f)/.2f);
                var pose=grip*Quaternion.Euler(0,0,18*(1-reach)-3*squeeze);
                var tip=contact+new Vector3(.19f,-.39f,-.16f)*(1-reach);
                tool.SetPositionAndRotation(tip-pose*Vector3.up*.498f,pose);
                jaws.SetBlendShapeWeight(0,100*squeeze);
                yield return null;
            }
            jaws.SetBlendShapeWeight(0,100);
            brass.sharedMesh=cutLock;
            if(chain!=DoorId.None)ReleaseDoor(chain);
            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/CutterHitA"),.72f);
            var toolStart=tool.position;
            var twist=tool.rotation;
            for(float t=0;t<.58f;t+=Time.deltaTime){
                float pull=Mathf.SmoothStep(0,1,t/.37f);
                tool.SetPositionAndRotation(toolStart+new Vector3(.21f,-.43f,-.12f)*pull,
                    twist*Quaternion.Euler(0,0,24*pull));
                falling.localPosition=latch+new Vector3(-.21f*t,.48f*t-5.1f*t*t,-.57f*t);
                falling.localRotation=Quaternion.Euler(310*t,95*t,-182*t);
                cam.position=eye+Vector3.up*(Mathf.Sin(89*t)*.012f*Mathf.Exp(-15*t));
                yield return null;
            }
            tool.gameObject.SetActive(false);
            falling.gameObject.SetActive(false);
            cues.PlayOneShot(Resources.Load<AudioClip>("Foley/ClangB"),.46f);
        }

        bool TryGeneratorFuse(bool use){
            if(generatorFuseTaken||!GeneratorSelection.gameObject.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.32f;
            var to=GeneratorSelection.GetComponent<MeshRenderer>().bounds.center;
            var delta=to-from;
            if(delta.z<=0||delta.sqrMagnitude>1.48f*1.48f||
                Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f||
                Physics.Linecast(from,to,1,QueryTriggerInteraction.Ignore))return false;
            if(!use)return true;
            if(CanCutFuseLock)StartCoroutine(CutFuseLock());
            else if(fuseCaseState!=CaseState.Open){
                SaveCase(CaseState.Inspected);
                opening.Begin(player,ArrivalDialogue.Scene.InspectFuseLock);
            }else{
                generatorFuse.gameObject.SetActive(false);
                Resume(true);
                BeginItemView(ItemView.Fuse);
            }
            return true;
        }

        void TakeGeneratorFuse(){
            if(generatorFuseTaken||fuseCaseState!=CaseState.Open)return;
            generatorFuseTaken=true;
            fuseCount++;
            PlayItemPickup(ItemView.Fuse);
            if(ReadControls){SaveFuses();MarkProgressChanged();}
            if(TrialFuseTaken)opening.Begin(player,ArrivalDialogue.Scene.BothFuses);
        }

        void SetPowerLever(float fraction){
            powerLever.localRotation=Quaternion.Euler(Mathf.Lerp(-39,39,fraction),0,0);
        }

        Material litFluorescent;
        AudioSource mainsHum;

        const float FluorescentIntensity=1.85f,FluorescentEmission=2.2f;
        static readonly Color FluorescentWhite=new Color(.76f,.93f,.91f);

        IEnumerable<(Transform fixture,Renderer lens,Light pool)> Fluorescents(Transform floor){
            // Match each fixture to its existing pool of light. Some pools sit
            // lower than the ceiling to reach under the reception canopy.
            var pools=new Dictionary<Vector2,Light>();
            Vector2 Position(Transform t)=>new Vector2(t.localPosition.x,t.localPosition.z);
            foreach(Transform child in floor)
                if(child.name=="Light"&&child.TryGetComponent(out Light light))
                    pools[Position(child)]=light;

            foreach(Transform fixture in floor){
                if(fixture.name!="TwinLight"||!pools.TryGetValue(Position(fixture),out var pool))continue;
                var lens=fixture.GetComponentInChildren<MeshRenderer>(true);
                if(!litFluorescent){
                    litFluorescent=sceneAssets.Own(new Material(lens.sharedMaterial));
                    litFluorescent.EnableKeyword("_EMISSION");
                    litFluorescent.SetTexture("_EmissionMap",litFluorescent.GetTexture("_BaseMap"));
                }
                lens.sharedMaterial=litFluorescent;
                yield return (fixture,lens,pool);
            }
        }

        const float SecondFloorPower=.2f;
        readonly List<(Renderer lens,Light pool,float interval,float delay)> flickeringLights=new();
        MaterialPropertyBlock tubeGlow;
        float lightsSinceEntry;

        void SetUpperLight(Renderer lens,Light pool,float power){
            float fraction=SecondFloorPower*power;
            pool.intensity=FluorescentIntensity*fraction;
            tubeGlow.SetColor("_EmissionColor",FluorescentWhite*(FluorescentEmission*fraction));
            lens.SetPropertyBlock(tubeGlow);
        }

        const int MedicineTube=1,PediatricTube=2,PediatricRoomTube=4;
        int burstTubes;
        readonly List<(int bit,Renderer lens,Light pool,AudioSource sound,AudioClip laugh)> burstFixtures=new(3);
        Mesh shatteredTubes;

        void BreakTubes(Renderer lens,Light pool){
            lens.GetComponent<MeshFilter>().sharedMesh=shatteredTubes;
            SetUpperLight(lens,pool,0);
            pool.enabled=false;
        }

        void RestoreBurstTubes(int saved){
            burstTubes=saved;
            foreach(var tube in burstFixtures)
                if((saved&tube.bit)!=0)BreakTubes(tube.lens,tube.pool);
        }

        void CheckBurstTubes(){
            if(!Entered||onTitle||ending||BlockInput||player.hp<=0)return;
            var p=player.transform.position;
            // The northbound approach to the T junction, then the west turn by pediatrics.
            int bit=p.z>=30.6f&&p.z<35.5f&&p.x>=-8.5f&&p.x< -5f?MedicineTube:
                p.z>=31.8f&&p.z<35.5f&&p.x<=-9.5f&&p.x>=-16f?PediatricTube:
                p.z>=36.75f&&p.z<42f&&p.x>=-16f&&p.x< -9f?PediatricRoomTube:0;
            if(bit==0)return;
            // Fire the tube and Horora's reaction together, two strides past the doorway.
            if(bit==PediatricRoomTube&&pediatricScare==PediatricStage.Fresh&&(player.Busy||EatingCheese))return;
            if((burstTubes&bit)==0){
                foreach(var tube in burstFixtures){
                    if(tube.bit!=bit)continue;
                    burstTubes|=bit;
                    StartCoroutine(BurstTube(tube.lens,tube.pool,tube.sound,tube.laugh,bit==MedicineTube?.5f:0f));
                    break;
                }
            }
            if(bit==PediatricRoomTube)CheckPediatricScare();
        }

        IEnumerator BurstTube(Renderer lens,Light pool,AudioSource sound,AudioClip laugh,float laughDelay){
            var origin=lens.bounds.center-Vector3.up*.10f;
            var fx=new Material(Resources.Load<Shader>("TubeBurst"));
            fx.SetVector("_Source",origin);
            var draw=new RenderParams(fx){camera=player.view,worldBounds=new Bounds(origin-Vector3.up*1.7f,new Vector3(5,4,4))};
            sound.Play();
            bool broken=false;
            try{
                for(float t=0;t<1.15f;t+=Time.deltaTime){
                    if(laugh&&t>=laughDelay){
                        sound.PlayOneShot(laugh,.95f);
                        laugh=null;
                    }
                    if(t<.09f)SetUpperLight(lens,pool,32f-24f*Mathf.SmoothStep(0,1,t/.09f));
                    else if(!broken){
                        BreakTubes(lens,pool);
                        broken=true;
                    }
                    fx.SetFloat("_Age",t);
                    Graphics.RenderPrimitives(draw,MeshTopology.Triangles,96*6);
                    yield return null;
                }
            }finally{
                if(!broken)BreakTubes(lens,pool);
                Destroy(fx);
            }
        }

        // Unity can reload the ceiling mesh while keeping the old scene hierarchy.
        // OnEnable also runs after a script reload, when Start won't run again.
        void RemoveBreachLights(){
            if(floors==null||floors.Length<2||!floors[1])return;
            foreach(Transform child in floors[1].transform){
                if(child.name is not ("TwinLight" or "Light"))continue;
                var p=child.localPosition;
                bool Over(float x,float z)=>Mathf.Abs(p.x-x)<1.5f&&Mathf.Abs(p.z-z)<1.5f;
                if(!Over(breach.x,breach.z)&&!Over(-12.25f,19.25f)&&!Over(-12.25f,13.25f))continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        void LightSecondFloor(){
            shatteredTubes=Resources.Load<GameObject>("BrokenTwinLight").GetComponentInChildren<MeshFilter>(true).sharedMesh;
            tubeGlow=new MaterialPropertyBlock();
            foreach(var (fixture,lens,pool) in Fluorescents(floors[1].transform)){
                pool.color=FluorescentWhite;
                var at=fixture.localPosition;
                // The two washrooms keep their fittings, but have no power.
                if((at.x,at.z) is (-12f,2.5f) or (-12f,7.5f)){
                    SetUpperLight(lens,pool,0);
                    pool.enabled=false;
                    continue;
                }
                // These fixtures, including both orthopedics bays, are already broken on arrival.
                if((at.x,at.z) is (0f,33.65f) or (-6.25f,29f) or (-12.25f,28.9f) or
                    (-6.25f,18f) or (-5.75f,38.75f) or (-1.25f,2.5f) or
                    (12.25f,21.55f) or (12.25f,28.2f)){
                    BreakTubes(lens,pool);
                    continue;
                }
                pool.enabled=true;
                SetUpperLight(lens,pool,1);
                int bit=(at.x,at.z) switch{
                    (-6.25f,33.65f)=>MedicineTube,
                    (-12f,33.65f)=>PediatricTube,
                    (-12.5f,38.75f)=>PediatricRoomTube,
                    _=>0
                };
                if(bit!=0){
                    bool medicine=bit==MedicineTube;
                    var sound=fixture.gameObject.AddGameAudio();
                    sound.playOnAwake=false;
                    sound.spatialBlend=1;
                    sound.rolloffMode=AudioRolloffMode.Linear;
                    sound.minDistance=4;
                    sound.maxDistance=18;
                    sound.dopplerLevel=0;
                    // Leave headroom where the burst and laugh start together.
                    sound.volume=bit==PediatricTube?.41f:.54f;
                    sound.clip=Resources.Load<AudioClip>(medicine?"Foley/MedicineTubeBurst":"Foley/PediatricTubeBurst");
                    if(bit==PediatricRoomTube)sound.pitch=.92f;
                    var laugh=bit switch{
                        MedicineTube=>Resources.Load<AudioClip>("Foley/ChildLaughA"),
                        PediatricTube=>Resources.Load<AudioClip>("Foley/ChildLaughB"),
                        _=>null
                    };
                    burstFixtures.Add((bit,lens,pool,sound,laugh));
                }
                // Stagger the faulty tubes along the corridors, starting at the stair door.
                switch((at.x,at.z)){
                    case (1f,38.4f): flickeringLights.Add((lens,pool,5.8f,.85f));break;
                    case (6.75f,24f): flickeringLights.Add((lens,pool,7.3f,2.1f));break;
                    case (13.7f,16.75f): flickeringLights.Add((lens,pool,9.6f,5.3f));break;
                    case (-6.25f,4f): flickeringLights.Add((lens,pool,6.9f,4.2f));break;
                }
            }
        }

        void UpdateUpperLights(float elapsed){
            if(elapsed>0)CheckBurstTubes();
            foreach(var lamp in flickeringLights){
                float t=Mathf.Repeat(elapsed-lamp.delay,lamp.interval);
                // Two short dips with an incomplete recovery between them.
                float power=t<.11f?.06f:t<.25f?.78f:t<.4f?.14f:Mathf.SmoothStep(.14f,1,(t-.4f)/.16f);
                if(!Mathf.Approximately(lamp.pool.intensity,FluorescentIntensity*SecondFloorPower*power))
                    SetUpperLight(lamp.lens,lamp.pool,power);
            }
        }

        IEnumerator LightFirstFloor(bool startUp){
#if !HORORA_DEMO
            StartCoroutine(WarmClinic());
#endif
            var lamps=new List<(Renderer lens,Light pool,float delay)>();
            foreach(var (fixture,lens,pool) in Fluorescents(floors[0].transform)){
                float distance=Vector3.Distance(fixture.position,powerLever.position);
                lamps.Add((lens,pool,distance*.014f));
            }
            mainsHum=AmbienceSource();
            mainsHum.clip=Resources.Load<AudioClip>("WardAudio/MainsHum");
            mainsHum.loop=true;
            mainsHum.volume=0;
            mainsHum.Play();
            if(startUp)cues.PlayOneShot(Resources.Load<AudioClip>("WardAudio/MainsStart"),.28f);

            var props=new MaterialPropertyBlock();
            for(float t=startUp?0:1.2f;;t+=Time.deltaTime){
                foreach(var lamp in lamps){
                    float age=t-lamp.delay;
                    // A weak strike, a short dip, then a steady cool-white glow.
                    float glow=age<0?0:age<.09f?.42f:age<.16f?.06f:
                        Mathf.SmoothStep(.06f,1,(age-.16f)/.35f);
                    lamp.pool.color=Color.Lerp(new Color(.46f,.69f,.88f),FluorescentWhite,glow);
                    lamp.pool.intensity=Mathf.Lerp(.02f,FluorescentIntensity,glow);
                    props.SetColor("_EmissionColor",FluorescentWhite*(FluorescentEmission*glow));
                    lamp.lens.SetPropertyBlock(props);
                }
                if(t>=1.2f)break;
                yield return null;
            }
        }

        void SaveFuses(){
            progress.fuseCase=(int)fuseCaseState;
            progress.generatorFuse=generatorFuseTaken?1:0;
            progress.fuses=fuseCount;
            progress.installedFuses=installedFuses;
            progress.main=mainOn?1:0;
        }

        void RestoreFuses(bool load,bool powered){
            generatorFuseTaken=powered||load&&progress.generatorFuse==1;
            fuseCaseState=generatorFuseTaken?CaseState.Open:
                load?(CaseState)progress.fuseCase:CaseState.Locked;
            bool openCase=fuseCaseState==CaseState.Open;
            SetCaseDoors(openCase?1:0);
            caseBrass.sharedMesh=intactLock;
            caseLock.localPosition=Vector3.zero;
            caseLock.localRotation=Quaternion.identity;
            caseLock.gameObject.SetActive(!openCase);
            lockGlint.SetActive(!openCase);
            generatorFuse.gameObject.SetActive(openCase&&!generatorFuseTaken);
            installedFuses=load?Mathf.Clamp(progress.installedFuses,0,replacements.Length):0;
            if(powered)installedFuses=replacements.Length;
            // Older saves only recorded whether the safe was looted.
            int spare=TrialFuseTaken&&installedFuses==0?1:0;
            fuseCount=load?Mathf.Max(0,progress.fuses<0?spare:progress.fuses):spare;
            for(int i=0;i<replacements.Length;i++)replacements[i].gameObject.SetActive(i<installedFuses);
            mainOn=powered||load&&FusesFull&&progress.main==1;
            SetPowerLever(mainOn?1:0);
            if(mainOn)StartCoroutine(LightFirstFloor(false));
        }

        IEnumerator InsertFuses(){
            yield return new WaitForSeconds(.15f);
            while(fuseCount>0&&!FusesFull){
                var part=replacements[installedFuses];
                var seat=part.localPosition;
                part.gameObject.SetActive(true);
                for(float t=0;t<.32f;t+=Time.deltaTime){
                    part.localPosition=seat+new Vector3(0,-.08f,-.23f)*Mathf.SmoothStep(1,0,t/.32f);
                    yield return null;
                }
                part.localPosition=seat;
                cues.PlayOneShot(padClick,.42f);
                installedFuses++;
                fuseCount--;
                if(ReadControls){SaveFuses();MarkProgressChanged();}
                yield return new WaitForSeconds(.23f);
            }
        }
    }
}
