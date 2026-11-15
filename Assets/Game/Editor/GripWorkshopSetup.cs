using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class GripWorkshopSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/GripWorkshop.unity";
        private const string GameScene = "Assets/Game/Scenes/Tests/ReadablePixelLab.unity";
        private const string Folder = "Assets/Game/Art/LightSources/GripProfiles";
        private static readonly string[] Prefabs = {
            "Assets/Game/Art/LightSources/Torch/Torch_Fitting.prefab",
            "Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab",
            "Assets/Game/Art/LightSources/Candle/Candle_Fitting.prefab" };
        [MenuItem("Dark Fantasy/Items/Open Grip Workshop")]
        public static void Open()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play before opening the workshop."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Build();
        }
        [MenuItem("Dark Fantasy/Items/Add Player Skull to Grip Workshop")]
        public static void AddPlayerSkull()
        {
            if (EditorApplication.isPlaying) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            AddPlayerSkull(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static void AddPlayerSkull(Scene scene)
        {
            var lab = Object.FindAnyObjectByType<GripWorkshop>();
            if (!lab) throw new System.InvalidOperationException("GripWorkshop is missing.");
            var settings = new SerializedObject(lab);
            var entries = settings.FindProperty("items");
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue is HeldItem item &&
                    item.gameObject.name == "Player Skull Grip Preview") return;
            var head = Object.FindAnyObjectByType<WatcherFloatingSkull>();
            if (!head || !head.SkullRenderer) throw new System.InvalidOperationException("Watcher skull is missing.");
            var skull = head.SkullRenderer;
            var copy = Object.Instantiate(skull.gameObject);
            SceneManager.MoveGameObjectToScene(copy, scene);
            copy.name = "Player Skull Grip Preview";
            copy.transform.SetPositionAndRotation(new Vector3(6, 1, 8), Quaternion.identity);
            copy.transform.localScale = skull.transform.lossyScale;
            foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
            foreach (var shape in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(shape);
            foreach (var child in copy.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 0;
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
            var collider = copy.AddComponent<SphereCollider>();
            collider.center = skull.localBounds.center;
            var e = skull.localBounds.extents;
            collider.radius = Mathf.Max(e.x, e.y, e.z);
            copy.AddComponent<Rigidbody>().isKinematic = true;
            var held = copy.AddComponent<HeldItem>();
            var heldData = new SerializedObject(held);
            heldData.FindProperty("displayName").stringValue = "Череп игрока";
            heldData.ApplyModifiedPropertiesWithoutUndo();
            const string folder = "Assets/Game/Resources/Skeleton";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Game/Resources", "Skeleton");
            var profile = AssetDatabase.LoadAssetAtPath<GripPoseProfile>(folder + "/PlayerSkullGrip.asset");
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<GripPoseProfile>();
                var player = head.GetComponentInParent<PlayerBodyMover>();
                var grip = player ? player.GetComponent<ItemHands>().RightSocket : null;
                var upright = grip ? Quaternion.Inverse(grip.rotation) * player.transform.rotation : Quaternion.identity;
                profile.SetItemPose(new Vector3(0, .04f, .02f), GripPoseProfile.SignedEuler(upright.eulerAngles));
                AssetDatabase.CreateAsset(profile, folder + "/PlayerSkullGrip.asset");
            }
            Assign(held, profile);
            int index = entries.arraySize++;
            entries.GetArrayElementAtIndex(index).objectReferenceValue = held;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("SKULL_GRIP_READY: Watcher skull added with a separate profile.");
        }

        public static void Build()
        {
            if (EditorApplication.isPlaying) return;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Art/LightSources", "GripProfiles");
            var source = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var profiles = new GripPoseProfile[3];
            for (int i = 0; i < Prefabs.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[i]);
                var initial = prefab.GetComponent<HeldItem>();
                string path = Folder + "/" + prefab.name + "_Grip.asset";
                profiles[i] = AssetDatabase.LoadAssetAtPath<GripPoseProfile>(path);
                if (!profiles[i])
                {
                    profiles[i] = ScriptableObject.CreateInstance<GripPoseProfile>();
                    var localGrip = initial.transform.InverseTransformPoint(initial.Grip.position);
                    var gripRotation = Quaternion.Inverse(initial.transform.rotation) * initial.Grip.rotation;
                    HeldItemMath.LocalPoseUnderSocket(localGrip, gripRotation, initial.transform.localScale, out var pos, out var rot);
                    profiles[i].SetItemPose(pos, GripPoseProfile.SignedEuler(rot.eulerAngles));
                    profiles[i].SetArm(i == 0 ? new Vector3(.35f,-.25f,.94f) : i == 1 ? new Vector3(.25f,.42f,.9f) : new Vector3(.25f,.1f,.9f),
                        GripPoseProfile.SignedEuler((initial.CarryRotation * gripRotation).eulerAngles), new Vector3(1,-.55f,-.2f), true, i == 0 ? -.38f : i == 1 ? .04f : -.2f);
                    AssetDatabase.CreateAsset(profiles[i], path);
                }
                var root = PrefabUtility.LoadPrefabContents(Prefabs[i]);
                Assign(root.GetComponent<HeldItem>(), profiles[i]);
                PrefabUtility.SaveAsPrefabAsset(root, Prefabs[i]); PrefabUtility.UnloadPrefabContents(root);
            }
            foreach (var item in Object.FindObjectsByType<HeldItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item.name == "Torch_Fitting") Assign(item, profiles[0]);
                else if (item.name == "RingLantern_Fitting") Assign(item, profiles[1]);
                else if (item.name == "Candle_Fitting") Assign(item, profiles[2]);
            }
            EditorSceneManager.SaveScene(source);
            var playerSource = GameObject.Find("Player");
            if (!playerSource) throw new System.InvalidOperationException("ReadablePixelLab needs Player");
            var clone = Object.Instantiate(playerSource); clone.name = "Watcher Grip Preview";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.MoveGameObjectToScene(clone, scene); EditorSceneManager.CloseScene(source, true); SceneManager.SetActiveScene(scene);
            foreach (var childItem in clone.GetComponentsInChildren<HeldItem>(true)) Object.DestroyImmediate(childItem.gameObject);
            foreach (var b in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string n = b.GetType().Name;
                if (n == "FirstPersonController" || n == "HeadSelfHide" || n == "ItemInspectionInput" || n == "QuestSheetViewer"
                    || n == "HeadYawLook" || n == "CharacterWardrobe" || n == "ItemHandCursor" || n.Contains("Readable") || n == "FogCamera") b.enabled = false;
            }
            var mover = clone.GetComponent<PlayerBodyMover>();
            var moveSettings = new SerializedObject(mover); moveSettings.FindProperty("showDebugOverlay").boolValue = false; moveSettings.ApplyModifiedPropertiesWithoutUndo();
            var hands = clone.GetComponent<ItemHands>(); var handSettings = new SerializedObject(hands);
            handSettings.FindProperty("startingItem").objectReferenceValue = null; handSettings.ApplyModifiedPropertiesWithoutUndo();
            clone.transform.SetPositionAndRotation(Vector3.up * .03f, Quaternion.identity);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Watcher/WatcherLabBody.mat");
            foreach (var r in clone.GetComponentsInChildren<SkinnedMeshRenderer>()) if (material) r.sharedMaterial = material;
            var eye = clone.GetComponentInChildren<Camera>(true);
            foreach (var camera in clone.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            eye.targetTexture = null; eye.rect = new Rect(0,0,1,1); eye.GetUniversalAdditionalCameraData().SetRenderer(1);
            eye.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.15f,.17f,.18f);
            var studio = new GameObject("Grip closeup camera").AddComponent<Camera>(); studio.tag = "MainCamera";
            studio.fieldOfView = 36; studio.nearClipPlane = .015f; studio.farClipPlane = 100;
            studio.clearFlags = CameraClearFlags.SolidColor; studio.backgroundColor = eye.backgroundColor;
            studio.gameObject.AddComponent<UniversalAdditionalCameraData>().SetRenderer(1);
            var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Watcher/WatcherLabFloor.mat");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Studio floor";
            floor.transform.localScale = new Vector3(40,.2f,40); floor.transform.position = Vector3.down * .1f;
            if (floorMaterial) floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var stairs = new GameObject("Grip test stairs");
            for (int i = 0; i < 6; i++)
            {
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube); step.transform.SetParent(stairs.transform);
                float height = (i+1)*.15f; step.transform.position = new Vector3(0,height*.5f,-1.65f+(i+.5f)*.55f);
                step.transform.localScale = new Vector3(3,height,.55f); if (floorMaterial) step.GetComponent<Renderer>().sharedMaterial=floorMaterial;
            }
            var landing = GameObject.CreatePrimitive(PrimitiveType.Cube); landing.transform.SetParent(stairs.transform);
            landing.transform.position = new Vector3(0,.45f,2.8f); landing.transform.localScale = new Vector3(3,.9f,2.4f);
            if (floorMaterial) landing.GetComponent<Renderer>().sharedMaterial=floorMaterial;
            stairs.SetActive(false);
            var props = new HeldItem[3];
            for (int i = 0; i < props.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs[i]), scene);
                go.transform.position = new Vector3(i*2,1,8); props[i] = go.GetComponent<HeldItem>();
            }
            Light("Studio key", new Vector3(40,-40,0), Color.white, 1.3f);
            Light("Studio fill", new Vector3(25,140,0), new Color(.75f,.85f,1), .65f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.3f,.3f,.3f);
            RenderSettings.fog = false;
            var lab = new GameObject("МАСТЕРСКАЯ ХВАТОВ").AddComponent<GripWorkshop>(); lab.Configure(mover,hands,eye,studio,props,stairs);
            AddPlayerSkull(scene);
            EditorSceneManager.SaveScene(scene,ScenePath); AssetDatabase.SaveAssets(); Selection.activeGameObject=lab.gameObject;
            Debug.Log("[DarkFantasy] Grip workshop: 3 profiles, 3 props, actual gameplay Watcher and UHPA; saved " + ScenePath);
        }
        private static void Assign(HeldItem item, GripPoseProfile profile)
        {
            var serialized = new SerializedObject(item); serialized.FindProperty("gripProfile").objectReferenceValue = profile; serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item); PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }
        private static void Light(string name, Vector3 angles, Color color, float intensity)
        {
            var light = new GameObject(name).AddComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(angles); light.color=color; light.intensity=intensity;
        }
    }

    [CustomEditor(typeof(GripWorkshop))]
    public sealed class GripWorkshopInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector(); var lab = (GripWorkshop)target;
            if (Application.isPlaying && lab.MapMode && lab.MapPose.Grip)
            {
                var grip = new SerializedObject(lab.MapPose.Grip);
                grip.Update();
                EditorGUILayout.PropertyField(grip.FindProperty("readingPosition"));
                EditorGUILayout.PropertyField(grip.FindProperty("left"), new GUIContent("Левая рука"), true);
                EditorGUILayout.PropertyField(grip.FindProperty("right"), new GUIContent("Правая рука"), true);
                grip.ApplyModifiedProperties();
                if (GUILayout.Button("Сохранить хват карты для игры")) AssetDatabase.SaveAssetIfDirty(lab.MapPose.Grip);
                return;
            }
            if (!Application.isPlaying || !lab.Draft) return;
            if (GUILayout.Button("Выбрать черновик хвата")) Selection.activeObject=lab.Draft;
            if (GUILayout.Button("Сохранить хват для игры")) lab.SaveProfile();
            if (GUILayout.Button("Вернуть сохранённый")) lab.ReloadProfile();
        }
        private void OnSceneGUI()
        {
            var lab = (GripWorkshop)target;
            if (Application.isPlaying && lab.MapMode && lab.MapPose.MapReady && lab.MapPose.Grip)
            {
                var sheet = lab.MapPose.Sheet;
                var grip = lab.MapPose.Grip;
                var left = grip.left;
                var right = grip.right;
                EditorGUI.BeginChangeCheck();
                Handles.color = Color.cyan;
                Handles.Label(sheet.TransformPoint(left.contact), "Левая кисть");
                left.contact = sheet.InverseTransformPoint(Handles.PositionHandle(sheet.TransformPoint(left.contact), sheet.rotation));
                Handles.color = new Color(1f, .65f, .2f);
                Handles.Label(sheet.TransformPoint(right.contact), "Правая кисть");
                right.contact = sheet.InverseTransformPoint(Handles.PositionHandle(sheet.TransformPoint(right.contact), sheet.rotation));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(grip, "Move map contacts");
                    grip.left = left;
                    grip.right = right;
                    EditorUtility.SetDirty(grip);
                }
                return;
            }
            if (!Application.isPlaying || !lab.Draft || !lab.CurrentItem || !lab.CurrentItem.IsHeld) return;
            if (!lab.Draft.ContactFramesReady || !lab.PalmSocket) return;
            var item=lab.CurrentItem.transform; var socket=lab.PalmSocket;
            var frame=socket.rotation*lab.Draft.PalmRotation;
            var palm=socket.TransformPoint(lab.Draft.PalmPoint);
            var contact=item.TransformPoint(lab.Draft.ObjectPoint);
            Handles.color=Color.green;
            Handles.Label(palm,"Ладонь");
            EditorGUI.BeginChangeCheck();
            var newPalm=Handles.PositionHandle(palm,frame);
            var palmRotation=Handles.RotationHandle(frame,palm);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(lab.Draft,"Move palm contact");
                lab.Draft.SetPalmContact(socket.InverseTransformPoint(newPalm),Quaternion.Inverse(socket.rotation)*palmRotation);
            }
            Handles.color=new Color(1,.6f,.1f);
            Handles.Label(contact,"Хват предмета — совместить кнопкой в Game");
            EditorGUI.BeginChangeCheck();
            var position=Handles.PositionHandle(contact,frame);
            var rotation=Handles.RotationHandle(Quaternion.identity,contact);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(lab.Draft,"Move item contact");
                lab.Draft.SetObjectContact(item.InverseTransformPoint(position),lab.Draft.ObjectRotation);
                if (Quaternion.Angle(rotation,Quaternion.identity)>.001f) lab.RotateObjectWorld(rotation);
            }
        }
    }
}
