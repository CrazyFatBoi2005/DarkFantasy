using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Wardrobe;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class SkinnedWardrobeTests
    {
        readonly List<Object> trash=new();
        GameObject Obj(string name) { var g=new GameObject(name);trash.Add(g);return g; }
        Transform Base(Vector3 position)
        {
            var root=Obj("Base").transform;root.position=position;root.localScale=Vector3.one*2;
            var hips=new GameObject("Hips").transform;hips.SetParent(root,false);
            var arm=new GameObject("Arm").transform;arm.SetParent(hips,false);arm.localPosition=Vector3.right*.5f;
            return root;
        }
        WardrobeItem Garment(Transform model)
        {
            var hips=model.Find("Hips");var arm=hips.Find("Arm");
            var m=new Mesh();trash.Add(m);m.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up*.5f};
            m.triangles=new[]{0,1,2};m.boneWeights=new[]{new BoneWeight{boneIndex0=0,weight0=1},new BoneWeight{boneIndex0=1,weight0=1},new BoneWeight{boneIndex0=0,weight0=.5f,boneIndex1=1,weight1=.5f}};
            m.bindposes=new[]{hips.worldToLocalMatrix*model.localToWorldMatrix,arm.worldToLocalMatrix*model.localToWorldMatrix};m.RecalculateBounds();m.RecalculateNormals();
            var prefab=Obj("Garment prefab");var smr=prefab.AddComponent<SkinnedMeshRenderer>();smr.sharedMesh=m;
            var binding=prefab.AddComponent<SkinnedWardrobeBinding>();binding.Renderer=smr;binding.BoneNames=new[]{"Hips","Arm"};binding.RootBoneName="Hips";
            var item=ScriptableObject.CreateInstance<WardrobeItem>();trash.Add(item);item.SlotId="torso";item.Prefab=prefab;item.AttachmentMode=WardrobeAttachmentMode.Skinned;return item;
        }
        CharacterWardrobe Wardrobe(Transform root) { var w=Obj("Wardrobe").AddComponent<CharacterWardrobe>();w.ModelRoot=root;return w; }
        [TearDown] public void Clean() { for(int i=trash.Count-1;i>=0;i--)if(trash[i]!=null)Object.DestroyImmediate(trash[i]);trash.Clear(); }
        [Test] public void WeightedVerticesFollowBonesWithoutDoubleTransformOnScaledBase()
        {
            var root=Base(new Vector3(4,2,-3));var item=Garment(root);var w=Wardrobe(root);
            Assert.That(w.Equip(item),Is.True,w.LastError);
            var smr=w.GetEquippedInstance("torso").GetComponentInChildren<SkinnedMeshRenderer>();
            var before=item.Prefab.GetComponent<SkinnedMeshRenderer>().sharedMesh.bindposes;
            root.Find("Hips/Arm").localRotation=Quaternion.Euler(0,0,75);
            var baked=new Mesh();trash.Add(baked);smr.BakeMesh(baked,true);
            var expected=smr.bones[1].localToWorldMatrix*before[1]*new Vector4(1,0,0,1);
            var actualTrue=smr.transform.TransformPoint(baked.vertices[1]);
            Assert.That(Vector3.Distance(actualTrue,new Vector3(expected.x,expected.y,expected.z)),Is.LessThan(.001f),$"actual={actualTrue} expected={expected} scale={smr.transform.lossyScale}");
            Assert.That(smr.sharedMesh,Is.SameAs(item.Prefab.GetComponent<SkinnedMeshRenderer>().sharedMesh));
            Assert.That(smr.sharedMesh.bindposes,Is.EqualTo(before));
            Assert.That(smr.bones[1],Is.SameAs(root.Find("Hips/Arm")));
        }
        [Test] public void MissingBoneFailsWithoutReplacingExistingShirt()
        {
            var root=Base(Vector3.zero);var w=Wardrobe(root);var valid=Garment(root);Assert.That(w.Equip(valid),Is.True);
            var old=w.GetEquippedInstance("torso");var invalid=Garment(root);invalid.Prefab.GetComponent<SkinnedWardrobeBinding>().BoneNames[1]="Missing";
            Assert.That(w.Equip(invalid),Is.False);Assert.That(w.GetEquippedInstance("torso"),Is.SameAs(old));
        }
        [Test] public void DuplicateRequiredBoneRejectsAmbiguousSkeleton()
        {
            var root=Base(Vector3.zero);var item=Garment(root);var duplicate=new GameObject("Arm");duplicate.transform.SetParent(root,false);
            Assert.That(Wardrobe(root).Equip(item),Is.False);
        }
        [Test] public void RebindUsesNewSkeletonAndMissingBoneRollsBack()
        {
            var a=Base(Vector3.zero);var w=Wardrobe(a);Assert.That(w.Equip(Garment(a)),Is.True);
            var b=Base(new Vector3(5,1,2));Assert.That(w.Rebind(b),Is.True,w.LastError);
            var instance=w.GetEquippedInstance("torso");Assert.That(instance.GetComponent<SkinnedMeshRenderer>().bones[1],Is.SameAs(b.Find("Hips/Arm")));
            var bad=Base(Vector3.zero);Object.DestroyImmediate(bad.Find("Hips/Arm").gameObject);
            Assert.That(w.Rebind(bad),Is.False);Assert.That(w.GetEquippedInstance("torso"),Is.SameAs(instance));
        }
        [UnityTest] public IEnumerator ActualShirtFollowsWalkingAndPhysicalRagdoll()
        {
            var scene=EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach(var r in scene.GetRootGameObjects())if(r.name=="VoiceChat")r.SetActive(false);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Shirt flat test floor";
            floor.transform.position=new Vector3(200,-.1f,200);floor.transform.localScale=new Vector3(30,.2f,30);
            GameObject.Find("Player").transform.position=new Vector3(200,.02f,200);
            yield return new EnterPlayMode();if(!Application.isPlaying)yield return new EnterPlayMode();
            float priorDelta=Time.captureDeltaTime;Time.captureDeltaTime=1f/60f;
            var player=GameObject.Find("Player");var animator=player.GetComponentInChildren<Animator>();
            var body=player.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="ZombieBody");
            var w=player.GetComponent<CharacterWardrobe>() ?? player.AddComponent<CharacterWardrobe>();w.ModelRoot=animator.transform;
            var item=AssetDatabase.LoadAssetAtPath<WardrobeItem>("Assets/Game/Art/WardrobeDemo/Shirt/TestShirt.asset");
            bool equipped=w.Equip(item);Assert.That(equipped,Is.True,w.LastError);
            var shirt=w.GetEquippedInstance("torso").GetComponentInChildren<SkinnedMeshRenderer>();
            var driver=player.GetComponent<PlayerZombieMover>();driver.Autopilot=true;driver.AutoMove=Vector2.up;
            var start=player.transform.position;float maxError=0;bool finite=true;
            var baked=new Mesh();
            var baseline=new Vector3[shirt.sharedMesh.vertexCount];
            shirt.BakeMesh(baked,true);System.Array.Copy(baked.vertices,baseline,baseline.Length);
            float maxMotion=0;float until=Time.time+1.5f;
            while(Time.time<until)
            {
                yield return null;maxError=Mathf.Max(maxError,FollowError(shirt,body,baked));
                var vertices=baked.vertices;
                for(int i=0;i<vertices.Length;i++)maxMotion=Mathf.Max(maxMotion,Vector3.Distance(vertices[i],baseline[i]));
                finite &= !float.IsNaN(shirt.bounds.center.sqrMagnitude) && shirt.bounds.size.magnitude<6f;
            }
            float travel=Vector3.Distance(start,player.transform.position);driver.AutoMove=Vector2.zero;
            Capture(shirt,"walking");
            var ragdoll=player.GetComponent<ZombieRagdoll>();bool knocked=ragdoll.KnockDown(Vector3.forward*3f,.7f);
            until=Time.time+6;bool sawDead=false;bool captured=false;
            while(ragdoll.Dead && Time.time<until)
            {
                sawDead=true;yield return null;maxError=Mathf.Max(maxError,FollowError(shirt,body,baked));
                finite &= !float.IsNaN(shirt.bounds.center.sqrMagnitude) && shirt.bounds.size.magnitude<6f;
                if(!captured && Time.time>until-5.7f){Capture(shirt,"falling");captured=true;}
            }
            bool recovered=!ragdoll.Dead;
            bool shared=shirt.bones.All(b=>body.bones.Contains(b));
            System.IO.Directory.CreateDirectory("output/skinned-wardrobe");
            var report=$"equipped={equipped} rootTravel={travel} localVertexMotion={maxMotion} bodySkinFollowErrorMeters={maxError} knocked={knocked} sawRagdoll={sawDead} recovered={recovered} finite={finite} sharedBones={shared}";
            System.IO.File.WriteAllText("output/skinned-wardrobe/physical-validation.txt",report);
            Object.Destroy(baked);Time.captureDeltaTime=priorDelta;
            yield return new ExitPlayMode();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(travel,Is.GreaterThan(.2f),report);Assert.That(maxMotion,Is.GreaterThan(.0001f),report);
            Assert.That(maxError,Is.LessThan(.002f),report);Assert.That(knocked && sawDead && recovered && finite && shared,Is.True,report);
        }
        static float FollowError(SkinnedMeshRenderer shirt,SkinnedMeshRenderer body,Mesh baked)
        {
            shirt.BakeMesh(baked,true);var actual=baked.vertices;var source=shirt.sharedMesh.vertices;
            var weights=shirt.sharedMesh.boneWeights;var poses=body.sharedMesh.bindposes;
            var binding=shirt.GetComponent<SkinnedWardrobeBinding>();float error=0;
            for(int i=0;i<source.Length;i++)
            {
                var w=weights[i];Vector3 p=Vector3.zero;
                int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] ws={w.weight0,w.weight1,w.weight2,w.weight3};
                for(int j=0;j<4;j++)if(ws[j]>0)
                {
                    int id=System.Array.FindIndex(body.bones,b=>b.name==binding.BoneNames[ids[j]]);
                    p+=(body.bones[id].localToWorldMatrix*poses[id]).MultiplyPoint3x4(source[i])*ws[j];
                }
                error=Mathf.Max(error,Vector3.Distance(p,shirt.transform.TransformPoint(actual[i])));
            }
            return error;
        }
        static void Capture(SkinnedMeshRenderer shirt,string label)
        {
            var g=new GameObject("Shirt validation camera");var c=g.AddComponent<Camera>();c.orthographic=true;c.orthographicSize=1.1f;
            var center=shirt.bounds.center;c.transform.position=center+new Vector3(2,.3f,4);c.transform.LookAt(center);
            var lightGo=new GameObject("Shirt validation light");var light=lightGo.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.5f;lightGo.transform.rotation=Quaternion.Euler(35,-30,0);
            var rt=new RenderTexture(800,800,24);var texture=new Texture2D(800,800,TextureFormat.RGB24,false);var previous=RenderTexture.active;
            try { c.targetTexture=rt;c.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,800,800),0,0);texture.Apply();System.IO.Directory.CreateDirectory("output/skinned-wardrobe");System.IO.File.WriteAllBytes("output/skinned-wardrobe/"+label+".png",texture.EncodeToPNG()); }
            finally {RenderTexture.active=previous;c.targetTexture=null;Object.Destroy(texture);Object.Destroy(rt);Object.Destroy(g);Object.Destroy(lightGo);}
        }
    }
}
