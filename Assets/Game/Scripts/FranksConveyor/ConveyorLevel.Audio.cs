using DarkFantasy.Net;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private AudioSource bunkerAmbience;
        private AudioSource coastAmbience;
        private AudioSource personalFarmCue;
        private float nextRemoteStepsBinding;
        private const float BunkerVolume = .19f;

        private void PrepareFarmAudio()
        {
            var door = frontDoor ? frontDoor.GetComponentInParent<DoorInteract>() : null;
            if (door) door.EnablePorchSound();
            var frankAudio = frank ? frank.GetComponentInChildren<Frank.FrankContactAudio>(true) : null;
            if (frankAudio) frankAudio.SetStoneStep(FarmAudio.Clip("FrankStone"));
            if (sorting)
                bunkerAmbience = FarmAudio.Ambience(transform, "Bunker", sorting.IntakePosition, BunkerVolume, 36f);
            if (portalInteraction)
            {
                coastAmbience = FarmAudio.Ambience(transform, "Coast", portalInteraction.transform.position, .22f, 37f);
                foreach (var motion in FindObjectsByType<FarmAmbientMotion>(FindObjectsInactive.Include))
                {
                    if (motion.gameObject.scene != gameObject.scene || !motion.TryGetComponent<AudioSource>(out var wind)
                        || !wind.clip || wind.clip.name != "FarmWind") continue;
                    wind.Stop();
                    wind.enabled = false;
                }
            }
        }

        private void PlayArrivalAudio()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (FarmSheepPlaytest.SkipRavenWarmup) return;
#endif
            if (CanPlayArrivalIntro)
                PresentFarmCue(FarmCue.Portal, Vector3.zero);
        }

        private void TickFarmAmbience()
        {
            if (Time.time >= nextRemoteStepsBinding)
            {
                nextRemoteStepsBinding = Time.time + .35f;
                foreach (var member in NetPlayer.All)
                    if (member && member.gameObject.scene == gameObject.scene && !member.IsOwner)
                        BindFarmSteps(member.transform, false);
            }
            float bunkerTarget = phase < ConveyorPhase.Escape ? BunkerVolume : 0f;
            if (bunkerAmbience)
                bunkerAmbience.volume = Mathf.MoveTowards(bunkerAmbience.volume, bunkerTarget, Time.deltaTime * .6f);
            if (coastAmbience)
                coastAmbience.volume = Mathf.MoveTowards(coastAmbience.volume,
                    phase is ConveyorPhase.Hub or ConveyorPhase.Complete ? 0f : .22f, Time.deltaTime * .6f);
        }

        internal void PresentFarmCue(FarmCue cue, Vector3 position)
        {
            if (cue == FarmCue.Tie || cue == FarmCue.Ritual)
            {
                FarmAudio.World(cue.ToString(), position);
                return;
            }
            var clip = FarmAudio.Clip(cue.ToString());
            if (!clip) return;
            if (!personalFarmCue) personalFarmCue = FarmAudio.Source(gameObject, false, 1f);
            personalFarmCue.PlayOneShot(clip, .56f);
        }

        private void PlayPersonalFarmCue(FarmCue cue, Transform member)
        {
            if (member == player) PresentFarmCue(cue, member.position);
            else if (member && sheepRound && member.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
                sheepRound.SendPersonalFarmCue(cue, net.OwnerClientId);
        }

        private void PlayRitualAudio()
        {
            if (!ritualSpot) return;
            var sourcePosition = nightRitualSeal ? nightRitualSeal.transform.position : ritualSpot.position;
            FarmAudio.World("Ritual", sourcePosition);
            if (sheepRound) sheepRound.SendWorldFarmCue(FarmCue.Ritual, sourcePosition);
        }

        private void BindFarmSteps(Transform actor, bool local = true)
        {
            if (!actor || !actor.TryGetComponent<PlayerBodyMover>(out _) || actor.TryGetComponent<FarmPlayerFootsteps>(out _))
                return;
            actor.gameObject.AddComponent<FarmPlayerFootsteps>().Configure(this, local);
        }
    }
}
