using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DarkFantasy.Tests;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FranksFarmRevision
    {
        const string Output="output/franks-farm-v3";
        static double next;
        static FranksFarmRevision(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+2;
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(File.Exists(Output+"/finish.request"))
            {
                File.Delete(Output+"/finish.request");
                try{FranksFarmArchitecture.FinishV3();}catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());Debug.LogException(e);}return;
            }
            if(File.Exists("output/franks-farm-v4/atmosphere.request"))
            {
                File.Delete("output/franks-farm-v4/atmosphere.request");
                try{FranksFarmArchitecture.ApplySleepingFarm();}catch(Exception e){File.WriteAllText("output/franks-farm-v4/failure.txt",e.ToString());Debug.LogException(e);}return;
            }
            if(File.Exists("output/franks-farm-moonlight/apply.request"))
            {
                File.Delete("output/franks-farm-moonlight/apply.request");
                try{FranksFarmArchitecture.AddWindowMoonlight();}catch(Exception e){File.WriteAllText("output/franks-farm-moonlight/failure.txt",e.ToString());Debug.LogException(e);}return;
            }
            if(File.Exists("output/franks-farm-furniture/apply.request"))
            {
                File.Delete("output/franks-farm-furniture/apply.request");
                try{FranksFarmArchitecture.DetailFurniture();}catch(Exception e){File.WriteAllText("output/franks-farm-furniture/failure.txt",e.ToString());Debug.LogException(e);}return;
            }
            if(File.Exists("output/franks-farm-moon-alignment/apply.request"))
            {
                File.Delete("output/franks-farm-moon-alignment/apply.request");
                try{FranksFarmArchitecture.AlignMoonShadows();}catch(Exception e){File.WriteAllText("output/franks-farm-moon-alignment/failure.txt",e.ToString());Debug.LogException(e);}return;
            }
            if(!File.Exists(Output+"/inspect.request"))return;
            File.Delete(Output+"/inspect.request");
            try{Inspect();}catch(Exception e){File.WriteAllText(Output+"/failure.txt",e.ToString());}
        }
        public static void Inspect()
        {
            Directory.CreateDirectory(Output);var lines=new List<string>();
            foreach(var path in new[]{"Assets/Game/Scenes/Tests/SheepWalkaroundLab.unity","Assets/Game/Scenes/Tests/ReadablePixelLab.unity"})
            {
                var scene=EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    lines.Add("SCENE "+path);
                    foreach(var root in scene.GetRootGameObjects())
                    {
                        lines.Add("ROOT "+root.name+" active="+root.activeSelf+" pos="+root.transform.position);
                        if(root.name=="Player"||root.GetComponent<SheepWanderAgent>()!=null)
                        {
                            if(root.GetComponent<SheepWanderAgent>()!=null && lines.Any(l=>l.StartsWith("SHEEP DETAILS")))continue;
                            if(root.GetComponent<SheepWanderAgent>()!=null)lines.Add("SHEEP DETAILS");
                            foreach(var c in root.GetComponentsInChildren<Component>(true))
                            {
                                if(c==null){lines.Add("MISSING SCRIPT");continue;}
                                lines.Add("  "+c.gameObject.name+" : "+c.GetType().FullName);
                                if(c is MonoBehaviour)
                                {
                                    var so=new SerializedObject(c);var p=so.GetIterator();
                                    while(p.NextVisible(true))if(p.propertyType==SerializedPropertyType.ObjectReference&&p.objectReferenceValue!=null)
                                        lines.Add("    "+p.propertyPath+" -> "+p.objectReferenceValue.name+" asset="+AssetDatabase.GetAssetPath(p.objectReferenceValue));
                                }
                            }
                        }
                    }
                }
                finally{EditorSceneManager.ClosePreviewScene(scene);}
            }
            var active=SceneManager.GetActiveScene();lines.Add("ACTIVE "+active.path+" dirty="+active.isDirty);
            File.WriteAllLines(Output+"/inspection.txt",lines);
            Debug.Log("[FarmV3] Inspection saved.");
        }
    }
}
