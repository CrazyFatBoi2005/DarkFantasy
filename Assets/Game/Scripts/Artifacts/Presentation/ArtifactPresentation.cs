using System;
using UnityEngine;

namespace DarkFantasy
{
    [RequireComponent(typeof(NetworkArtifact))]
    public sealed class ArtifactPresentation : MonoBehaviour
    {
        [Serializable] private sealed class Cue
        {
            [SerializeField] private AudioClip sound;
            [SerializeField] private GameObject visual;
            [SerializeField,Range(0,1)] private float volume=.5f;
            [SerializeField,Min(.01f)] private float lifetime=3;
            [SerializeField] private Animator animator;
            [SerializeField] private string animationTrigger;
            public void Play(Vector3 point)
            {
                if(animator && !string.IsNullOrEmpty(animationTrigger)) animator.SetTrigger(animationTrigger);
                if(sound)DarkFantasy.Audio.GameAudioSettings.PlaySfxAtPoint(sound,point,volume);
                if(visual){var obj=Instantiate(visual,point,Quaternion.identity);Destroy(obj,Mathf.Max(.01f,lifetime));}
            }
        }
        [SerializeField] private Cue committed=new Cue();
        [SerializeField] private Cue rejected=new Cue();
        [SerializeField] private Cue preparing=new Cue();
        [SerializeField] private Cue stopped=new Cue();
        [SerializeField] private Cue ready=new Cue();
        [SerializeField] private Cue exhausted=new Cue();
        private bool wasExhausted;
        private NetworkArtifact artifact;
        private bool hadSnapshot,wasActive,wasWaiting;
        private ulong lastActivation;
        private void OnEnable()
        {
            artifact=GetComponent<NetworkArtifact>();
            artifact.UseConfirmed+=Confirmed;artifact.UseRejected+=Rejected;artifact.StateChanged+=Changed;
        }
        private void OnDisable()
        {
            if(!artifact)return;
            artifact.UseConfirmed-=Confirmed;artifact.UseRejected-=Rejected;artifact.StateChanged-=Changed;
            hadSnapshot=false;lastActivation=0;
        }
        private void Confirmed(ArtifactUseResult result)
        {
            if(!result.Committed||result.ActivationId==lastActivation)return;
            lastActivation=result.ActivationId;SafePlay(committed);
        }
        private void Rejected(string reason)=>SafePlay(rejected);
        private void Changed(ArtifactNetworkSnapshot value)
        {
            // A joining peer receives current state silently rather than replaying historical activation sounds.
            if(hadSnapshot && value.Active!=wasActive)SafePlay(value.Active?preparing:stopped);
            bool empty=artifact.State != null && artifact.State.Exhausted;
            if(hadSnapshot && empty && !wasExhausted) SafePlay(exhausted);
            wasExhausted=empty;wasActive=value.Active;hadSnapshot=true;
        }
        private void Update()
        {
            if(!artifact||!hadSnapshot)return;
            double now=artifact.IsSpawned?artifact.NetworkManager.ServerTime.Time:Time.timeAsDouble;
            var s=artifact.Snapshot;bool waiting=s.PrimaryReadyAt>now||s.SelfReadyAt>now;
            if(wasWaiting&&!waiting)SafePlay(ready);wasWaiting=waiting;
        }
        private void SafePlay(Cue cue){try{cue?.Play(transform.position);}catch(Exception e){Debug.LogException(e,this);}}
    }
}
