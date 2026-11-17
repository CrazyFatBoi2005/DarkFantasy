using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        const string WindowLightName = "House | sky through windows";

        static Transform AddHouseWindowLight(Transform house)
        {
            var windows = Group(house,WindowLightName);
            Place("Living room | west, south", new Vector3(Left,1.58f,-2.02f), Vector3.right,4.8f);
            Place("Living room | west, north", new Vector3(Left,1.58f,2.02f), Vector3.right,3.0f);
            Place("Yard gallery", new Vector3(1.445f,1.58f,YardZ), Vector3.back,3.1f);
            Place("Letter room", new Vector3(-4.58f,Upper+1.58f,BaseZ), Vector3.forward,4.1f);
            Place("Nursery", new Vector3(Right,Upper+1.58f,1.51f), Vector3.left,3.7f);
            Place("Office | open window", new Vector3(Right,Upper+(WindowSill+WindowLintel)*.5f,WindowZ), Vector3.left,3.9f);
            return windows;

            void Place(string name,Vector3 opening,Vector3 inward,float intensity)
            {
                var direction = inward + Vector3.Cross(Vector3.up,inward)*.21f - Vector3.up*.72f;
                var light = Group(windows,name).gameObject.AddComponent<Light>();
                light.transform.localPosition = opening - direction*1.13f;
                light.transform.localRotation = Quaternion.LookRotation(direction);
                light.type = LightType.Spot;
                light.color = new Color(.75f,.82f,.92f);
                light.intensity = intensity;
                light.range = 5.4f;
                light.spotAngle = 64;
                light.innerSpotAngle = 49;
                light.shadows = LightShadows.Soft;
                light.shadowBias = .025f;
                light.shadowNormalBias = .05f;
                // Use the built frame for the silhouette, including the empty opening in the office.
                var data = new SerializedObject(light.GetUniversalAdditionalLightData());
                data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue =
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void MakeHouseSurfaceMatte(Material material)
        {
            if (material.name == "HouseIron64" || !material.HasProperty("_SpecularHighlights") ||
                !material.HasProperty("_EnvironmentReflections")) return;
            material.SetFloat("_Smoothness",0);
            material.SetFloat("_SpecularHighlights",0);
            material.SetFloat("_EnvironmentReflections",0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
    }
}
