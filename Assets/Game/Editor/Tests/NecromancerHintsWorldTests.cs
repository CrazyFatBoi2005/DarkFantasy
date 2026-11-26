using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Hints;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    /// <summary>Edit-mode checks of the engine-facing parts that need no network: fonts, wrapping, raven body, shield pool, route clearance.</summary>
    public class NecromancerHintsWorldTests
    {
        [Test]
        public void ActionKeycapsUseConfiguredKeysWithAuthoredFallbacks()
        {
            string rendered = HintWorldText.Present("Jump [key:@Jump|F9] · map [key:@Map|F8] · fixed [key:F7]");
            StringAssert.Contains(">Space</color>", rendered);
            StringAssert.Contains(">F8</color>", rendered);
            StringAssert.Contains(">F7</color>", rendered);
        }

        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp] public void SetUp() { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        private T Track<T>(T component) where T : Component { created.Add(component.gameObject); return component; }

        // ------------------------------------------------------------------ fonts and wrapping

        [Test]
        public void FontChainCoversRussianLatinDigitsAndPunctuation()
        {
            const string phrase = "Подними камень, брось его в цель! Ёё Йй Ъъ Ыы. Pick it up: 0123456789 — «да», (нет)?";
            var font = HintFontProvider.Resolve(null, phrase, out var missing);
            Assert.IsNotNull(font, "some font is always chosen");
            Assert.AreEqual(string.Empty, missing, "no glyph of the phrase is missing: " + missing);
        }

        [Test]
        public void WorldLetteringFollowsThePhraseScriptAndUsesAWorldRenderer()
        {
            var text = Track(HintWorldText.Create("t.lettering", "", Vector3.zero, Quaternion.identity));
            text.ShowForCapture("Step onto the plate.");
            Assert.That(text.Label.font.faceInfo.familyName, Does.Contain("Grenze Gotisch"));
            Assert.AreEqual("DarkFantasy/Hints/World Lettering", text.Label.fontSharedMaterial.shader.name);
            Assert.IsNotNull(text.Label.GetComponent<MeshRenderer>());
            Assert.IsNull(text.Label.GetComponentInParent<Canvas>());
            Assert.AreSame(text.Label.font.atlasTexture, text.Label.fontSharedMaterial.mainTexture);

            var backlight = text.Label.transform.Find("World hint backlight");
            Assert.IsNotNull(backlight);
            Assert.Greater(backlight.localPosition.z, 0f, "glow sits behind the front of the world lettering");
            Assert.AreEqual("DarkFantasy/Hints/World Backlight", backlight.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
            var info = text.Label.textInfo;
            int visibleLines = info.lineInfo.Take(info.lineCount).Count(line => line.visibleCharacterCount > 0);
            Assert.Greater(visibleLines, 0);
            Assert.AreEqual(4 * visibleLines, backlight.GetComponent<MeshFilter>().sharedMesh.vertexCount, "one soft strip per visible line");

            text.ApplyText("Встань на плиту — ёмкость № 2");
            Assert.That(text.Label.font.faceInfo.familyName, Does.Contain("Bona Nova"));
            Assert.IsEmpty(text.MissingGlyphs);
            Assert.AreSame(text.Label.font.atlasTexture, text.Label.fontSharedMaterial.mainTexture);
        }

        [Test]
        public void OnlyExplicitControlReferencesGetKeycapsAndAReplacementClearsThem()
        {
            var text = Track(HintWorldText.Create("t.keycaps", "", Vector3.zero, Quaternion.identity));
            text.ShowForCapture("Hold [key:Ctrl] + [key:Left Mouse].\nGate: closed");
            var info = text.Label.textInfo;
            Assert.AreEqual(2, info.linkCount);
            Assert.AreEqual("Ctrl", info.linkInfo[0].GetLinkText());
            Assert.AreEqual("Left Mouse", info.linkInfo[1].GetLinkText());
            var caps = text.Label.transform.Find("World hint keycaps");
            Assert.IsNotNull(caps);
            var mesh = caps.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(8, mesh.vertexCount, "each physical button gets a world quad");
            Assert.Greater(caps.localPosition.z, 0, "plates sit behind the lettering");
            Assert.Less(caps.GetComponent<MeshRenderer>().sharedMaterial.renderQueue,
                text.Label.fontSharedMaterial.renderQueue, "letters draw over the plates");

            text.ApplyText("Gate: closed");
            Assert.Zero(mesh.vertexCount);

            var arrows = text.ApplyText("Choose: [key:↑] [key:↓]");
            Assert.IsEmpty(arrows.Missing);
            Assert.AreEqual(2, text.Label.textInfo.linkCount);
            Assert.AreEqual(8, mesh.vertexCount);
        }

        [Test]
        public void ArrowGlyphsAreCenteredInsideTheirWorldKeycapsAfterMeshRebuild()
        {
            var text = Track(HintWorldText.Create("t.centred-arrows", "", Vector3.zero, Quaternion.identity));
            text.ShowForCapture("Move the cage [key:←] [key:→]");
            text.Label.ForceMeshUpdate();
            var info = text.Label.textInfo;
            var caps = text.Label.transform.Find("World hint keycaps").GetComponent<MeshFilter>().sharedMesh.vertices;
            Assert.AreEqual(8, caps.Length);
            for (int i = 0; i < 2; i++)
            {
                var glyph = info.characterInfo[info.linkInfo[i].linkTextfirstCharacterIndex];
                var rendered = info.meshInfo[glyph.materialReferenceIndex].vertices;
                var shift = rendered[glyph.vertexIndex] - glyph.vertex_BL.position;
                var glyphCentre = (glyph.bottomLeft + glyph.topRight) * .5f + shift;
                var capCentre = (caps[4 * i] + caps[4 * i + 2]) * .5f;
                Assert.That(Vector3.Distance(glyphCentre, capCentre), Is.LessThan(.001f), glyph.character.ToString());
            }
        }

        [Test]
        public void MissingGlyphsAreReportedNotHidden()
        {
            Assert.IsFalse(HintFontProvider.Covers(null, "abc", out var missing));
            Assert.AreEqual("abc", missing);
            var font = HintFontProvider.Resolve(null, "Привет \U00016A40\U00016A41", out var gaps);
            Assert.IsNotNull(font);
            Assert.IsTrue(gaps.Length > 0, "characters that no font of the chain has are reported");
        }

        [Test]
        public void ShortPhraseIsOneLineAndLongPhraseWrapsInsideTheBlock()
        {
            var text = Track(HintWorldText.Create("t.wrap", "", Vector3.zero, Quaternion.identity, HintTextAnchor.Surface, 2.4f));
            text.Configure("", 2.4f, 1.2f, .22f);
            var shortReport = text.Measure("Встань на плиту");
            Assert.AreEqual(1, shortReport.LineCount, "a short phrase stays on one line");
            Assert.LessOrEqual(shortReport.Width, 2.4f + .01f);
            var longReport = text.Measure("Встань на плиту, и решётка откроется для всей команды сразу, как только вы все соберётесь рядом");
            Assert.GreaterOrEqual(longReport.LineCount, 2, "a long phrase wraps");
            Assert.LessOrEqual(longReport.Width, 2.4f + .01f, "no line is wider than the block");
            Assert.AreEqual(longReport.Height > 1.2f + .001f, longReport.Overflows, "overflow is reported honestly");
            Assert.IsFalse(longReport.Overflows, "a normal long phrase fits after wrapping");
            Assert.AreEqual(string.Empty, longReport.Missing);
        }

        [Test]
        public void AnAbsurdlyLongPhraseShrinksThenReportsOverflowInsteadOfSilentlyCutting()
        {
            var text = Track(HintWorldText.Create("t.huge", "", Vector3.zero, Quaternion.identity, HintTextAnchor.Floating, 1.5f));
            text.Configure("", 1.5f, .5f, .22f);
            var report = text.Measure(string.Concat(Enumerable.Repeat("очень длинная фраза ", 20)));
            Assert.Less(report.FontScale, 1f, "it tried to shrink");
            Assert.IsTrue(report.Overflows, "and it says that it still does not fit");
        }

        // ------------------------------------------------------------------ raven body

        [Test]
        public void PlaceholderRavenNeverObstructsMovementAndHasOneTriggerForHits()
        {
            var view = Track(HintRavenView.CreatePlaceholder(null));
            var colliders = view.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, colliders.Count(c => c.enabled), "exactly one live collider");
            var hit = colliders.Single(c => c.enabled);
            Assert.IsTrue(hit.isTrigger, "hit detection is a trigger, never a wall");
            Assert.AreSame(view.HitCollider, hit);
            var body = view.GetComponent<Rigidbody>();
            Assert.IsNotNull(body); Assert.IsTrue(body.isKinematic, "a kinematic body cannot push anything");
            Assert.Greater(view.GetComponentsInChildren<Renderer>().Length, 6, "body, head, beak, wings and tail are separate parts");
            view.SetVisible(false);
            Assert.IsFalse(view.HitCollider.enabled, "a hidden raven cannot be hit");
            view.Tick(.016f, 9f, 1f, Vector3.forward * 3f);
        }

        [Test]
        public void WingsAreFoldedBackAlongTheBodyUnlessTheRavenFlies()
        {
            var view = Track(HintRavenView.CreatePlaceholder(null));
            view.SetAnim(HintRavenAnim.Idle);
            view.Tick(.016f, 0f, 0f, Vector3.forward);
            foreach (var name in new[] { "wing left", "wing right" })
            {
                var wing = view.transform.Find(name);
                Vector3 along = wing.parent.rotation * (wing.localRotation * Vector3.right * (name == "wing right" ? 1 : -1));
                Assert.Less(along.z, -.9f, name + " points back along the body, not up");
                Assert.Less(Mathf.Abs(along.y), .2f, name + " does not stick up");
            }
            view.SetAnim(HintRavenAnim.Fly);
            for (int i = 0; i < 40; i++) view.Tick(.05f, 0f, 0f, Vector3.forward); // glide: wings spread
            var spread = view.transform.Find("wing right");
            Assert.Greater((spread.localRotation * Vector3.right).x, .6f, "spread sideways in flight");
            view.SetAnim(HintRavenAnim.Talk, true);
            for (int i = 0; i < 40; i++) view.Tick(.05f, 0f, 1f, Vector3.forward);
            Assert.Less((view.transform.Find("wing right").localRotation * Vector3.right).z, -.9f, "folded again when it speaks");
        }

        [Test]
        public void HatchNeckStretchesTheHeadWhileTheBodyStays()
        {
            var view = Track(HintRavenView.CreatePlaceholder(null));
            var head = view.transform.Find("head"); var body = view.transform.Find("body");
            float headZ = head.localPosition.z, bodyZ = body.localPosition.z;
            view.SetNeck(.32f);
            Assert.AreEqual(headZ + .32f, head.localPosition.z, 1e-4f);
            Assert.AreEqual(bodyZ, body.localPosition.z, 1e-6f);
            view.SetNeck(0f);
            Assert.AreEqual(headZ, head.localPosition.z, 1e-4f);
        }

        [Test]
        public void WorldTextInsideABarrierIsReportedAndBesideItPasses()
        {
            var barrier = Track(HintBarrier.Create("t.rb", HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 15), Quaternion.identity, new Vector3(3, 3, .3f)));
            HintBarrier.All.Add(barrier);
            var inside = Track(HintWorldText.Create("t.rt1", "x", new Vector3(0, 1.5f, 15), Quaternion.identity, HintTextAnchor.Surface, 2f));
            Assert.IsFalse(inside.ValidateReadability(out var bad)); StringAssert.Contains("t.rb", bad);
            var beside = Track(HintWorldText.Create("t.rt2", "x", new Vector3(0, 2.9f, 10), Quaternion.identity, HintTextAnchor.Floating, 3.4f));
            Assert.IsTrue(beside.ValidateReadability(out var ok), ok);
            HintBarrier.All.Remove(barrier);
        }

        // ------------------------------------------------------------------ scene validator

        private HintEncounter CastleStyleEncounter(string id, string line, int approachPoints)
        {
            var perch = new Vector3(0, 4f, 4f);
            var pts = new List<Vector3>(); for (int i = 0; i < approachPoints; i++) pts.Add(perch + new Vector3(0, -.2f + i * .1f, -3.2f + i * 1.8f));
            var route = Track(HintRavenRoute.Create(id + ".route", pts.ToArray(), perch, 180f, new[] { perch + new Vector3(0, .3f, -5.5f) }));
            return Track(HintEncounter.Create(id, HintAudience.Personal, new[] { line }, route));
        }

        [Test]
        public void ValidatorAcceptsACastleStyleEncounterAndReportsBrokenOnes()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, -.5f, 0); floor.transform.localScale = new Vector3(40, 1, 40); created.Add(floor);
            CastleStyleEncounter("v.good", "Нажми пробел.", 2);
            var problems = new List<string>();
            Assert.IsTrue(HintSceneValidator.Validate(problems), string.Join("\n", problems));
            CastleStyleEncounter("v.empty", "  ", 2);
            CastleStyleEncounter("v.noapproach", "Текст", 0);
            problems.Clear();
            Assert.IsFalse(HintSceneValidator.Validate(problems));
            Assert.IsTrue(problems.Any(p => p.Contains("v.empty") && p.Contains("no line of text")), "empty line reported");
            Assert.IsTrue(problems.Any(p => p.Contains("v.noapproach") && p.Contains("no approach waypoint")), "missing approach reported");
            Assert.IsFalse(problems.Any(p => p.Contains("v.good")), "the good one stays clean");
        }

        [Test]
        public void ValidatorReportsAPerchWithNoGroundAndAPerchInsideGeometry()
        {
            CastleStyleEncounter("v.void", "Текст", 2);
            var problems = new List<string>();
            Assert.IsFalse(HintSceneValidator.Validate(problems));
            Assert.IsTrue(problems.Any(p => p.Contains("v.void") && p.Contains("no ground below")));
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube); block.transform.position = new Vector3(0, 4f, 4f); block.transform.localScale = Vector3.one * 2f; created.Add(block);
            problems.Clear(); HintSceneValidator.Validate(problems);
            Assert.IsTrue(problems.Any(p => p.Contains("inside geometry")));
        }

        // ------------------------------------------------------------------ shield pool

        [Test]
        public void ShieldPoolNeverCreatesMoreThanItsCapacityAndRecyclesTheOldest()
        {
            var root = Track(new GameObject("pool root").transform);
            var pool = new HintShieldPool(root, null, 4);
            int played = 0; pool.Played += (p, n) => played++;
            for (int i = 0; i < 25; i++) pool.Play(new Vector3(i, 0, 0), Vector3.up);
            Assert.AreEqual(4, pool.Created, "the number of effect objects is capped");
            Assert.AreEqual(25, played); Assert.AreEqual(25, pool.TotalPlayed);
            Assert.LessOrEqual(pool.AliveCount, 4);
            Assert.Greater(pool.RecycledWhileAlive, 0, "when all are alive the oldest is restarted instead of creating more");
            pool.Dispose();
        }

        // ------------------------------------------------------------------ routes and hatch

        private static GameObject Wall(Vector3 position, Vector3 size)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = position; wall.transform.localScale = size; return wall;
        }

        [Test]
        public void RouteValidationFindsAWallOnThePathAndPassesAClearPath()
        {
            var route = Track(HintRavenRoute.Create("t.route", new[] { new Vector3(-10, 6, 0), new Vector3(-5, 3, 0) }, new Vector3(0, 1.3f, 0), 0f, new[] { new Vector3(0, 5, 0), new Vector3(10, 9, 0) }));
            Physics.SyncTransforms();
            Assert.IsTrue(route.Validate(HintArrivalMode.Flight, out var clear), clear);
            created.Add(Wall(new Vector3(-7.5f, 4.5f, 0), new Vector3(.5f, 4f, 4f)));
            Physics.SyncTransforms();
            Assert.IsFalse(route.Validate(HintArrivalMode.Flight, out var blocked), "a wall across the approach is detected");
            StringAssert.Contains("blocked", blocked);
        }

        [Test]
        public void HatchClearanceNeedsTheFlapVolumeToBeFree()
        {
            var hatch = Track(HintVentHatch.Create("t.hatch", new Vector3(0, 1.4f, 0), Quaternion.identity));
            Physics.SyncTransforms();
            Assert.IsTrue(hatch.ValidateClearance(out var clear), clear);
            created.Add(Wall(hatch.ClearanceCenterWorld, Vector3.one * .2f));
            Physics.SyncTransforms();
            Assert.IsFalse(hatch.ValidateClearance(out var blocked), "an object inside the flap volume is detected");
        }

        [Test]
        public void AreaTriggerBoxIsLocalToItsTransform()
        {
            var area = Track(HintAreaTrigger.Create("t.area", "x", HintTriggerAction.EventOnly, new Vector3(10, 0, 0), Quaternion.identity, new Vector3(4, 3, 4)));
            Assert.IsTrue(area.Contains(new Vector3(11, 1, 1)));
            Assert.IsFalse(area.Contains(new Vector3(13, 1, 0)));
            Assert.IsFalse(area.Contains(new Vector3(10, 4, 0)));
        }

        [Test]
        public void WarningAndWallAreBuiltFromDifferentShapes()
        {
            var wall = Track(HintBarrier.Create("t.w", HintBarrierKind.Physical, HintAdmissionMode.Personal, Vector3.zero, Quaternion.identity, new Vector3(3, 3, .3f)));
            var sign = Track(HintBarrier.Create("t.s", HintBarrierKind.Warning, HintAdmissionMode.Personal, new Vector3(10, 0, 0), Quaternion.identity, new Vector3(3, 1.5f, .3f)));
            Assert.AreEqual(HintBarrierKind.Physical, wall.Kind); Assert.IsTrue(wall.ServerEnforce);
            Assert.AreEqual(HintBarrierKind.Warning, sign.Kind); Assert.IsFalse(sign.ServerEnforce, "a warning is never enforced");
        }
    }
}
