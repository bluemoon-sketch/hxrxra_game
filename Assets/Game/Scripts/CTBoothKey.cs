using System.Collections;
using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string dressingKeyName="탈의실 열쇠";
        Transform dressingDrop;
        GameObject dressingGlint;
        bool showDressingKey;

        void PlaceDressingKey(){
            dressingDrop=new GameObject(dressingKeyName).transform;
            dressingDrop.SetParent(ctRoom.transform,false);
            var metal=LabelledKey(dressingDrop,"DressingKey");
            dressingDrop.localScale*=.201f/metal.bounds.size.magnitude;
            dressingDrop.rotation=Quaternion.Euler(0,-6,0)*Quaternion.Euler(90,0,0)*Quaternion.Euler(0,180,0);
            var b=metal.bounds;
            dressingDrop.position+=new Vector3(-10.88f-b.center.x,1.107f-b.min.y,30.39f-b.center.z);
            dressingGlint=PickupSparkle(dressingDrop,metal.bounds.center+Vector3.up*.035f);
            dressingGlint.transform.localScale*=.46f;
            dressingDrop.gameObject.SetActive(!releasedDoors.Contains(DoorId.DressingNorth));
        }

        internal bool CanShowDressingKey=>!progress.dressingKeySeen&&dressingDrop&&dressingDrop.gameObject.activeInHierarchy&&!player.Busy&&!EatingCheese;
        internal Vector3 DressingKeyPosition=>dressingDrop.GetComponentInChildren<MeshRenderer>().bounds.center;
        internal IEnumerator ShowDressingKey(){
            InSequence=true;
            focus=default;
            showAim=false;
            var cam=player.view;
            var beam=player.flashlight;
            float fov=cam.fieldOfView,light=beam.intensity;
            bool lit=beam.enabled;
            var key=DressingKeyPosition;
            player.SetPlayerVisible(false);
            dressingGlint.SetActive(false);
            try{
                beam.enabled=true;
                yield return Shot(.84f,u=>{
                    u=Mathf.SmoothStep(0,1,u);
                    var eye=key+Vector3.Lerp(new Vector3(-.43f,.5f,-1.82f),new Vector3(0,.83f,-.66f),u);
                    var look=key+new Vector3(-.3f,.27f,.1f)*(1-u);
                    FilmShot(eye,look,Mathf.Lerp(39,13,u));
                    beam.intensity=Mathf.Lerp(7f,2.2f,u);
                });
                showDressingKey=true;
                yield return new WaitForSeconds(1.4f);
                progress.dressingKeySeen=true;
                MarkProgressChanged();
            }finally{
                showDressingKey=false;
                dressingGlint.SetActive(true);
                beam.intensity=light;
                beam.enabled=lit;
                cam.fieldOfView=fov;
                player.SetPlayerVisible(true);
                player.PlaceCamera(1);
                InSequence=false;
            }
        }
    }
}
