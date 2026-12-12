using UnityEngine;

namespace Ponyeo {
    public sealed partial class HospitalTour {
        const string examKeySave=checkpoint+".rustyExamKey";
        public bool HasRustyExamKey {get;private set;}
        bool nearExamKey;
        GameObject cartKey;
        MeshRenderer rustyKeyModel;

        void PrepareRustyExamKey(){
            var cart=floors[0].transform.Find("Clinical furnishings/MedicineCart");
            cartKey=Instantiate(Resources.Load<GameObject>("ExamKey/Rusted"),cart,false);
            // The Rodin tray is at .9415 m. Rest the raised collar on it, stamped face up.
            cartKey.transform.SetLocalPositionAndRotation(new Vector3(-.055f,.9484f,-.123f),Quaternion.Euler(-90,-62,0));
            rustyKeyModel=cartKey.GetComponentInChildren<MeshRenderer>();
            PickupSparkle(cartKey.transform,rustyKeyModel.bounds.center);
        }

        void SetRustyExamKey(bool owned){
            HasRustyExamKey=owned&&!lab.Complete;
            nearExamKey=false;
            cartKey.SetActive(!HasRustyExamKey&&!lab.Complete);
            RefreshLab();
        }

        bool TryRustyExamKey(bool use){
            if(!Entered||level!=0||HasRustyExamKey||BlockInput||player.Busy||!cartKey.activeInHierarchy)return false;
            var from=player.transform.position+Vector3.up*1.24f;
            var to=cartKey.transform.position;
            var delta=to-from;
            if(delta.sqrMagnitude>1.35f*1.35f||Vector3.Dot(player.view.transform.forward,delta.normalized)<.32f)return false;
            // The cart collider includes the rails above the top tray.
            if(Physics.Linecast(from,to,out var hit,1,QueryTriggerInteraction.Ignore)&&
                !hit.transform.IsChildOf(cartKey.transform.parent))return false;
            nearExamKey=!use;
            if(use){
                cartKey.SetActive(false);
                Resume(true);
                BeginItemView(ItemView.RustyExamKey);
            }
            return true;
        }
    }
}
