using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private static readonly Vector2 ManifestSheetSize = new(.58f, .46f);

        private static void InstallManifestDesk(Transform outfit, Transform clerk, ConveyorLevel level, Materials m)
        {
            if (clerk.TryGetComponent<LowerManifestDesk>(out _))
            {
                FitManifestStationery(clerk);
                return;
            }

            foreach (var legacy in new[] { clerk.Find("Freight ledger press"), clerk.Find("Impression counterfoil"),
                         outfit.Find("Species field"), outfit.Find("Pen field") })
                if (legacy) Undo.DestroyObjectImmediate(legacy.gameObject);

            var hardware = new SerializedObject(outfit.GetComponent<LowerDockHardware>());
            foreach (string field in new[] { "stamp", "stampStatus", "speciesField", "penField", "redUnderline", "penUnderline" })
                Assign(hardware, field, null);

            var props = outfit.Find("Despatch paperwork");
            if (props)
            {
                // The previous loose letter and the left tray used the area now occupied by the form.
                var letter = props.Find("Letter");
                if (letter) Retire(letter);
                var tray = props.Find("Filed slips");
                if (tray) tray.localPosition = new Vector3(13.87f, .995f, 44.62f);
            }

            var lower = outfit.parent.parent;
            Move(clerk, lower.TransformPoint(new Vector3(RegistryX, 1.00f, DispatchZ)), FacePens);
            Surface(clerk, new Vector3(0, .031f, -.008f), new Vector3(.65f, .062f, .52f));
            FitManifestStationery(clerk);

            var paper = Load<Material>(FarmArt + "HouseInteriorR1/Materials/Paper.mat");
            Block(clerk, "Ledger writing board", new Vector3(0, .011f, 0), new Vector3(.624f, .027f, .497f), m.Wood, false);
            Block(clerk, "Tarnished paper clip", new Vector3(0, .031f, .221f), new Vector3(.138f, .016f, .038f), m.Brass, false);
            foreach (float x in new[] { -.294f, .294f })
                Block(clerk, "Desk board corner cap", new Vector3(x, .022f, -.232f), new Vector3(.028f, .012f, .026f), m.Iron, false);

            // The animation and the native text pass share this unscaled top-face coordinate frame.
            var look = Group(clerk, "Look at manifest", Vector3.up * .030f);
            var sheet = Group(clerk, "Manifest paper", look.localPosition);
            ManifestPaperLeaf(sheet, paper, m);
            var red = Load<Material>(FarmArt + "HouseInteriorR1/Materials/RedCloth.mat");
            var seal = ManifestSeal(sheet, red);
            seal.gameObject.SetActive(false);

            var stamp = PlacePrefab(ManifestHandStamp(m), clerk, new Vector3(.446f, 0, -.026f));
            var contact = Group(clerk, "Stamp on the manifest", new Vector3(.200f, look.localPosition.y, -.150f));

            var receipt = InstallManifestWindow(outfit, lower, level, hardware, paper, red, m);
            hardware.ApplyModifiedPropertiesWithoutUndo();
            var desk = new SerializedObject(clerk.gameObject.AddComponent<LowerManifestDesk>());
            Assign(desk, "level", level);
            Assign(desk, "lookPoint", look);
            Assign(desk, "sheet", sheet);
            Assign(desk, "stamp", stamp);
            Assign(desk, "stampContact", contact);
            Assign(desk, "receipt", receipt.gameObject);
            Assign(desk, "sheetSeal", seal.gameObject);
            desk.FindProperty("paperSize").vector2Value = ManifestSheetSize;
            desk.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ManifestPaperLeaf(Transform sheet, Material paper, Materials m)
        {
            Block(sheet, "Paper leaf", Vector3.down * .002f,
                new Vector3(ManifestSheetSize.x, .004f, ManifestSheetSize.y), paper, false);
            foreach (float fieldEnd in new[] { .258f, .463f, .673f })
                Block(sheet, "Printed form rule", new Vector3(0, .0005f, (.5f - fieldEnd) * ManifestSheetSize.y),
                    new Vector3(.462f, .001f, .0028f), m.Iron, false);
        }

        private static Transform ManifestSeal(Transform sheet, Material red)
        {
            var seal = Group(sheet, "Stamped red seal", new Vector3(.200f, .0005f, -.150f));
            foreach (float edge in new[] { -.034f, .034f })
            {
                Block(seal, "Seal rule", new Vector3(edge, 0, 0), new Vector3(.003f, .001f, .069f), red, false);
                Block(seal, "Seal rule", new Vector3(0, 0, edge), new Vector3(.069f, .001f, .003f), red, false);
            }
            var check = Block(seal, "Long seal stroke", new Vector3(.008f, 0, .001f),
                new Vector3(.040f, .001f, .005f), red, false);
            check.localRotation = Quaternion.Euler(0, -42, 0);
            var tick = Block(seal, "Short seal stroke", new Vector3(-.012f, 0, -.004f),
                new Vector3(.022f, .001f, .005f), red, false);
            tick.localRotation = Quaternion.Euler(0, 38, 0);
            return seal;
        }

        private static GameObject ManifestHandStamp(Materials m) => Fitting("Handheld manifest stamp", root =>
        {
            Block(root, "Brass seal die", Vector3.up * .012f, new Vector3(.117f, .024f, .095f), m.Brass, false);
            Block(root, "Iron ferrule", Vector3.up * .031f, new Vector3(.076f, .018f, .063f), m.Iron, false);
            Rod(root, "Turned spindle", Vector3.up * .035f, Vector3.up * .098f, .021f, m.Brass);
            var knob = Turned("Stamp palm knob", 10, new Vector2(.032f, 0), new Vector2(.056f, .035f),
                new Vector2(.051f, .058f), new Vector2(.035f, .067f));
            Part(root, "Oak palm grip", knob, m.Wood, Vector3.up * .087f);
        });

        private static Transform InstallManifestWindow(Transform outfit, Transform lower, ConveyorLevel level,
            SerializedObject hardware, Material paper, Material red, Materials m)
        {
            const float x = 19.50f, z = 51.48f, underside = .83f, lintel = 1.13f, width = .66f;
            var oldGlass = Require(lower, "06 | South inaccessible observer room/Continuous sealed observer glass");
            var glazing = Group(oldGlass.parent, "Observer glazing around manifest slot");
            Vector3 center = oldGlass.localPosition;
            Vector3 size = oldGlass.localScale;
            float left = center.x - size.x * .5f, right = center.x + size.x * .5f;
            float bottom = center.y - size.y * .5f, top = center.y + size.y * .5f;
            var material = oldGlass.GetComponent<Renderer>().sharedMaterial;
            void Pane(string name, float fromX, float toX, float fromY, float toY) =>
                Block(glazing, name, new Vector3((fromX + toX) * .5f, (fromY + toY) * .5f, center.z),
                    new Vector3(toX - fromX, toY - fromY, size.z), material);
            Pane("West pane", left, x - width / 2, bottom, top);
            Pane("East pane", x + width / 2, right, bottom, top);
            Pane("Pane over slot", x - width / 2, x + width / 2, lintel, top);
            Retire(oldGlass);

            var slot = NewControl(outfit, level, FarmAction.ManifestHandoff, "Worker manifest slot",
                lower.TransformPoint(new Vector3(x, underside, z)), Quaternion.identity, new Vector3(width, .23f, .27f));
            Surface(slot, new Vector3(0, .138f, -.046f), new Vector3(width, .23f, .27f));
            Block(slot, "Iron pass-through tray", new Vector3(0, .016f, .060f), new Vector3(width + .10f, .034f, .59f), m.Iron, false);
            Block(slot, "Worker side of receipt tray", new Vector3(0, .014f, .474f), new Vector3(width + .10f, .038f, .245f), m.Iron, false);
            Block(slot, "Burnished public lip", new Vector3(0, .033f, -.231f), new Vector3(width + .093f, .035f, .027f), m.Brass, false);
            Block(slot, "Brass slot header", new Vector3(0, lintel - underside, .102f), new Vector3(width + .10f, .055f, .096f), m.Brass, false);
            foreach (float side in new[] { -.36f, .36f })
                Block(slot, "Iron slot jamb", new Vector3(side, .154f, .103f), new Vector3(.056f, .31f, .104f), m.Iron, false);
            var glazingJoin = .82f - bottom;
            if (glazingJoin > .005f)
                Pane("Glass at stone sill", x - width / 2, x + width / 2, bottom, .82f);

            Block(slot, "Submission sign backing", new Vector3(0, .382f, .051f), new Vector3(.54f, .113f, .050f), m.Iron, false);
            var sign = Label(slot, "Submission sign", "НАКЛАДНЫЕ", new Vector3(0, .385f, .022f), 0, .63f, m);
            AddManifestSign(hardware, sign);

            var receipt = Group(slot, "Stamped sheet in receipt tray", new Vector3(0, .036f, .095f));
            ManifestPaperLeaf(receipt, paper, m);
            ManifestSeal(receipt, red);
            receipt.gameObject.SetActive(false);
            return receipt;
        }

        private static void AddManifestSign(SerializedObject hardware, TMP_Text sign)
        {
            var signs = hardware.FindProperty("signs");
            var ru = hardware.FindProperty("russianSigns");
            var en = hardware.FindProperty("englishSigns");
            int index = signs.arraySize;
            signs.arraySize = ru.arraySize = en.arraySize = index + 1;
            signs.GetArrayElementAtIndex(index).objectReferenceValue = sign;
            ru.GetArrayElementAtIndex(index).stringValue = "НАКЛАДНЫЕ";
            en.GetArrayElementAtIndex(index).stringValue = "MANIFESTS";
        }
    }
}
