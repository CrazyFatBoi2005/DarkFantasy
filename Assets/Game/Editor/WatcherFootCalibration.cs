using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class WatcherFootCalibration
    {
        [MenuItem("Dark Fantasy/Watcher/Calibrate Sole Contacts")]
        public static void Calibrate()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play Mode before calibrating.");
            var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx");
            var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
            var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
            var vertices=skin.sharedMesh.vertices;var weights=skin.sharedMesh.boneWeights;
            var mappings=anatomy.Bones.Select(b=>b.Copy()).ToList();
            foreach(var role in new[]{BoneRole.LeftFoot,BoneRole.RightFoot})
            {
                string side=role==BoneRole.LeftFoot?"Left":"Right";
                var selected=new HashSet<int>();
                for(int i=0;i<skin.bones.Length;i++)
                    if(skin.bones[i].name.Contains(side+"Foot")||skin.bones[i].name.Contains(side+"Toe")) selected.Add(i);
                int count=0;var bounds=new Bounds();
                for(int i=0;i<vertices.Length;i++)
                {
                    var w=weights[i];
                    float weight=(selected.Contains(w.boneIndex0)?w.weight0:0)+(selected.Contains(w.boneIndex1)?w.weight1:0)
                        +(selected.Contains(w.boneIndex2)?w.weight2:0)+(selected.Contains(w.boneIndex3)?w.weight3:0);
                    if(weight<.5f)continue;
                    var point=model.transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
                    if(count++==0)bounds=new Bounds(point,Vector3.zero);else bounds.Encapsulate(point);
                }
                if(count<10)throw new InvalidOperationException("Insufficient foot vertices: "+side);
                int index=mappings.FindIndex(b=>b.Role==role);
                var mapping=mappings[index];var joint=model.transform.Find(mapping.Path);
                Vector3 Local(Vector3 p)=>joint.InverseTransformPoint(model.transform.TransformPoint(p));
                var center=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                var heel=new Vector3(center.x,center.y,bounds.min.z);
                var toe=new Vector3(center.x,center.y,bounds.max.z);
                var inner=new Vector3(side=="Left"?bounds.max.x:bounds.min.x,center.y,center.z);
                var outer=new Vector3(side=="Left"?bounds.min.x:bounds.max.x,center.y,center.z);
                mappings[index]=mapping.WithSupportOffset(Local(center)).WithSolePoints(new[]{Local(heel),Local(toe),Local(inner),Local(outer)});
            }
            Undo.RecordObject(anatomy,"Calibrate Watcher soles");
            anatomy.Configure(mappings,AssetDatabase.GetAssetDependencyHash("Assets/Game/Art/Watcher/WatcherPlayer.fbx").ToString(),
                "Watcher: mesh-weighted sole bounds and ground contacts");
            EditorUtility.SetDirty(anatomy);AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Calibrated 2 Watcher soles from skinned mesh vertices.");
        }
    }
}
