using System.Collections.Generic;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private static void InstallFieldGuide(Transform outfit, Transform catalogue, ConveyorLevel level, Materials m)
        {
            if (catalogue.GetComponent<LowerFieldGuide>()) return;
            foreach (var old in new[] { catalogue.Find("Open field guide"), outfit.Find("Previous field page"), outfit.Find("Next field page") })
                if (old) Undo.DestroyObjectImmediate(old.gameObject);

            var paper = Surface64(Load<Material>(FarmArt + "HouseInteriorR1/Materials/Paper.mat"));
            var leather = Surface64(Load<Material>(FarmArt + "HouseInteriorR1/Materials/Leather.mat"));
            var ribbon = Surface64(Load<Material>(FarmArt + "HouseInteriorR1/Materials/RedCloth.mat"));
            var darkInk = new Color32(44, 34, 27, 255);
            var redInk = new Color32(103, 43, 32, 255);
            var goldInk = new Color32(242, 211, 147, 255);

            // Keep the original station (including the worker and audio anchors); its broad box now hugs the closed cover.
            Move(catalogue, outfit.parent.parent.TransformPoint(new Vector3(CatalogueX, 1.265f, DispatchZ)), Quaternion.Euler(46, 180, 0));
            const float width = .68f, height = .79f, half = width / 2;
            Surface(catalogue, new Vector3(half, 0, -.102f), new Vector3(width, height, .032f));
            var book = Group(catalogue, "Bound intake field guide");
            var model = catalogue.gameObject.AddComponent<LowerFieldGuide>();
            var so = new SerializedObject(model);
            Assign(so, "shift", level.GetComponent<LowerShiftEvents>());
            Assign(so, "coverHit", catalogue.GetComponent<BoxCollider>());

            TMP_Text Print(Transform parent, string name, string text, Vector3 pos, Vector2 area, float size, Color32 ink)
            {
                var label = Label(parent, name, text, pos, 0, size, m);
                label.rectTransform.sizeDelta = area;
                label.rectTransform.anchoredPosition3D = pos;
                label.color = ink;
                label.enableAutoSizing = true;
                label.fontSizeMax = size;
                label.fontSizeMin = size * .73f;
                label.verticalAlignment = VerticalAlignmentOptions.Geometry;
                label.overflowMode = TextOverflowModes.Overflow;
                return label;
            }
            void Rule(Transform face, string name, float x, float y, float z, float length, Material mat) =>
                Block(face, name, new Vector3(x,y,z), new Vector3(length,.008f,.003f), mat, false);

            // Two narrow rails form the sloped support. The back board, signatures and marker remain on the desk as the lid opens.
            foreach (float x in new[] { -.42f, .42f })
            {
                Block(book, "Reading rest stile", new Vector3(x, 0, .075f), new Vector3(.055f,.76f,.048f), m.Wood, false);
                var high = book.TransformPoint(new Vector3(x,.30f,.096f));
                var foot = new Vector3(high.x, outfit.position.y + .84f, high.z);
                Rod(book, "Reading rest leg", book.InverseTransformPoint(foot), book.InverseTransformPoint(high), .029f, m.Wood);
            }
            Block(book,"Rest lip",new Vector3(0,-.399f,.012f),new Vector3(1.42f,.044f,.116f),m.Wood,false);
            Block(book,"Back leather board",new Vector3(half,0,.019f),new Vector3(width+.034f,height+.027f,.033f),leather,false);
            for (int i=0; i<4; i++)
                Block(book,"Sewn paper signature",new Vector3(half,0,.001f-i*.017f),
                    new Vector3(width-.013f-(i%2)*.008f,height-.030f-(i%2)*.006f,.016f),paper,false);
            Block(book,"Cloth bookmark",new Vector3(.48f,-.399f,-.034f),new Vector3(.041f,.12f,.005f),ribbon,false);
            Block(book,"Leather spine",new Vector3(0,0,-.031f),new Vector3(.070f,height+.039f,.119f),leather,false);
            foreach (float y in new[] { -.30f,-.19f,.19f,.30f })
                Block(book,"Raised spine band",new Vector3(0,y,-.030f),new Vector3(.078f,.026f,.124f),leather,false);

            var cover = Group(book,"Hinged front board",new Vector3(0,0,-.084f));
            Assign(so,"cover",cover);
            Block(cover,"Leather front",new Vector3(half,0,-.007f),new Vector3(width+.024f,height+.025f,.035f),leather,false);
            Rule(cover,"Upper gilt rule",half,.318f,-.027f,.54f,m.Brass);
            Rule(cover,"Lower gilt rule",half,-.318f,-.027f,.54f,m.Brass);
            foreach (float y in new[] { -.345f,.345f })
            {
                Block(cover,"Brass corner edge",new Vector3(.631f,y,-.028f),new Vector3(.080f,.015f,.007f),m.Brass,false);
                Block(cover,"Brass corner return",new Vector3(.665f,y*.90f,-.028f),new Vector3(.012f,.079f,.007f),m.Brass,false);
            }
            var badge = Group(cover,"Stamped eye",new Vector3(half,.166f,-.030f));
            var diamond = new[] { new Vector2(-.095f,0), new Vector2(0,.050f), new Vector2(.095f,0), new Vector2(0,-.050f) };
            for (int i=0;i<diamond.Length;i++) Rod(badge,"Gilt impression",diamond[i],diamond[(i+1)%diamond.Length],.006f,m.Brass);
            Block(badge,"Pupil",Vector3.zero,new Vector3(.015f,.049f,.006f),m.Brass,false);
            Assign(so,"coverTitle",Print(cover,"Gilt title","ПОЛЕВОЙ\nАТЛАС",new Vector3(half,-.066f,-.036f),
                new Vector2(.59f,.28f),1.35f,goldInk));

            // An inset endpaper travels on the physical inside of the board; its face reads toward the player only when open.
            var left = Group(cover,"Inside front board",new Vector3(half,0,.016f),180);
            var right = Group(book,"Right printed page",new Vector3(half,0,-.063f));
            Block(left,"Left endpaper",Vector3.zero,new Vector3(width-.022f,height-.025f,.006f),paper,false);
            Block(right,"Right leaf",Vector3.zero,new Vector3(width-.022f,height-.025f,.006f),paper,false);
            Rule(left,"Plate head rule",0,.211f,-.005f,.54f,m.Brass);
            Rule(left,"Plate foot rule",0,-.219f,-.005f,.54f,m.Brass);
            Rule(right,"Trait divider",0,.011f,-.005f,.41f,m.Brass);

            Assign(so,"speciesName",Print(left,"Species name","Совомедведь",new Vector3(0,.284f,-.010f),new Vector2(.60f,.102f),1.03f,darkInk));
            Assign(so,"penNumber",Print(left,"Pen stamp","ЗАГОН  1",new Vector3(0,-.294f,-.010f),new Vector2(.58f,.10f),.98f,redInk));
            Assign(so,"sharedTrait",Print(right,"Shared trait","Крюковатый\nклюв",new Vector3(0,.19f,-.010f),new Vector2(.61f,.25f),1.06f,darkInk));
            Assign(so,"fieldMark",Print(right,"Distinguishing mark","Широкие\nмедвежьи лапы",new Vector3(0,-.147f,-.010f),new Vector2(.62f,.25f),1.03f,darkInk));
            Assign(so,"folio",Print(right,"Folio","1 / 5",new Vector3(.161f,-.318f,-.010f),new Vector2(.26f,.07f),.71f,redInk));
            var plates = new List<Object>();
            string[] penNames = { "Owlbear", "Cockatrice", "Rust monster", "Blink dog", "Basilisk" };
            for (int i=0; i<penNames.Length; i++)
            {
                var source = Require(outfit.parent,$"Receiving pens/Dock {i+1} | {penNames[i]}/Species stamp");
                var stamp = Object.Instantiate(source.gameObject,left,false);
                stamp.name = penNames[i] + " impression";
                stamp.transform.SetLocalPositionAndRotation(Vector3.back*.012f,Quaternion.Euler(0,180,0));
                stamp.transform.localScale = new Vector3(.45f,.45f,.09f);
                foreach (var ink in stamp.GetComponentsInChildren<Renderer>()) ink.sharedMaterial=m.Iron;
                stamp.SetActive(i==0);
                plates.Add(stamp);
            }
            AssignArray(so,"plates",plates);

            // Three connected strips roll across the binding under one replicated turn clock.
            var turning = Group(book,"Turning sheet",new Vector3(0,0,-.115f));
            var strip = turning;
            const float section = (width-.017f)/3;
            for (int i=0; i<3; i++)
            {
                if (i>0)
                {
                    strip = Group(strip,"Paper fold",Vector3.right*section);
                    Assign(so,i==1?"secondFold":"outerFold",strip);
                }
                Block(strip,"Paper",new Vector3(section*.5f,0,0),new Vector3(section+.001f,height-.03f,.004f),paper,false);
            }
            turning.gameObject.SetActive(false);
            Assign(so,"turningSheet",turning);

            // Sibling targets keep the authority's reach check for one page independent of any collider on the opposite page.
            foreach (int side in new[]{-1,1})
            {
                var page=NewControl(outfit,level,side<0?FarmAction.CataloguePrevious:FarmAction.CatalogueNext,
                    side<0?"Field guide left sheet":"Field guide right sheet",
                    catalogue.TransformPoint(new Vector3(side*half,0,side<0?-.102f:-.067f)),catalogue.rotation,
                    new Vector3(width-.032f,height-.031f,.018f));
                var hit=page.GetComponent<BoxCollider>();
                hit.enabled=false;
                Assign(so,side<0?"leftHit":"rightHit",hit);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
