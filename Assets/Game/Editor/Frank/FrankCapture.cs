using System.IO;
using DarkFantasy.Frank;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Contact sheets of Frank's poses for review, without Play Mode: eight poses of the calm walk and eight of the hunt,
    /// side view, plus the idle and the listening tilt from the front. Output: output/frank-character/.
    /// Batch: -executeMethod DarkFantasy.EditorTools.FrankCapture.CaptureAll
    /// </summary>
    public static class FrankCapture
    {
        public const string Folder = "output/frank-character";
        private const int Tile = 300, TileH = 420;

        [MenuItem("Dark Fantasy/Frank/Capture Frank Poses")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 2.2f; light.transform.rotation = Quaternion.Euler(35f, 60f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.6f, .6f, .65f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var frank = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath));
            var animator = frank.GetComponentInChildren<Animator>();
            // Without a running frame loop the skin is not re-deformed before a manual Render; force it per render.
            foreach (var skin in frank.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            var character = frank.GetComponentInChildren<FrankCharacter>();
            var talk = frank.GetComponentInChildren<FrankDialogueHead>();
            var cam = new GameObject("Capture camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.16f, .16f, .18f);
            cam.fieldOfView = 30f;

            var sheet = new Texture2D(Tile * 8, TileH * 2, TextureFormat.RGB24, false);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 8; i++)
                {
                    Pose(animator, FrankCharacter.WalkState, i / 8f);
                    character.PreviewArmSpread(row);
                    if (row == 1) character.PreviewHuntPose(1f, 0f);
                    Side(cam);
                    Blit(cam, sheet, i * Tile, (1 - row) * TileH);
                }
            Save(sheet, "walk-calm-top-hunt-bottom.png");

            // Plain clip (top) against the swagger layer (bottom), side and front, one stride.
            foreach (var (view, file) in new[] { (0, "swagger-side-plain-top-swagger-bottom.png"), (1, "swagger-front-plain-top-swagger-bottom.png") })
            {
                var sw = new Texture2D(Tile * 8, TileH * 2, TextureFormat.RGB24, false);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 8; i++)
                    {
                        Pose(animator, FrankCharacter.WalkState, i / 8f);
                        character.PreviewArmSpread(0f);
                        if (row == 1) character.PreviewSwagger(i % 4 == 0 ? 1f : i % 4 == 1 ? .4f : 0f);
                        if (view == 0) Side(cam); else Front(cam);
                        Blit(cam, sw, i * Tile, (1 - row) * TileH);
                    }
                Save(sw, file);
            }

            var front = new Texture2D(Tile * 3, TileH, TextureFormat.RGB24, false);
            Pose(animator, FrankCharacter.IdleState, .3f); character.PreviewArmSpread(0f); Front(cam); Blit(cam, front, 0, 0);
            Pose(animator, FrankCharacter.WalkState, .25f); character.PreviewArmSpread(0f); Front(cam); Blit(cam, front, Tile, 0);
            Pose(animator, FrankCharacter.WalkState, .25f); character.PreviewArmSpread(1f); character.PreviewHuntPose(1f, .85f); Front(cam); Blit(cam, front, Tile * 2, 0);
            Save(front, "idle-walk-hunt-front.png");

            var close = new Texture2D(Tile * 3, TileH, TextureFormat.RGB24, false);
            foreach (var (tilt, slot) in new[] { (-16f, 0), (0f, 1), (16f, 2) })
            {
                Pose(animator, FrankCharacter.IdleState, .3f); talk.PreviewTilt(tilt);
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                cam.transform.position = head.position + new Vector3(0f, .15f, 2.2f);
                cam.transform.rotation = Quaternion.LookRotation(Vector3.back);
                Blit(cam, close, slot * Tile, 0);
            }
            Save(close, "talk-tilt-closeup-left-none-right.png");
            Debug.Log("[Frank capture] written to " + Folder);
        }

        [MenuItem("Dark Fantasy/Frank/Capture Frank On The Farm")]
        public static void CaptureFarm()
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(FrankCharacterBuilder.FarmScenePath, OpenSceneMode.Single);
            var character = Object.FindFirstObjectByType<FrankCharacter>(FindObjectsInactive.Include);
            var animator = character.GetComponent<Animator>();
            foreach (var skin in character.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            Pose(animator, FrankCharacter.IdleState, .3f);
            var cam = new GameObject("Capture camera").AddComponent<Camera>();
            cam.fieldOfView = 50f;
            var t = character.transform;
            float distance = 4.5f;
            if (Physics.Raycast(t.position + Vector3.up * 1.4f, t.forward, out var wall, 4.5f, ~0, QueryTriggerInteraction.Ignore)) distance = Mathf.Max(1.4f, wall.distance - .3f);
            cam.transform.position = t.position + t.forward * distance + Vector3.up * 1.5f;
            var lamp = new GameObject("Capture lamp").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 8f; lamp.intensity = 4f;
            lamp.transform.position = cam.transform.position + Vector3.up * .5f;
            Physics.SyncTransforms();
            Physics.Raycast(t.position + Vector3.up, Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore);
            Debug.Log($"[Frank capture] frank y={t.position.y:0.00} floor y={floor.point.y:0.00} ({floor.collider?.name}) proxy={t.parent?.name} camera distance={distance:0.00}");
            cam.transform.rotation = Quaternion.LookRotation(t.position + Vector3.up * 1.2f - cam.transform.position);
            var shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); RenderTexture.active = null; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            Save(shot, "farm-porch.png");
        }

        private static void Pose(Animator animator, string state, float normalized)
        {
            animator.Rebind();
            animator.Play(state, 0, normalized);
            animator.Update(0f);
        }

        private static void Side(Camera cam) => Aim(cam, Vector3.right);
        private static void Front(Camera cam) => Aim(cam, Vector3.forward);

        // Frames the body from its real rendered bounds, so a wrong height shows up as a wrong place on the floor line, not as a cut-off image.
        private static void Aim(Camera cam, Vector3 side)
        {
            const float centre = 1.15f;
            cam.transform.position = new Vector3(0f, centre, 0f) + side * 6.8f;
            cam.transform.rotation = Quaternion.LookRotation(-side);
        }

        private static void Blit(Camera cam, Texture2D sheet, int x, int y)
        {
            var rt = RenderTexture.GetTemporary(Tile, TileH, 24);
            cam.targetTexture = rt; cam.aspect = (float)Tile / TileH; cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, Tile, TileH), x, y);
            RenderTexture.active = null; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
        }

        private static void Save(Texture2D tex, string name)
        {
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name), tex.EncodeToPNG());
        }
    }
}
