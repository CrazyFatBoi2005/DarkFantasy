using System;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        const string InteriorDoorPath = DoorDirectory + "/FrankHouseInteriorDoor.prefab";

        static bool ExteriorDoor(string wall) => wall=="Entry wall" || wall=="Yard wall";
        static bool OpenTransition(string wall,float middle) =>
            (wall=="Living room and kitchen divider" && middle>3f) ||
            (wall=="Key vestibule and north reserve" && middle>0);

        static GameObject EnsureInteriorDoorPrefab()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(InteriorDoorPath);
            if (asset) return asset;
            var exterior=AssetDatabase.LoadAssetAtPath<GameObject>(DoorPath);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(exterior);
            try
            {
                var panel=instance.GetComponentInChildren<BoxCollider>().transform;
                var wood=ExteriorMaterial("HouseInteriorOak64","Old_oak",Color.white,mipmaps:false);
                var iron=ExteriorMaterial("HouseIron64","Old_oak",Color.white,mipmaps:false);
                panel.GetComponent<MeshRenderer>().sharedMaterial=wood;
                var trim=Group(instance.transform,"Inset interior door panels and handles");
                trim.localPosition=panel.localPosition;
                trim.localScale=panel.localScale;
                foreach (float face in new[] {-1f,1f})
                {
                    foreach (float x in new[] {-.40f,.40f})
                        Detail(trim,"Door panel stile",new Vector3(x,0,.57f*face),new Vector3(.047f,.89f,.16f),wood);
                    foreach (float y in new[] {-.43f,-.08f,.43f})
                        Detail(trim,"Door panel rail",new Vector3(0,y,.57f*face),new Vector3(.76f,.047f,.16f),wood);
                    Detail(trim,"Handle backplate",new Vector3(.38f,-.046f,.58f*face),new Vector3(.045f,.086f,.18f),iron);
                    Detail(trim,"Handle neck",new Vector3(.38f,-.039f,.82f*face),new Vector3(.031f,.025f,.48f),iron);
                    Detail(trim,"Iron lever",new Vector3(.333f,-.039f,1.05f*face),new Vector3(.116f,.020f,.21f),iron);
                }
                instance.name="FrankHouseInteriorDoor";
                return PrefabUtility.SaveAsPrefabAsset(instance,InteriorDoorPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
        static void AssertFrankRoute()
        {
            // Ignore feet and step noses here: door checks above already sweep a full sized capsule.
            Sweep(new Vector3(Hall,0,BaseZ+.15f),new Vector3(Hall,0,YardZ-.15f));
            Sweep(new Vector3(3.24f,Upper,-4.01f),new Vector3(3.24f,Upper,1.52f));
            Sweep(new Vector3(3.24f,Upper,-1.72f),new Vector3(6.84f,Upper,-1.72f));
            foreach (float x in new[] {4.46f,4.63f})
                Sweep(new Vector3(x,Lower,-4.2f),new Vector3(x,Lower,1.32f));
            for (int i=0;i<16;i++)
                Check(new Vector3(MainStairStart+(i+.5f)*MainStairRun/16, (i+1)*StairRise,MainStairCenterZ));
            for (int i=0;i<6;i++)
                Check(new Vector3(8.04f,-(i+1)*StairRise,BasementStartZ-(i+.5f)*1.24f/6));
            Sweep(new Vector3(8.04f,-6*StairRise,-4.26f),new Vector3(7.1f,-6*StairRise,-4.26f));
            for (int i=0;i<9;i++)
                Check(new Vector3(BasementTurnX-(i+.5f)*1.90f/9,-(i+7)*StairRise,-4.26f));

            static void Sweep(Vector3 a,Vector3 b)
            {
                int steps=Mathf.CeilToInt((b-a).magnitude/.15f);
                for(int i=0;i<=steps;i++) Check(Vector3.Lerp(a,b,(float)i/steps));
            }
            static void Check(Vector3 localFeet)
            {
                const float radius=.43f;
                var feet=PlanPoint(localFeet);
                var from=feet+Vector3.up*(.92f+radius);
                var to=feet+Vector3.up*(FrankCharacterBuilder.Height+.04f-radius);
                if (Physics.CheckCapsule(from,to,radius,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException($"Frank's head or shoulders clip the route near {localFeet}.");
            }
        }

    }
}
