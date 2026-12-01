using DarkFantasy.Dialogue;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        [Header("Night escape raven")]
        [SerializeField] private GameObject nightRaven;
        [SerializeField] private Transform nightRavenLanding;
        [SerializeField, Min(.1f)] private float nightRavenVoiceRange = 11f;

        private System.IDisposable nightRavenSubtitle;
        private bool heardNightRaven;
        private System.IDisposable abandonmentReport;

        internal bool AllowsNightLadderHeldItem => NightCaptureConfigured && Escaping;

        private void TickNightRaven()
        {
            if (!nightRaven) return;
            if (phase == ConveyorPhase.Hub && leftCaptive && abandonmentReport == null)
                abandonmentReport = SpeakNightRaven("abandonment");
            if (phase < ConveyorPhase.Hub && abandonmentReport != null)
            {
                abandonmentReport.Dispose();
                abandonmentReport = null;
            }
            bool onDuty = Escaping;
            if (nightRaven.activeSelf != onDuty)
            {
                if (onDuty && nightRavenLanding)
                    nightRaven.transform.SetPositionAndRotation(nightRavenLanding.position, nightRavenLanding.rotation);
                nightRaven.SetActive(onDuty);
            }
            if (!onDuty || !NightCaptureStarted)
            {
                ClearNightRavenSpeech();
                return;
            }

            if (nightCapture.Stage < NightCaptureStage.Escorting || heardNightRaven ||
                !player || IsNightCaptive(player) || InsideHouse(player.position))
                return;
            if ((player.position - nightRaven.transform.position).sqrMagnitude >
                nightRavenVoiceRange * nightRavenVoiceRange) return;

            heardNightRaven = true;
            nightRavenSubtitle = SpeakNightRaven("escape");
        }

        private System.IDisposable SpeakNightRaven(string dialogueId)
        {
            var npc = nightRaven.GetComponent<DialogueNpc>();
            var line = npc ? npc.Dialogue(dialogueId) : null;
            if (!line) return null;
            System.IDisposable subtitle = null;
            subtitle = DialogueSpeech.ShowVoicedSubtitle(npc.SpeakerName, line.text.Trim(), 0f,
                onAdvance: () => subtitle.Dispose(), profile: npc.Voice);
            return subtitle;
        }

        private string NightLadderObjective()
        {
            if (!Escaping || !NightCaptureConfigured || !player || IsNightCaptive(player))
                return null;
            var freight = FarmLiftNetwork.Active;
            if (freight && freight.Lift && player.position.y < freight.Lift.Landing(true).y - 1.5f)
                return DarkFantasy.UI.UiLanguage.Text("Вернитесь к лифту с овцой и поднимитесь во двор.",
                    "Carry the sheep back to the lift and ride up to the yard.");
            if (!InsideHouse(player.position) && !hasKey)
                return NightLadderNeedsRaising ? "Поднимите лестницу и заберитесь в дом с овцой."
                    : "Поднимитесь по лестнице к открытому окну. Возьмите овцу с собой.";
            if (InsideHouse(player.position) && NightCaptureStarted && !hasKey)
                return "Ключ от двери у спальни. Пленника можно освободить в подвале.";
            return null;
        }

        private void ClearNightRavenSpeech()
        {
            nightRavenSubtitle?.Dispose();
            nightRavenSubtitle = null;
            heardNightRaven = false;
        }
    }
}
