using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using System.Linq;
using Ponyeo;
public static class BeamSurfaceProbe {
    [MenuItem("Horora/Hospital/Marquee Probe")]
    static void Sign(){
        var t=Object.FindFirstObjectByType<HospitalTour>();var yard=t.grounds.transform;
        var root=new GameObject("Test"){hideFlags=HideFlags.HideAndDontSave};
        var c=root.AddComponent<Camera>(); c.enabled=false;c.fieldOfView=37;c.nearClipPlane=.04f;
        c.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        var port=yard.Find("Portico");var old=port.localPosition;
        var lamp=Object.Instantiate(t.player.flashlight,root.transform);
        try{
            var bb=new Bounds(new Vector3(0,3.34f,-3.35f),new Vector3(7,.88f,.14f));
            var logs="";
            foreach(var r in yard.GetComponentsInChildren<Renderer>())if(r.bounds.Intersects(bb))
                logs+=r.name+" "+r.transform.parent.name+" "+r.bounds.min.ToString("F4")+" "+r.bounds.max.ToString("F4")+" "+string.Join(",",r.sharedMaterials.Select(m=>m.name))+"\n";
            System.IO.File.WriteAllText("Logs/Hospital/Geo.txt",logs);
            root.transform.position=new Vector3(-1.18f,1.74f,-6.96f);root.transform.LookAt(new Vector3(.03f,3.24f,-3.33f));
            lamp.transform.localPosition=Vector3.down*.27f;lamp.transform.localRotation=Quaternion.identity;
            HororaPlayer.ConfigureHospitalBeam(lamp);lamp.enabled=true;
            void Shot(string n)=>HaewolBuilder.Capture(c,"Marquee"+n,1240,420);
            Shot("Normal");port.localPosition+=Vector3.forward*.148f;Shot("Recess");
            port.gameObject.SetActive(false);Shot("Face");
        }finally{port.gameObject.SetActive(true);port.localPosition=old;Object.DestroyImmediate(root);}
    }
    [MenuItem("Horora/Hospital/Beam Run")]
    static void Run(){
        var t=Object.FindFirstObjectByType<HospitalTour>();if(!Application.isPlaying)return;
        t.StartCoroutine(Observe(t));
    }
    static System.Collections.IEnumerator Observe(HospitalTour t){
        t.reviewing=true;while(t.InSequence)yield return null;
        var p=t.player;t.SetAtmosphere(true);
        void Shot(string n)=>HaewolBuilder.Capture(p.view,"Beam"+n,840,520);
        void At(float x,float z,float yaw,float pitch=5){p.Teleport(new Vector3(x,.025f,z));p.transform.rotation=Quaternion.Euler(0,yaw,0);p.yaw=yaw;p.pitch=pitch;}
        var w=new WaitForSeconds(.45f);
        At(0,4.1f,0);yield return w;Shot("Far");
        At(7.44f,3.32f,90);yield return w;Shot("Close");
        At(-13.55f,.89f,180,50);yield return w;Shot("Sink");
        At(-12.52f,12.87f,-90,38);yield return w;Shot("Bed");
        At(-12.52f,12.87f,-65,38);yield return w;Shot("Floor");
        At(12.15f,4.44f,72,10);yield return w;
        string samples="";
        for(int i=0;i<=24;i++){
            p.pitch=10+i*1.5f;p.yaw=65+i*1.5f;
            yield return new WaitForEndOfFrame();
            if(i%6==0)Shot("Cart"+i);
            samples+=p.pitch+" "+p.yaw+" "+p.flashlight.intensity+" "+p.flashlight.spotAngle+" "+p.view.transform.position+"\n";
        }
        System.IO.File.WriteAllText("Logs/Hospital/CartSweep.txt",samples);
        var locker=t.lockers.First(a=>a.position.x>14&&a.position.z<7.2f);
        p.Teleport(locker.TransformPoint(0,.025f,-1.38f));yield return w;
        Shot("Locker");if(!t.TryLocker(true))yield break;
        yield return new WaitForSeconds(1.54f);Shot("In");
        yield return new WaitForSeconds(1.42f);Shot("Hidden");
        t.ExitLocker();yield return new WaitForSeconds(.83f);Shot("Out");
        yield return new WaitForSeconds(1.32f);
        p.flashlight.enabled=false;p.lightOn=false;yield return w;Shot("Room");
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var v=(int[])typeof(HospitalTour).GetField("values",flags).GetValue(t);
        var old=v[3];v[3]=20;t.SetAtmosphere(true);yield return w;Shot("Bright");v[3]=old;t.SetAtmosphere(true);
        t.reviewing=false;
        EditorApplication.isPlaying=false;
    }
}
