using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Playground
{
    [Serializable]
    public sealed class LabRigFixture
    {
        [SerializeField] private string fixtureName, sourcePath;
        [SerializeField] private GameObject prefab;
        [SerializeField] private RigDefinition profile;
        public string Name => fixtureName;
        public string SourcePath => sourcePath;
        public GameObject Prefab => prefab;
        public RigDefinition Profile => profile;
        public LabRigFixture(string label, string source, GameObject body, RigDefinition definition)
        {
            fixtureName = label;
            sourcePath = source;
            prefab = body;
            profile = definition;
        }
    }
    [CreateAssetMenu(menuName = "UHPA/Lab Damage Risk Matrix")]
    public sealed class DamageRiskMatrix : ScriptableObject
    {
        [SerializeField] private List<LabRigFixture> fixtures = new List<LabRigFixture>();
        [SerializeField] private RigQualityLimits limits;
        public RigQualityLimits Limits => limits;
        public IReadOnlyList<LabRigFixture> Fixtures => fixtures;
        public void Configure(IEnumerable<LabRigFixture> values, RigQualityLimits quality = null)
        {
            fixtures = values.ToList();
            limits = quality;
        }
    }
}
