using UnityEngine;
namespace Ponyeo {
    public class AdventureInteractable : MonoBehaviour {
        public string id, title, text;
        public string kind="note";
        public int floor;
        public bool hideOnComplete;
        public Vector3 focusOffset=new Vector3(0,.6f,0);
        public Vector3 Focus => transform.position+focusOffset;
        public void Refresh(AdventureGame game) {
            if(hideOnComplete) gameObject.SetActive(!game.Has(id));
        }
    }
}
