using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Netcode;
using DarkFantasy.Skeleton;
using DarkFantasy.Items;
using Object=UnityEngine.Object;
namespace DarkFantasy.EditorTools
{
    public static class ArtifactCatalogSetup
    {
        public const string ScenePath=ArtifactLabSetup.ScenePath;
        public const string Prefabs="Assets/Game/Prefabs/Artifacts";
        const string Output="output/pig-transformation";
        static Material stone,dark,bone;static Font font;
        [MenuItem("Dark Fantasy/Artifacts/Build Unified Catalog")]
        public static void Build()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Stop Play before building catalog");
            Directory.CreateDirectory(Prefabs+"/Prototypes");AssetDatabase.Refresh();
            ArtifactLabSetup.BuildForBatch();PigArtifactSetup.Build();
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach(var root in scene.GetRootGameObjects())if(root.name=="Artifact catalog architecture")Object.DestroyImmediate(root);
            stone=Material("CatalogStone",new Color32(66,67,72,255));dark=Material("CatalogDark",new Color32(18,21,29,255));bone=Material("CatalogBone",new Color32(189,186,169,255));font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var architecture=new GameObject("Artifact catalog architecture");
            foreach(var root in scene.GetRootGameObjects())if(root.name=="Safe floor"){root.transform.position=new Vector3(0,-.3f,18);root.transform.localScale=new Vector3(38,.6f,48);root.GetComponent<Renderer>().sharedMaterial=dark;}
            Box(architecture,"Back wall",new Vector3(0,3.5f,42),new Vector3(38,7,.4f),stone);
            Box(architecture,"West wall",new Vector3(-19,3.5f,18),new Vector3(.4f,7,48),stone);Box(architecture,"East wall",new Vector3(19,3.5f,18),new Vector3(.4f,7,48),stone);
            for(int z=0;z<=40;z+=8){Box(architecture,"Aisle inlay",new Vector3(0,.006f,z),new Vector3(3,.012f,.14f),bone);foreach(int side in new[]{-1,1}){Box(architecture,"Pillar",new Vector3(side*18,2.8f,z),new Vector3(.7f,5.6f,.7f),stone);}}
            string[] zones={"01 · НА ЦЕЛЬ","02 · НА СЕБЯ","03 · ПО ОБЛАСТИ","04 · СНАРЯДОМ","05 · УДЕРЖАНИЕ / ПОДГОТОВКА","06 · ПО СОБЫТИЮ"};
            var centres=new[]{new Vector3(-10,0,5),new Vector3(10,0,5),new Vector3(-10,0,19),new Vector3(10,0,19),new Vector3(-10,0,33),new Vector3(10,0,33)};
            for(int i=0;i<zones.Length;i++){Box(architecture,zones[i],centres[i]+new Vector3(0,.012f,2),new Vector3(15,.024f,12),stone);Panel(architecture,zones[i],centres[i]+new Vector3(0,4,5.6f),new Vector2(1100,130),.009f,50);}
            Panel(architecture,"КАТАЛОГ АРТЕФАКТОВ\nE — взять · ЛКМ — применить · F — на себя\nT — тест события · Y — зарядить\nОбразцы LAB — проверка механик, не финальный игровой арт",new Vector3(0,2.6f,-3),new Vector2(1000,320),.006f,36);
            int[] used=new int[6];int count=0;
            var manager=Object.FindAnyObjectByType<NetworkManager>();
            var catalog=AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/Game/Art/Artifacts/NetworkPrefabs.asset");
            var present=Object.FindObjectsByType<NetworkArtifact>(FindObjectsSortMode.None).Select(a=>a.Definition.DefinitionId).ToHashSet();
            foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{Prefabs}))
            {var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));var a=prefab?prefab.GetComponent<NetworkArtifact>():null;if(a&&a.Definition&&present.Add(a.Definition.DefinitionId))PrefabUtility.InstantiatePrefab(prefab,scene);}
            var items=Object.FindObjectsByType<NetworkArtifact>(FindObjectsSortMode.None).OrderBy(x=>x.Definition.DefinitionId).ToArray();
            foreach(var item in items)
            {
                bool pig=item.Definition.DefinitionId=="frank.pig-transformation";int sample=-2;if(item.Definition.DefinitionId.StartsWith("lab.artifact."))int.TryParse(item.Definition.DefinitionId.Split('.').Last(),out sample);
                int zone=pig||sample<3?0:sample==3?1:sample==4?2:sample==5?3:sample==9?5:4;
                if(!pig&&sample<0){var settings=item.GetComponent<ArtifactDeliverySettings>();var activation=item.Definition.Resolve(ArtifactUseMode.Primary).Activation;zone=activation==ArtifactActivationKind.Event?5:activation!=ArtifactActivationKind.Press?4:settings&&settings.Delivery==ArtifactDeliveryKind.Projectile?3:settings&&settings.Targeting(ArtifactUseMode.Primary).Mode==ArtifactTargetMode.AreaAtPoint?2:settings&&settings.Targeting(ArtifactUseMode.Primary).Mode==ArtifactTargetMode.Self?1:0;}
                int n=used[zone]++;Vector3 position=centres[zone]+new Vector3((n%2)*7-3.5f,0,(n/2)*5-1.5f);
                string title=pig?"Печать свиного облика":sample<0?item.name:new[]{"Разборщик · LAB","Одноразовый · LAB","Перезаряжаемый · LAB","Два режима · LAB","Область · LAB","Снаряд · LAB","Подготовка · LAB","Канал · LAB","Периодический · LAB","Событийный · LAB"}[sample];
                string use=pig?"ЛКМ по другу → поросёнок на 5 с.\nМеньше размер, выше скрытность.":sample<0?"ЛКМ — применение; настройки ниже.":sample==9?"T — доверенное тестовое событие.":sample==7?"Удерживать ЛКМ: серия импульсов.":sample==6?"Удерживать ЛКМ 1 с для подготовки.":sample==8?"ЛКМ: три отложенных импульса.":sample==5?"ЛКМ: выпустить снаряд в цель.":sample==4?"ЛКМ: разборка в области радиусом 3 м.":"ЛКМ по скелету: отделить части.\nF — применить на себя.";
                string path=pig?Prefabs+"/PigArtifact.prefab":sample<0?PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject):Prefabs+"/Prototypes/ArtifactSample"+sample+".prefab";
                GameObject prefab;
                if(pig||sample<0)prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                else {var clone=Object.Instantiate(item.gameObject);clone.name="ArtifactSample"+sample;clone.transform.SetParent(null);clone.transform.position=Vector3.zero;prefab=PrefabUtility.SaveAsPrefabAsset(clone,path);Object.DestroyImmediate(clone);catalog.Add(new NetworkPrefab{Prefab=prefab});}
                Object.DestroyImmediate(item.gameObject);
                var placed=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);placed.name=title;placed.transform.position=position+new Vector3(-1.9f,1.4f,0);placed.transform.SetParent(architecture.transform,true);
                Box(architecture,"Pedestal base",position+new Vector3(-1.9f,.12f,0),new Vector3(1.5f,.24f,1.5f),dark);Box(architecture,"Pedestal",position+new Vector3(-1.9f,.68f,0),new Vector3(1.05f,.88f,1.05f),stone);Box(architecture,"Pedestal cap",position+new Vector3(-1.9f,1.16f,0),new Vector3(1.3f,.08f,1.3f),bone);
                var text=Panel(architecture,"",position+new Vector3(.95f,1.9f,.5f),new Vector2(850,780),.0035f,30);
                var card=text.gameObject.AddComponent<ArtifactDisplayCard>();card.testPrefab=prefab;card.title=title;card.application=use;card.label=text;card.Refresh();count++;
            }
            EditorUtility.SetDirty(catalog);
            foreach(var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional)light.intensity=.8f;
            foreach(var c in centres){var go=new GameObject("Warm catalog lamp");go.transform.SetParent(architecture.transform);go.transform.position=c+new Vector3(0,3,0);var lamp=go.AddComponent<Light>();lamp.type=LightType.Point;lamp.range=10;lamp.intensity=2;lamp.color=new Color32(241,230,204,255);}
            var players=Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None).OrderBy(b=>b.BodyId).ToArray();
            for(int i=0;i<players.Length;i++)players[i].transform.position=new Vector3(i==0?0:i==1?-2:2,.1f,i==0?-5:10);
            foreach(var t in Object.FindObjectsByType<ArtifactTarget>(FindObjectsSortMode.None))if(!t.GetComponent<SkeletonBody>()&&t.GetComponent<Rigidbody>())t.transform.position=new Vector3((int)(t.transform.position.x)*2,1,25);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/catalog-report.txt","PASS scene="+ScenePath+" artifacts="+count+" cards="+Object.FindObjectsByType<ArtifactDisplayCard>(FindObjectsSortMode.None).Length+" zones=6 prefabs="+Prefabs);
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Game/Scenes/Tests/PigArtifactLab.unity"))AssetDatabase.DeleteAsset("Assets/Game/Scenes/Tests/PigArtifactLab.unity");
            Capture();Debug.Log("[DarkFantasy] Unified artifact catalog saved: "+count+" pedestals, 6 zones.");
        }
        static Material Material(string name,Color color){string path="Assets/Game/Art/Artifacts/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.color=color;return m;}
        static GameObject Box(GameObject parent,string name,Vector3 p,Vector3 scale,Material material){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent.transform);go.transform.position=p;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;return go;}
        static Text Panel(GameObject parent,string content,Vector3 p,Vector2 size,float scale,int fontSize){var go=new GameObject("Artifact information",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(parent.transform);go.transform.position=p;go.transform.localScale=Vector3.one*scale;var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;var rt=go.GetComponent<RectTransform>();rt.sizeDelta=size;var bg=new GameObject("Panel",typeof(RectTransform),typeof(Image));bg.transform.SetParent(go.transform,false);var br=bg.GetComponent<RectTransform>();br.sizeDelta=size;bg.GetComponent<Image>().color=new Color32(18,21,29,245);var label=new GameObject("Description",typeof(RectTransform),typeof(Text));label.transform.SetParent(go.transform,false);var lr=label.GetComponent<RectTransform>();lr.sizeDelta=size-new Vector2(48,32);var text=label.GetComponent<Text>();text.font=font;text.fontSize=fontSize;text.color=new Color32(241,230,204,255);text.alignment=TextAnchor.UpperLeft;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;text.text=content;return text;}
        static void Capture(){var go=new GameObject("Catalog review");var cam=go.AddComponent<Camera>();cam.GetUniversalAdditionalCameraData().SetRenderer(1);cam.transform.position=new Vector3(27,30,-19);cam.transform.LookAt(new Vector3(0,0,18));cam.fieldOfView=58;var rt=new RenderTexture(1400,1000,24);var tex=new Texture2D(1400,1000,TextureFormat.RGB24,false);var old=RenderTexture.active;try{cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1400,1000),0,0);tex.Apply();File.WriteAllBytes(Output+"/catalog-overview.png",tex.EncodeToPNG());}finally{RenderTexture.active=old;cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);}}
    }
}
