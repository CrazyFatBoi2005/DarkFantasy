using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    // Read-only farm audit followed by a disposable Play Mode scene.
    [InitializeOnLoad]
    public static class PlayerLightingStudy
    {
        const string Output = "output/player-lighting-study";
        const string Pending = "DarkFantasy.PlayerLightingStudy";
        static Camera camera;
        static ReadablePixelCanvas pixels;
        static List<(string file, Action prepare)> frames;
        static int index, readyFrame;
        static double next;
        static bool? previousBackground;

        static PlayerLightingStudy()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode) ResetCapture();
            };
        }

        [MenuItem("Dark Fantasy/Lighting/Capture player lighting study")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Start from a saved editor scene, outside Play Mode.");
            Directory.CreateDirectory(Output);
            File.Delete(Output + "/done.txt");
            File.Delete(Output + "/error.txt");
            EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity");
            SessionState.SetBool(Pending, true);
            next = 0;
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Pending, false)) return;
            try
            {
                if (!camera)
                {
                    if (!previousBackground.HasValue)
                    {
                        previousBackground = Application.runInBackground;
                        Application.runInBackground = true;
                    }
                    if (Time.frameCount < 30) return;
                    StartAudit();
                }
                if (!pixels.WorldTarget || Time.frameCount < readyFrame || EditorApplication.timeSinceStartup < next) return;
                if (index > 0 && frames[index - 1].file != null) Capture(frames[index - 1].file);
                if (index == frames.Count)
                {
                    File.WriteAllText(Output + "/done.txt", "Captured " + frames.Count(f => f.file != null) + " frames.");
                    Debug.Log("[DarkFantasy] Lighting study complete: " + Output);
                    Stop();
                    return;
                }
                var frame = frames[index++];
                frame.prepare();
                readyFrame = Time.frameCount + 2;
                next = EditorApplication.timeSinceStartup + (frame.file == null || frame.file.StartsWith("audit", StringComparison.Ordinal) ? .65 : 0);
            }
            catch (Exception e)
            {
                File.WriteAllText(Output + "/error.txt", e.ToString());
                Debug.LogException(e);
                Stop();
            }
        }

        static void Stop()
        {
            ResetCapture();
            EditorApplication.isPlaying = false;
        }

        static void ResetCapture()
        {
            SessionState.EraseBool(Pending);
            if (previousBackground.HasValue)
            {
                Application.runInBackground = previousBackground.Value;
                previousBackground = null;
            }
            camera = null;
            frames = null;
            index = readyFrame = 0;
        }

        static void StartAudit()
        {
            var look = Object.FindAnyObjectByType<FranksConveyorLook>();
            if (!look) throw new InvalidOperationException("No FranksConveyorLook in " + SceneManager.GetActiveScene().path);
            pixels = new SerializedObject(look).FindProperty("playerCanvas").objectReferenceValue as ReadablePixelCanvas;
            if (!pixels) throw new InvalidOperationException("FranksConveyorLook has no player camera binding.");
            camera = pixels.GetComponent<Camera>();
            var data = camera.GetUniversalAdditionalCameraData();
            var fog = Object.FindAnyObjectByType<FogController>();
            var sun = RenderSettings.sun;
            if (!pixels || !data.renderPostProcessing || pixels.PaletteStrength <= 0 || !look || !sun || !fog)
                throw new InvalidOperationException("The farm camera is missing its expected render stack.");
            var player = camera.GetComponentInParent<PlayerBodyMover>();
            if (player)
            {
                player.enabled = false;
                foreach (var head in player.GetComponentsInChildren<PlayerHeadCamera>(true)) head.enabled = false;
            }
            var cameraDriver = camera.GetComponent<PlayerHeadCamera>();
            if (cameraDriver) cameraDriver.enabled = false;
            camera.transform.SetParent(null, true);

            var sky = RenderSettings.ambientSkyColor;
            var side = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            var reflection = RenderSettings.reflectionIntensity;
            var legacyFog = RenderSettings.fog;
            var nativeFog = fog.enabled;
            var palette = pixels.PaletteStrength;
            var volume = look.GetComponent<Volume>();
            var lightIntensity = sun.intensity;
            var far = Physics.RaycastAll(new Vector3(0, 60, -35), Vector3.down, 120)
                .Where(h => h.collider.name.ToLowerInvariant().Contains("terrain")).OrderByDescending(h => h.point.y).First();
            var lower = GameObject.Find(LowerBunkerPass.RootName).transform.position;
            var room = LowerBunkerPass.Viewpoints()[5];
            File.WriteAllText(Output + "/runtime.txt",
                $"camera={camera.name}; FOV={camera.fieldOfView}; pipeline={GraphicsSettings.currentRenderPipeline.name}; palette={palette}; exposure={look.exposure}; " +
                $"contrast={look.contrast}; saturation={look.saturation}; bloom={look.bloomIntensity}/{look.bloomThreshold}\n" +
                $"sun={sun.name}/{lightIntensity}; shadowStrength={sun.shadowStrength}; ambient={RenderSettings.ambientMode}/{sky}/{side}/{ground}; reflection={reflection}\n" +
                $"legacyFog={legacyFog}; managedFog={nativeFog}; background={fog.Background.Density}/{fog.Background.StartDistance}/{fog.Background.EndDistance}\n");

            frames = new();
            (string, Action)[] variants = {
                ("baseline", () => {}),
                ("no-sun", () => sun.intensity = 0),
                ("no-fill", () => { RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = Color.black; RenderSettings.reflectionIntensity = 0; }),
                ("no-managed-fog", () => fog.enabled = false),
                ("no-legacy-fog", () => RenderSettings.fog = false),
                ("no-urp-post", () => data.renderPostProcessing = false),
                ("no-palette", () => pixels.PaletteStrength = 0)
            };
            foreach (var view in new[] { ("road", far.point + Vector3.up * 1.65f, new Vector3(0,3.5f,-5)),
                                         ("lower", lower + room.feet + Vector3.up * 1.5f, lower + room.look) })
            foreach (var (label, change) in variants)
                frames.Add(($"audit-{view.Item1}-{label}", () =>
                {
                    sun.intensity = lightIntensity;
                    RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = side; RenderSettings.ambientGroundColor = ground;
                    RenderSettings.reflectionIntensity = reflection; RenderSettings.fog = legacyFog;
                    fog.enabled = nativeFog; data.renderPostProcessing = true; pixels.PaletteStrength = palette;
                    Aim(view.Item2, view.Item3);
                    change();
                }));
            frames.Add((null, () =>
            {
                pixels.PaletteStrength = palette;
                data.renderPostProcessing = true;
                BuildLab(volume, sun, sky, side, ground, reflection, lightIntensity);
            }));
        }

        static void BuildLab(Volume farmVolume, Light farmSun, Color sky, Color side, Color ground, float reflection, float intensity)
        {
            var farm = SceneManager.GetActiveScene();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            foreach (var component in farmVolume.profile.components) profile.components.Add(Object.Instantiate(component));
            var lab = SceneManager.CreateScene("Lighting study");
            SceneManager.MoveGameObjectToScene(camera.gameObject, lab);
            var skybox = RenderSettings.skybox;
            var sunRotation = farmSun.transform.rotation;
            var sunColor = farmSun.color;
            var shadowStrength = farmSun.shadowStrength;
            foreach (var root in farm.GetRootGameObjects()) root.SetActive(false);
            SceneManager.SetActiveScene(lab);
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            // Keep both fog stacks off in the short lab; measure them independently on the farm.
            RenderSettings.fog = false;
            var volume = new GameObject("Farm grading").AddComponent<Volume>();
            volume.gameObject.layer = farmVolume.gameObject.layer;
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            var sun = new GameObject("Farm directional").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = sunColor; sun.transform.rotation = sunRotation;
            sun.shadows = LightShadows.Soft; RenderSettings.sun = sun;

            var stone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.38f,.36f,.33f) };
            var wood = new Material(stone) { color = new Color(.24f,.19f,.15f) };
            Box("Yard", new Vector3(0,-.15f,-4), new Vector3(24,.3f,14), wood);
            for (int i = 0; i < 3; i++)
                Box("Stone step", new Vector3(0,.09f*(i+1),-.9f+.45f*i), new Vector3(2.8f,.18f*(i+1),.45f), stone);
            Box("Raised floor", new Vector3(0,.37f,3.8f), new Vector3(4,.34f,8.05f), stone);
            Box("Side passage floor", new Vector3(4,.37f,5.65f), new Vector3(4,.34f,3.7f), stone);
            Box("Left wall", new Vector3(-2,1.8f,3.7f), new Vector3(.32f,3.6f,8), wood);
            Box("Right wall", new Vector3(2,1.8f,2.15f), new Vector3(.32f,3.6f,5), wood);
            Box("Far wall", new Vector3(2,1.8f,7.6f), new Vector3(8,3.6f,.32f), wood);
            Box("Roof", new Vector3(0,3.55f,3.65f), new Vector3(4.35f,.35f,8.2f), wood);
            Box("Passage roof", new Vector3(4,3.55f,5.65f), new Vector3(4,.35f,3.75f), wood);
            Box("Passage end", new Vector3(6,1.8f,5.65f), new Vector3(.32f,3.6f,4), wood);
            Box("Passage return", new Vector3(4,1.8f,3.72f), new Vector3(4,3.6f,.32f), wood);
            Box("Lintel", new Vector3(0,3.15f,-.31f), new Vector3(4,.55f,.42f), wood);

            var watcher = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/P54 Watcher.prefab"),
                new Vector3(-.75f,.54f,1.45f), Quaternion.Euler(0,180,0));
            if (!watcher.GetComponentsInChildren<Renderer>().Any()) throw new InvalidOperationException("Watcher did not import.");
            var threshold = Spot("Shielded threshold light", new Vector3(0,2.8f,-.35f), new Vector3(0,0,-.45f), 4, 70, 5);
            var rim = Spot("Corner-side rim", new Vector3(.45f,2.8f,.72f), new Vector3(-.75f,1.42f,1.4f), 3, 49, 4.2f);
            var source = Spot("Hidden work light", new Vector3(4.65f,2.65f,5.9f), new Vector3(4.8f,.55f,5.9f), 3.3f, 55, 4.5f);
            var housing = new Material(wood) { color = new Color(.42f,.28f,.15f) };
            Box("Hidden light housing", source.transform.position + Vector3.up * .2f, new Vector3(.38f,.23f,.38f), housing);
            var lens = new Material(housing);
            lens.EnableKeyword("_EMISSION");
            lens.SetColor("_EmissionColor", new Color(.75f,.39f,.15f));
            Box("Hidden light lens", source.transform.position + Vector3.up * .05f, new Vector3(.28f,.07f,.28f), lens);
            Box("Bench at source", new Vector3(4.8f,.93f,6), new Vector3(1.4f,.15f,.65f), wood);
            Physics.SyncTransforms();
            Route(76);
            if (!Physics.Linecast(camera.transform.position, source.transform.position))
                throw new InvalidOperationException("The reveal source is not occluded on approach.");
            Route(150);
            if (Physics.Linecast(camera.transform.position, source.transform.position))
                throw new InvalidOperationException("The reveal source remains occluded after the turn.");
            var lantern = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Art/LightSources/RingLantern/RingLantern_Fitting.prefab"));
            var lanternLight = lantern.GetComponentInChildren<Light>(true);
            if (!lanternLight) throw new InvalidOperationException("Ring lantern has no light.");
            lantern.transform.SetParent(camera.transform, false);
            lantern.transform.localPosition = new Vector3(.44f,-.57f,.76f);
            lantern.transform.localRotation = Quaternion.identity;
            foreach (var script in lantern.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
            // A Rigidbody can keep its pose in world space while the camera moves.
            foreach (var body in lantern.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);
            var heldLightPosition = camera.transform.InverseTransformPoint(lanternLight.transform.position);
            // The fitting is saved unlit; the lab has no ignition or fuel simulation.
            lanternLight.enabled = true;

            foreach (var candidate in new[] {false,true})
            foreach (var held in new[] {false,true})
            {
                var prefix = (candidate ? "B" : "A") + (held ? "-lantern" : "-empty");
                frames.Add((null, () =>
                {
                    sun.intensity = intensity * (candidate ? .55f : 1);
                    sun.shadowStrength = candidate ? 1 : shadowStrength;
                    RenderSettings.ambientSkyColor = sky * (candidate ? .37f : 1);
                    RenderSettings.ambientEquatorColor = side * (candidate ? .32f : 1);
                    RenderSettings.ambientGroundColor = ground * (candidate ? .32f : 1);
                    RenderSettings.reflectionIntensity = reflection * (candidate ? .25f : 1);
                    threshold.enabled = rim.enabled = candidate;
                    lantern.SetActive(held);
                }));
                // Fixed 8-second route sampled at 20 fps. The route starts outside and ends past the reveal.
                for (int i = 0; i <= 160; i++)
                {
                    var sample = i;
                    frames.Add(($"{prefix}-{sample:D03}", () =>
                    {
                        Route(sample);
                        if (held && (!lanternLight.isActiveAndEnabled ||
                            (camera.transform.InverseTransformPoint(lanternLight.transform.position) - heldLightPosition).sqrMagnitude > .0001f))
                            throw new InvalidOperationException("The light is off or moved relative to the camera.");
                    }));
                }
            }
        }

        static void Route(int frame)
        {
            var eyes = new[] { new Vector3(0,1.65f,-5.2f), new Vector3(0,1.65f,-1.55f),
                new Vector3(0,2.19f,.8f), new Vector3(.15f,2.19f,4.15f), new Vector3(1.85f,2.19f,5.4f), new Vector3(3.15f,2.19f,5.55f) };
            var looks = new[] { new Vector3(0,1.35f,0), new Vector3(-.1f,1.23f,1.4f),
                new Vector3(-.25f,1.43f,3), new Vector3(1.3f,1.48f,5.25f), new Vector3(4.7f,1.35f,5.65f), new Vector3(4.9f,1.91f,5.8f) };
            var t = frame / 32f;
            var i = Mathf.Min(4, Mathf.FloorToInt(t));
            Aim(Vector3.Lerp(eyes[i], eyes[i+1], t-i), Vector3.Lerp(looks[i], looks[i+1], t-i));
        }

        static void Aim(Vector3 eye, Vector3 look) =>
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look-eye));

        static Light Spot(string name, Vector3 position, Vector3 target, float range, float angle, float intensity)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target-position));
            light.type = LightType.Spot; light.range = range; light.spotAngle = angle; light.innerSpotAngle = angle*.55f;
            light.intensity = intensity; light.color = new Color(1,.67f,.40f); light.shadows = LightShadows.Soft;
            return light;
        }

        static void Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.position = position; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Capture(string file)
        {
            var target = pixels.WorldTarget;
            var old = RenderTexture.active;
            var writingSrgb = GL.sRGBWrite;
            var srgb = RenderTexture.GetTemporary(target.width, target.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(target, srgb);
                RenderTexture.active = srgb;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Output,file+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = old;
                GL.sRGBWrite = writingSrgb;
                RenderTexture.ReleaseTemporary(srgb);
                Object.Destroy(image);
            }
        }
    }
}
