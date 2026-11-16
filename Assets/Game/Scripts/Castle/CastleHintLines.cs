using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>Ids of every hint object. Pure; the builder, the glue and the tests all derive ids here, so they cannot drift apart.</summary>
    public static class CastleHintIds
    {
        public const string Hall = "castle.hall", HallGate = "castle.hall.gate", HallCount = "castle.hall.count", HallRoute = "castle.hall.route", HallSignal = "castle.hall.sig";
        public const string ExitGate = "castle.exit.gate", ExitText = "castle.exit.text";
        public const string OrbText = "castle.orb.text", OrbSignal = "castle.orb.sig", OrbRoute = "castle.orb.route";

        public static string Slug(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Jump: return "jump";
                case TutorialStep.Crouch: return "crouch";
                case TutorialStep.PickupThrow: return "throw";
                case TutorialStep.Skeleton: return "skeleton";
                case TutorialStep.Stealth: return "stealth";
                case TutorialStep.InspectEquip: return "equip";
                default: return "other";
            }
        }
        static string Base(int corridor, TutorialStep step) => "castle.c" + (corridor + 1) + "." + Slug(step);
        /// <summary>The personal raven encounter of an obstacle (for InspectEquip: the equip lesson after the purchase).</summary>
        public static string Encounter(int corridor, TutorialStep step) => Base(corridor, step);
        public static string Gate(int corridor, TutorialStep step) => Base(corridor, step) + ".gate";
        /// <summary>The world text of the first station of an obstacle (for the pick-up lesson: at the stone; for the skeleton lesson it changes with the stage).</summary>
        public static string Text(int corridor, TutorialStep step) => Base(corridor, step) + ".text";
        /// <summary>Second world text of a station (the pick-up lesson: at the pedestal).</summary>
        public static string Text2(int corridor, TutorialStep step) => Base(corridor, step) + ".text2";
        /// <summary>Third world text of a station (the pick-up lesson: at the throw line).</summary>
        public static string Text3(int corridor, TutorialStep step) => Base(corridor, step) + ".text3";
        public static string Signal(int corridor, TutorialStep step) => Base(corridor, step) + ".sig";
        public static string Route(int corridor, TutorialStep step) => Base(corridor, step) + ".route";
        public static string OrbEncounter(int corridor) => "castle.c" + (corridor + 1) + ".orb";
        /// <summary>The raven that speaks the second line of a two-part lesson (the skeleton lesson after the skull came off).</summary>
        public static string Stage2(int corridor, TutorialStep step) => Base(corridor, step) + ".s2";
        /// <summary>The closing raven of the tutorial, after the last lesson.</summary>
        public static string Done(int corridor) => "castle.c" + (corridor + 1) + ".done";
        /// <summary>The raven that says a lesson is skipped because the body cannot do it (the hub's zombie body cannot be taken apart).</summary>
        public static string Skip(int corridor) => "castle.c" + (corridor + 1) + ".skip";

        /// <summary>Reverse lookup used for restored progress: which obstacle a barrier or encounter id belongs to.</summary>
        public static bool TryParse(string id, out int corridor, out TutorialStep step, out bool gate)
        {
            corridor = -1; step = TutorialStep.None; gate = false;
            if (id == null || !id.StartsWith("castle.c")) return false;
            for (int c = 0; c < CastleLayout.MaxCorridors; c++)
                foreach (var s in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth, TutorialStep.InspectEquip })
                {
                    if (id == Encounter(c, s)) { corridor = c; step = s; return true; }
                    if (id == Gate(c, s)) { corridor = c; step = s; gate = true; return true; }
                }
            return false;
        }

        public static bool IsOrbEncounter(string id, out int corridor)
        {
            corridor = -1;
            for (int c = 0; c < CastleLayout.MaxCorridors; c++) if (id == OrbEncounter(c)) { corridor = c; return true; }
            return false;
        }

        public static bool IsDone(string id, out int corridor)
        {
            corridor = -1;
            for (int c = 0; c < CastleLayout.MaxCorridors; c++) if (id == Done(c)) { corridor = c; return true; }
            return false;
        }

        public static bool IsSkip(string id, out int corridor)
        {
            corridor = -1;
            for (int c = 0; c < CastleLayout.MaxCorridors; c++) if (id == Skip(c)) { corridor = c; return true; }
            return false;
        }

        public static bool IsStage2(string id, out int corridor, out TutorialStep step)
        {
            corridor = -1; step = TutorialStep.None;
            for (int c = 0; c < CastleLayout.MaxCorridors; c++)
                if (id == Stage2(c, TutorialStep.Skeleton)) { corridor = c; step = TutorialStep.Skeleton; return true; }
            return false;
        }
    }

    /// <summary>
    /// EVERY line the necromancer teaches with, in one place, so a writer can edit them without touching logic. Voice: mentor and controller,
    /// dry, a little mocking, never cruel to the player, informal "ты". Each line: one idea, tells exactly what to do and with which key, short
    /// sentences. No quest lists or objectives: the raven speaks (<c>Raven*</c>), the world text shows the control
    /// (<c>Control*</c>), a barrier and a signal show where. Key names come from <see cref="CastleKeyNames"/> (read from the input code at runtime).
    /// One word per action everywhere: hold = "держи", put = "положи", inspect = "осмотреть"; the equipment key is written "Tab".
    /// </summary>
    public static class CastleHintLines
    {
        /// <summary>One row of the table: where it is spoken, who hears it, what triggers it, the text.</summary>
        public readonly struct Row
        {
            public readonly string Where, Recipient, Trigger, Text;
            public Row(string where, string recipient, string trigger, string text) { Where = where; Recipient = recipient; Trigger = trigger; Text = text; }
        }

        // ---------------------------------------------------------------- raven lines (personal unless noted)

        /// <summary>The first words of the whole tutorial: spoken at the spawn point, before the jump lesson, once.</summary>
        public const string RavenOpening = "Очнулся? Хорошо. Дальше я говорю через ворона, иди вперёд.";

        /// <summary>The main raven line of an obstacle (for the skeleton lesson: the part before the pad).</summary>
        public static string RavenIntro(TutorialStep step, CastleKeyNames k)
        {
            switch (step)
            {
                case TutorialStep.Jump: return $"Впереди ров. Прыгай с самого края, {k.Jump}.";
                case TutorialStep.Crouch: return $"Балка низко. Пригнись: держи {k.Crouch}.";
                case TutorialStep.PickupThrow: return "Видишь камень? Подними его и положи на круг. Что дальше, разберёшься.";
                case TutorialStep.Skeleton: return "Встань на круг, голову я сниму сам.";
                case TutorialStep.Stealth: return $"Дальше дозорный. Держи {k.Crouch} и иди, пока он смотрит в другую сторону.";
                case TutorialStep.InspectEquip: return $"Вещь твоя, теперь надень её. Открой {k.Equipment}, выбери класс и нажми на вещь.";
                default: return string.Empty;
            }
        }

        /// <summary>Second part of the skeleton lesson, spoken after the skull came off.</summary>
        public static string RavenSkullOff(CastleKeyNames k) => $"Теперь катись к телу: {k.Move}, прыжок на {k.Jump}. Рядом с телом нажми {k.Skeleton}.";

        /// <summary>The body cannot be taken apart (the hub's zombie): the lesson is skipped, one line says so.</summary>
        public const string RavenSkipped = "Это тело не разбирается, так что здесь учить нечему. Иди дальше.";

        /// <summary>The closing line, after the last lesson.</summary>
        public const string RavenDone = "Всё, учёба закончилась. Пора за дело.";

        /// <summary>
        /// The lines of any hint encounter id (empty for an unknown id). <paramref name="firstTime"/> adds the opening line before the first lesson of the
        /// tutorial; <paramref name="solo"/> picks the hall line of a one-player session.
        /// </summary>
        public static string[] RavenLinesFor(string encounterId, CastleKeyNames k, bool solo = false, bool firstTime = true)
        {
            if (encounterId == CastleHintIds.Hall) return new[] { RavenHall(k, solo) };
            if (CastleHintIds.IsOrbEncounter(encounterId, out _)) return new[] { RavenOrb(k) };
            if (CastleHintIds.IsDone(encounterId, out _)) return new[] { RavenDone };
            if (CastleHintIds.IsSkip(encounterId, out _)) return new[] { RavenSkipped };
            if (CastleHintIds.IsStage2(encounterId, out _, out _)) return new[] { RavenSkullOff(k) };
            if (!CastleHintIds.TryParse(encounterId, out _, out var step, out bool gate) || gate) return new string[0];
            string line = RavenIntro(step, k);
            return step == TutorialStep.Jump && firstTime ? new[] { RavenOpening, line } : new[] { line };
        }

        public static string RavenHall(CastleKeyNames k, bool solo = false) =>
            solo ? $"Подойди к столу в центре зала. Заговорить: {k.Dialogue}." : $"Наконец все здесь. Подходите к столу в центре, заговорить: {k.Dialogue}.";

        public static string RavenOrb(CastleKeyNames k) =>
            $"Этот шар берёт плату и выдаёт вещь. Подойди, нажми {k.Orb} и выбери одну. Без вещи дальше не пущу.";

        // ---------------------------------------------------------------- world texts: the control being taught

        /// <summary>
        /// The control being taught, at most two short lines. The first station of an obstacle (for the pick-up lesson this is the stone; the pedestal
        /// and the throw line have their own texts, see <see cref="Control2"/> and <see cref="Control3"/>).
        /// </summary>
        public static string Control(TutorialStep step, CastleKeyNames k)
        {
            switch (step)
            {
                case TutorialStep.Jump: return $"Прыжок: {k.Jump}";
                case TutorialStep.Crouch: return $"Пригнуться: держи {k.Crouch}";
                case TutorialStep.PickupThrow: return $"Взять: {k.Take}";
                case TutorialStep.Skeleton: return "Встань на круг";
                case TutorialStep.Stealth: return $"Красться: держи {k.Crouch}\nИди, когда он отвернётся";
                case TutorialStep.InspectEquip: return $"Надеть: {k.Equipment}, потом класс и вещь\nОсмотреть: {k.Inspect}";
                default: return string.Empty;
            }
        }

        /// <summary>The text of the first station while a stage is running (the skeleton lesson changes its text once the skull is off). Stage 0 is <see cref="Control"/>.</summary>
        public static string ControlStage(TutorialStep step, CastleKeyNames k, int stage) =>
            step == TutorialStep.Skeleton && stage >= 1 ? $"Череп: {k.Move}, {k.Jump}\nУ тела: {k.Skeleton}" : Control(step, k);

        /// <summary>A second station, placed at the second object it refers to (the pick-up lesson: the pedestal, after the take). Empty for the others.</summary>
        public static string Control2(TutorialStep step, CastleKeyNames k) =>
            step == TutorialStep.PickupThrow ? $"Положить на круг: {k.Take}" : string.Empty;

        /// <summary>
        /// A third station (the throw line, after the stone was put down). Worded after the real feedback of <c>ItemHands</c>: while the throw key is held a
        /// predicted arc is drawn, and the power swings between 30 and 100 percent while it is held (there is no bar).
        /// </summary>
        public static string Control3(TutorialStep step, CastleKeyNames k) =>
            step == TutorialStep.PickupThrow ? $"Бросок: держи {k.Throw}\nОтпусти, когда дуга у мишени" : string.Empty;

        /// <summary>Shown for a moment at a station that was just finished, before it disappears (the stage was noticed).</summary>
        public static string StageDone(TutorialStep step, int finishedStage) =>
            step == TutorialStep.PickupThrow ? (finishedStage == 0 ? "Взял." : "Положил.") : string.Empty;

        public const float StageAckSeconds = 1.2f;

        public static string OrbControl(CastleKeyNames k) => $"Войти в шар: {k.Orb}\nВыбор: стрелки и Enter. Выйти: Esc";

        /// <summary>Shown while the hand holds something other than the stone near the stone. Only displayed when the hand really is occupied.</summary>
        public static string HandBusy(CastleKeyNames k) => $"Руки заняты. Положи факел: {k.Take}";

        /// <summary>Shown instead of the control text for a few seconds after a mistake. It corrects, it does not scold, and it does not call the raven again.</summary>
        public static string Mistake(TutorialStep step, CastleKeyNames k, bool timedOut = false)
        {
            switch (step)
            {
                case TutorialStep.Jump: return "Не допрыгнул. Отталкивайся у светлой полосы на краю.";
                case TutorialStep.Crouch: return $"Так не пролезешь. Держи {k.Crouch}.";
                case TutorialStep.PickupThrow: return "Камень вернулся на место. Попробуй ещё раз.";
                case TutorialStep.Skeleton: return timedOut ? "Слишком долго. Я вернул череп на место, попробуй ещё раз." : "Череп укатился, я его вернул. Попробуй ещё раз.";
                case TutorialStep.Stealth: return $"Тебя заметили. Держи {k.Crouch} и жди, пока он отвернётся.";
                default: return string.Empty;
            }
        }

        // ---------------------------------------------------------------- team texts

        /// <summary>The gathered count above the table; names the players who are still awaited (lobby names).</summary>
        public static string HallCount(int gathered, int total, IReadOnlyList<string> awaitedNames = null) =>
            awaitedNames == null || awaitedNames.Count == 0 || gathered >= total
                ? $"Собрались: {gathered}/{total}"
                : $"Собрались: {gathered}/{total}\nЖдём: {string.Join(", ", awaitedNames)}";

        public static string ExitText(IReadOnlyList<string> missingPickNames, bool dialogueMissing)
        {
            var parts = new List<string>();
            if (missingPickNames != null && missingPickNames.Count > 0)
                parts.Add("Ещё не взяли вещь в шаре: " + string.Join(", ", missingPickNames) + ".");
            if (dialogueMissing) parts.Add("Сначала общий разговор в зале.");
            return parts.Count == 0 ? "Выход открыт, портал за дверью." : string.Join("\n", parts);
        }

        public const float MistakeTextSeconds = 6f;
        /// <summary>The next raven waits this long after a reward toast, so the two never talk over each other.</summary>
        public const double RavenAfterToastSeconds = 1.0;

        // ---------------------------------------------------------------- the table as data (docs, tests)

        public static IEnumerable<Row> All(CastleKeyNames k)
        {
            yield return new Row("raven opening", "the corridor's player", "first arrival at the jump start, spoken before the jump line", RavenOpening);
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth })
            {
                string name = step.ToString();
                yield return new Row("raven " + name, "the corridor's player", "first arrival at the start of the obstacle", RavenIntro(step, k));
                if (step == TutorialStep.Skeleton) yield return new Row("raven Skeleton (skull off)", "the corridor's player", "the skull came off", RavenSkullOff(k));
                yield return new Row("world text " + name, "the corridor's player", "first arrival at the start of the obstacle (hidden when done)", Control(step, k));
                if (step == TutorialStep.Skeleton) yield return new Row("world text Skeleton (skull off)", "the corridor's player", "the skull came off", ControlStage(step, k, 1));
                if (Control2(step, k).Length > 0) yield return new Row("world text " + name + " (second, at the pedestal)", "the corridor's player", "the stone was taken (the first text is acknowledged and goes)", Control2(step, k));
                if (Control3(step, k).Length > 0) yield return new Row("world text " + name + " (third, at the throw line)", "the corridor's player", "the stone was put down", Control3(step, k));
                yield return new Row("world text " + name + " (after a mistake)", "the corridor's player", "a mistake; replaced by the control text after " + MistakeTextSeconds + " s", Mistake(step, k));
            }
            yield return new Row("world text Skeleton (after a mistake, too long)", "the corridor's player", "the skull was loose too long", Mistake(TutorialStep.Skeleton, k, true));
            yield return new Row("raven skipped", "the corridor's player", "the body cannot do the skeleton lesson (the hub's zombie body)", RavenSkipped);
            yield return new Row("raven hall", "the whole team", "every training player is within the meeting circle", RavenHall(k));
            yield return new Row("raven hall (one player)", "the whole team", "the only training player is within the meeting circle", RavenHall(k, true));
            yield return new Row("world text hall count", "everyone", "always while the tutorial runs; updated by the server", HallCount(1, 3, new[] { "Игрок 2", "Игрок 3" }));
            yield return new Row("raven orb", "the player", "first entry into the orb room", RavenOrb(k));
            yield return new Row("world text orb", "the player", "first entry into the orb room (hidden after the first item)", OrbControl(k));
            yield return new Row("raven equip", "the player", "the first item was received and the player left the orb", RavenIntro(TutorialStep.InspectEquip, k));
            yield return new Row("world text equip", "the player", "same (hidden when inspected and worn)", Control(TutorialStep.InspectEquip, k));
            yield return new Row("raven done", "the player", "the equip lesson is finished", RavenDone);
            yield return new Row("world text hand busy", "the local player", "the hand holds something near the stone", HandBusy(k));
            yield return new Row("world text exit (pick missing)", "everyone", "always; updated by the server", ExitText(new[] { "Игрок 2" }, false));
            yield return new Row("world text exit (dialogue missing)", "everyone", "always; updated by the server", ExitText(null, true));
            yield return new Row("world text exit (open)", "everyone", "always; updated by the server", ExitText(null, false));
        }
    }
}
