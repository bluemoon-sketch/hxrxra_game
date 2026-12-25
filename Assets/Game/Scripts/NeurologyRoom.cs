using UnityEngine;
using DarkRoom=Ponyeo.HospitalTour.DarkRoom;

namespace Ponyeo {
    // Read the final beam direction after the player camera has moved.
    [DefaultExecutionOrder(320)]
    internal sealed class NeurologyRoom : MonoBehaviour {
        HospitalTour tour;
        Transform head;
        Renderer headRenderer;
        AudioSource printer;

        MeshFilter slip;
        Mesh paper;
        Vector3[] flat,bent;
        const float Feed=.82f,Fall=.58f,Settle=.18f;
        float elapsed=-1;

        internal void Bind(HospitalTour owner){
            tour=owner;
            var group=transform.Find("Neurophysiology");
            head=group.Find("ElectrodeCap");
            headRenderer=head.GetComponentInChildren<Renderer>();
            var recorder=group.Find("EEGRecorder");
            printer=Effect(recorder,"EEGPrint",.72f);
            slip=recorder.Find("EEGSlip").GetComponent<MeshFilter>();
            if(tour.PrepareNeurology(transform)&&!tour.HasSecondFloorMap){
                Print(false);
                elapsed=Feed+Fall+Settle;
                Advance(elapsed);
            }
        }

        static AudioSource Effect(Transform at,string clip,float volume){
            var source=at.gameObject.AddGameAudio();
            source.playOnAwake=false;
            source.clip=Resources.Load<AudioClip>("Foley/"+clip);
            source.spatialBlend=1;
            source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=1.6f;
            source.maxDistance=8;
            source.volume=volume;
            return source;
        }

        void LateUpdate(){
            if(!tour||tour.level!=1)return;
            if(elapsed>=0&&elapsed<Feed+Fall+Settle){
                elapsed+=Time.deltaTime;
                Advance(elapsed);
            }
            if(!tour.Entered||tour.InFlashback)return;
            var player=tour.player;
            if(!player||!player.view||player.hp<=0)return;
            var p=player.transform.position;
            bool inside=p.x>4.5f&&p.x<10.5f&&p.z>35.5f&&p.z<42f;
            bool inFluoroscopy=p.x> -16f&&p.x< -8.5f&&p.z>16.5f&&p.z<22f;
            tour.RoomLighting(inside?DarkRoom.Neurology:inFluoroscopy?DarkRoom.Fluoroscopy:DarkRoom.None);
            if(!inside||Time.timeScale==0)return;
            Watch(player.flashlight,p);
            // Wait for the player to clear the inward swing of both door leaves.
            if(!tour.BlockInput&&!player.Busy&&p.z>=36.75f)tour.BeginNeuroEvent(this);
        }

        void OnDisable(){
            if(tour)tour.RoomLighting(DarkRoom.None);
        }

        void Watch(Light beam,Vector3 p){
            var face=headRenderer.bounds.center;
            var ray=face-beam.transform.position;
            float cone=Mathf.Cos(beam.spotAngle*.5f*Mathf.Deg2Rad);
            if(beam.isActiveAndEnabled&&ray.sqrMagnitude<=beam.range*beam.range&&
                Vector3.Dot(beam.transform.forward,ray.normalized)>=cone)return;
            // The trailing electrode cable offsets the model origin behind the stand.
            var offset=new Vector3(.014f,0,.05f);
            var pivot=head.TransformPoint(offset);
            var toward=p-pivot;
            toward.y=0;
            if(toward.sqrMagnitude<.01f)return;
            // The nose on the sculpt is turned 13 degrees from the mesh axis.
            var target=Quaternion.LookRotation(toward)*Quaternion.Euler(0,-13,0);
            head.rotation=Quaternion.RotateTowards(head.rotation,target,300*Time.deltaTime);
            head.position=pivot-head.rotation*offset;
        }

        internal double ImpactTime {get;private set;}=double.PositiveInfinity;
        internal void Print(bool sound){
            elapsed=0;
            paper=slip.mesh;
            paper.MarkDynamic();
            flat=paper.vertices;
            bent=new Vector3[flat.Length];
            // Flattened original EEG print, in recorder space. +Z is the feed direction.
            var t=slip.transform;
            // The recorder atlas has fragmented UVs. Fit the plan to the unfolded
            // sheet before curling it, with the title nearest the printer.
            var uv=new Vector2[flat.Length];
            const float length=.30772f,width=length*1127f/1396f;
            for(int i=0;i<flat.Length;i++){
                var p=t.localRotation*Vector3.Scale(t.localScale,flat[i]);
                float across=p.x/.526f;
                uv[i]=new Vector2(.5f-across,1-p.z/length);
                p.x=across*width;
                flat[i]=p;
            }
            paper.uv=uv;
            tour.BindPrintedMap(slip.GetComponent<Renderer>());
            t.localRotation=Quaternion.identity;
            t.localScale=Vector3.one;
            Advance(0);
            slip.gameObject.SetActive(true);
            if(sound)printer.Play();
        }

        internal Vector3 PrintTarget{
            get{
                float drop=Mathf.Clamp01((elapsed-Feed)/Fall);
                return printer.transform.TransformPoint(new Vector3(.04f,.66f-.54f*drop*drop,.31f+.38f*drop));
            }
        }

        void Advance(float seconds){
            bool touched=false;
            float feed=Mathf.Clamp01(seconds/Feed);
            float drop=Mathf.Clamp01((seconds-Feed)/Fall);
            float land=Mathf.Clamp01((seconds-Feed-Fall)/Settle);
            float unfold=Mathf.SmoothStep(0,1,drop);
            float bounce=.021f*Mathf.Sin(land*Mathf.PI)*(1-land);
            var twist=Quaternion.Euler(0,-13*unfold,0);
            for(int i=0;i<flat.Length;i++){
                float x=flat[i].x,z=flat[i].z;
                // The portion still inside the rollers stays folded into the slot.
                float length=Mathf.Max(0,z-.308f*(1-feed));
                float curl=Mathf.Max(0,length-.108f);
                float forward=.174f+length-2.1f*curl*curl;
                float height=.699f-.14f*length-3.3f*curl*curl;
                float wave=Mathf.Sin(28*seconds+z*21+x*6);
                height+=.045f*wave*curl;
                var point=new Vector3(x,height,forward);
                if(drop>0){
                    point.z+=.37f*drop+2.1f*curl*curl*unfold;
                    point.y-=.69f*drop*drop;
                    point.x+=.048f*drop;
                    point.y+=unfold*(.017f*wave+.13f*x)*(1-drop);
                    if(point.y<=.006f)touched=true;
                    point.y=Mathf.Max(.006f,point.y)+bounce*(.7f+z);
                    point.y+=unfold*(.005f*Mathf.Pow(Mathf.Abs(x)*3.8f,4)+.006f*Mathf.Pow(z*3.25f,6));
                    var center=new Vector3(.048f,0,.71f);
                    point=center+twist*(point-center);
                }
                bent[i]=point;
            }
            if(touched&&double.IsPositiveInfinity(ImpactTime))ImpactTime=Time.timeAsDouble;
            paper.vertices=bent;
            paper.RecalculateBounds();
            paper.RecalculateNormals();
            paper.RecalculateTangents();
            if(seconds>=Feed+Fall+Settle){
                flat=bent=null;
                tour.RevealPrintedMap();
            }
        }
        void OnDestroy(){
            if(paper)Destroy(paper);
        }
    }
}

