using DarkFantasy.Voice;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// Идемпотентная установка голосового чата в активную сцену.
    public static class VoiceChatSetup
    {
        const string RootName = "VoiceChat";

        [MenuItem("Dark Fantasy/Install Voice Chat")]
        public static void Install()
        {
            var existing = GameObject.Find(RootName);
            if (existing != null && existing.GetComponent<VivoxVoiceService>() != null)
            {
                Debug.Log("[Voice] VoiceChat уже в сцене — делать нечего.");
                return;
            }

            var go = existing != null ? existing : new GameObject(RootName);
            if (go.GetComponent<VivoxVoiceService>() == null)
                go.AddComponent<VivoxVoiceService>();

            EditorSceneManager.MarkSceneDirty(go.scene);
            EditorSceneManager.SaveScene(go.scene);
            Debug.Log("[Voice] VoiceChat установлен в сцену и сохранён.");
        }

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
