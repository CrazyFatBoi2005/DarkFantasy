using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [CustomEditor(typeof(ArtifactDefinition))]
    public sealed class ArtifactDefinitionEditor : Editor
    {
        private void Field(string name) => EditorGUILayout.PropertyField(serializedObject.FindProperty(name), true);
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Field("definitionId"); Field("cooldownGroup"); Field("lockTargetAtStart"); Profile("primary", true, true, true);
            Field("allowSelfUse");
            if (serializedObject.FindProperty("allowSelfUse").boolValue)
            {
                EditorGUILayout.HelpBox("Self-use inherits ordinary settings unless the corresponding override is enabled. Charge and cooldown pools are independent switches.", MessageType.Info);
                Field("separateCharges"); Field("separateCooldown"); Field("overrideSelfProfile"); Field("overrideSelfCost"); Field("overrideSelfEffects");
                bool settings = serializedObject.FindProperty("overrideSelfProfile").boolValue;
                bool cost = serializedObject.FindProperty("overrideSelfCost").boolValue;
                bool effects = serializedObject.FindProperty("overrideSelfEffects").boolValue;
                if (settings || cost || effects) Profile("self", settings, cost, effects);
            }
            Field("exhaustion");
            if (serializedObject.FindProperty("exhaustion").enumValueIndex == (int)ArtifactExhaustion.Replace) Field("replacement");
            serializedObject.ApplyModifiedProperties();
            if (!ArtifactConfigurationValidator.Validate((ArtifactDefinition)target, out string reason)) EditorGUILayout.HelpBox(reason, MessageType.Error);
        }
        private void Profile(string path, bool settings, bool cost, bool effects)
        {
            var p = serializedObject.FindProperty(path);
            EditorGUILayout.LabelField(path == "primary" ? "Ordinary use" : "Self-use overrides", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            void F(string name) => EditorGUILayout.PropertyField(p.FindPropertyRelative(name), true);
            if (settings)
            {
                F("enabled"); F("unlimited");
                if (!p.FindPropertyRelative("unlimited").boolValue)
                { F("capacity"); F("rechargeable"); if (p.FindPropertyRelative("rechargeable").boolValue) F("rechargeSeconds"); }
                F("cooldownSeconds"); F("activation");
                var kind = (ArtifactActivationKind)p.FindPropertyRelative("activation").enumValueIndex;
                if (kind == ArtifactActivationKind.Preparation) F("preparationSeconds");
                if (kind == ArtifactActivationKind.Channel)
                { F("channelInterval"); F("channelTickCost"); F("channelMaximumSeconds"); F("cooldownStart"); }
            }
            if (cost) F("cost");
            if (effects) F("effects");
            EditorGUI.indentLevel--;
        }
    }
}
