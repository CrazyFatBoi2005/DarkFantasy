using System;
using System.Linq;
using System.Reflection;
using DarkFantasy.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace DarkFantasy.EditorTools
{
    public static class GameAudioSetup
    {
        public const string MixerPath = "Assets/Game/Resources/Audio/GameAudio.mixer";
        public const string ConfigPath = "Assets/Game/Resources/Audio/GameAudioConfig.asset";
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [MenuItem("Dark Fantasy/Audio/Setup Music and SFX")]
        public static void Setup()
        {
            // Unity has no public editor API for creating mixer groups. Keep its internal API
            // isolated here; the shipped runtime uses only UnityEngine.Audio.
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Audio.AudioMixerController"))
                    .First(t => t != null);
                mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Flags).Invoke(null, new object[] { MixerPath });
            }
            var music = EnsureGroup(mixer, "Music");
            var sfx = EnsureGroup(mixer, "SFX");
            var master = (AudioMixerGroup)mixer.GetType().GetProperty("masterGroup", Flags).GetValue(mixer);
            ExposeVolume(mixer, master, GameAudioSettings.MasterParameter);
            ExposeVolume(mixer, music, GameAudioSettings.MusicParameter);
            ExposeVolume(mixer, sfx, GameAudioSettings.SfxParameter);
            EnsureDefaultView(mixer);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssetIfDirty(mixer);

            var config = AssetDatabase.LoadAssetAtPath<GameAudioConfig>(ConfigPath);
            bool created = config == null;
            if (created)
            {
                config = ScriptableObject.CreateInstance<GameAudioConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            var serialized = new SerializedObject(config);
            serialized.FindProperty("mixer").objectReferenceValue = mixer;
            serialized.FindProperty("musicGroup").objectReferenceValue = music;
            serialized.FindProperty("sfxGroup").objectReferenceValue = sfx;
            if (created) serialized.FindProperty("music").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/Music_Suspenseful.ogg");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(config);
            Debug.Log("[DarkFantasy] Audio configured: 1 mixer, Music/SFX into Master, 3 exposed volumes, 1 persistent music source.");
        }

        private static AudioMixerGroup EnsureGroup(AudioMixer mixer, string name)
        {
            var existing = mixer.FindMatchingGroups(name).FirstOrDefault(g => g.name == name);
            if (existing != null) return existing;
            var type = mixer.GetType();
            var group = (AudioMixerGroup)type.GetMethod("CreateNewGroup", Flags).Invoke(mixer, new object[] { name, false });
            var master = type.GetProperty("masterGroup", Flags).GetValue(mixer);
            type.GetMethod("AddChildToParent", Flags).Invoke(mixer, new[] { (object)group, master });
            EditorUtility.SetDirty(group);
            EditorUtility.SetDirty((UnityEngine.Object)master);
            return group;
        }

        private static void ExposeVolume(AudioMixer mixer, AudioMixerGroup group, string name)
        {
            var property = mixer.GetType().GetProperty("exposedParameters", Flags);
            var current = (Array)property.GetValue(mixer);
            var elementType = current.GetType().GetElementType();
            var nameField = elementType.GetField("name", Flags);
            var guidField = elementType.GetField("guid", Flags);
            object guid = group.GetType().GetMethod("GetGUIDForVolume", Flags).Invoke(group, null);
            foreach (var entry in current)
            {
                if ((string)nameField.GetValue(entry) != name) continue;
                if (!guidField.GetValue(entry).Equals(guid)) throw new InvalidOperationException(name + " is exposed on the wrong group.");
                return;
            }
            var updated = Array.CreateInstance(elementType, current.Length + 1);
            Array.Copy(current, updated, current.Length);
            var parameter = Activator.CreateInstance(elementType);
            nameField.SetValue(parameter, name);
            guidField.SetValue(parameter, guid);
            updated.SetValue(parameter, current.Length);
            property.SetValue(mixer, updated);
        }

        private static void EnsureDefaultView(AudioMixer mixer)
        {
            var property = mixer.GetType().GetProperty("views", Flags);
            var views = (Array)property.GetValue(mixer);
            if (views.Length != 0) return;
            var viewType = views.GetType().GetElementType();
            var view = Activator.CreateInstance(viewType);
            viewType.GetField("name", Flags).SetValue(view, "All");
            var groups = mixer.FindMatchingGroups("");
            var idProperty = groups[0].GetType().GetProperty("groupID", Flags);
            var ids = Array.CreateInstance(idProperty.PropertyType, groups.Length);
            for (int i = 0; i < groups.Length; i++) ids.SetValue(idProperty.GetValue(groups[i]), i);
            viewType.GetField("guids", Flags).SetValue(view, ids);
            var updated = Array.CreateInstance(viewType, 1);
            updated.SetValue(view, 0);
            property.SetValue(mixer, updated);
            mixer.GetType().GetProperty("currentViewIndex", Flags).SetValue(mixer, 0);
        }
    }
}
