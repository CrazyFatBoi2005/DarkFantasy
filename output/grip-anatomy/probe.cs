var s=UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
var features=new System.Collections.Generic.Dictionary<UnityEngine.Rendering.Universal.ScriptableRendererFeature,bool>();
var ambient=RenderSettings.ambientLight; var mode=RenderSettings.ambientMode;
RenderTexture rt=null;Texture2D tex=null;
try {
 var pipeline=new UnityEditor.SerializedObject(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
 var data=pipeline.FindProperty("m_RendererDataList");
 for(int i=0;i<data.arraySize;i++) {var d=data.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.Rendering.Universal.ScriptableRendererData;if(d==null)continue;foreach(var f in d.rendererFeatures)if(f!=null&&!features.ContainsKey(f)){features.Add(f,f.isActive);f.SetActive(false);}}
 var p=s.GetRootGameObjects().First(x=>x.name=="Player");
 var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
 var hands=p.GetComponent<DarkFantasy.Items.ItemHands>();typeof(DarkFantasy.Items.ItemHands).GetMethod("Awake",flags).Invoke(hands,null);
 var lamp=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<DarkFantasy.Items.HeldItem>(true)).First(x=>x.name=="RingLantern_Fitting");
 typeof(DarkFantasy.Items.ItemHands).GetMethod("Adopt",flags).Invoke(hands,new object[]{lamp});
 var carry=p.GetComponent<DarkFantasy.Items.ItemCarryPose>();typeof(DarkFantasy.Items.ItemCarryPose).GetMethod("Awake",flags).Invoke(carry,null);carry.Tick(1f);
 var grasp=p.GetComponent<DarkFantasy.Items.HeldItemGrasp>();typeof(DarkFantasy.Items.HeldItemGrasp).GetMethod("Awake",flags).Invoke(grasp,null);
 // EXPERIMENT
 grasp.Tick(1f);
 foreach(var root in s.GetRootGameObjects())foreach(var l in root.GetComponentsInChildren<Light>(true))l.enabled=false;
 foreach(var r in p.GetComponentsInChildren<Renderer>())r.gameObject.layer=30;
 foreach(var r in p.GetComponentsInChildren<SkinnedMeshRenderer>())r.forceMatrixRecalculationPerRender=true;
 RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray*.65f;
 var cameraObject=new GameObject("Probe camera");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,s);
 var cam=cameraObject.AddComponent<Camera>();cam.enabled=false;cam.scene=s;cam.fieldOfView=42;cam.nearClipPlane=.01f;cam.farClipPlane=5;cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.16f,.17f,.19f);
 for(int i=0;i<2;i++){var o=new GameObject("Probe light");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(o,s);var l=o.AddComponent<Light>();l.type=LightType.Directional;l.intensity=i==0?.9f:.45f;l.shadows=LightShadows.None;o.transform.rotation=Quaternion.Euler(35,i==0?40:220,0);}
 rt=new RenderTexture(1200,900,24);rt.Create();tex=new Texture2D(1200,900,TextureFormat.RGB24,false);
 for(int i=0;i<2;i++){
 cam.transform.position=lamp.Grip.position+(i==0?p.transform.forward*.65f+p.transform.right*.2f:p.transform.right*.65f+p.transform.forward*.15f)+Vector3.up*.10f;
 cam.transform.LookAt(lamp.Grip.position-Vector3.up*.035f);
 UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=rt});
 var previous=RenderTexture.active;RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1200,900),0,0);tex.Apply();RenderTexture.active=previous;
 System.IO.File.WriteAllBytes("output/grip-anatomy/PROBE-"+i+".png",tex.EncodeToPNG());
 }
 return "captured";
}finally{foreach(var pair in features)pair.Key.SetActive(pair.Value);RenderSettings.ambientLight=ambient;RenderSettings.ambientMode=mode;if(rt!=null){rt.Release();UnityEngine.Object.DestroyImmediate(rt);}if(tex!=null)UnityEngine.Object.DestroyImmediate(tex);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(s);}
