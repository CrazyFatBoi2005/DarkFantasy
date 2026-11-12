using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class ConveyorLowerBlockoutPass
    {
        const string Root = "Conveyor | Lower intake split stations";
        const string Architecture = "Assets/Game/Art/FranksFarmArchitecture/";
        const string Art = "Assets/Game/Art/FranksConveyor/";

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Lower Intake Blockout")]
        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                scene.name != "FranksConveyor")
                throw new InvalidOperationException("Requires FranksConveyor in Edit Mode.");
            var roots = scene.GetRootGameObjects();
            if (roots.Any(go => go.name == Root))
            {
                Debug.Log("[DarkFantasy] Lower intake blockout already installed.");
                return;
            }
            var freight = roots.SelectMany(go => go.GetComponentsInChildren<RuneFreightLift>(true)).Single();
            var sorting = roots.SelectMany(go => go.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var rails = roots.Single(go => go.name == "08 | Conveyor rails and pens");
            var actions = rails.GetComponentsInChildren<ConveyorInteraction>(true);
            var inspect = actions.Single(item => item.Action == FarmAction.Inspect);
            var release = actions.Single(item => item.Action == FarmAction.Release);
            var operatorLever = actions.Single(item => item.Action == FarmAction.Operator);
            var catalogue = actions.Single(item => item.Action == FarmAction.Catalogue);
            var manifest = actions.Single(item => item.Action == FarmAction.Clerk);
            var carriage = rails.transform.Find("Animal carriage");
            var firstDock = rails.transform.Find("Dock 0");
            var lastDock = rails.transform.Find("Dock 4");
            var bottom = new SerializedObject(freight).FindProperty("lower").vector3Value;
            var wood = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Old_oak.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
            var brass = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Brass.mat");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Art + "ConveyorLabels.asset");
            if (!wood || !iron || !brass || !font || !carriage || !firstDock || !lastDock)
                throw new InvalidOperationException("The existing lower platform, dock markers and workshop assets are required.");
            // This first blockout is dimensioned for the current freight pier, not a level rebuild.
            var first = firstDock.position - bottom;
            var last = lastDock.position - bottom;
            if (Vector3.Distance(first, new Vector3(5,0,19.5f)) > .15f ||
                Vector3.Distance(last, new Vector3(5,0,63.5f)) > .15f)
                throw new InvalidOperationException("Freight pier dimensions have changed; review intake offsets before installing.");

            var mesh = UnitBlock();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install lower intake split stations");
            try
            {
                var group = NewObject(Root, null);
                group.transform.position = bottom;
                var t = group.transform;

                // Both groups reach their post from the existing lower landing; x < -.55 is the bypass.
                Block(t, mesh, wood, "Intake cross-baffle | west bypass", new Vector3(8.1f,2.1f,23.3f), new Vector3(17.2f,4.2f,.24f));
                Block(t, mesh, wood, "Return baffle | hides intake from the west bend", new Vector3(-.4f,2.1f,20.35f), new Vector3(.22f,4.2f,5.9f));
                Block(t, mesh, wood, "Intake backboard | no view into pen one", new Vector3(7.4f,1.9f,19.55f), new Vector3(.24f,3.8f,7.4f));
                // The gallery reads the outside of the rail hood. Its cargo bay never opens towards B.
                Block(t, mesh, wood, "Hood west wall", new Vector3(3.09f,1.92f,44.55f), new Vector3(.22f,3.84f,42.6f));
                Block(t, mesh, iron, "Hood cap", new Vector3(5,3.8f,44.55f), new Vector3(4.06f,.24f,42.6f));
                Block(t, mesh, wood, "Hood tail cap", new Vector3(5,1.86f,65.85f), new Vector3(4.06f,3.72f,.20f));
                Block(t, mesh, iron, "Outside rail and load marker guide", new Vector3(2.90f,1.03f,43.7f), new Vector3(.14f,.19f,43), false);
                Block(t, mesh, iron, "West bypass guard", new Vector3(-2.82f,.68f,25.8f), new Vector3(.11f,1.36f,5.7f));

                Move(inspect.transform, bottom + new Vector3(1.55f,1.2f,18.45f));
                Move(release.transform, bottom + new Vector3(1.62f,1.3f,20.55f));
                Move(operatorLever.transform, bottom + new Vector3(.88f,1.30f,28.4f));
                Move(catalogue.transform, bottom + new Vector3(.88f,1.26f,30.05f));
                Move(manifest.transform, bottom + new Vector3(.88f,1.30f,31.7f));

                foreach (var legacy in rails.GetComponentsInChildren<TMP_Text>(true)
                             .Where(text => text.text.StartsWith("НАВИГАТОР\n", StringComparison.Ordinal) ||
                                            text.text.StartsWith("УПРАВЛЯЮЩИЙ\n", StringComparison.Ordinal)))
                {
                    Undo.RecordObject(legacy.gameObject, "Retire old station sign");
                    legacy.gameObject.SetActive(false);
                }

                Label(t,font,"A · ОСМОТР\nПризнаки — вслух", new Vector3(1.05f,2.35f,22.98f),0,2.2f);
                Label(t,font,"B · МАРШРУТ\nРычаг · каталог · лист", new Vector3(2.92f,2.35f,30.1f),90,2.2f);
                Label(t,font,"B ← ОБХОД    ОСМОТР → A", new Vector3(.55f,2.2f,16.0f),0,1.7f);
                for (int dock = 0; dock < 5; dock++)
                {
                    float z = 19.5f + dock*11;
                    // Dock one lies inside the bay. B sees its marker on the south end of the gallery.
                    if (dock == 0) z = 24.3f;
                    Block(t, mesh, brass, $"Dock indicator {dock+1}", new Vector3(2.90f,1.45f,z), new Vector3(.16f,.81f,.81f), false);
                    Label(t,font,(dock+1).ToString(),new Vector3(2.803f,1.48f,z),90,2.5f);
                }
                var a = Label(t,font,"НЕТ ГРУЗА",new Vector3(2.35f,2.32f,19.4f),90,1.65f);
                var b = Label(t,font,"НЕТ ГРУЗА",new Vector3(2.92f,1.58f,30.1f),90,1.65f);
                var board = Undo.AddComponent<ConveyorLoadBoard>(group);
                board.Configure(sorting,a,b);
                var marker = Block(carriage,mesh,brass,"Moving load marker",new Vector3(-2.16f,1.03f,0),new Vector3(.2f,.32f,1.2f),false);
                // The exterior indicator must follow the carriage, while the generated geometry can be undone together.
                var markerSupport = Block(carriage,mesh,iron,"Load marker arm",new Vector3(-1.91f,1.03f,0),new Vector3(.56f,.10f,.18f),false);
                marker.isStatic = markerSupport.isStatic = false;
                AddTaskLight(t,"Inspection work light",new Vector3(4.9f,3.35f,18.9f),5.2f,2.1f);
                AddTaskLight(t,"Routing work light",new Vector3(.7f,3.2f,29.9f),6,1.7f);

                var data = new SerializedObject(sorting);
                data.FindProperty("splitStations").boolValue = true;
                data.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Lower intake installed on the existing lift pier: separated inspection and routing, five dock signs and two neutral load displays. Inspect before saving.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        static Mesh UnitBlock()
        {
            const string path = Art + "LowerIntakeUnitBlock.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var source = ShapeGenerator.GenerateCube(PivotLocation.Center,Vector3.one);
            try
            {
                source.ToMesh(); source.Refresh();
                var mesh = UnityEngine.Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
                mesh.name = "Lower intake shared ProBuilder block";
                AssetDatabase.CreateAsset(mesh,path);
                return mesh;
            }
            finally { UnityEngine.Object.DestroyImmediate(source.gameObject); }
        }

        static GameObject NewObject(string name, Transform parent)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go,"Create "+name);
            if(parent) Undo.SetTransformParent(go.transform,parent,"Parent "+name);
            return go;
        }
        static void Move(Transform transform,Vector3 world)
        {
            Undo.RecordObject(transform,"Place existing intake control");
            transform.position=world;
        }
        static GameObject Block(Transform parent,Mesh mesh,Material material,string name,Vector3 local,Vector3 size,bool collision=true)
        {
            var go = NewObject(name,parent);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            Undo.AddComponent<MeshFilter>(go).sharedMesh = mesh;
            Undo.AddComponent<MeshRenderer>(go).sharedMaterial = material;
            if(collision) Undo.AddComponent<BoxCollider>(go);
            return go;
        }
        static TMP_Text Label(Transform parent,TMP_FontAsset font,string text,Vector3 local,float yaw,float size)
        {
            var go = NewObject("Intake sign | "+text.Replace('\n',' '),parent);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0,yaw,0);
            var label = Undo.AddComponent<TextMeshPro>(go);
            label.font=font; label.text=text; label.fontSize=size; label.alignment=TextAlignmentOptions.Center;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta=new Vector2(4,2);
            label.color=new Color(.85f,.79f,.61f);
            return label;
        }
        static void AddTaskLight(Transform parent,string name,Vector3 local,float range,float intensity)
        {
            var go = NewObject(name,parent);
            go.transform.localPosition=local;
            var light = Undo.AddComponent<Light>(go);
            light.type=LightType.Point; light.range=range; light.intensity=intensity;
            light.color=new Color(1,.76f,.46f); light.shadows=LightShadows.None;
        }
    }
}
