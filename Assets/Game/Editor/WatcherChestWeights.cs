using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    // Keep the source FBX intact. Every reimport reproduces the same targeted correction.
    public sealed class WatcherChestWeights : AssetPostprocessor
    {
        public override uint GetVersion() => 1;
        private void OnPostprocessModel(GameObject root)
        {
            if (assetPath != "Assets/Game/Art/Watcher/WatcherPlayer.fbx") return;
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.name != "Watcher_RiggedBody") continue;
                var names = Array.ConvertAll(skin.bones, b => b.name);
                int spine = Array.FindIndex(names, n => n.EndsWith(":Spine2") || n == "Spine2");
                if (spine < 0) continue;
                var mesh = skin.sharedMesh;
                var weights = mesh.boneWeights;
                var torso = FindTorsoVertices(mesh.vertices, mesh.triangles, weights, names);
                int changed = 0;
                for (int i = 0; i < weights.Length; i++)
                {
                    if (!torso[i]) continue;
                    var fixedWeight = RemoveArmInfluence(weights[i], names, spine);
                    if (!weights[i].Equals(fixedWeight)) { weights[i] = fixedWeight; changed++; }
                }
                mesh.boneWeights = weights;
                Debug.Log($"[DarkFantasy] Watcher chest weights: corrected {changed} torso vertices; disconnected arms untouched.");
            }
        }
        private static bool Arm(string name) => name.Contains("Shoulder") || name.Contains("Arm") || name.Contains("Hand");
        private static bool Torso(string name) => name.Contains("Spine") || name.EndsWith("Hips") || name.EndsWith("Neck");
        public static BoneWeight RemoveArmInfluence(BoneWeight source, string[] names, int fallbackSpine)
        {
            int[] indices = { source.boneIndex0, source.boneIndex1, source.boneIndex2, source.boneIndex3 };
            float[] weights = { source.weight0, source.weight1, source.weight2, source.weight3 };
            float removed = 0, torsoWeight = 0;
            var kept = new Dictionary<int, float>();
            for (int i = 0; i < 4; i++)
            {
                if (weights[i] <= 0) continue;
                int b = indices[i];
                if (Arm(names[b])) { removed += weights[i]; continue; }
                kept[b] = kept.TryGetValue(b, out float old) ? old + weights[i] : weights[i];
                if (Torso(names[b])) torsoWeight += weights[i];
            }
            if (removed <= 0) return source;
            if (torsoWeight > .000001f)
            {
                foreach (int b in kept.Keys.ToArray())
                    if (Torso(names[b])) kept[b] += removed * kept[b] / torsoWeight;
            }
            else kept[fallbackSpine] = kept.TryGetValue(fallbackSpine, out float old) ? old + removed : removed;
            var sorted = kept.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).ToArray();
            var result = new BoneWeight();
            for (int i = 0; i < sorted.Length; i++)
            {
                int b = sorted[i].Key; float w = sorted[i].Value;
                switch (i)
                {
                    case 0: result.boneIndex0=b;result.weight0=w;break;
                    case 1: result.boneIndex1=b;result.weight1=w;break;
                    case 2: result.boneIndex2=b;result.weight2=w;break;
                    case 3: result.boneIndex3=b;result.weight3=w;break;
                }
            }
            return result;
        }
        public static bool[] FindTorsoVertices(Vector3[] vertices, int[] triangles, BoneWeight[] weights, string[] names)
        {
            var parents = new int[vertices.Length];
            var seams = new Dictionary<Vector3Int,int>();
            for (int i=0;i<parents.Length;i++) parents[i]=i;
            // Imported UV/normal seams duplicate vertices. Weld only for connectivity,
            // at FBX mesh units; neither geometry nor actual skin vertices are merged.
            for (int i=0;i<vertices.Length;i++)
            {
                var v=vertices[i]; var key=new Vector3Int(Mathf.RoundToInt(v.x*10000000),Mathf.RoundToInt(v.y*10000000),Mathf.RoundToInt(v.z*10000000));
                if (seams.TryGetValue(key,out int other)) Join(parents,i,other); else seams[key]=i;
            }
            for(int i=0;i<triangles.Length;i+=3)
            { Join(parents,triangles[i],triangles[i+1]); Join(parents,triangles[i],triangles[i+2]); }
            var scores=new Dictionary<int,float>();
            for(int i=0;i<weights.Length;i++)
            {
                var w=weights[i];int group=Find(parents,i);
                float score=(Torso(names[w.boneIndex0])?w.weight0:0)+(Torso(names[w.boneIndex1])?w.weight1:0)
                    +(Torso(names[w.boneIndex2])?w.weight2:0)+(Torso(names[w.boneIndex3])?w.weight3:0);
                scores[group]=scores.TryGetValue(group,out float old)?old+score:score;
            }
            int body=-1;float best=0;
            foreach(var pair in scores) if(pair.Value>best){best=pair.Value;body=pair.Key;}
            var mask=new bool[vertices.Length];
            for(int i=0;i<mask.Length;i++) mask[i]=body>=0&&Find(parents,i)==body;
            return mask;
        }
        private static int Find(int[] parents,int i)
        {
            while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}
            return i;
        }
        private static void Join(int[] parents,int a,int b) => parents[Find(parents,a)]=Find(parents,b);
    }
}
