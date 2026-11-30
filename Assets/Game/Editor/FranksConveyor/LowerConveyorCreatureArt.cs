using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Tests;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerConveyorCreatureArt
    {
        private const string Folder = "Assets/Game/Art/LowerConveyorCreatures/";
        private const string SheepSource = "Assets/Game/Prefabs/FranksFarm_WanderingSheep.prefab";
        private const string Sheep = "HumanEyedSheep";
        private const string BlinkDog = "BlinkDog";
        internal const string NightHound = "NightBlinkHound";
        private static readonly string[] States =
        {
            "Idle", "IdleVariation", "Walk", "Turn", "Inspect", "ReleaseReady", "PenIdle", "PenVariation"
        };

        private static string[] SpeciesStates(string name) => name switch
        {
            "RustMonster" => States.Append("InspectionReply").ToArray(),
            BlinkDog or NightHound => States.Concat(new[] { "NightReveal", "Trot" }).ToArray(),
            Sheep => States.Append("Carried").ToArray(),
            _ => States
        };

        private static bool LoopState(string state) => state is "Idle" or "Walk" or "Trot" or "Turn" or "PenIdle" or "Carried";
        private static readonly Species[] Found =
        {
            new("Owlbear", new Vector3(.81f, .81f, 1.19f), new Vector3(0, .78f, .68f)),
            new("Cockatrice", new Vector3(.45f, .73f, .59f), new Vector3(0, .79f, .56f)),
            new("RustMonster", new Vector3(.70f, .50f, .96f), new Vector3(0, .34f, .54f))
        };
        private static readonly Species[] Pending =
        {
            new(BlinkDog, new Vector3(.42f, .40f, .89f), new Vector3(0, .657f, .608f), new Vector3(0, .476f, -.016f)),
            new("Basilisk", new Vector3(.22f, .19f, .82f), new Vector3(0, .196f, .502f), new Vector3(0, .231f, -.019f))
        };

        private readonly struct Species
        {
            public readonly string Name;
            public readonly Vector3 Body;
            public readonly Vector3 BodyCenter;
            public readonly Vector3 Inspection;
            public Species(string name, Vector3 body, Vector3 inspection, Vector3? bodyCenter = null)
            {
                Name = name;
                Body = body;
                BodyCenter = bodyCenter ?? Vector3.up * (body.y * .50f);
                Inspection = inspection;
            }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Authoring/Bake Cargo Creature Prefabs")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Bake cargo art in stable Edit Mode.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int count = 0;
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var species in Found)
                {
                    BakeSpecies(scene, species);
                    count++;
                }
                BakeSheep(scene);
                count++;
                foreach (var species in Pending)
                {
                    // Do not manufacture placeholder animals or cover an incomplete approved delivery.
                    if (!File.Exists(ModelPath(species))) continue;
                    BakeSpecies(scene, species);
                    count++;
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log($"[DarkFantasy] Lower conveyor art: baked {count} cargo prefabs; no game scene changed.");
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Authoring/Bake Night Sheep")]
        public static void BakeSheepOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Bake cargo art in stable Edit Mode.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                BakeSheep(scene);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
            Debug.Log("[DarkFantasy] Lower conveyor art: baked the night sheep variant.");
        }

        private static string ModelPath(Species species) => Folder + species.Name + ".fbx";

        private static void BakeSpecies(Scene scene, Species species)
        {
            string name = species.Name;
            string modelPath = ModelPath(species);
            var states = SpeciesStates(name);
            ImportGeneric(modelPath, states);
            var fbx = Load<GameObject>(modelPath);
            var importClips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().ToArray();
            var clips = states.Select(state => importClips.SingleOrDefault(c => c.name == state) ??
                throw new InvalidOperationException($"{modelPath}: missing imported {state} clip.")).ToArray();
            var controller = SaveController(name, states, clips);
            var atlas = ImportAtlas(name);
            var mat = SaveMaterial(name, atlas, false);
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, scene);
                model.name = "Visual";
                model.transform.SetParent(root.transform, false);
                var animator = model.GetComponent<Animator>();
                if (!animator || !animator.avatar || !animator.avatar.isValid)
                    throw new InvalidOperationException($"{modelPath}: missing a valid Generic Animator avatar.");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);

                var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skins.Length == 0)
                    throw new InvalidOperationException($"{modelPath}: no skinned meshes.");
                foreach (var skin in skins)
                {
                    skin.sharedMaterials = Enumerable.Repeat(mat, skin.sharedMesh.subMeshCount).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                }

                ConfigurePresentation(root, name == NightHound ? BlinkDog : name, animator);

                if (name is BlinkDog or NightHound)
                {
                    // URP Lit keeps the pulse within the textured silhouette and opaque depth pass.
                    mat.SetTexture("_EmissionMap", atlas);
                    mat.SetColor("_EmissionColor", BlinkDogShimmer.RestEmission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mat.EnableKeyword("_EMISSION");
                    EditorUtility.SetDirty(mat);
                    root.AddComponent<BlinkDogShimmer>().Bind(skins);
                }

                var collider = root.AddComponent<BoxCollider>();
                collider.center = species.BodyCenter;
                collider.size = species.Body;
                collider.enabled = false; // Scene sorting owns passage and interaction; this is the authored body clearance.
                AddInspectionMarker(root.transform, species.Inspection);
                SavePrefab(root, name);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ImportGeneric(string path, string[] states)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) throw new InvalidOperationException($"Missing FBX importer: {path}");
            bool change = importer.animationType != ModelImporterAnimationType.Generic ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
                !importer.importAnimation || importer.optimizeGameObjects ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                importer.importCameras || importer.importLights ||
                importer.meshCompression != ModelImporterMeshCompression.Off ||
                importer.animationCompression != ModelImporterAnimationCompression.Off ||
                Mathf.Abs(importer.globalScale - 1) > .0001f;
            if (change)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.globalScale = 1;
                importer.SaveAndReimport();
            }

            var defaults = importer.defaultClipAnimations;
            var configured = importer.clipAnimations;
            bool updateClips = configured.Length != states.Length;
            var clips = states.Select(state =>
            {
                var take = defaults.SingleOrDefault(c => IsTake(c, state)) ??
                    throw new InvalidOperationException($"{path}: no unambiguous {state} take. Actual: " +
                        string.Join(", ", defaults.Select(c => c.takeName)));
                bool loop = LoopState(state);
                var current = configured.FirstOrDefault(c => c.name == state && c.takeName == take.takeName);
                if (current == null || current.loopTime != loop || !current.lockRootRotation ||
                    !current.lockRootHeightY || !current.lockRootPositionXZ ||
                    current.firstFrame != take.firstFrame || current.lastFrame != take.lastFrame) updateClips = true;
                take.name = state;
                take.loopTime = loop;
                take.lockRootRotation = true;
                take.lockRootHeightY = true;
                take.lockRootPositionXZ = true;
                take.keepOriginalOrientation = true;
                take.keepOriginalPositionY = true;
                take.keepOriginalPositionXZ = true;
                return take;
            }).ToArray();
            if (updateClips)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static bool IsTake(ModelImporterClipAnimation clip, string state) =>
            clip.name == state || clip.takeName == state ||
            clip.takeName.EndsWith("|" + state, StringComparison.Ordinal) ||
            clip.name.EndsWith("|" + state, StringComparison.Ordinal);

        private static Texture2D ImportAtlas(string name, bool alpha = false)
        {
            string path = Folder + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException($"Missing texture importer: {path}");
            bool useMipmaps = !alpha;
            if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled != useMipmaps ||
                !importer.sRGBTexture || importer.wrapMode != TextureWrapMode.Clamp ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.maxTextureSize != 64 || importer.alphaIsTransparency != alpha)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = useMipmaps;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 64;
                importer.alphaIsTransparency = alpha;
                importer.SaveAndReimport();
            }

            var texture = Load<Texture2D>(path);
            if (texture.width != 64 || texture.height != 64)
                throw new InvalidOperationException($"{path}: expected 64 x 64, found {texture.width} x {texture.height}.");
            return texture;
        }

        private static Material SaveMaterial(string name, Texture texture, bool clipped)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Required URP Lit shader missing.");
            string path = Folder + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0);
            mat.SetFloat("_Smoothness", clipped ? .2f : .035f);
            mat.SetFloat("_SpecularHighlights", 0);
            mat.SetFloat("_EnvironmentReflections", 0);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (clipped)
            {
                mat.SetFloat("_AlphaClip", 1);
                mat.SetFloat("_AlphaToMask", 0);
                mat.SetFloat("_Cutoff", .32f);
                mat.SetFloat("_Cull", 0);
                mat.SetFloat("_ReceiveShadows", 0);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AnimatorController SaveController(string name, string[] states, AnimationClip[] clips)
        {
            string path = Folder + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            string walkRate = ConveyorCreaturePresentation.WalkRateParameter;
            if (!controller.parameters.Any(parameter => parameter.name == walkRate))
            {
                controller.AddParameter(walkRate, AnimatorControllerParameterType.Float);
                var parameters = controller.parameters;
                parameters.Single(parameter => parameter.name == walkRate).defaultFloat = 1;
                controller.parameters = parameters;
            }
            var machine = controller.layers[0].stateMachine;
            for (int i = 0; i < states.Length; i++)
            {
                string id = states[i];
                var state = machine.states.FirstOrDefault(s => s.state.name == id).state ??
                    machine.AddState(id, new Vector3(250, 60 + 63 * i, 0));
                state.motion = clips[i];
                state.speed = id == "IdleVariation" ? clips[i].length / 1.6f : 1;
                state.speedParameterActive = id is "Walk" or "Trot";
                if (state.speedParameterActive) state.speedParameter = walkRate;
                state.writeDefaultValues = true;
                if (i == 0) machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(machine);
            return controller;
        }

        private static void BakeSheep(Scene scene)
        {
            var source = Load<GameObject>(SheepSource);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            root.name = Sheep;
            try
            {
                var wander = root.GetComponent<SheepWanderAgent>();
                var animator = root.GetComponentInChildren<Animator>(true);
                var wool = (SkinnedMeshRenderer)new SerializedObject(wander).FindProperty("wool").objectReferenceValue;
                var head = wool.bones.Single(b => b.name == "head");
                var walk = animator.runtimeAnimatorController.animationClips.Single(c => c.name == "Walk");
                var states = SpeciesStates(Sheep);
                var clips = states.Select(id => id == "Walk" ? walk : SaveSheepPose(id, animator.transform, head)).ToArray();
                animator.runtimeAnimatorController = SaveController(Sheep, states, clips);
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                wander.enabled = false;
                var body = root.GetComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.detectCollisions = true;
                var originalCollider = root.GetComponent<BoxCollider>();
                originalCollider.enabled = false; // Recovery adds its own appropriately-scoped interactable trigger.

                var coat = SaveMaterial(Sheep + "Body", ImportAtlas(Sheep + "Body"), false);
                var eyes = SaveMaterial(Sheep + "Eyes", ImportAtlas(Sheep + "Eyes", true), true);
                wander.SetEyes(coat);
                var surfaces = MakeEyeSurfaces(wool, eyes);
                var eyeDriver = root.AddComponent<NightCargoSheepEyes>();
                eyeDriver.Configure(wool, coat, surfaces, animator, wander);
                ConfigurePresentation(root, Sheep, animator, eyeDriver);
                AddInspectionMarker(root.transform, root.transform.InverseTransformPoint(head.position) + new Vector3(0, .05f, .18f));
                foreach (var part in new Component[] { wander, animator, body, originalCollider, wool })
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                SavePrefab(root, Sheep);
                var variant = Load<GameObject>(Folder + Sheep + ".prefab");
                if (PrefabUtility.GetPrefabAssetType(variant) != PrefabAssetType.Variant)
                    throw new InvalidOperationException("HumanEyedSheep must inherit the shared surface sheep prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void WriteCurve(AnimationClip clip, string path, string property, float length, params float[] values)
        {
            var keys = values.Select((value, index) => new Keyframe(index * length / (values.Length - 1), value)).ToArray();
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), new AnimationCurve(keys));
        }

        [Serializable]
        private sealed class SurfaceTable
        {
            public int width;
            public int height;
            public EyeData[] eyes;
        }
        [Serializable]
        private sealed class EyeData
        {
            public Sample[] samples;
        }
        [Serializable]
        private struct Sample
        {
            public float u, v;
            public float x, y, z;
        }

        private static Renderer[] MakeEyeSurfaces(SkinnedMeshRenderer wool, Material material)
        {
            var table = JsonUtility.FromJson<SurfaceTable>(Load<TextAsset>(Folder + Sheep + "EyeSurface.json").text);
            Mesh source = wool.sharedMesh;
            var uv = source.uv;
            var positions = source.vertices;
            var normals = source.normals;
            var triangles = source.triangles;
            var bodyWeights = source.boneWeights;
            var bones = wool.bones;
            var bindposes = source.bindposes;
            var result = new Renderer[table.eyes.Length];

            for (int eye = 0; eye < result.Length; eye++)
            {
                var samples = table.eyes[eye].samples;
                var vertices = new Vector3[samples.Length];
                var eyeNormals = new Vector3[samples.Length];
                var texcoords = new Vector2[samples.Length];
                var weights = new BoneWeight[samples.Length];
                for (int i = 0; i < samples.Length; i++)
                {
                    var hit = FindEyeSample(samples[i], uv, positions, triangles);
                    Vector3 surface = positions[hit.a] * hit.weights.x + positions[hit.b] * hit.weights.y + positions[hit.c] * hit.weights.z;
                    Vector3 normal = (normals[hit.a] * hit.weights.x + normals[hit.b] * hit.weights.y + normals[hit.c] * hit.weights.z).normalized;
                    // Keep the eye just outside the eyelid along the bind normal and give it the same skin deformation.
                    var outward = wool.transform.TransformVector(normal).normalized;
                    vertices[i] = surface + wool.transform.InverseTransformVector(outward * .009f);
                    eyeNormals[i] = normal;
                    texcoords[i] = new Vector2((float)(i % table.width) / (table.width - 1),
                        (float)(i / table.width) / (table.height - 1));
                    weights[i] = SurfaceBoneWeight(bodyWeights, hit.a, hit.b, hit.c, hit.weights);
                }

                var indices = new List<int>();
                for (int y = 0; y < table.height - 1; y++)
                for (int x = 0; x < table.width - 1; x++)
                {
                    int a = y * table.width + x;
                    int b = a + 1;
                    int c = a + table.width;
                    int d = c + 1;
                    AddFace(a, b, c);
                    AddFace(b, d, c);
                }

                void AddFace(int a, int b, int c)
                {
                    indices.Add(a);
                    bool aligned = Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), eyeNormals[a]) >= 0;
                    indices.Add(aligned ? b : c);
                    indices.Add(aligned ? c : b);
                }

                string label = $"{Sheep}Eye{eye + 1}";
                string path = Folder + label + ".asset";
                var eyeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!eyeMesh)
                {
                    eyeMesh = new Mesh { name = label };
                    AssetDatabase.CreateAsset(eyeMesh, path);
                }
                eyeMesh.Clear();
                eyeMesh.vertices = vertices;
                eyeMesh.normals = eyeNormals;
                eyeMesh.uv = texcoords;
                eyeMesh.bindposes = bindposes;
                eyeMesh.boneWeights = weights;
                eyeMesh.SetTriangles(indices, 0);
                eyeMesh.RecalculateBounds();
                EditorUtility.SetDirty(eyeMesh);

                var go = new GameObject(eye == 0 ? "Human Eye A" : "Human Eye B");
                go.transform.SetParent(wool.transform, false);
                var renderer = go.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = eyeMesh;
                renderer.rootBone = wool.rootBone;
                renderer.bones = bones;
                renderer.quality = wool.quality;
                renderer.localBounds = wool.localBounds;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sharedMaterial = material;
                result[eye] = renderer;
            }
            return result;
        }

        private static BoneWeight SurfaceBoneWeight(BoneWeight[] weights, int a, int b, int c, Vector3 factors)
        {
            var accumulated = new Dictionary<int, float>(12);
            Add(weights[a], factors.x);
            Add(weights[b], factors.y);
            Add(weights[c], factors.z);
            var influences = accumulated.OrderByDescending(item => item.Value).Take(4).ToArray();
            float total = influences.Sum(item => item.Value);
            if (total <= 0)
                throw new InvalidOperationException("The sheep eye sample has no valid skin weights.");

            var result = new BoneWeight { boneIndex0 = influences[0].Key, weight0 = influences[0].Value / total };
            if (influences.Length > 1) { result.boneIndex1 = influences[1].Key; result.weight1 = influences[1].Value / total; }
            if (influences.Length > 2) { result.boneIndex2 = influences[2].Key; result.weight2 = influences[2].Value / total; }
            if (influences.Length > 3) { result.boneIndex3 = influences[3].Key; result.weight3 = influences[3].Value / total; }
            return result;

            void Add(BoneWeight entry, float factor)
            {
                Accumulate(entry.boneIndex0, entry.weight0 * factor);
                Accumulate(entry.boneIndex1, entry.weight1 * factor);
                Accumulate(entry.boneIndex2, entry.weight2 * factor);
                Accumulate(entry.boneIndex3, entry.weight3 * factor);
            }

            void Accumulate(int index, float weight)
            {
                if (weight <= 0) return;
                accumulated.TryGetValue(index, out float previous);
                accumulated[index] = previous + weight;
            }
        }

        private static (int a, int b, int c, Vector3 weights) FindEyeSample(Sample s, Vector2[] uv, Vector3[] vertices, int[] faces)
        {
            Vector2 point = new(s.u, s.v);
            Vector3 expected = new(s.x, s.y, s.z);
            float best = float.PositiveInfinity;
            (int, int, int, Vector3) hit = default;
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                Vector2 p = uv[b] - uv[a], q = uv[c] - uv[a], z = point - uv[a];
                float denom = p.x * q.y - p.y * q.x;
                if (Mathf.Abs(denom) < 1e-11f) continue;
                float v = (z.x * q.y - z.y * q.x) / denom;
                float w = (p.x * z.y - p.y * z.x) / denom;
                float u = 1 - v - w;
                float negative = Mathf.Max(0, -Mathf.Min(u, v, w));
                if (negative > .015f) continue;
                float error = (vertices[a] * u + vertices[b] * v + vertices[c] * w - expected).sqrMagnitude + 1e-4f * negative;
                if (error >= best) continue;
                best = error;
                hit = (a, b, c, new Vector3(u, v, w));
            }
            if (float.IsPositiveInfinity(best))
                throw new InvalidOperationException($"Could not locate canonical sheep surface at UV ({s.u}, {s.v}).");
            return hit;
        }

        private static void AddInspectionMarker(Transform root, Vector3 point)
        {
            var marker = new GameObject("InspectionPoint");
            marker.transform.SetParent(root, false);
            marker.transform.localPosition = point;
        }

        private static void SavePrefab(GameObject root, string name)
        {
            string path = Folder + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved) throw new InvalidOperationException($"Failed to save {path}.");
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException($"Missing required asset: {path}");
    }
}
