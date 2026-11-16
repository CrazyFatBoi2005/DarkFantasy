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
        const string BasementFlightClosure = "Basement stair | continuous masonry above flight";
        const string InteriorDetailsName = "Interior architectural finish";
        const string StairCornerNorth = "Stairwell north enclosure";
        const string StairCornerEast = "Stairwell east enclosure";
        const string UpperStairSide = "Upper stairs | enclosed north wall";
        const float MainStairStart = -1.86f, MainStairRun = 4.25f, MainStairCenterZ = -4.01f;

        static void BuildStairCornerWalls(Transform stairs)
        {
            const float width = .09f, lowerEdge = -.555f, eastFace = BasementTurnX-width*.5f;
            var plaster = Material("StageGrid");
            Block(stairs,StairCornerNorth,new Vector3((Service+eastFace)*.5f,Upper*.5f,BasementStartZ),
                new Vector3(eastFace-Service,Upper,width),plaster);
            float end = BasementStartZ+width*.5f;
            Block(stairs,StairCornerEast,new Vector3(BasementTurnX,(lowerEdge+Upper)*.5f,(BasementTurnZ+end)*.5f),
                new Vector3(width,Upper-lowerEdge,end-BasementTurnZ),plaster);
        }

        static void BuildStairCornerHearth(Transform house)
        {
            var hearth = Group(house,"Stair corner | stone stove and chimney");
            var stone = ExteriorMaterial("HouseStoveBrick64","Old_oak",Color.white,mipmaps:false);
            var iron = AssetDatabase.LoadAssetAtPath<Material>(ExteriorArt+"HouseIron64.mat");
            const float x = 6.20f, rear = -2.385f, front = -1.90f, middle = (rear+front)*.5f;
            void Piece(string label, Vector3 center, Vector3 size, Material material)
            {
                MapArchitectureUv(Block(hearth,label,center,size,material),house);
            }
            Piece("Stone stove plinth",new Vector3(x,.12f,middle+.025f),new Vector3(1.18f,.24f,front-rear+.10f),stone);
            Piece("Stone stove back",new Vector3(x,.54f,rear+.10f),new Vector3(1.04f,.62f,.20f),stone);
            foreach (var side in new[] { -1f,1f })
                Piece("Stone stove jamb",new Vector3(x+side*.40f,.54f,middle+.06f),new Vector3(.24f,.62f,.36f),stone);
            Piece("Stone stove mantle",new Vector3(x,.91f,middle),new Vector3(1.18f,.16f,front-rear+.04f),stone);
            Piece("Soot-dark firebox door",new Vector3(x,.53f,front-.040f),new Vector3(.57f,.43f,.036f),iron);
            Piece("Firebox latch",new Vector3(x+.15f,.54f,front-.005f),new Vector3(.11f,.055f,.055f),iron);
            BuildStairCornerFlue(hearth,stone);
            InstallHearthEffects(hearth);
        }

        static void BuildStairCornerFlue(Transform hearth, Material brick)
        {
            const float flueZ = -3.08f, cap = 7.64f;
            var lowerJoint = new Vector3(6.20f,2.04f,-2.385f);
            var upperJoint = new Vector3(Service,2.55f,flueZ);
            Piece("Stove flue | lower riser",(new Vector3(6.20f,.96f,-2.385f)+lowerJoint)*.5f,
                new Vector3(.43f,lowerJoint.y-.96f+.12f,.36f));
            var offset = upperJoint-lowerJoint;
            var connector = Block(hearth,"Stove flue | angled connector",(upperJoint+lowerJoint)*.5f,
                new Vector3(.35f,offset.magnitude+.13f,.34f),brick);
            connector.transform.localRotation = Quaternion.FromToRotation(Vector3.up,offset);
            MapArchitectureUv(connector,hearth.parent);
            Piece("Stove flue | against office partition",new Vector3(Service,(upperJoint.y+cap)*.5f,flueZ),
                new Vector3(.47f,cap-upperJoint.y,.44f));
            Piece("Chimney cap",new Vector3(Service,cap+.06f,flueZ),new Vector3(.61f,.12f,.58f));

            void Piece(string name, Vector3 center, Vector3 size) =>
                MapArchitectureUv(Block(hearth,name,center,size,brick),hearth.parent);
        }

        static ProBuilderMesh CloseUpperStairSide(Transform upper, Material material) =>
            Block(upper,UpperStairSide,new Vector3(MainStairStart+MainStairRun*.5f,WallHeight*.5f,-3.17f),
                new Vector3(MainStairRun,WallHeight,.09f),material);

        static void TrimMainStairJoints(Transform house, Material oak)
        {
            var finish=house.Find(InteriorDetailsName);
            foreach(float z in new[] { BaseZ+Thickness*.5f, KitchenBottom-Thickness*.5f })
            {
                var foot=new Vector3(MainStairStart,.135f,z);
                var top=new Vector3(MainStairStart+MainStairRun,Upper+.135f,z);
                var trim=Block(finish,"Main stairs | fitted oak stringer",(foot+top)*.5f,
                    new Vector3((top-foot).magnitude,.31f,.095f),oak);
                trim.transform.localRotation=Quaternion.FromToRotation(Vector3.right,top-foot);
                UnityEngine.Object.DestroyImmediate(trim.GetComponent<BoxCollider>());
                MapArchitectureUv(trim,house);
            }
        }

        static void AssertStairCorner()
        {
            Physics.SyncTransforms();
            foreach (float y in new[] { .12f,1.08f,2.40f })
            {
                foreach (float x in new[] { 5.34f,5.66f,7.04f })
                    RequireWall(new Vector3(x,y,-2.78f),Vector3.forward,StairCornerNorth);
                foreach (float z in new[] { -3.59f,-2.96f,-2.42f })
                    RequireWall(new Vector3(7.44f,y,z),Vector3.left,StairCornerEast);
            }

            static void RequireWall(Vector3 origin, Vector3 direction, string wall)
            {
                if (!Physics.Raycast(PlanPoint(origin),direction,out var hit,.46f,~0,QueryTriggerInteraction.Ignore)
                    || hit.collider.name!=wall)
                    throw new System.InvalidOperationException($"Stair corner is open at {origin}: expected {wall}, hit {hit.collider}.");
            }
        }

        static void AddBasementFlightWall(Transform stairs)
        {
            Block(stairs,BasementFlightWallName,new Vector3((Service+BasementTurnX)*.5f,Lower*.5f,
                BasementTurnZ-.02f+Thickness*.5f),new Vector3(BasementTurnX-Service,-Lower,Thickness),
                Material("StageGrid"));
            CloseBasementFlightTop(stairs,Material("StageGrid"));
        }

        static ProBuilderMesh CloseBasementFlightTop(Transform stairs, Material stone)
        {
            const float top = Upper-.034f;
            return Block(stairs,BasementFlightClosure,new Vector3((Service+BasementTurnX)*.5f,top*.5f,
                BasementTurnZ-.02f+Thickness*.5f),new Vector3(BasementTurnX-Service,top,Thickness),stone);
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
            RecessWallCaps(house.Find("Rooms").GetComponentsInChildren<ProBuilderMesh>());
            var stairs = house.Find("Stairs and landings");
            RecessWallCaps(new[] { stairs.Find(StairCornerNorth).GetComponent<ProBuilderMesh>(),
                stairs.Find(StairCornerEast).GetComponent<ProBuilderMesh>() });
            TrimMainStairJoints(house,oak);
            foreach (var door in house.GetComponentsInChildren<DarkFantasy.FranksConveyor.DoorInteract>())
                if (ExteriorDoor(door.transform.parent.name))
                    door.GetComponentInChildren<BoxCollider>().GetComponent<MeshRenderer>().sharedMaterial = doors;
            foreach (float z in new[] {-2.82f,-.3f,2.25f})
                Detail(decor,"Hall ceiling beam",new Vector3((Kitchen+Service)*.5f,2.46f,z),
                    new Vector3(Service-Kitchen,.16f,.15f),doors);
        }

        static void RecessWallCaps(IEnumerable<ProBuilderMesh> blocks)
        {
            const float inset = .034f;
            Physics.SyncTransforms();
            foreach (var block in blocks)
            {
                var box = block.GetComponent<BoxCollider>();
                if (!box || Mathf.Abs(box.bounds.max.y-Upper)>.002f) continue;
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
