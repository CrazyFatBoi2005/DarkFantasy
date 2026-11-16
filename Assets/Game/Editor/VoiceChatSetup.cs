using DarkFantasy.Voice;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class VoiceChatSetup
    {
        const string MicTestName = "VoiceMicTest";

        /// Тумблер: добавляет/убирает локальный мик-тест зомби-голоса (без сети).
        [MenuItem("Dark Fantasy/Voice Mic Test (toggle)")]
        public static void ToggleMicTest()
        {
            var existing = GameObject.Find(MicTestName);
            if (existing != null)
            {
                var scene = existing.gameObject.scene;
                Object.DestroyImmediate(existing);
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log("[VoiceTest] Мик-тест убран из сцены.");
                return;
            }

            var go = new GameObject(MicTestName);
            go.AddComponent<PlayerVoiceMicTest>();
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("[VoiceTest] Мик-тест добавлен. Жми Play, говори в микрофон (наушники!).");
        }
    }
}
