using System;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Faces = DarkFantasy.EditorTools.LowerBunkerMineCorridorPass.Faces;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string Accent = "Assets/Game/Art/LowerBunkerAccents/";

        private static Material WorkerWindowBrass() => Load<Material>(PrefabFolder + "/Brass 805b56 64.mat");

        private const float WorkerSideTableHeight = .56f;

        private static void FitWorkerSideTable(Transform outfit)
        {
            const string name = "Worker oak side table";
            if (outfit.Find(name)) return;
            var former = outfit.Find("SideTable");
            var origin = former ? former.localPosition : new Vector3(20.23f, 0, 52.43f);
            var boards = new Faces();
            var frame = new Faces();
            var pegs = new Faces();

            for (int i = -1; i <= 1; i++)
            {
                boards.Box(new Vector3(0, WorkerSideTableHeight - .026f, i * .198f), new Vector3(.598f, .052f, .196f));
                boards.Box(new Vector3(0, .145f, i * .151f), new Vector3(.461f, .039f, .149f));
            }
            frame.Box(new Vector3(0, .497f, 0), new Vector3(.572f, .027f, .572f));
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    frame.Beam(new Vector3(sx * .23f, 0, sz * .23f), new Vector3(sx * .222f, .507f, sz * .222f),
                        .079f, .079f, sx == sz ? 7 : 13);
                    pegs.Box(new Vector3(sx * .221f, .443f, sz * .266f), new Vector3(.024f, .024f, .013f));
                    pegs.Box(new Vector3(sx * .266f, .443f, sz * .221f), new Vector3(.013f, .024f, .024f));
                }
                frame.Box(new Vector3(sx * .222f, .449f, 0), new Vector3(.048f, .083f, .486f));
                frame.Box(new Vector3(0, .449f, sx * .222f), new Vector3(.486f, .083f, .048f));
                frame.Box(new Vector3(sx * .222f, .110f, 0), new Vector3(.046f, .044f, .479f));
            }
            frame.Box(new Vector3(0, .182f, .206f), new Vector3(.438f, .041f, .041f));
            DispatchJoinery(outfit, name, (boards, TimberMaterial("Sawn mine boards"), 1.55f),
                (frame, TimberMaterial("Hewn mine beams"), .87f), (pegs, DispatchFurnitureIron(), 0));
            outfit.Find(name).SetLocalPositionAndRotation(origin, Quaternion.Euler(0, 180, 0));
            if (former) Undo.DestroyObjectImmediate(former.gameObject);

            // These two props sat below the original 0.56 m top; the paper already rests at that height.
            foreach (var (propName, height) in new[] { ("Mug", WorkerSideTableHeight), ("Cup stain", WorkerSideTableHeight + .0005f) })
            {
                var prop = outfit.Find(propName);
                if (!prop) continue;
                Undo.RecordObject(prop, "Seat the side table dressing");
                var position = prop.localPosition;
                position.y = origin.y + height;
                prop.localPosition = position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(prop);
            }
        }

        private static void FitWorkerSpeakingGrille(Transform grille)
        {
            const string name = "Worker recessed speaking grille";
            if (grille.Find(name)) return;
            var iron = new Faces();
            var brass = new Faces();
            // The rear collar reaches the glass. The bars sit proud of a recessed acoustic chamber.
            WorkerWindowRim(iron, Vector3.forward * .043f, new(.221f, .187f), new(.174f, .142f), .144f);
            WorkerWindowRim(iron, Vector3.forward * .026f, new(.179f, .147f), new(.028f, .025f), .018f);
            iron.Box(new Vector3(0, 0, .028f), new Vector3(.070f, .062f, .015f));
            WorkerWindowRim(brass, Vector3.back * .033f, new(.208f, .173f), new(.181f, .146f), .022f);
            for (int i = -2; i <= 2; i++)
            {
                float y = i * .046f;
                float width = .359f * Mathf.Sqrt(1 - Mathf.Pow(y / .147f, 2));
                brass.Box(new Vector3(0, y, -.029f), new Vector3(width, .016f, .026f));
            }
            foreach (float x in new[] { -.193f, .193f })
                iron.Box(new Vector3(x, 0, -.047f), new Vector3(.029f, .029f, .014f));
            DispatchJoinery(grille, name, (iron, DispatchFurnitureIron(), 0), (brass, WorkerWindowBrass(), 0));
            RemoveWorkerWindowParts(grille, "Perforated plaque", "Recessed sound slot");
        }

        private static void FitWorkerKnockPlate(Transform plate)
        {
            const string name = "Worker hinged glass knocker";
            if (plate.Find(name)) return;
            var iron = new Faces();
            var brass = new Faces();
            // A deep socket seats the backplate against the pane, with a visible pivot and strike pad.
            iron.Box(new Vector3(0, 0, .072f), new Vector3(.160f, .205f, .183f));
            WorkerWindowRim(iron, Vector3.back * .012f, new(.127f, .138f), new(.065f, .069f), .052f);
            iron.Box(new Vector3(0, 0, -.014f), new Vector3(.148f, .174f, .050f));
            WorkerWindowRim(brass, new Vector3(0, -.025f, -.068f), new(.087f, .080f), new(.061f, .055f), .034f);
            brass.Box(new Vector3(0, .065f, -.059f), new Vector3(.099f, .043f, .067f));
            iron.Box(new Vector3(0, -.100f, -.048f), new Vector3(.078f, .039f, .051f));
            foreach (float y in new[] { -.118f, .113f })
                brass.Box(new Vector3(0, y, -.040f), new Vector3(.024f, .020f, .013f));
            DispatchJoinery(plate, name, (iron, DispatchFurnitureIron(), 0), (brass, WorkerWindowBrass(), 0));
            RemoveWorkerWindowParts(plate, "Knock plate", "Knocker", "Hinge");
        }

        private static void FitWorkerManifestSlot(Transform slot, bool refresh = false)
        {
            const string name = "Worker manifest pass-through fitting";
            if (!refresh && slot.Find(name)) return;
            var iron = new Faces();
            var brass = new Faces();
            // Keep the lane flat and clear under the moving paper, with the taller guides outside its width.
            iron.Box(new Vector3(0, .025f, .178f), new Vector3(.722f, .040f, 1.032f));
            iron.Box(new Vector3(0, -.040f, -.135f), new Vector3(.673f, .065f, .349f));
            brass.Box(new Vector3(0, .026f, -.332f), new Vector3(.655f, .035f, .039f));
            foreach (float x in new[] { -.358f, .358f })
            {
                iron.Box(new Vector3(x, .066f, -.113f), new Vector3(.053f, .105f, .403f));
                iron.Box(new Vector3(x, .152f, .110f), new Vector3(.078f, .323f, .134f));
                brass.Box(new Vector3(x, .085f, -.130f), new Vector3(.026f, .019f, .337f));
                brass.Box(new Vector3(x, .169f, .036f), new Vector3(.025f, .027f, .023f));
                brass.Box(new Vector3(x, .059f, -.300f), new Vector3(.036f, .025f, .018f));
            }
            iron.Box(new Vector3(0, .337f, .100f), new Vector3(.79f, .066f, .131f));
            brass.Box(new Vector3(0, .320f, .033f), new Vector3(.744f, .025f, .019f));
            iron.Box(new Vector3(0, .386f, .056f), new Vector3(.588f, .119f, .063f));
            foreach (float x in new[] { -.259f, .259f })
                brass.Box(new Vector3(x, .386f, .020f), new Vector3(.019f, .022f, .013f));
            DispatchJoinery(slot, name, (iron, DispatchFurnitureIron(), 0), (brass, WorkerWindowBrass(), 0));
            RemoveWorkerWindowParts(slot, "Iron pass-through tray", "Worker side of receipt tray", "Burnished public lip",
                "Brass slot header", "Iron slot jamb", "Submission sign backing", "Dispatch | receipt tray public guides");
            var receipt = slot.Find("Stamped sheet in receipt tray");
            if (receipt)
            {
                Undo.RecordObject(receipt, "Seat the receipt above the window rail");
                var position = receipt.localPosition;
                position.y = ManifestTrayPaperHeight;
                receipt.localPosition = position;
            }
        }

        private static void WorkerWindowRim(Faces mesh, Vector3 centre, Vector2 outer, Vector2 inner, float depth)
        {
            Vector3 Point(float angle, Vector2 radius) =>
                centre + new Vector3(Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y, -depth * .5f);
            const int facets = 16;
            var back = Vector3.forward * depth;
            for (int i = 0; i < facets; i++)
            {
                float a = i * Mathf.PI * 2 / facets, b = (i + 1) * Mathf.PI * 2 / facets;
                var u = Point(a, outer);
                var v = Point(b, outer);
                var w = Point(b, inner);
                var x = Point(a, inner);
                mesh.Quad(u,x,w,v);
                mesh.Quad(v+back,w+back,x+back,u+back);
                mesh.Quad(u,v,v+back,u+back);
                mesh.Quad(w,x,x+back,w+back);
            }
        }

        private static void RemoveWorkerWindowParts(Transform mount, params string[] names)
        {
            foreach (var part in mount.Cast<Transform>().Where(t => names.Contains(t.name)).ToArray())
                Undo.DestroyObjectImmediate(part.gameObject);
        }

        private static void InstallObserver(Scene scene, Transform root, ConveyorLevel level, ConveyorSorting sorting, Materials m)
        {
            var transforms = scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).ToArray();
            var previous = transforms.Single(t=>t.name=="Supervisor | static A-pose behind glass");
            var npc = transforms.Single(t=>t.name=="OldWorker_DIALOGUE_PLACEHOLDER").GetComponent<WorkerDialogueNpc>();
            Retire(previous);
            PrefabUtility.RecordPrefabInstancePropertyModifications(previous.gameObject);
            // Keep the original graph, view and interaction on one NPC. Its own target stays on the public side of the glass.
            foreach(var renderer in npc.GetComponentsInChildren<Renderer>(true)) renderer.enabled=false;
            foreach(var col in npc.GetComponentsInChildren<Collider>(true)) col.enabled=false;
            foreach(var vol in npc.GetComponentsInChildren<DarkFantasy.Interaction.InteractionVolume>(true))
                Retire(vol.transform);
            Undo.SetTransformParent(npc.transform,root,UndoName);
            npc.transform.SetLocalPositionAndRotation(new Vector3(19.4f,0,51.42f),Quaternion.identity);
            var talk=npc.gameObject.AddComponent<BoxCollider>();
            talk.center=new Vector3(0,1.42f,0);talk.size=new Vector3(.34f,.36f,.12f);
            Prop(root,"Chair",new Vector3(19.4f,0,52.64f),180,.88f,false);
            var worker=PlacePrefab(WorkerFitting(),root,new Vector3(19.4f,-.25f,52.57f));
            worker.localScale=Vector3.one*1.74f;worker.localRotation=Quaternion.Euler(0,180,0);
            var head=Require(worker,"Hips/Back/Head");
            var hand=Require(worker,"Hips/Back/Right arm/Right forearm");
            npc.ConfigureStaging(head,36);
            var voice=Group(root,"Voice at speaking grille",new Vector3(19.42f,1.39f,51.50f));
            var grill=Group(root,"Cast speaking grille",new Vector3(19.4f,1.4f,51.51f));
            FitWorkerSpeakingGrille(grill);
            Label(grill,"Talk plate","...",new Vector3(0,.27f,-.03f),0,.72f,m);
            var repeat=NewControl(root,level,FarmAction.RepeatLesson,"Glass knock plate",root.TransformPoint(new Vector3(19.91f,1.34f,51.44f)),Quaternion.identity,new Vector3(.28f,.31f,.12f));
            FitWorkerKnockPlate(repeat);
            // Local soft face light has its source inside the room and does not change the shared grade.
            var lamp=PlacePrefab(Load<GameObject>(PrefabFolder+"/Caged lantern.prefab"),root,new Vector3(20.26f,2.08f,52.42f));
            var bulb=lamp.GetComponentInChildren<Light>();bulb.range=3.1f;bulb.intensity=1.38f;
            Prop(root,"Mug",new Vector3(20.22f,.54f,52.36f),18,.155f,false);
            Part(root,"Cup stain",Turned("Circular cup wear",16,new Vector2(.082f,0),new Vector2(.082f,.003f)),
                m.Wood,new Vector3(20.22f,.545f,52.36f));
            Prop(root,"PaperRoll",new Vector3(20.02f,.56f,52.57f),-12,.14f,false);
            FitWorkerSideTable(root);
            // The author-controlled first greeting is keyed to leaving the lift, while the worker can be approached later.
            var zone=Group(root,"First arrival volume",new Vector3(.2f,2.2f,4.75f)).gameObject.AddComponent<BoxCollider>();
            zone.isTrigger=true;zone.size=new Vector3(4.1f,3.9f,5.35f);
            var contact=Group(root,"Rust antenna contact",new Vector3(23.44f,1.28f,39.84f));
            var events=level.GetComponent<LowerShiftEvents>();
            if(!events) events=level.gameObject.AddComponent<LowerShiftEvents>();
            var sortingData=new SerializedObject(sorting);Assign(sortingData,"shiftEvents",events);sortingData.ApplyModifiedPropertiesWithoutUndo();
            var so=new SerializedObject(events);Assign(so,"briefingZone",zone);Assign(so,"workerHead",head);Assign(so,"workerHand",hand);
            Assign(so, "workerVoicePoint", voice);
            Assign(so, "rustContactPoint", contact);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void InstallSevenReveal(Scene scene)
        {
            var lower = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var outfit = Require(lower, RootName + "/" + Outfit);
            var obsolete = outfit.Find("Inspection side glass");
            if (obsolete) Undo.DestroyObjectImmediate(obsolete.gameObject);
            var events = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<LowerShiftEvents>(true)).Single();
            var target = outfit.Find("Sightline through the freight grille");
            if (!target) target = Group(outfit, "Sightline through the freight grille");
            target.localPosition = new Vector3(22.93f, 1.34f, 39.90f);
            var strike = outfit.Find("Struck freight bars");
            if (!strike) strike = Group(outfit, "Struck freight bars");
            strike.localPosition = new Vector3(23.14f, 1.28f, 39.90f);
            var data = new SerializedObject(events);
            Assign(data, "cageLookTarget", target);
            Assign(data, "scareSoundPoint", strike);
            data.ApplyModifiedPropertiesWithoutUndo();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }

        private static GameObject WorkerFitting() => Fitting("Seated shift worker", root =>
        {
            var original=Load<Mesh>(Accent+"Generated/Supervisor.asset");
            var hips=Group(root,"Hips",new Vector3(0,.48f,0));
            var back=Group(hips,"Back",Vector3.up*.06f);
            var head=Group(back,"Head",Vector3.up*.29f);
            var bones=new Transform[11];bones[0]=hips;bones[1]=back;bones[2]=head;
            for(int i=0;i<2;i++)
            {
                int sign=i==0?-1:1; int b=3+i*4; string side=sign<0?"Left":"Right";
                bones[b]=Group(back,side+" arm",new Vector3(sign*.108f,.26f,0));
                bones[b+1]=Group(bones[b],side+" forearm",new Vector3(sign*.084f,-.135f,0));
                bones[b+2]=Group(hips,side+" thigh",new Vector3(sign*.072f,-.015f,0));
                bones[b+3]=Group(bones[b+2],side+" shin",new Vector3(0,-.237f,0));
            }
            const string path=PrefabFolder+"/Seated supervisor skin.asset";
            var skin=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!skin)
            {
                skin=UnityEngine.Object.Instantiate(original);skin.name="Seated supervisor skin";
                var points=skin.vertices;var weights=new BoneWeight[points.Length];
                for(int i=0;i<weights.Length;i++)
                {
                    var p=points[i]; int side=p.x<0?3:7;float x=Mathf.Abs(p.x);
                    if(p.y>.813f)weights[i]=Pair(1,2,Mathf.InverseLerp(.813f,.88f,p.y));
                    else if(p.y<.475f && (x<.17f || p.y<.405f))
                        weights[i]=p.y>.425f?Pair(side+2,0,Mathf.InverseLerp(.425f,.475f,p.y)):
                            Pair(side+3,side+2,Mathf.InverseLerp(.207f,.262f,p.y));
                    else if(x>Mathf.Lerp(.168f,.115f,Mathf.InverseLerp(.45f,.81f,p.y)))
                        weights[i]=p.y>.73f?Pair(side,1,Mathf.InverseLerp(.18f,.09f,x)):
                            Pair(side+1,side,Mathf.InverseLerp(.59f,.69f,p.y));
                    else weights[i]=Pair(0,1,Mathf.InverseLerp(.47f,.61f,p.y));
                }
                skin.boneWeights=weights;skin.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.localToWorldMatrix).ToArray();
                AssetDatabase.CreateAsset(skin,path);
            }
            var skinned=root.gameObject.AddComponent<SkinnedMeshRenderer>();skinned.sharedMesh=skin;skinned.rootBone=hips;
            skinned.bones=bones;skinned.sharedMaterial=LocalAccent("Supervisor","Worker coat and face");skinned.updateWhenOffscreen=false;
            skinned.localBounds=new Bounds(new Vector3(0,.49f,.1f),new Vector3(.85f,1.15f,.85f));
            back.localRotation=Quaternion.Euler(12,0,-4); head.localRotation=Quaternion.Euler(10,-9,3);
            for(int i=0;i<2;i++)
            {
                int b=3+i*4,sign=i==0?-1:1;
                bones[b].localRotation=Quaternion.Euler(-18,0,-sign*10);
                bones[b+1].localRotation=Quaternion.Euler(i==0?-49:-64,sign*8,sign*4);
                bones[b+2].localRotation=Quaternion.Euler(-78,sign*7,0);
                bones[b+3].localRotation=Quaternion.Euler(88,0,0);
            }
        });

        private static BoneWeight Pair(int a,int b,float t) =>
            new BoneWeight{boneIndex0=a,boneIndex1=b,weight0=1-t,weight1=t};

        private static Material LocalAccent(string source,string name)
        {
            string dest=PrefabFolder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(dest);
            if(material) return material;
            var original=Load<Material>(Accent+"Generated/"+source+".mat");
            material=new Material(original){name=name};
            var map=Load<Texture2D>(PrefabFolder+"/"+source+"64.png");
            material.mainTexture=map;
            if(material.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",map);
            AssetDatabase.CreateAsset(material,dest);return material;
        }
    }
}
