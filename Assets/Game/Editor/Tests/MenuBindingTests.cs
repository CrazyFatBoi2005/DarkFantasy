using System.Collections;
using System.Collections.Generic;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Reflection;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace DarkFantasy.EditorTests
{
    public sealed class MenuBindingTests
    {
        [UnityTest]
        public IEnumerator ConfirmRemapReplacesKeyboardSubmitAndRestoringDefaultsRemovesTheOldKey()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            yield return new EnterPlayMode();
            Assert.That(Application.isPlaying,Is.True);
            var field=typeof(ControlBindings).GetField("overrides",BindingFlags.Static|BindingFlags.NonPublic);
            var saved=field.GetValue(null);
            var previous=EventSystem.current;
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var root=new GameObject("Menu binding test",typeof(EventSystem),typeof(InputSystemUIInputModule));
            try
            {

                field.SetValue(null,new Dictionary<ControlBindings.Action,string>{{ControlBindings.Action.MenuConfirm,"F9"}});
                MenuUi.EnsureEventSystem();
                var submit=root.GetComponent<InputSystemUIInputModule>().submit.action;submit.Enable();
                Assert.That(submit.controls.Contains(keyboard.f9Key),Is.True,"The requested key resolves to a real input control.");
                Assert.That(submit.controls.Contains(keyboard.enterKey),Is.False,"Wildcard Submit must not keep the old keyboard key active.");
                field.SetValue(null,new Dictionary<ControlBindings.Action,string>());
                MenuUi.EnsureEventSystem();
                Assert.That(submit.controls.Contains(keyboard.enterKey),Is.True);
                Assert.That(submit.controls.Contains(keyboard.f9Key),Is.False,"A previous override must not remain as an extra shortcut.");
            }
            finally
            {
                field.SetValue(null,saved);
                Object.DestroyImmediate(root);
                if(previous!=null&&previous.isActiveAndEnabled)EventSystem.current=previous;
                InputSystem.RemoveDevice(keyboard);
            }
            if(Application.isPlaying)yield return new ExitPlayMode();
        }
    }
}
