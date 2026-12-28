using UnityEngine;

namespace Ponyeo {
    public enum WardVoice { WardPatient, Crawler, Matron, Warden }

    public sealed partial class WardMonster {
        public WardVoice voice;
        AudioSource throat;
        AudioClip[] moans,attacks;
        AudioClip contactSound;
        AudioClip rattle,rushCry;
        AudioSource alertVoice;
        AudioClip roar,answer;
        AudioSource pounding;
        float nextRoar,roarLevel;
        int lastMoan=-1,nextAttack;
        float nextMoan;
        bool fading,voicePaused;

        void PrepareVoice(){
            bool spider=upperKind==UpperKind.Spider;
            if(!showcase)footfalls.Prepare(gameObject,spider?"Spider":voice.ToString(),true);
            if(spider&&!spiderBite)PrepareSpiderSounds();
            if(!throat){
                throat=gameObject.AddGameAudio();
                throat.playOnAwake=false;
                throat.spatialBlend=1;
                throat.dopplerLevel=0;
                throat.rolloffMode=AudioRolloffMode.Linear;
                throat.minDistance=showcase?9f:3.8f;
                throat.maxDistance=17;
                throat.spread=38;
            }
            // A Unity script reload can restore a missing array as an empty one.
            if(moans?.Length!=3||attacks?.Length!=2||!contactSound){
                var bank=upperKind switch {
                    UpperKind.Surgeon=>nameof(WardVoice.Warden),UpperKind.Spider=>"Spider",_=>voice.ToString()
                };
                AudioClip Clip(string suffix)=>Resources.Load<AudioClip>("WardAudio/"+bank+suffix);
                moans=new[]{Clip("IdleA"),Clip("IdleB"),Clip("IdleC")};
                attacks=new[]{Clip("AttackA"),Clip("AttackB")};
                contactSound=Clip("Impact");
            }
            nextMoan=Upper?Random.Range(1f,7f):Random.Range(.2f,.55f);
            if(voice==WardVoice.Matron&&!showcase){
                rattle=Resources.Load<AudioClip>("WardAudio/MatronRattle");
                rushCry=Resources.Load<AudioClip>("WardAudio/MatronRush");
                contactSound=Resources.Load<AudioClip>("WardAudio/MatronBite");
                if(!alertVoice){
                    roar=Resources.Load<AudioClip>("WardAudio/MatronRoarA");
                    answer=Resources.Load<AudioClip>("WardAudio/MatronRoarB");
                    alertVoice=gameObject.AddGameAudio();
                    alertVoice.playOnAwake=false;
                    alertVoice.spatialBlend=.72f;
                    alertVoice.rolloffMode=AudioRolloffMode.Linear;
                    alertVoice.minDistance=5;
                    alertVoice.maxDistance=19;
                    alertVoice.dopplerLevel=0;
                }
            }
            throat.mute=false;
            if(alertVoice)alertVoice.mute=false;
            voicePaused=fading=false;
        }
        // Patrol and combat have separate mixes. A roar cannot pass a closed leaf,
        // even after the player has already unlocked that door.
        RaycastHit[] voiceHits;
        (bool locked,bool wall,bool closed) MatronVoiceObstacles(){
            if(!tour||!tour.player)return default;
            bool wall=false,closed=false,locked=false;
            var from=transform.position+Vector3.up*1.45f;
            var delta=tour.player.transform.position+Vector3.up*1.45f-from;
            voiceHits??=new RaycastHit[32];
            int count=Physics.SphereCastNonAlloc(from,.075f,delta.normalized,voiceHits,
                delta.magnitude,1,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                if(voiceHits[i].collider is not BoxCollider box)continue;
                var frame=box.transform;
                if(frame.parent&&frame.parent.TryGetComponent<HospitalDoor>(out var door)){
                    if(!door.Open){
                        closed=true;
                        locked|=tour.DoorLocked(door);
                    }
                    continue;
                }
                if(frame.name=="Collision"&&box.size.y>=2.4f&&Mathf.Min(box.size.x,box.size.z)<=.28f)wall=true;
            }
            return (locked,wall,closed);
        }
        internal float MatronRoarGain(){
            if(!tour||!tour.player)return 1;
            float d=Vector3.Distance(transform.position,tour.player.transform.position);
            // Keep only a faint tail at seven metres, including the non-spatial mix.
            float near=Mathf.SmoothStep(1,.045f,Mathf.InverseLerp(2.5f,7f,d));
            return near*Mathf.SmoothStep(1,0,Mathf.InverseLerp(7,10,d));
        }
        void UpdateMatronVoice(){
            if(voice!=WardVoice.Matron||showcase)return;
            // Alerts have their own source. A blind rush before detection is still patrol.
            bool combat=Pursuing||Biting||attacking||doorTime>=0||throat.clip==attacks[0]||throat.clip==attacks[1];
            var (locked,behindWall,closed)=MatronVoiceObstacles();
            bool rush=rushCry&&throat.clip==rushCry;
            bool blocked=closed||(behindWall&&tour&&!tour.SoundPathOpen(transform.position));
            float gain=MatronRoarGain();
            throat.mute=rush?blocked:locked||(!combat&&behindWall);
            if(rush&&!fading)throat.volume=.56f*gain;
            if(alertVoice){
                alertVoice.mute=blocked;
                alertVoice.volume=roarLevel*gain;
            }
        }
        void Roar(bool first){
            if(!alertVoice)return;
            if(throat.clip==rattle||lastMoan>=0&&throat.clip==moans[lastMoan])throat.Stop();
            alertVoice.clip=first?roar:answer;
            roarLevel=first?.6f:.5f;
            alertVoice.pitch=first?1f:Random.Range(.89f,1.03f);
            UpdateMatronVoice();
            alertVoice.Play();
            nextRoar=alertVoice.clip.length/alertVoice.pitch+Random.Range(1.65f,2.65f);
        }
        void QuietRoar(){
            if(alertVoice)alertVoice.Stop();
            nextRoar=2.7f;
        }
        void MatronCry(bool rush){
            if(rush)QuietRoar();
            fading=false;
            throat.clip=rush?rushCry:rattle;
            throat.pitch=rush?1:Random.Range(.83f,1.08f);
            if(!rush)throat.volume=.53f;
            UpdateMatronVoice();
            throat.Play();
            nextMoan=Random.Range(4.2f,7.3f);
        }
        void OnDisable(){
            if(crawlMotion!=null)UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=DrawCrawlerFloor;
            if(upperKind==UpperKind.Surgeon){
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=DrawSurgeonWarning;
                CancelBottle();
            }
            // Finish the unseen part of a retreat when the stairwell unloads 1F.
            if(!Upper&&!showcase&&tour&&tour.level==1&&(ReturningToPatrol||Pursuing||SearchingForPlayer)){
                Pursuing=false;
                transform.position=patrolOrigin;
            }
            if(nest)StopSpider();
            ReleasePatientFX();
            ReleaseSurgeonFX();
            footfalls.Stop();
            StopPattern();
            ClearDoors();
            if(throat)throat.Stop();
            if(alertVoice)alertVoice.Stop();
        }
        void Vocalize(bool attack){
            fading=false;
            if(attack){
                // The recorded sweep peaks at 50.5% of this species' attack animation.
                var cue=upperKind==UpperKind.Surgeon?SurgeonVoice():null;
                throat.clip=cue?cue:attacks[nextAttack];
                nextAttack=1-nextAttack;
                throat.pitch=1;
                throat.volume=.54f;
            }else{
                lastMoan=lastMoan<0?Random.Range(0,3):(lastMoan+Random.Range(1,3))%3;
                throat.clip=moans[lastMoan];
                throat.pitch=Random.Range(.965f,1.035f);
                throat.volume=tour&&!tour.Entered?.22f:.43f;
            }
            if(Upper){
                throat.pitch*=upperKind switch {
                    UpperKind.Internist=>.79f, UpperKind.Cast=>.91f, UpperKind.IV=>1.12f,_=>1f
                };
                if(!tour.SoundPathOpen(transform.position))throat.volume*=.12f;
            }
            UpdateMatronVoice();
            throat.Play();
            nextMoan=Random.Range(6.2f,11.5f);
        }
        void VoiceMotion(string motion){
            // The four gallery animations run together. Give each a turn at the microphone.
            if(showcase){
                int cycle=sample/Samples.Length;
                if(cycle%4!=(int)voice)return;
                if(motion=="Idle")Vocalize(false);
                if(motion=="Attack")Vocalize(true);
                return;
            }
            if(motion=="Attack")Vocalize(true);
            else if(motion=="Fall"||motion.StartsWith("Hit")||
                    ((Motion=="Attack"||Motion=="DuckAttack")&&!contact))fading=true;
        }
        void VoiceFrame(float dt){
            if(nest&&voicePaused!=(dt<=0))nest.PauseNestSounds(dt<=0);
            if(dt<=0){
                if(!voicePaused){throat.Pause();if(alertVoice)alertVoice.Pause();if(pounding)pounding.Pause();voicePaused=true;}
                return;
            }
            if(throat.isPlaying||voicePaused||(alertVoice&&(alertVoice.isPlaying||Pursuing)))UpdateMatronVoice();
            if(voicePaused){throat.UnPause();if(alertVoice)alertVoice.UnPause();if(pounding)pounding.UnPause();voicePaused=false;}
            if(alertVoice&&Pursuing){
                nextRoar-=dt;
                if(nextRoar<=0&&!Biting&&!WindingUp&&!Charging&&!Resting&&doorTime<0&&tour&&!tour.BlockMonsters)
                    Roar(false);
            }else if(alertVoice&&alertVoice.isPlaying){
                roarLevel=Mathf.MoveTowards(roarLevel,0,dt*3f);
                alertVoice.volume=roarLevel*MatronRoarGain();
                if(roarLevel<=0)alertVoice.Stop();
            }
            if(showcase)return;
            if(fading){
                throat.volume=Mathf.MoveTowards(throat.volume,0,dt*12);
                if(throat.volume<=0){throat.Stop();fading=false;}
            }
            if(Stunned||Pursuing||attacking||!tour||!tour.Indoors)return;
            if(tour.BlockMonsters&&!tour.Hidden&&(tour.Entered||tour.opening&&tour.opening.Active))return;
            if(Motion is not ("Idle" or "Walk" or "Crouch" or "DuckWalk"))return;
            nextMoan-=dt;
            if(nextMoan<=0&&!throat.isPlaying){
                if(voice==WardVoice.Matron&&Random.value<.65f)MatronCry(false);
                else Vocalize(false);
            }
        }
    }

    public sealed partial class HospitalTour {
        int RoomMask(Vector3 position){
            var local=floors[level].transform.InverseTransformPoint(position);
            var point=new Vector2(local.x,local.z);
            if(level==1)return 1<<ClinicRoomIndex(point);
            for(int i=0;i<mapRooms.Length;i++)if(mapRooms[i].Contains(point))return 1<<i;
            return 1<<mapRooms.Length;
        }

        // The direct ray may hit the wall beside the door. Follow open thresholds
        // between rooms and corridor without treating shelves as walls.
        internal bool SoundPathOpen(Vector3 source){
            if(level>1||!player)return true;
            int heard=RoomMask(source),listener=RoomMask(player.transform.position);
            if((heard&listener)!=0)return true;
            int previous;
            do{
                previous=heard;
                foreach(var door in doors){
                    if(!door||!door.Open||door.stair!=0||!door.isActiveAndEnabled)continue;
                    var frame=door.transform;
                    var step=frame.forward*.32f;
                    int sides=RoomMask(frame.position-step)|RoomMask(frame.position+step);
                    if((sides&heard)!=0)heard|=sides;
                    if((heard&listener)!=0)return true;
                }
            }while(heard!=previous);
            return false;
        }
    }
}
