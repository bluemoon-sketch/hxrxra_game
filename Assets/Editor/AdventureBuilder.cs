using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Ponyeo;

public static class AdventureBuilder {
    const string Art="Assets/Game/Art/Environment/";
    const string Character="Assets/Game/Art/Character/Horora_Rig.fbx";
    static List<AdventureInteractable> items;
    static List<AdventureEnemy> enemies;
    static Dictionary<string,Material> materials;
    [MenuItem("Horora/Game/Build Playable Adventure")]
    public static void Build(){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit play mode before rebuilding.");
        Directory.CreateDirectory("Assets/Game/Materials");Directory.CreateDirectory("Assets/Scenes/Game");
        AssetDatabase.Refresh();
        var importer=(ModelImporter)AssetImporter.GetAtPath(Character);
        importer.animationType=ModelImporterAnimationType.Legacy;importer.importAnimation=true;importer.materialImportMode=ModelImporterMaterialImportMode.None;
        var clips=importer.defaultClipAnimations;
        foreach(var clip in clips){clip.name=ClipName(clip.name);clip.wrapMode=new[]{"Idle","Walk","Run"}.Contains(clip.name)?WrapMode.Loop:WrapMode.Once;clip.loopTime=clip.wrapMode==WrapMode.Loop;}
        importer.clipAnimations=clips;importer.SaveAndReimport();
        foreach(var kind in new[]{"Guard","Boss"}){
            var enemyImporter=(ModelImporter)AssetImporter.GetAtPath(Art+kind+"_Animated.fbx");enemyImporter.animationType=ModelImporterAnimationType.Legacy;enemyImporter.importAnimation=true;
            var enemyClips=enemyImporter.defaultClipAnimations.Where(c=>c.name.Contains(kind+"_")).ToArray();
            foreach(var c in enemyClips){c.name=c.name.Substring(c.name.LastIndexOf(kind+"_",StringComparison.Ordinal)+kind.Length+1);c.wrapMode=c.name=="Attack"?WrapMode.Once:WrapMode.Loop;c.loopTime=c.wrapMode==WrapMode.Loop;}
            enemyImporter.clipAnimations=enemyClips;enemyImporter.SaveAndReimport();
        }
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        materials=new Dictionary<string,Material>();items=new List<AdventureInteractable>();enemies=new List<AdventureEnemy>();
        var root=new GameObject("Adventure");var game=root.AddComponent<AdventureGame>();game.audioSource=root.AddComponent<AudioSource>();
        game.floors=new GameObject[4];game.spawns=new Transform[4];
        for(int i=0;i<4;i++){
            var floor=new GameObject("Floor_0"+(i+1));floor.transform.position=new Vector3(i*40,0,0);game.floors[i]=floor;
            var spawn=new GameObject("Arrival");spawn.transform.SetParent(floor.transform,false);spawn.transform.localPosition=new Vector3(0,.05f,1);game.spawns[i]=spawn.transform;
            Model(i==3?"Arena":"FloorShell",floor.transform,Vector3.zero,true);
            for(int z=3;z<19;z+=6){Lamp(floor.transform,new Vector3(0,2.8f,z),i==3?new Color(1,.18f,.12f):new Color(.4f,.65f,.7f),i==3?2:1.8f,7);}
            if(i<3){
                for(int j=0;j<6;j++){
                    float x=j%2==0?-4.5f:4.5f;float z=3+(j/2)*6;
                    Model("Desk",floor.transform,new Vector3(x,0,z),true);Model("Chair",floor.transform,new Vector3(x,0,z-1),true);
                    Model("Locker",floor.transform,new Vector3(x+(x>0?1:-1),0,z+1.8f),true);
                    Lamp(floor.transform,new Vector3(x,2.6f,z),new Color(.6f,.5f,.33f),.8f,5);
                }
                Item("Door",floor.transform,new Vector3(0,0,18.6f),i,"EXIT"+i,"exit","다음 층으로","");
                Sign("Exit",floor.transform,new Vector3(0,2.5f,18.4f),180);
            }
            Item("Battery",floor.transform,new Vector3(1,.1f,17),i,"BAT"+i,"battery","건전지 2개", "",true,new Vector3(0,.1f,0));
        }
        var f=game.floors[0].transform;
        Sign("Office",f,new Vector3(-1.65f,2.5f,3),90);Sign("Power",f,new Vector3(1.65f,2.5f,15),-90);
        Item("Barricade",f,new Vector3(0,0,2.1f),0,"GATE01","barrier","빠루로 널빤지 제거","",true);
        Note(f,0,new Vector3(-4.5f,.85f,3),"CLUE01","어제의 메모","호로라, 위로 올라오지 마. 내 목소리가 들려도 먼저 확인해.\n— 포녀, 어제");
        Item("FuseBox",f,new Vector3(4.5f,1.15f,15),0,"POWER","power","전기실 / 전력 배분", "",false,Vector3.zero);
        Enemy(f,0,"E01",new Vector3(0,0,9));
        f=game.floors[1].transform;
        Sign("Lounge",f,new Vector3(-1.65f,2.5f,3),90);Sign("Storage",f,new Vector3(-1.65f,2.5f,15),90);
        Note(f,1,new Vector3(-4.5f,.85f,3),"CLUE02","가방 속 사진","사진 뒷면: 삼각형 → 별 → 달 → 토끼.\n표식 안내: 삼각형 1 / 별 0 / 달 4 / 토끼 7.");
        Note(f,1,new Vector3(4.5f,.85f,9),"CLUE03","날짜 없는 쪽지","기록 날짜가 이상해. 내가 한 말을 숨소리까지 그대로 돌려줘. 새로운 대답은 못 하는 것 같아.");
        Item("Locker",f,new Vector3(-4.5f,0,16),1,"LOCKER","code","유실물 보관함 / 네 자리 암호", "");
        Enemy(f,1,"E02",new Vector3(0,0,7));Enemy(f,1,"E03",new Vector3(0,0,14),true);
        f=game.floors[2].transform;
        Sign("Records",f,new Vector3(-1.65f,2.5f,3),90);Sign("Broadcast",f,new Vector3(1.65f,2.5f,15),-90);
        Note(f,2,new Vector3(-4.5f,.85f,3),"TAPE_A","녹음 A / 한 달 전","불이 꺼졌어. 그래도 문은 아직 열려 있어.","Recorder");
        Note(f,2,new Vector3(4.5f,.85f,9),"TAPE_B","녹음 B / 오늘","불이 꺼진 뒤 문이 잠겼어. 전화는 아직 돼.","Recorder");
        Note(f,2,new Vector3(-4.5f,.85f,15),"TAPE_C","녹음 C / 어제","갇힌 뒤 전화가 끊겼어. 날짜를 믿지 마. 밖에서 정한 신호 기억하지?","Recorder");
        Item("Recorder",f,new Vector3(4.5f,.85f,15),2,"PLAYBACK","tapes","방송실 / 녹음 순서 재생", "",false,Vector3.zero);
        Enemy(f,2,"E04",new Vector3(0,0,7),true);Enemy(f,2,"E05",new Vector3(0,0,16),false,150);
        f=game.floors[3].transform;
        Sign("401",f,new Vector3(-5,2.4f,2.9f),180);Sign("402",f,new Vector3(5,2.4f,2.9f),180);
        Item("Door",f,new Vector3(-5,0,3),3,"DOOR401","knockFake","401호 / 세 번 두드리기", "");
        Item("Door",f,new Vector3(5,0,3),3,"DOOR402","knockReal","402호 / 세 번 두드리기", "");
        var ponyeo = new GameObject("Ponye0").transform;
        ponyeo.SetParent(f, false);
        ponyeo.localPosition = new Vector3(6, 0, 4);
        var npc = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(PonyeoRodin.Prefab), ponyeo);
        npc.transform.localRotation = Quaternion.Euler(0, -135, 0);
        Model("Stage",f,new Vector3(0,0,15),true);
        Enemy(f,3,"BOSS",new Vector3(0,.4f,15),false,100,true);
        Item("Crowbar",f,new Vector3(-4,1,12),3,"DEVICE0","boss0","좌측 결박 / 빠루", "");
        Item("BoltCutter",f,new Vector3(4,1,12),3,"DEVICE1","boss1","우측 결박 / 절단기", "");
        Item("FuseBox",f,new Vector3(0,1.1f,8),3,"DEVICE2","boss2","중앙 방송 / 차단", "",false,Vector3.zero);
        var p=new GameObject("Horora_Player");p.layer=9;
        var motor=p.AddComponent<CharacterController>();motor.height=1.65f;motor.radius=.25f;motor.center=new Vector3(0,.85f,0);motor.stepOffset=.35f;
        var player=p.AddComponent<HororaPlayer>();game.player=player;
        var visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Character));visual.name="Blender_Horora";visual.transform.SetParent(p.transform,false);
        player.visual=visual.transform;
        var charMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Horora/Materials/Horora.mat");
        foreach(var r in visual.GetComponentsInChildren<Renderer>()){r.sharedMaterials=Enumerable.Repeat(charMaterial,r.sharedMaterials.Length).ToArray();r.gameObject.layer=9;}
        var animation=visual.GetComponent<Animation>()??visual.AddComponent<Animation>();
        foreach(var clip in AssetDatabase.LoadAllAssetsAtPath(Character).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__"))){var n=ClipName(clip.name);animation.AddClip(clip,n);animation[n].wrapMode=new[]{"Idle","Walk","Run"}.Contains(n)?WrapMode.Loop:WrapMode.Once;}
        animation.clip=animation.GetClip("Idle");animation.playAutomatically=true;player.animationPlayer=animation;
        if(animation.clip)animation.clip.SampleAnimation(visual,0);
        // Blender hand-held mesh, attached to its authored skeletal hand.
        var hand=visual.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="Hand.L");if(hand){var torch=Model("Flashlight",hand,Vector3.zero,false);var s=hand.lossyScale;torch.transform.localScale=new Vector3(1/Mathf.Abs(s.x),1/Mathf.Abs(s.y),1/Mathf.Abs(s.z));}
        if(HororaRodin.Install(player))animation=player.animationPlayer;
        else if(AssetDatabase.LoadAssetAtPath<GameObject>(HororaCharacterUpgrade.Path)){
            HororaCharacterUpgrade.ConfigureImport();HororaCharacterUpgrade.Upgrade(player);animation=player.animationPlayer;
        }
        var cam=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));cam.tag="MainCamera";player.view=cam.GetComponent<Camera>();player.view.fieldOfView=65;player.view.nearClipPlane=.05f;player.view.farClipPlane=45;player.view.backgroundColor=new Color(.02f,.04f,.05f);player.view.clearFlags=CameraClearFlags.SolidColor;
        cam.transform.position=new Vector3(.45f,1.7f,-1.4f);cam.transform.rotation=Quaternion.Euler(12,0,0);
        var flashlight=new GameObject("Flashlight_Beam",typeof(Light));player.flashlight=flashlight.GetComponent<Light>();player.flashlight.type=LightType.Spot;player.flashlight.range=12;player.flashlight.spotAngle=58;player.flashlight.innerSpotAngle=35;player.flashlight.intensity=5;player.flashlight.color=new Color(1,.89f,.72f);player.flashlight.shadows=LightShadows.Soft;
        game.interactables=items.ToArray();game.enemies=enemies.ToArray();
        RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.12f,.16f,.18f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.025f;RenderSettings.fogColor=new Color(.025f,.045f,.055f);
        p.transform.position=game.spawns[0].position;
        for(int i=1;i<4;i++)game.floors[i].SetActive(false);
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/Game/Adventure.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Scenes/Game/Adventure.unity",true)};
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Logs/Game");File.WriteAllText("Logs/Game/build.txt",$"Scene created. Interactables: {items.Count}; enemies: {enemies.Count}; animation clips: {animation.GetClipCount()}\n"+string.Join("\n",AssetDatabase.LoadAllAssetsAtPath(Character).OfType<AnimationClip>().Select(c=>c.name)));
        Selection.activeGameObject=p;Debug.Log("Playable adventure scene built from Blender FBX assets.");
    }
    static string ClipName(string name){foreach(var n in new[]{"Idle","Walk","Run","Punch","Heavy","Dodge","Interact","Hit"})if(name.EndsWith(n,StringComparison.OrdinalIgnoreCase))return n;return name;}
    static GameObject Model(string name,Transform parent,Vector3 pos,bool collider){
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+name+".fbx");if(!source)throw new Exception("Missing Blender asset: "+name);
        var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=pos;
        var imported=(GameObject)PrefabUtility.InstantiatePrefab(source);imported.transform.SetParent(go.transform,false);
        foreach(var r in imported.GetComponentsInChildren<Renderer>()){
            r.sharedMaterials=r.sharedMaterials.Select(m=>ConvertMaterial(m)).ToArray();
            if(collider && r.TryGetComponent<MeshFilter>(out var mf)){var mc=r.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mf.sharedMesh;}
        }
        return go;
    }
    static Material ConvertMaterial(Material original){
        string name=original?original.name:"Concrete";
        if(materials.TryGetValue(name,out var material))return material;
        string path="Assets/Game/Materials/"+name+".mat";material=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
        material.color=original?original.color:Color.gray;material.SetFloat("_Smoothness",.12f);
        string textureName=name.Split('.')[0];var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/Textures/"+textureName+".png");
        if(texture){material.SetTexture("_BaseMap",texture);material.SetTextureScale("_BaseMap",new Vector2(3,3));}
        materials[name]=material;return material;
    }
    static void Lamp(Transform p,Vector3 pos,Color c,float intensity,float range){var o=new GameObject("Practical light",typeof(Light));o.transform.SetParent(p,false);o.transform.localPosition=pos;var l=o.GetComponent<Light>();l.type=LightType.Point;l.color=c;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;}
    static void Sign(string name,Transform parent,Vector3 pos,float yaw){var sign=Model("Sign_"+name,parent,pos,false);sign.transform.localRotation=Quaternion.Euler(0,yaw,0);}
    static AdventureInteractable Item(string model,Transform parent,Vector3 pos,int floor,string id,string kind,string title,string text,bool hide=false,Vector3? focus=null){
        var go=Model(model,parent,pos,false);go.name=id+"_"+model;var it=go.AddComponent<AdventureInteractable>();it.id=id;it.kind=kind;it.title=title;it.text=text;it.floor=floor;it.hideOnComplete=hide;if(focus.HasValue)it.focusOffset=focus.Value;
        if(kind=="barrier"){go.layer=8;var c=go.AddComponent<BoxCollider>();c.center=new Vector3(0,1,0);c.size=new Vector3(3.5f,2,.2f);}
        if(kind=="note"||kind=="battery"||kind=="power"||kind.StartsWith("boss"))Lamp(go.transform,new Vector3(0,.18f,0),new Color(.2f,.8f,.6f),.25f,.7f);
        items.Add(it);return it;
    }
    static void Note(Transform parent,int floor,Vector3 pos,string id,string title,string text,string model="Note"){Item(model,parent,pos,floor,id,"note",title,text,false,Vector3.zero);}
    static void Enemy(Transform parent,int floor,string id,Vector3 pos,bool folded=false,float hp=60,bool boss=false){
        var root=new GameObject(id);root.transform.SetParent(parent,false);root.transform.localPosition=pos;root.layer=10;
        var model=Model(boss?"Boss_Animated":"Guard_Animated",root.transform,Vector3.zero,false);if(folded){model.transform.localScale=new Vector3(1.15f,.72f,1);model.transform.localRotation=Quaternion.Euler(0,0,12);}
        var motor=root.AddComponent<CharacterController>();motor.height=boss?3.6f:1.8f;motor.radius=boss?.7f:.3f;motor.center=new Vector3(0,motor.height/2,0);
        var e=root.AddComponent<AdventureEnemy>();e.id=id;e.floor=floor;e.folded=folded;e.maxHP=hp;e.boss=boss;
        e.animationPlayer=model.GetComponentInChildren<Animation>();
        if(e.animationPlayer){e.animationPlayer.clip=e.animationPlayer.GetClip("Idle");e.animationPlayer.playAutomatically=true;}
        enemies.Add(e);
    }
    [MenuItem("Horora/Game/Capture Preview")]
    public static void Capture(){var camera=Camera.main;var rt=new RenderTexture(1280,720,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var img=new Texture2D(1280,720,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();Directory.CreateDirectory("Logs/Game");File.WriteAllBytes("Logs/Game/scene-preview.png",img.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=null;UnityEngine.Object.DestroyImmediate(img);UnityEngine.Object.DestroyImmediate(rt);}
    [MenuItem("Horora/Game/Inspect Character Bounds")]
    public static void Inspect(){var p=UnityEngine.Object.FindFirstObjectByType<HororaPlayer>();File.WriteAllLines("Logs/Game/character-bounds.txt",p.GetComponentsInChildren<Renderer>().Select(r=>r.name+" "+r.bounds+" scale="+r.transform.lossyScale));}
}
