using UnityEngine;
namespace Ponyeo {
    public class AdventureEnemy : MonoBehaviour {
        public string id;
        public int floor;
        public bool boss, folded;
        public float maxHP=60;
        public Animation animationPlayer;
        string animationName;
        public void Animate(string name){if(animationPlayer && animationName!=name && animationPlayer[name]!=null){animationPlayer.CrossFade(name,.12f);animationName=name;}}
        public float HP {get;private set;}
        public bool Dead => HP<=0;
        public bool Telegraphing => windup>0;
        float windup,nextAttack,stunnedUntil,lightTime,nextLightStun;
        Vector3 origin;Quaternion rotation;
        CharacterController motor;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        bool initialized;
        void Awake(){Initialize();}
        void Initialize(){if(initialized)return;initialized=true;origin=transform.position;rotation=transform.rotation;motor=GetComponent<CharacterController>();renderers=GetComponentsInChildren<Renderer>();block=new MaterialPropertyBlock();HP=maxHP;}
        public void ResetEnemy(AdventureGame g){Initialize();HP=maxHP;windup=0;nextAttack=Time.time+1;stunnedUntil=0;if(motor)motor.enabled=false;transform.SetPositionAndRotation(origin,rotation);if(motor)motor.enabled=true;gameObject.SetActive(!g.Has(id));}
        void Update(){
            var g=AdventureGame.Instance;if(!g||g.Paused||Dead||floor!=g.Floor)return;
            Vector3 delta=g.player.transform.position-transform.position;delta.y=0;float distance=delta.magnitude;
            if(boss){g.UpdateBoss(this);return;}
            if(folded && Time.time>nextLightStun && g.player.lightOn && g.player.charge>0 && distance<6 && Vector3.Dot(g.player.view.transform.forward,(transform.position+Vector3.up-g.player.view.transform.position).normalized)>.94f){lightTime+=Time.deltaTime;if(lightTime>.8f){stunnedUntil=Time.time+2;nextLightStun=Time.time+7;lightTime=0;g.Toast("빛에 굳었다. 지금 반격!");}}else lightTime=0;
            if(Time.time<stunnedUntil)return;
            if(windup>0){
                if(Time.time>=windup){windup=0;nextAttack=Time.time+1.6f;if(distance<1.65f)g.player.Damage(folded?20:15,transform.position);Tint(Color.white);}
                return;
            }
            if(distance>8){Animate("Idle");return;}
            if(Physics.Linecast(transform.position+Vector3.up,g.player.transform.position+Vector3.up,1<<0,QueryTriggerInteraction.Ignore))return;
            if(delta.sqrMagnitude>.01f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(delta),Time.deltaTime*5);
            if(distance>1.25f){Animate("Walk");motor.Move((delta.normalized*1.15f+Vector3.down*2)*Time.deltaTime);}
            else if(Time.time>nextAttack){Animate("Attack");animationName="";windup=Time.time+(folded?.9f:.7f);Tint(new Color(2,.3f,.2f));g.Sound(85,.2f,.12f);}
        }
        void Tint(Color c){block.SetColor("_BaseColor",c);foreach(var r in renderers)r.SetPropertyBlock(block);}
        public bool Receive(float damage){
            var g=AdventureGame.Instance;if(Dead || (boss && !g.BossExposed))return false;
            HP=Mathf.Max(0,HP-damage);stunnedUntil=Time.time+.25f;windup=0;Tint(Color.white);
            if(Dead){if(boss){g.BossPhaseComplete(this);}else{g.Mark(id);gameObject.SetActive(false);g.Toast("아. 맞긴 맞네.");g.Save();}}
            return true;
        }
        public void NewBossPhase(){HP=maxHP;}
    }
}
