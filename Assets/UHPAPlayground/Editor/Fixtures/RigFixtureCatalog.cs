using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace UHPA.Playground.Editor
{
    [Serializable]
    public sealed class RigFixtureRecord
    {
        [SerializeField] private string assetPath, guid, skeletonSignature, sourceHash, evidence;
        [SerializeField] private int boneCount;
        public string AssetPath => assetPath;
        public string Guid => guid;
        public string SkeletonSignature => skeletonSignature;
        public string SourceHash => sourceHash;
        public string Evidence => evidence;
        public int BoneCount => boneCount;
        public RigFixtureRecord(string path, string id, string signature, string hash, int count, string rationale)
        {
            assetPath = path;
            guid = id;
            skeletonSignature = signature;
            sourceHash = hash;
            boneCount = count;
            evidence = rationale;
        }
    }
    public sealed class RigFixtureCatalog : ScriptableObject
    {
        [SerializeField] private List<RigFixtureRecord> fixtures = new List<RigFixtureRecord>();
        public IReadOnlyList<RigFixtureRecord> Fixtures => fixtures;
        public bool AddUnique(RigFixtureRecord record)
        {
            if (fixtures.Any(f => f.SkeletonSignature == record.SkeletonSignature))
                return false;
            fixtures.Add(record);
            return true;
        }
        public static RigFixtureRecord Capture(string prefabOrModelPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(prefabOrModelPath);
            if (model == null)
                throw new InvalidDataException("Cannot load model: " + prefabOrModelPath);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.sharedMesh != null && s.bones.Length > 0);
            if (skin == null)
                throw new InvalidDataException("Fixture requires a skinned mesh and bones: " + prefabOrModelPath);
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var indices = transforms.Select((t, i) => new { t, i }).ToDictionary(x => x.t, x => x.i);
            var bounds = skin.bounds;
            float scale = Mathf.Max(bounds.size.magnitude, .00001f);
            var text = new StringBuilder();
            foreach (var bone in skin.bones)
            {
                if (bone == null)
                    throw new InvalidDataException("Missing skin bone: " + prefabOrModelPath);
                var p = model.transform.InverseTransformPoint(bone.position) / scale;
                var r = Quaternion.Inverse(model.transform.rotation) * bone.rotation;
                text.Append(bone.parent != null && indices.TryGetValue(bone.parent, out var parent) ? parent : -1).Append('|');
                foreach (float f in new[] { p.x, p.y, p.z, r.x, r.y, r.z, r.w })
                    text.Append(f.ToString("F5", CultureInfo.InvariantCulture)).Append(',');
                text.Append(';');
            }
            return new RigFixtureRecord(prefabOrModelPath, AssetDatabase.AssetPathToGUID(prefabOrModelPath), SourceAssetSnapshot.HashText(text.ToString()), SourceAssetSnapshot.HashFile(prefabOrModelPath), skin.bones.Length, "Existing source asset; independence additionally reviewed using hierarchy and origin.");
        }
    }
}
