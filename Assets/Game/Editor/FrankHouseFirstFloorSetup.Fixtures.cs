using System;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        const string MountedLightingName = "House | mounted lighting";

        static Fire InstallHouseLighting(Transform house, Light skyLight)
        {
            if (house.Find(MountedLightingName)) throw new InvalidOperationException("House lighting is already installed.");
            var fixtures=Group(house,MountedLightingName);
            var iron=AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseIron64.mat");
            var oak=AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseOak64.mat");
            var porchAsset=HouseFixturePrefab("HousePorchLantern",.32f,true,iron);
            var wallAsset=HouseFixturePrefab("HouseWallLantern",.19f,false,iron);
            var candleAsset=HouseFixturePrefab("HouseShelfCandle",0,false,iron);

            var porch=Place(porchAsset,"Porch | lantern",
                new Vector3(EntryDoorX-1.18f,1.91f,BaseZ-.085f),Vector3.back,.32f,2.68f,2f);
            Mount("Hall | yard exit",new Vector3(5.03f,1.91f,YardZ-.085f),Vector3.back,1.42f,.42f);
            Mount("Living room | window-side lantern",new Vector3(Left+.085f,1.77f,-3.03f),Vector3.right,1.80f,.82f);
            Mount("Kitchen | work lantern",new Vector3(.64f,1.76f,KitchenTop-.085f),Vector3.back,1.68f,.72f);
            Mount("Stair | bottom wall",new Vector3(-1.13f,1.9f,KitchenBottom-.085f),Vector3.back,1.90f,.72f);
            Mount("Stair | upper landing",new Vector3(3.04f,Upper+1.63f,BaseZ+.085f),Vector3.forward,2.26f,.95f);
            Mount("Second floor | corridor turn",new Vector3(.64f,Upper+1.77f,2.7f-.085f),Vector3.back,1.53f,.58f);
            Mount("Office | away from the open window",new Vector3(Right-.085f,Upper+1.65f,-1.96f),
                Vector3.left,1.23f,.40f);
            Mount("Basement | foot of stairs",new Vector3(4.47f,Lower+1.47f,BaseZ+.085f),Vector3.forward,1.82f,.73f);
            Mount("Workshop | task light",new Vector3(7.56f,Lower+1.49f,1.86f-.085f),Vector3.back,1.72f,.86f);

            var sleeper=house.GetComponentInChildren<FrankSleepDisturbance>(true);
            var wake=Mount("Bedroom | Frank's unlit lantern",new Vector3(-6.27f,Upper+1.54f,YardZ-.085f),
                Vector3.back,1.91f,1.25f,false);
            var sleeperSettings=new SerializedObject(sleeper);
            sleeperSettings.FindProperty("bedroomFire").objectReferenceValue=wake;
            sleeperSettings.ApplyModifiedPropertiesWithoutUndo();
            var old=house.Find("Second floor/Key marker | placeholder");
            old.gameObject.SetActive(false);
            Detail(fixtures,"F08 | shelf for the key and candle",new Vector3(-2.13f,Upper+.61f,4.63f),
                new Vector3(.53f,.053f,.32f),oak);
            Place(candleAsset,"Key vestibule | candle beside the key",new Vector3(-2.32f,Upper+.85f,4.65f),
                Vector3.forward,0,.78f,.22f);
            var key=Group(fixtures,"G01 | non-emissive key proxy");
            key.localPosition=new Vector3(-2.20f,Upper+.663f,4.56f);
            for (int i=0;i<8;i++)
            {
                var turn=Quaternion.Euler(0,0,i*45);
                Detail(key,"Key bow",turn*new Vector3(-.033f,0,0),new Vector3(.011f,.03f,.014f),iron).localRotation=turn;
            }
            Detail(key,"Key shaft",new Vector3(.091f,0,0),new Vector3(.126f,.014f,.020f),iron);
            Detail(key,"Key bit",new Vector3(.147f,-.014f,0),new Vector3(.031f,.032f,.023f),iron);

            // Keep the farm's design principle local to the house: readable direct shadows, less sky fill.
            skyLight.intensity=.65f;
            skyLight.shadowStrength=1f;
            SetHouseAmbient(new Color(.16f,.173f,.205f),.40f);
            return porch;

            Fire Mount(string name,Vector3 wall,Vector3 outward,float range,float intensity,bool on=true) =>
                Place(wallAsset,name,wall,outward,.19f,range,intensity,on);

            Fire Place(GameObject asset,string name,Vector3 wall,Vector3 outward,float projection,float range,float intensity,
                bool on=true)
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,fixtures);
                instance.name=name;
                instance.transform.localPosition=wall+outward*projection;
                instance.transform.localRotation=Quaternion.LookRotation(outward);
                var fire=instance.GetComponentInChildren<Fire>();
                var settings=new SerializedObject(fire);
                settings.FindProperty("litOnStart").boolValue=on;
                settings.FindProperty("lightIntensity").floatValue=intensity;
                settings.FindProperty("lightRange").floatValue=range;
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(fire);
                fire.RefreshVisual();
                return fire;
            }
        }

        static void SetHouseAmbient(Color fill,float reflection)
        {
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=fill;
            var probe=new SphericalHarmonicsL2();
            probe.AddAmbientLight(fill.linear);
            RenderSettings.ambientProbe=probe;
            RenderSettings.reflectionIntensity=reflection;
        }

        static GameObject HouseFixturePrefab(string name,float projection,bool exterior,Material iron)
        {
            string path=ExteriorArt+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing) return existing;
            var source=new GameObject("Temporary house light source");
            try
            {
                var fire=BuildHouseFixtureModel(source.transform,Vector3.forward*projection,
                    projection>0 ? Vector3.zero : (Vector3?)null,exterior,iron);
                var fixture=source.transform.GetChild(0);
                fixture.name=name;
                fixture.localPosition=Vector3.zero;
                fire.SuspendGeneratedVisual();
                return PrefabUtility.SaveAsPrefabAsset(fixture.gameObject,path);
            }
            finally { Object.DestroyImmediate(source); }
        }

        static Fire BuildHouseFixtureModel(Transform parent, Vector3 at, Vector3? mount, bool exterior, Material iron)
        {
            string kind=mount.HasValue ? "RingLantern" : "Candle";
            var prop=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Game/Art/LightSources/{kind}/{kind}_Fitting.prefab");
            var authoredFire=prop.GetComponentInChildren<Fire>(true);
            var wick=prop.transform.InverseTransformPoint(authoredFire.transform.position);
            var fixture=Group(parent,"Fixture");
            var outward=Vector3.zero;
            if (mount.HasValue)
            {
                var projection=Vector3.ProjectOnPlane(at-mount.Value,Vector3.up);
                outward=projection.normalized;
                at+=outward*Mathf.Max(0,(exterior ? .32f : .19f)-projection.magnitude);
            }
            fixture.localPosition=at;
            float crown=0;
            // Use only the original rendered parts; mounted props never inherit carry or network behaviour.
            foreach (var part in prop.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (mount.HasValue && part.name=="RingHandle") continue;
                var pose=prop.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                var bounds=part.sharedMesh.bounds;
                for (int i=0;i<8;i++)
                    crown=Mathf.Max(crown,pose.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,
                        new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))).y-wick.y);
                var model=Group(fixture,part.name);
                model.localPosition=(Vector3)pose.GetColumn(3)-wick;
                model.localRotation=pose.rotation;
                model.localScale=pose.lossyScale;
                model.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                model.gameObject.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
            }
            if (mount.HasValue)
            {
                var wall=mount.Value-at;
                wall.y=0;
                float projection=wall.magnitude;
                float armY=crown+.104f, drop=exterior ? .45f : .34f;
                Vector3 At(float depth,float y)=>wall+outward*depth+Vector3.up*y;
                var pose=Quaternion.LookRotation(outward);
                Detail(fixture,"Vertical mounting strap",At(.018f,armY-drop*.39f),
                    new Vector3(.091f,drop+.13f,.038f),iron).localRotation=pose;
                foreach (float y in new[] {armY+.043f,armY-drop+.036f})
                    Detail(fixture,"Forged wall bolt",At(.043f,y),new Vector3(.040f,.041f,.022f),iron).localRotation=pose;
                Rod("Load bearing arm",At(.02f,armY),At(projection+.025f,armY),.038f);
                Rod("Short hanger from top cap",At(projection,crown-.009f),At(projection,armY),.044f);
                Detail(fixture,"Canopy hanger collar",At(projection,crown+.024f),new Vector3(.072f,.043f,.072f),iron);

                var brace=new[] {At(.024f,armY-drop+.043f),At(projection*.30f,armY-drop*.76f),
                    At(projection*.60f,armY-drop*.52f),At(projection*.79f,armY-drop*.26f),At(projection*.83f,armY)};
                for (int i=1;i<brace.Length;i++) Rod("Curved structural brace",brace[i-1],brace[i],.027f);
                if (exterior)
                {
                    var points=new[] {At(.035f,armY-.048f),At(.10f,armY-.062f),At(.128f,armY-.101f),
                        At(.122f,armY-.142f),At(.093f,armY-.164f),At(.058f,armY-.155f),At(.049f,armY-.128f),
                        At(.067f,armY-.108f),At(.086f,armY-.117f)};
                    for (int i=1;i<points.Length;i++) Rod("Forged scroll",points[i-1],points[i],.023f);
                }
                void Rod(string label,Vector3 a,Vector3 b,float width) =>
                    Detail(fixture,label,(a+b)*.5f,new Vector3(width,width,(b-a).magnitude+.009f),iron)
                        .localRotation=Quaternion.LookRotation(b-a);
            }
            var lit=Group(fixture,"Visible flame and throw").gameObject;
            var flame=Group(lit.transform,"Wick flame");
            flame.localScale=(prop.transform.worldToLocalMatrix*authoredFire.transform.localToWorldMatrix).lossyScale;
            var fire=flame.gameObject.AddComponent<Fire>();
            var light=Group(lit.transform,"Short point light from wick").gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.shadows=LightShadows.None;
            var fireSettings=new SerializedObject(fire);
            fireSettings.FindProperty("profile").objectReferenceValue=authoredFire.Profile;
            fireSettings.FindProperty("sourceLight").objectReferenceValue=light;
            fireSettings.ApplyModifiedPropertiesWithoutUndo();
            return fire;
        }

    }
}
