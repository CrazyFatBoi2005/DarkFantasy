using DarkFantasy.Dialogue;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        [Header("Night escape raven")]
        [SerializeField] private GameObject nightRaven;
        [SerializeField, Min(.1f)] private float nightRavenVoiceRange = 11f;
        [SerializeField, TextArea] private string nightRavenLine =
            "Главное — вытащить овцу. Это ваша миссия и предназначение.";

        private System.IDisposable nightRavenSubtitle;
        private bool heardNightRaven;
        private System.IDisposable abandonmentReport;

        internal bool AllowsNightLadderHeldItem => NightCaptureConfigured && Escaping;

        private void TickNightRaven()
        {
            if (!nightRaven) return;
            if (phase == ConveyorPhase.Hub && leftCaptive && abandonmentReport == null)
                abandonmentReport = DialogueSpeech.ShowVoicedSubtitle("Ворон", "Овцу вынесли. Одного из своих оставили у Фрэнка.", 0f);
            if (phase < ConveyorPhase.Hub && abandonmentReport != null)
            {
                abandonmentReport.Dispose();
                abandonmentReport = null;
            }
            bool onDuty = Escaping;
            if (nightRaven.activeSelf != onDuty)
                nightRaven.SetActive(onDuty);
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
            nightRavenSubtitle = DialogueSpeech.ShowVoicedSubtitle("Ворон", nightRavenLine, 0f);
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
