using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    [CustomEditor(typeof(FogRoute))]
    public sealed class FogRouteEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox("Move A, bends and B in the Scene view. Off-route progress freezes. Higher priority wins overlaps.",MessageType.Info);
            if(GUILayout.Button("Add intermediate point before B"))
            {
                serializedObject.Update(); var points=serializedObject.FindProperty("points");
                int last=points.arraySize-1;
                if(last>=1)
                {
                    Vector3 mid=(points.GetArrayElementAtIndex(last-1).vector3Value+points.GetArrayElementAtIndex(last).vector3Value)*.5f;
                    points.InsertArrayElementAtIndex(last);points.GetArrayElementAtIndex(last).vector3Value=mid;
                    serializedObject.ApplyModifiedProperties();((FogRoute)target).Invalidate();
                }
            }
        }
        private void OnSceneGUI()
        {
            var route=(FogRoute)target; serializedObject.Update(); var points=serializedObject.FindProperty("points");
            Handles.color=new Color(.4f,.75f,1f);
            for(int i=0;i<points.arraySize;i++)
            {
                var p=points.GetArrayElementAtIndex(i); Vector3 world=route.transform.TransformPoint(p.vector3Value);
                Handles.Label(world+Vector3.up*.2f,i==0?"A":i==points.arraySize-1?"B":"Point "+i);
                EditorGUI.BeginChangeCheck();Vector3 next=Handles.PositionHandle(world,Quaternion.identity);
                if(EditorGUI.EndChangeCheck())
                { Undo.RecordObject(route,"Move fog route point"); p.vector3Value=route.transform.InverseTransformPoint(next);serializedObject.ApplyModifiedProperties();route.Invalidate(); }
            }
            var samples=route.Samples;
            for(int i=1;i<samples.Count;i++) Handles.DrawLine(samples[i-1],samples[i]);
        }
        [MenuItem("GameObject/Dark Fantasy/Fog Route",false,20)]
        private static void CreateRoute(MenuCommand command)
        {
            var go=new GameObject("Fog Route",typeof(FogRoute));GameObjectUtility.SetParentAndAlign(go,command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go,"Create fog route");Selection.activeGameObject=go;
        }
    }
}
