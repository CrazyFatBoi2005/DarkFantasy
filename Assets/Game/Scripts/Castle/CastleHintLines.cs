using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>Ids of every hint object. Pure; the builder, the glue and the tests all derive ids here, so they cannot drift apart.</summary>
    public static class CastleHintIds
    {
        public const string Hall = "castle.hall", HallGate = "castle.hall.gate", HallCount = "castle.hall.count", HallRoute = "castle.hall.route";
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
        public static string Text(int corridor, TutorialStep step) => Base(corridor, step) + ".text";
        /// <summary>Second world text of a station (the throw line of the pick-up lesson).</summary>
        public static string Text2(int corridor, TutorialStep step) => Base(corridor, step) + ".text2";
        public static string Signal(int corridor, TutorialStep step) => Base(corridor, step) + ".sig";
        public static string Route(int corridor, TutorialStep step) => Base(corridor, step) + ".route";
        public static string OrbEncounter(int corridor) => "castle.c" + (corridor + 1) + ".orb";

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
    }

    /// <summary>
    /// EVERY line the necromancer teaches with, in one place, so a writer can edit them without touching logic. Voice: mentor and controller,
    /// dry, a little mocking, never cruel to the player. Each line: one idea, tells exactly what to do and with which key, two short
    /// sentences at most. No quest lists or objectives: the raven speaks (<c>Raven*</c>), the world text shows the control
    /// (<c>Control*</c>), a barrier and a signal show where. Key names come from <see cref="CastleKeyNames"/> (read from the input code at runtime).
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

        public static string RavenIntro(TutorialStep step, CastleKeyNames k)
        {
            switch (step)
            {
                case TutorialStep.Jump: return $"Ров. Разбегись на {k.Sprint} и прыгни на {k.Jump} — падать, к слову, умеют все.";
                case TutorialStep.Crouch: return $"Низкая балка. Удерживай {k.Crouch}, чтобы пригнуться — стоя ты пройдёшь разве что головой.";
                case TutorialStep.PickupThrow: return $"Камень. Если в руке факел, сначала поставь его на {k.Take}; потом бери камень, ставь на круг и бросай в мишень, зажав {k.Take}.";
                case TutorialStep.Skeleton: return $"Встань на круг — я сниму с тебя голову. Верни её: катись на {k.Move}, прыгай на {k.Jump}, на тело нажми {k.Skeleton}.";
                case TutorialStep.Stealth: return $"Дозорный не любит гостей. Иди, удерживая {k.Crouch}, и не стой у него на виду.";
                case TutorialStep.InspectEquip: return $"Вещь ждёт тебя на постаменте. Рассмотри её на {k.Inspect}, надень через {k.Equipment}.";
                default: return string.Empty;
            }
        }

        /// <summary>The raven line of any hint encounter id (empty for an unknown id).</summary>
        public static string RavenFor(string encounterId, CastleKeyNames k)
        {
            if (encounterId == CastleHintIds.Hall) return RavenHall(k);
            if (CastleHintIds.IsOrbEncounter(encounterId, out _)) return RavenOrb(k);
            return CastleHintIds.TryParse(encounterId, out _, out var step, out bool gate) && !gate ? RavenIntro(step, k) : string.Empty;
        }

        public static string RavenHall(CastleKeyNames k) =>
            $"Все в сборе, как трогательно. Подойдите к столу и нажмите {k.Dialogue}; ответы выбирайте стрелками, подтверждайте {k.VoteYes}.";

        public static string RavenOrb(CastleKeyNames k) =>
            $"Шар берёт плату и выдаёт вещь. Подойди и нажми {k.Orb}, возьми одну — без неё я тебя не выпущу.";

        // ---------------------------------------------------------------- world texts: the control being taught

        /// <summary>The control being taught, at most two short lines. For the pick-up lesson this is the line at the stone; the throw has its own, see <see cref="Control2"/>.</summary>
        public static string Control(TutorialStep step, CastleKeyNames k)
        {
            switch (step)
            {
                case TutorialStep.Jump: return $"Бег: {k.Sprint}\nПрыжок: {k.Jump}";
                case TutorialStep.Crouch: return $"Пригнуться: держи {k.Crouch}";
                case TutorialStep.PickupThrow: return $"Рука занята — поставь: {k.Take}\nКамень: взять / поставить — {k.Take}";
                case TutorialStep.Skeleton: return $"Встань на круг — тело разберётся\nЧереп: {k.Move}, {k.Jump} · на тело: {k.Skeleton}";
                case TutorialStep.Stealth: return $"Красться: держи {k.Crouch}";
                case TutorialStep.InspectEquip: return $"Осмотреть: {k.Inspect}\nНадеть: {k.Equipment}, затем кнопка";
                default: return string.Empty;
            }
        }

        /// <summary>A second world text of a station, placed at the second object it refers to (the throw line). Empty for the others.</summary>
        public static string Control2(TutorialStep step, CastleKeyNames k) =>
            step == TutorialStep.PickupThrow ? $"Бросок: зажми {k.Take}\nСила качается — отпусти на пике" : string.Empty;

        public static string OrbControl(CastleKeyNames k) => $"Шар: {k.Orb}\nВ шаре: стрелки и Enter, выход Esc";

        /// <summary>Shown instead of the control text for a few seconds after a mistake. It corrects, it does not scold, and it does not call the raven again.</summary>
        public static string Mistake(TutorialStep step, CastleKeyNames k)
        {
            switch (step)
            {
                case TutorialStep.Jump: return "Не вышло. Разбег подлиннее — и прыжок у самого края.";
                case TutorialStep.Crouch: return $"Стоя не пролезть. Держи {k.Crouch}.";
                case TutorialStep.PickupThrow: return "Камень вернулся на место. Начни заново.";
                case TutorialStep.Skeleton: return "Череп укатился, я вернул его к кругу. Собери себя.";
                case TutorialStep.Stealth: return $"Заметили. Держи {k.Crouch} и жди, пока он отвернётся.";
                default: return string.Empty;
            }
        }

        // ---------------------------------------------------------------- team texts

        public static string HallCount(int gathered, int total) => $"Собрались: {gathered}/{total}";

        public static string ExitText(IReadOnlyList<string> missingPickNames, bool dialogueMissing)
        {
            var parts = new List<string>();
            if (missingPickNames != null && missingPickNames.Count > 0)
                parts.Add("Ещё не взяли вещь в шаре: " + string.Join(", ", missingPickNames) + ".");
            if (dialogueMissing) parts.Add("Сначала общий разговор в зале.");
            return parts.Count == 0 ? "Выход открыт." : string.Join("\n", parts);
        }

        public const float MistakeTextSeconds = 6f;

        // ---------------------------------------------------------------- the table as data (docs, tests)

        public static IEnumerable<Row> All(CastleKeyNames k)
        {
            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.Crouch, TutorialStep.PickupThrow, TutorialStep.Skeleton, TutorialStep.Stealth })
            {
                string name = step.ToString();
                if (Control2(step, k).Length > 0) yield return new Row("world text " + name + " (second, at the throw line)", "the corridor's player", "first arrival at the start of the obstacle (hidden when done)", Control2(step, k));
                yield return new Row("raven " + name, "the corridor's player", "first arrival at the start of the obstacle", RavenIntro(step, k));
                yield return new Row("world text " + name, "the corridor's player", "first arrival at the start of the obstacle (hidden when done)", Control(step, k));
                yield return new Row("world text " + name + " (after a mistake)", "the corridor's player", "a mistake; replaced by the control text after " + MistakeTextSeconds + " s", Mistake(step, k));
            }
            yield return new Row("raven hall", "the whole team", "every training player is in the meeting hall", RavenHall(k));
            yield return new Row("world text hall count", "everyone", "always while the tutorial runs; updated by the server", HallCount(1, 4));
            yield return new Row("raven orb", "the player", "first entry into the orb room", RavenOrb(k));
            yield return new Row("world text orb", "the player", "first entry into the orb room (hidden after the first item)", OrbControl(k));
            yield return new Row("raven equip", "the player", "the first item was received", RavenIntro(TutorialStep.InspectEquip, k));
            yield return new Row("world text equip", "the player", "the first item was received (hidden when inspected and worn)", Control(TutorialStep.InspectEquip, k));
            yield return new Row("world text exit (pick missing)", "everyone", "always; updated by the server", ExitText(new[] { "Игрок 2" }, false));
            yield return new Row("world text exit (dialogue missing)", "everyone", "always; updated by the server", ExitText(null, true));
            yield return new Row("world text exit (open)", "everyone", "always; updated by the server", ExitText(null, false));
        }
    }
}
