using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        const string BasementFlightWallName = "Basement wall beside the lower flight";
        const string InteriorDetailsName = "Interior architectural finish";

        static void AddBasementFlightWall(Transform stairs)
        {
            Block(stairs,BasementFlightWallName,new Vector3((Service+BasementTurnX)*.5f,Lower*.5f,
                BasementTurnZ-.02f+Thickness*.5f),new Vector3(BasementTurnX-Service,-Lower,Thickness),
                Material("StageGrid"));
        }

        static Material HouseGlass()
        {
            var path = ExteriorArt+"HouseWindowGlass.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) {name="HouseWindowGlass"};
            material.SetColor("_BaseColor",new Color(.52f,.62f,.65f,.11f));
            material.SetFloat("_Surface",1);
            material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite",0);
            material.SetFloat("_Cull",0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType","Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material,path);
            return material;
        }

        static void DisableGlassShadows(MeshRenderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void FinishReferenceInterior(Transform house)
        {
            var old = house.Find(InteriorDetailsName);
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var decor = Group(house,InteriorDetailsName);
            var plaster = ExteriorMaterial("HouseInteriorPlaster64","Old_oak",Color.white,mipmaps:false);
            var oak = ExteriorMaterial("HouseInteriorOak64","Old_oak",Color.white,mipmaps:false);
            var masonry = ExteriorMaterial("HouseInteriorStone64","Old_oak",Color.white,mipmaps:false);
            var doors = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseShutter64.mat");
            var wall = Material("StageGrid");
            var floor = Material("StageFloor");
            var upstairs = Material("StageAxisZ");
            var downstairs = Material("StageAxisX");
            var originalPlaster = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HousePlaster64.mat");

            foreach (var group in new[] {"Shell","Rooms","Stairs and landings","Second floor","Basement","House | full roof"})
            foreach (var block in house.Find(group).GetComponentsInChildren<ProBuilderMesh>())
            {
                if (block.name.Contains(" | placeholder") || block.name=="Front approach" || block.name=="Yard approach") continue;
                var renderer = block.GetComponent<MeshRenderer>();
                var slots = renderer.sharedMaterials;
                bool below = group=="Basement" || block.name.StartsWith("Basement");
                var plasterSlots = new HashSet<int>();
                bool changed = false;
                for (int i=0;i<slots.Length;i++)
                {
                    var current = slots[i];
                    if (current == wall || current == originalPlaster)
                    {
                        slots[i] = below ? masonry : plaster;
                        if (!below) plasterSlots.Add(i);
                        changed = true;
                    }
                    else if (current==floor || current==upstairs || current==downstairs)
                    {
                        // Interior floors and treads are visual only; their existing walkable boxes stay put.
                        slots[i] = group=="Basement" ? masonry : oak;
                        changed = true;
                    }
                }
                if (!changed) continue;
                renderer.sharedMaterials = slots;
                // Gable rim vertices share the exterior projection; interior plaster must not flatten it.
                if (group=="House | full roof" && plasterSlots.Count!=0) continue;
                if (slots.Length==1 && !plasterSlots.Contains(0))
                {
                    MapArchitectureUv(block,house);
                    continue;
                }
                var mesh = block.GetComponent<MeshFilter>().sharedMesh;
                var uv = new List<Vector2>(block.textures).ToArray();
                float baseLevel = group=="Second floor" ? Upper : 0;
                var toHouse = house.worldToLocalMatrix*block.transform.localToWorldMatrix;
                foreach (var face in block.faces)
                {
                    if (!plasterSlots.Contains(face.submeshIndex)) continue;
                    face.manualUV = true;
                    foreach (int i in face.indexes)
                    {
                        var v = toHouse.MultiplyPoint3x4(block.positions[i]);
                        var n = mesh.normals[i];
                        uv[i] = new Vector2((Mathf.Abs(n.x)>.55f ? v.z : v.x)*.68f,
                            Mathf.Clamp((v.y-baseLevel)/WallHeight, .008f,.992f));
                    }
                }
                block.textures = uv;
                mesh.uv = uv;
            }
            RecessFirstFloorWallCaps(house.Find("Rooms"));
            foreach (var door in house.GetComponentsInChildren<DarkFantasy.FranksConveyor.DoorInteract>())
                door.GetComponentInChildren<BoxCollider>().GetComponent<MeshRenderer>().sharedMaterial = doors;
            foreach (float z in new[] {-2.82f,-.3f,2.25f})
                Detail(decor,"Hall ceiling beam",new Vector3((Kitchen+Service)*.5f,2.46f,z),
                    new Vector3(Service-Kitchen,.16f,.15f),doors);
        }

        static void RecessFirstFloorWallCaps(Transform rooms)
        {
            const float inset = .034f;
            Physics.SyncTransforms();
            foreach (var block in rooms.GetComponentsInChildren<ProBuilderMesh>())
            {
                var box = block.GetComponent<BoxCollider>();
                if (!box || Mathf.Abs(box.bounds.max.y-(rooms.position.y+Upper))>.002f) continue;
                var points = new List<Vector3>(block.positions);
                float cap = box.center.y+box.size.y*.5f;
                // Partition caps run into the upper boards; recess them so the two faces cannot fight.
                for (int i=0;i<points.Count;i++)
                {
                    var vertex = points[i];
                    if (Mathf.Abs(vertex.y-cap)>.002f) continue;
                    vertex.y -= inset;
                    points[i]=vertex;
                }
                block.positions = points;
                block.ToMesh();
                block.Refresh();
                box.center -= Vector3.up*inset*.5f;
                box.size -= Vector3.up*inset;
            }
        }
    }
}
