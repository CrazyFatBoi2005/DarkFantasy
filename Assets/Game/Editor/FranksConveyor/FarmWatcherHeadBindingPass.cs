using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using DarkFantasy.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FarmWatcherHeadBindingPass
    {
        public const string PrefabPath = "Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab";
        private const string Output = "output/farm-watcher-head-binding";
        private static IEnumerator<object> proof;
        private static double proofDeadline;

        static FarmWatcherHeadBindingPass() => EditorApplication.update += Poll;

        [MenuItem("Dark Fantasy/Franks Conveyor/Connect approved Watcher head binding")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use saved FranksConveyor in stable Edit Mode.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Save the active FranksConveyor scene first.");
            RequireResources();
            var player=FindPlayer(scene);
            var localSkull=FindSkull(player);
            var initialMatrix=player.transform.localToWorldMatrix;
            var localSkullMatrix=localSkull.transform.localToWorldMatrix;
            int bodies=player.GetComponentsInChildren<SkeletonBody>(true).Length;
            int worlds=scene.GetRootGameObjects().Sum(root=>root.GetComponentsInChildren<SkeletonWorld>(true).Length);
            Directory.CreateDirectory(Output);
            string run=Output+"/before-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            Directory.CreateDirectory(run);
            File.Copy(scene.path,run+"/FranksConveyor.unity");
            File.Copy(PrefabPath,run+"/FranksFarm_WatcherPlayer.prefab");
            File.Copy(PrefabPath+".meta",run+"/FranksFarm_WatcherPlayer.prefab.meta");
            string guid=AssetDatabase.AssetPathToGUID(PrefabPath);

            var prefab=PrefabUtility.LoadPrefabContents(PrefabPath);
            bool editedPrefab=false;
            try
            {
                var skull=FindSkull(prefab);
                if(!skull.TryGetComponent<NecromancerHeadVfx>(out _))
                {
                    skull.gameObject.AddComponent<NecromancerHeadVfx>();
                    if(!PrefabUtility.SaveAsPrefabAsset(prefab,PrefabPath))
                        throw new IOException("Could not save the Watcher farm prefab.");
                    editedPrefab=true;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            // A scene skull that has been replaced as an override may not inherit the prefab component.
            var resolvedPlayer=FindPlayer(scene);
            var resolvedSkull=FindSkull(resolvedPlayer);
            bool fallback=false;
            if(!resolvedSkull.TryGetComponent<NecromancerHeadVfx>(out _))
            {
                if(PrefabUtility.GetCorrespondingObjectFromSource(resolvedSkull.gameObject) &&
                    !PrefabUtility.IsAddedGameObjectOverride(resolvedSkull.gameObject))
                    throw new InvalidOperationException("The authored farm skull did not inherit the prefab change. Inspect its override before adding another VFX.");
                Undo.AddComponent<NecromancerHeadVfx>(resolvedSkull.gameObject);
                fallback=true;
                EditorSceneManager.MarkSceneDirty(scene);
            }

            if(AssetDatabase.AssetPathToGUID(PrefabPath)!=guid ||
                !resolvedPlayer.transform.localToWorldMatrix.Equals(initialMatrix) ||
                !resolvedSkull.transform.localToWorldMatrix.Equals(localSkullMatrix) ||
                resolvedPlayer.GetComponentsInChildren<SkeletonBody>(true).Length!=bodies ||
                scene.GetRootGameObjects().Sum(root=>root.GetComponentsInChildren<SkeletonWorld>(true).Length)!=worlds ||
                resolvedPlayer.GetComponentsInChildren<NecromancerHeadVfx>(true).Length!=1)
                throw new InvalidOperationException("Player/VFX prefab validation failed; inspect backup "+run);

            if(scene.isDirty && !EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the existing farm scene.");
            File.WriteAllText(Output+"/install.txt",$"Prefab: {PrefabPath} ({guid}); saved addition={editedPrefab}.\n"+
                $"Scene player={resolvedPlayer.name}; skull={resolvedSkull.name}; one VFX; inherited={!fallback}.\n"+
                $"Existing local SkeletonBody count={bodies}; scene SkeletonWorld count={worlds}; original poses unchanged.\n"+
                $"Backup: {run}. No networking prefab, player model, palette or Skeleton system changes.\n");
            Debug.Log("[DarkFantasy] Connected approved Watcher head binding; see "+Output+"/install.txt.");
        }

        private static GameObject FindPlayer(Scene scene) => scene.GetRootGameObjects().Single(go=>
            go.name=="Player" && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)==PrefabPath);

        private static WatcherFloatingSkull FindSkull(GameObject player)
        {
            var skull=player.GetComponentsInChildren<WatcherFloatingSkull>(true).Single();
            if(!skull.SkullRenderer || !skull.GetComponentsInChildren<Animator>(true).Any(a=>a.isHuman))
                throw new InvalidOperationException("Expected authored Watcher skull renderer and humanoid Animator.");
            return skull;
        }

        private static void RequireResources()
        {
            foreach (string path in new[]{"VFX/NecromancerHead","VFX/HeadBindingThreads"})
            {
                var material=Resources.Load<Material>(path);
                if(!material || !material.shader || ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Missing or invalid head binding resource "+path);
            }
        }

        private static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            try
            {
                if(proof!=null)
                {
                    if(!EditorApplication.isPlaying || EditorApplication.timeSinceStartup>proofDeadline)
                        throw new InvalidOperationException("Head binding proof interrupted.");
                    if(!proof.MoveNext()){proof.Dispose();proof=null;}
                    return;
                }
                if(!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    if(Consume("apply")){Apply();return;}
                    if(Consume("tests")){RunEditTests();return;}
                    if(Consume("open-lab")){OpenProofScene("Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity");return;}
                    if(Consume("open-farm")){OpenProofScene(FranksConveyorBuilder.ScenePath);return;}
                    if(Consume("play-proof"))
                    {
                        var active=SceneManager.GetActiveScene();
                        if(active.isDirty||(active.path!=FranksConveyorBuilder.ScenePath&&active.name!="SkeletonAssemblyLab"))
                            throw new InvalidOperationException("Use a clean farm or skeleton lab scene.");
                        EditorApplication.isPlaying=true;
                        return;
                    }
                }
                if(!EditorApplication.isPlaying)return;
                if(Consume("farm-proof"))
                {
                    if(SceneManager.GetActiveScene().path!=FranksConveyorBuilder.ScenePath)
                        throw new InvalidOperationException("Run farm proof inside FranksConveyor Play Mode.");
                    RequireResources();
                    var player=SceneManager.GetActiveScene().GetRootGameObjects().Single(go=>go.name=="Player");
                    var skull=FindSkull(player);
                    var fx=VerifyAttached(skull);
                    bool assembly=skull.GetComponentInParent<SkeletonBody>();
                    File.WriteAllText(Output+"/farm-proof.txt","PASS: actual farm prefab instance has one initialized VFX, one volume/threads root, attached visibility, disable/enable without duplicates. "+
                        (assembly?"An existing SkeletonBody is available.":"No SkeletonBody on farm player; detach/return requires separate SkeletonAssemblyLab proof.")+"\n");
                    return;
                }
                if(Consume("lab-proof"))
                {
                    if(SceneManager.GetActiveScene().name!="SkeletonAssemblyLab")
                        throw new InvalidOperationException("Run detach proof inside the existing SkeletonAssemblyLab Play Mode.");
                    proof=DetachProof().GetEnumerator();
                    proofDeadline=EditorApplication.timeSinceStartup+15;
                }
            }
            catch(Exception error)
            {
                proof?.Dispose(); proof=null;
                Directory.CreateDirectory(Output);
                File.AppendAllText(Output+"/error.txt",DateTime.UtcNow.ToString("O")+" "+error+"\n");
                Debug.LogException(error);
            }
        }

        private static NecromancerHeadVfx VerifyAttached(WatcherFloatingSkull skull)
        {
            var fx=skull.GetComponents<NecromancerHeadVfx>().Single();
            fx.Evaluate();
            Require(fx.IsVisible && fx.Phase==HeadBindingPhase.Attached,"Attached binding invisible.");
            int Count(string name)=>skull.transform.Cast<Transform>().Count(t=>t.name==name);
            Require(Count("Necromancer threads")==1 && Count("Necromancer head binding")==1,"Duplicate or missing generated effects.");
            try { fx.enabled=false; Require(!fx.IsVisible,"Disable left visible effects."); }
            finally { fx.enabled=true; }
            fx.Evaluate();
            Require(fx.IsVisible && Count("Necromancer threads")==1 && Count("Necromancer head binding")==1,
                "Re-enable did not restore the same single effect.");
            return fx;
        }

        private static IEnumerable<object> DetachProof()
        {
            RequireResources();
            foreach(var tick in WaitFrames(5))yield return tick;
            var body=Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None).Single(b=>b.BodyId==1);
            var world=body.World;
            if(!world)
            {
                world=Object.FindObjectsByType<SkeletonWorld>(FindObjectsSortMode.None).Single();
                Require(!world.Online,"Refusing to register a body in a network session.");
                world.Register(body);
            }
            Require(world && !world.Online && body.World==world,"Expected existing offline SkeletonWorld registered for body 1.");
            var labSkull=body.GetComponentsInChildren<WatcherFloatingSkull>(true).Single();
            var fx=VerifyAttached(labSkull);
            SkeletonPartView head=null;
            bool originalKinematic=false;
            try
            {
                Require(world.Detach(body.BodyId,SkeletonSlot.Skull),"Real detach rejected.");
                head=world.Part(body.BodyId*3);
                Require(head && head.PhysicsBody,"Detached skull unavailable.");
                originalKinematic=head.PhysicsBody.isKinematic;
                fx.Evaluate();
                Require(fx.IsVisible && fx.Phase==HeadBindingPhase.Reaching,"First detached frame lost binding.");
                head.PhysicsBody.isKinematic=true;
                head.transform.position=body.transform.position+Vector3.right*4+Vector3.up;
                Physics.SyncTransforms();
                foreach(var tick in WaitFrames(4))yield return tick;
                fx.Evaluate();
                Require(fx.IsVisible && fx.Scatter>.9f,"Far skull lost connection or remained too concentrated.");
                head.transform.position=body.Socket(SkeletonSlot.Skull).position+Vector3.right*.4f;
                Physics.SyncTransforms();
                foreach(var tick in WaitFrames(4))yield return tick;
                fx.Evaluate();
                Require(fx.IsVisible && fx.Scatter<.2f,"Returning skull did not regain clarity.");
                world.Request(body.BodyId,head.Id,head.Revision,body.BodyId,3);
                foreach(var tick in WaitFrames(4))yield return tick;
                fx.Evaluate();
                Require(body.HasHead && fx.IsVisible && fx.Phase==HeadBindingPhase.Attached,"Assembly did not reconnect: "+world.LastRejection);
                File.WriteAllText(Output+"/lab-proof.txt","PASS: attached, real detach and immediate continuity, far dispersion, near clarity, actual self-assembly, disable/enable without duplicates. Existing offline SkeletonAssemblyLab; no transport test.\n");
            }
            finally
            {
                if(head && !body.HasHead)
                {
                    head.transform.position=body.Socket(SkeletonSlot.Skull).position+Vector3.right*.4f;
                    head.PhysicsBody.isKinematic=originalKinematic;
                    Physics.SyncTransforms();
                    world.Request(body.BodyId,head.Id,head.Revision,body.BodyId,3);
                }
            }
        }

        private static IEnumerable<object> WaitFrames(int count)
        {
            int until=Time.frameCount+count;
            while(Time.frameCount<until)yield return null;
        }

        private static void OpenProofScene(string path)
        {
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Preserve dirty scenes before switching for proof.");
            EditorSceneManager.OpenScene(path);
            File.WriteAllText(Output+"/open.txt",path+" "+DateTime.UtcNow.ToString("O")+"\n");
        }

        private static TestRunnerApi editTestRunner;
        private static void RunEditTests()
        {
            editTestRunner=ScriptableObject.CreateInstance<TestRunnerApi>();
            editTestRunner.RegisterCallbacks(new EditResults());
            editTestRunner.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{
                "DarkFantasy.EditorTests.HeadBindingThreadTests","DarkFantasy.EditorTests.HeadBindingDepthTests"}}));
        }

        private sealed class EditResults : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) {}
            public void TestStarted(ITestAdaptor test) {}
            public void TestFinished(ITestResultAdaptor result) {}
            public void RunFinished(ITestResultAdaptor result)
            {
                File.WriteAllText(Output+"/edit-tests.txt",
                    $"Passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount} duration={result.Duration:F2}s\n");
                TestRunnerApi.SaveResultToFile(result,Output+"/edit-tests.xml");
                if(editTestRunner)Object.DestroyImmediate(editTestRunner);
                editTestRunner=null;
            }
        }

        private static bool Consume(string command)
        {
            string path=Output+"/"+command+".request";
            if(!File.Exists(path))return false;
            File.Delete(path);
            return true;
        }

        private static void Require(bool result,string message)
        { if(!result)throw new InvalidOperationException(message); }
    }
}
