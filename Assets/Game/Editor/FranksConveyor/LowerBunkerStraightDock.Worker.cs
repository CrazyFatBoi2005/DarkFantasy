using System;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private const string Accent = "Assets/Game/Art/LowerBunkerAccents/";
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
            Block(grill,"Perforated plaque",Vector3.zero,new Vector3(.43f,.41f,.04f),m.Brass,false);
            for(int i=0;i<6;i++)
                Block(grill,"Recessed sound slot",new Vector3(0,-.135f+i*.055f,-.024f),new Vector3(.30f,.024f,.009f),m.Iron,false);
            Label(grill,"Talk plate","...",new Vector3(0,.27f,-.03f),0,.72f,m);
            var repeat=NewControl(root,level,FarmAction.RepeatLesson,"Glass knock plate",root.TransformPoint(new Vector3(19.91f,1.34f,51.44f)),Quaternion.identity,new Vector3(.28f,.31f,.12f));
            Block(repeat,"Knock plate",Vector3.zero,new Vector3(.235f,.24f,.045f),m.Iron,false);
            Rod(repeat,"Knocker",new Vector3(-.076f,-.028f,-.075f),new Vector3(.076f,-.028f,-.075f),.018f,m.Brass);
            foreach(float x in new[]{-.076f,.076f}) Rod(repeat,"Hinge",new Vector3(x,.045f,-.035f),new Vector3(x,-.028f,-.075f),.012f,m.Brass);
            // Local soft face light has its source inside the room and does not change the shared grade.
            var lamp=PlacePrefab(Load<GameObject>(PrefabFolder+"/Caged lantern.prefab"),root,new Vector3(20.26f,2.08f,52.42f));
            var bulb=lamp.GetComponentInChildren<Light>();bulb.range=3.1f;bulb.intensity=1.38f;
            Prop(root,"SideTable",new Vector3(20.23f,0,52.43f),180,.56f,false);
            Prop(root,"Mug",new Vector3(20.22f,.54f,52.36f),18,.155f,false);
            Part(root,"Cup stain",Turned("Circular cup wear",16,new Vector2(.082f,0),new Vector2(.082f,.003f)),
                m.Wood,new Vector3(20.22f,.545f,52.36f));
            Prop(root,"PaperRoll",new Vector3(20.02f,.56f,52.57f),-12,.14f,false);
            // The author-controlled first greeting is keyed to leaving the lift, while the worker can be approached later.
            var zone=Group(root,"First arrival volume",new Vector3(.2f,2.2f,4.75f)).gameObject.AddComponent<BoxCollider>();
            zone.isTrigger=true;zone.size=new Vector3(4.1f,3.9f,5.35f);
            var side=Group(root,"Inspection side glass",new Vector3(24.03f,1.65f,37.96f));
            Block(side,"Side window frame",Vector3.zero,new Vector3(1.26f,.80f,.058f),m.Iron,false);
            var glass=transforms.First(t=>t.name=="Continuous sealed observer glass").GetComponent<Renderer>().sharedMaterial;
            Block(side,"Angled smoked glass",new Vector3(0,0,.045f),new Vector3(1.15f,.70f,.028f),glass,false);
            var reflection=Group(side,"Dog reflected in the side pane",new Vector3(-.18f,-.18f,.072f));
            var apparition=Group(side,"Dog at the side pane",new Vector3(.19f,-.27f,.110f));
            DogAtGlass(reflection,.40f,.11f);DogAtGlass(apparition,.68f,.17f);
            reflection.gameObject.SetActive(false);apparition.gameObject.SetActive(false);
            var focus=Group(side,"Watcher eye target",new Vector3(.16f,.06f,.142f));
            var contact=Group(root,"Rust antenna contact",new Vector3(23.44f,1.28f,39.84f));
            var events=level.GetComponent<LowerShiftEvents>();
            if(!events) events=level.gameObject.AddComponent<LowerShiftEvents>();
            var sortingData=new SerializedObject(sorting);Assign(sortingData,"shiftEvents",events);sortingData.ApplyModifiedPropertiesWithoutUndo();
            var so=new SerializedObject(events);Assign(so,"briefingZone",zone);Assign(so,"workerHead",head);Assign(so,"workerHand",hand);
            Assign(so,"workerVoicePoint",voice);Assign(so,"reflectionVisual",reflection.gameObject);Assign(so,"apparitionVisual",apparition.gameObject);
            Assign(so,"sideLookTarget",focus);Assign(so,"scareSoundPoint",focus);Assign(so,"rustContactPoint",contact);so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void InstallSevenReveal(Scene scene)
        {
            var lower = scene.GetRootGameObjects().Single(o => o.name == LowerBunkerPass.RootName).transform;
            var dock = Require(lower, RootName);
            var side = Require(dock, Outfit + "/Inspection side glass");
            var stand = Require(dock, "Markers/Inspector Ready");
            var level = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<LowerShiftEvents>(true)).Single();
            var reveal = Require(side, "Dog at the side pane");
            var focus = Require(side, "Watcher eye target");
            foreach (Transform child in reveal.Cast<Transform>().ToArray())
                Undo.DestroyObjectImmediate(child.gameObject);

            // Face the inspection post at full depth. The nose sits on the observer side of
            // the pane at the peak, so the opaque surface only hides the receding shoulders.
            Vector3 outward = stand.position - side.position;
            outward.y = 0;
            outward.Normalize();
            reveal.SetPositionAndRotation(side.position + outward * .12f + Vector3.up * .04f,
                Quaternion.LookRotation(outward, Vector3.up));
            var pivot = Group(reveal, "Lunge from the pane");
            var source = Load<GameObject>(LowerShiftIntegration.Art + "BlinkDogNight.prefab");
            var creature = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            Undo.SetTransformParent(creature.transform, pivot, UndoName);
            creature.name = "Seventh cargo | face at the glass";
            creature.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            creature.transform.localScale *= 1.34f;
            var head = creature.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            var rig = creature.GetComponentInChildren<Animator>(true);
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            foreach (var collider in creature.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            // Anchor the face instead of placing the rig at its feet and reducing its depth.
            Vector3 skull = pivot.InverseTransformPoint(head.position);
            creature.transform.localPosition -= skull + new Vector3(0, .035f, -.025f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(creature.transform);
            focus.position = reveal.position + outward * .19f + Vector3.up * .01f;

            var light = Group(reveal, "Brief pale light under the muzzle", new Vector3(.32f, -.10f, .48f))
                .gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.92f, .91f, .82f);
            light.range = 1.55f;
            light.intensity = 3.1f;
            light.shadows = LightShadows.None;
            reveal.gameObject.SetActive(false);

            var so = new SerializedObject(level);
            Assign(so, "apparitionBody", pivot);
            Assign(so, "apparitionRig", rig);
            Assign(so, "apparitionLight", light);
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void DogAtGlass(Transform parent,float height,float depth)
        {
            var source=Load<GameObject>(LowerShiftIntegration.Art+"BlinkDog.prefab");
            var temp=UnityEngine.Object.Instantiate(source);
            try
            {
                var mesh=temp.GetComponentInChildren<SkinnedMeshRenderer>(true);
                const string path=PrefabFolder+"/Reflected blink dog.asset";
                var baked=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!baked)
                {
                    baked=new Mesh{name="Reflected blink dog"}; mesh.BakeMesh(baked);
                    AssetDatabase.CreateAsset(baked,path);
                }
                var silhouette=Group(parent,"Dog silhouette");
                silhouette.localRotation=Quaternion.Euler(0,22,0);
                var s=baked.bounds.size;
                silhouette.localScale=new Vector3(height/s.y,height/s.y,depth/Mathf.Max(.03f,s.z));
                silhouette.localPosition=Vector3.up*(-baked.bounds.min.y*silhouette.localScale.y);
                silhouette.gameObject.AddComponent<MeshFilter>().sharedMesh=baked;
                silhouette.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mesh.sharedMaterial;
            }
            finally{UnityEngine.Object.DestroyImmediate(temp);}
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
