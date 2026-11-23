using System;
using System.Linq;
using DarkFantasy.Frank;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class FrankPresentationSetup
    {
        private const string AudioFolder = "Assets/Game/Art/Frank/Audio/";

        [MenuItem("Dark Fantasy/Frank/Bind Shared Presentation")]
        public static void Bind()
        {
            var prefab = PrefabUtility.LoadPrefabContents(FrankCharacterBuilder.PrefabPath);
            try
            {
                Configure(prefab.GetComponentInChildren<FrankCharacter>(true));
                PrefabUtility.SaveAsPrefabAsset(prefab, FrankCharacterBuilder.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Bound Frank's run, the grab animation and five contact surfaces on his shared prefab.");
        }

        internal static void Configure(FrankCharacter character)
        {
            var controller = (AnimatorController)character.GetComponent<Animator>().runtimeAnimatorController;
            const string obsoleteAttackTime = "AttackMotionTime";
            var previous = controller.parameters.FirstOrDefault(p => p.name == obsoleteAttackTime);
            if (previous != null) controller.RemoveParameter(previous);
            var machine = controller.layers[0].stateMachine;
            var run = Clip("Assets/Game/Art/Watcher/Motion/Running.fbx");
            State(machine, FrankCharacter.RunState, run, 220f);
            var formerShove = machine.states.FirstOrDefault(child => child.state.name == "Shove").state;
            if (formerShove) machine.RemoveState(formerShove);
            var grab = AssetDatabase.LoadAssetAtPath<FrankStrikePoses>(FrankGrabClipBuilder.PosePath);
            if (!grab) throw new InvalidOperationException("Bake Frank's grab poses before binding the controller.");
            var heavy = State(machine, FrankCharacter.StrikeState, Clip(FrankCharacterBuilder.IdleClipPath), 380f);
            heavy.timeParameterActive = false;
            heavy.timeParameter = string.Empty;
            heavy.mirror = false;
            EditorUtility.SetDirty(heavy);
            EditorUtility.SetDirty(controller);
            var model = new SerializedObject(character);
            model.FindProperty("plantedStrike").objectReferenceValue = grab;
            var speed = run.averageSpeed.magnitude;
            if (speed > .1f) model.FindProperty("runClipSpeed").floatValue = speed;
            model.FindProperty("calmStepShake").floatValue = .50f;
            model.ApplyModifiedPropertiesWithoutUndo();

            var audio = character.GetComponent<FrankContactAudio>() ?? character.gameObject.AddComponent<FrankContactAudio>();
            var source = audio.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.6f;
            source.maxDistance = 17f;
            source.dopplerLevel = 0f;
            var settings = new SerializedObject(audio);
            Clips("soil", "mud02.ogg");
            Clips("litter", "leaves01.ogg", "leaves02.ogg");
            Clips("gravel", "gravel.ogg");
            Clips("wood", "wood01.ogg", "wood02.ogg", "wood03.ogg");
            Clips("stone", "stone01.ogg");
            settings.FindProperty("heavy").objectReferenceValue = Audio("FrankHeavy.wav");
            settings.ApplyModifiedPropertiesWithoutUndo();

            void Clips(string field, params string[] files)
            {
                var clips = settings.FindProperty(field);
                clips.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = Audio(files[i]);
            }
        }

        private static AnimatorState State(AnimatorStateMachine machine, string name, AnimationClip clip, float y)
        {
            var state = machine.states.Select(child => child.state).FirstOrDefault(candidate => candidate.name == name)
                ?? machine.AddState(name, new Vector3(260f, y));
            state.motion = clip;
            EditorUtility.SetDirty(state);
            return state;
        }

        private static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .First(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));

        private static AudioClip Audio(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + file)
            ?? throw new InvalidOperationException("Missing Frank audio: " + file);
    }
}
