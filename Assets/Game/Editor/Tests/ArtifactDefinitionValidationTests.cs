using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactDefinitionValidationTests
    {
        [Test] public void MissingEffectsGiveFieldDiagnostic()
        {
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                definition.Configure("empty", new ArtifactUseProfile(true, 1, 0, 0));
                Assert.IsFalse(ArtifactConfigurationValidator.Validate(definition, out string reason));
                StringAssert.Contains("Effects", reason);
            }
            finally { Object.DestroyImmediate(definition); }
        }
        [Test] public void ConflictingDisassemblyModulesRejectedBeforeUse()
        {
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            var effect = ScriptableObject.CreateInstance<DisassembleSkeletonEffect>();
            try
            {
                definition.Configure("duplicate", new ArtifactUseProfile(true, 1, 0, 0));
                var serialized = new SerializedObject(definition);
                var effects = serialized.FindProperty("primary.effects"); effects.arraySize = 2;
                for (int i = 0; i < 2; i++) effects.GetArrayElementAtIndex(i).objectReferenceValue = effect;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(ArtifactConfigurationValidator.Validate(definition, out string reason));
                StringAssert.Contains("conflicting", reason);
            }
            finally { Object.DestroyImmediate(definition); Object.DestroyImmediate(effect); }
        }
    }
}
