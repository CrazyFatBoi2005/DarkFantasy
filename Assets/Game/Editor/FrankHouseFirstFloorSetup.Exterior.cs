using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHouseFirstFloorSetup
    {
        const string ExteriorDetailsName = "Reference exterior details";

        static void FinishReferenceExterior(Transform house)
        {
            var old = house.Find(ExteriorDetailsName);
            if (old) Object.DestroyImmediate(old.gameObject);
            var decor = Group(house,ExteriorDetailsName);
            var shell = house.Find("Shell");
            var upper = house.Find("Second floor");
            var roof = house.Find("House | full roof");
            var oak = ExteriorMaterial("HouseOak64","Old_oak",Color.white,mipmaps:false);
            var darkWood = ExteriorMaterial("HouseShutter64","Old_oak",Color.white,mipmaps:false);
            var stone = ExteriorMaterial("HousePlinth64","Old_oak",Color.white,mipmaps:false);
            var deck = ExteriorMaterial("HouseDeck64","Old_oak",Color.white,mipmaps:false);
            var iron = ExteriorMaterial("HouseIron64","Old_oak",Color.white,mipmaps:false);
            var slate = ExteriorMaterial("HouseReferenceSlate64","Slate_tiles",Color.white,mipmaps:false);
            foreach (var part in roof.GetComponentsInChildren<ProBuilderMesh>())
                if (part.name.EndsWith("slate slope",StringComparison.Ordinal) || part.name=="Slate ridge")
                    part.GetComponent<MeshRenderer>().sharedMaterial = slate;
            var ends = YardZ*2;
            float wallTop = Upper+WallHeight;
            const float gableRise = 3.45f;
            const float plinthHeight = .32f;
            float eastFace = Right+Thickness*.5f, frontFace = YardZ+Thickness*.5f;
            Side("Front",shell.Find("Entry wall"),upper.Find("Upper south exterior"),false,-1);
            Side("Yard",shell.Find("Yard wall"),upper.Find("Upper north exterior"),false,1);
            Side("East",shell.Find("Service outside wall"),upper.Find(OfficeExteriorName),true,1);
            Side("West",shell.Find("Living room outside wall"),upper.Find("Upper west exterior"),true,-1);
            FinishGableBoarding(house);
            foreach (float x in new[] { -eastFace,eastFace })
            foreach (float z in new[] { -frontFace,frontFace })
            {
                Detail(decor,"Oak corner board",new Vector3(x,wallTop*.5f+plinthHeight*.5f,z),
                    new Vector3(.19f,wallTop-plinthHeight,.19f),oak);
                Detail(decor,"Fieldstone corner block",
                    new Vector3(x+Mathf.Sign(x)*.047f,.126f,z+Mathf.Sign(z)*.047f),
                    new Vector3(.17f,.422f,.17f),stone);
            }

            Frame(true,1,WindowZ,Upper+WindowSill,1.55f/PlanScale,WindowLintel-WindowSill,false);
            foreach (var child in house.Find(PorchName).GetComponentsInChildren<ProBuilderMesh>())
            {
                if (child.name.Contains("canopy"))
                {
                    child.GetComponent<MeshRenderer>().sharedMaterial = slate;
                    continue;
                }
                child.GetComponent<MeshRenderer>().sharedMaterial = child.name=="Covered porch deck" ? deck : oak;
                MapArchitectureUv(child,house);
                if (child.name.Contains("post"))
                    Detail(decor,"Porch post stone foot",child.transform.localPosition-Vector3.up*(child.transform.localPosition.y-.12f),
                        new Vector3(.27f,.24f,.27f),stone);
            }
            for (int i = -3; i <= 3; i++)
            {
                var bracket = Detail(decor,"Porch rafter end",
                    new Vector3(EntryDoorX+i*.70f,2.92f,BaseZ-PorchDepth-.08f),
                    new Vector3(.13f,.13f,.33f),oak);
                bracket.localRotation = Quaternion.Euler(-10f,0,0);
            }

            void Side(string label, Transform lower, Transform higher, bool alongZ, float sign)
            {
                float axis = sign*(alongZ ? eastFace : frontFace);
                float extent = alongZ ? ends : Right-Left;
                float height = alongZ ? wallTop+gableRise : wallTop;
                var boards = ExteriorMaterial("HouseBoards"+label+"64","Old_oak",Color.white,TextureWrapMode.Clamp,mipmaps:false);
                foreach (var wall in new[] { lower,higher })
                foreach (var part in wall.GetComponentsInChildren<ProBuilderMesh>())
                {
                    if (part.name == WindowPaneName)
                    {
                        var box = part.GetComponent<BoxCollider>();
                        float middle = alongZ ? part.transform.localPosition.z : part.transform.localPosition.x;
                        float baseY = house.InverseTransformPoint(part.transform.position).y-box.size.y*.5f;
                        Frame(alongZ,sign,middle,baseY,alongZ ? box.size.z : box.size.x,box.size.y,true);
                    }
                    else PaintOuterFace(house,part,boards,alongZ,axis,extent,height,alongZ ? sign : -sign);
                }

                var mainDoor = lower.GetComponentInChildren<DarkFantasy.FranksConveyor.DoorInteract>();
                float doorCenter = 1000f;
                if (mainDoor)
                {
                    var leaf = mainDoor.transform.GetComponentInChildren<BoxCollider>().transform;
                    doorCenter = house.InverseTransformPoint(leaf.position).x;
                    Frame(alongZ,sign,doorCenter,0,DoorWidth/PlanScale,DoorHeight,false);
                    Detail(decor,"Worn oak threshold",At(alongZ,axis+sign*.035f,doorCenter,-.022f),
                        Size(alongZ,DoorWidth/PlanScale,.055f,.25f),oak);
                    var previous = leaf.Find("Reference moving exterior");
                    if (previous) Object.DestroyImmediate(previous.gameObject);
                    var doorFacing = Group(leaf,"Reference moving exterior");
                    Detail(doorFacing,"Exterior oak door facing",new Vector3(0,0,.537f*sign),
                        new Vector3(1f,1f,.07f),darkWood);
                    foreach (float h in new[] { -.29f,.29f })
                        Detail(doorFacing,"Door hinge strap",new Vector3(-.26f,h,.595f*sign),
                            new Vector3(.44f,.035f,.06f),iron);
                    foreach (float face in new[] { -sign,sign })
                    {
                        var pull = Group(doorFacing,"Forged pull handle");
                        float normal = .565f*face;
                        Detail(pull,"Handle backplate",new Vector3(.34f,0,normal),
                            new Vector3(.067f,.13f,.14f),iron);
                        foreach (float h in new[] { -.042f,.042f })
                            Detail(pull,"Handle stand-off",new Vector3(.34f,h,normal+face*.53f),
                                new Vector3(.034f,.024f,1.08f),iron);
                        Detail(pull,"Forged hand grip",new Vector3(.34f,0,normal+face*1.07f),
                            new Vector3(.036f,.106f,.35f),iron);
                    }
                }

                float start = -extent*.5f-.108f, end = extent*.5f+.108f, opening = DoorWidth/(2*PlanScale);
                if (mainDoor) { Plinth(start,doorCenter-opening); Plinth(doorCenter+opening,end); }
                else Plinth(start,end);
                if (alongZ)
                {
                    foreach (float endSign in new[] { -1f,1f })
                    {
                        float run = ends*.5f;
                        var bar = Detail(decor,"Gable rake board",new Vector3(axis+sign*.14f,wallTop+gableRise*.5f,endSign*run*.5f),
                            new Vector3(.14f,.16f,Mathf.Sqrt(run*run+gableRise*gableRise)),oak);
                        bar.localRotation = Quaternion.Euler(endSign*Mathf.Atan2(gableRise,run)*Mathf.Rad2Deg,0,0);
                    }
                }
                else
                {
                    Detail(decor,"Oak eave fascia",At(false,axis+sign*.15f,0,wallTop-.09f),
                        Size(false,extent+.36f,.18f,.23f),darkWood);
                    for (float x = -8.4f; x < 8.5f; x += 1.24f)
                        Detail(decor,"Exposed rafter tail",At(false,axis+sign*.13f,x,wallTop-.22f),
                            Size(false,.15f,.15f,.36f),oak);
                }

                void Plinth(float a, float b)
                {
                    const float buried = .085f;
                    var plinth = Block(decor,"Fieldstone plinth",At(alongZ,axis+sign*.047f,(a+b)*.5f,(plinthHeight-buried)*.5f),
                        Size(alongZ,b-a,plinthHeight+buried,.11f),stone);
                    Object.DestroyImmediate(plinth.GetComponent<BoxCollider>());
                    MapArchitectureUv(plinth,house);
                }
            }

            void Frame(bool alongZ,float sign,float c,float bottom,float width,float height,bool glazed)
            {
                float axis = sign*(alongZ ? eastFace : frontFace);
                const float trim = .11f;
                var middle = bottom+height*.5f;
                foreach (float side in new[] { -1f,1f })
                    Detail(decor,"Oak jamb",At(alongZ,axis+sign*.03f,c+side*(width+trim)*.5f,middle),
                        Size(alongZ,trim,height,.13f),oak);
                Detail(decor,"Oak lintel trim",At(alongZ,axis+sign*.04f,c,bottom+height+trim*.5f),
                    Size(alongZ,width+trim*2.25f,trim,.17f),oak);
                if (bottom > 0f)
                    Detail(decor,"Projecting oak sill",At(alongZ,axis+sign*.075f,c,bottom-trim*.36f),
                        Size(alongZ,width+trim*2.4f,trim*.72f,.26f),oak);
                if (!glazed) return;
                float framePlane = axis-sign*Thickness*.5f;
                Detail(decor,"Window centre bar",At(alongZ,framePlane,c,middle),
                    Size(alongZ,.055f,height,.17f),oak);
                Detail(decor,"Window crossbar",At(alongZ,framePlane,c,middle+.09f),
                    Size(alongZ,width,.049f,.17f),oak);
                foreach (float side in new[] {-1f,1f})
                    Detail(decor,"Inner window jamb",At(alongZ,framePlane,c+side*(width-.055f)*.5f,middle),
                        Size(alongZ,.055f,height,.09f),oak);
                Detail(decor,"Inner window sill",At(alongZ,framePlane,c,bottom+.025f),
                    Size(alongZ,width,.05f,.16f),oak);
                Detail(decor,"Inner window head",At(alongZ,framePlane,c,bottom+height-.027f),
                    Size(alongZ,width,.055f,.085f),oak);
            }

        }

        static void FinishGableBoarding(Transform house)
        {
            var roof = house.Find("House | full roof");
            foreach (var (side,sign) in new[] { ("East",1f),("West",-1f) })
            {
                var mesh = roof.Find(side+" plaster gable").GetComponent<ProBuilderMesh>();
                var boards = ExteriorMaterial("HouseBoards"+side+"64","Old_oak",Color.white,TextureWrapMode.Clamp,mipmaps:false);
                PaintOuterFace(house,mesh,boards,true,sign*(Right+Thickness*.5f),YardZ*2,Upper+WallHeight+3.45f,sign);
            }
        }

        static void PaintOuterFace(Transform house,ProBuilderMesh part, Material paint,bool alongZ,float axis,float extent,float height,float direction)
        {
            var inv = house.worldToLocalMatrix*part.transform.localToWorldMatrix;
            var vertices = part.positions;
            var faces = new List<Face>();
            foreach (var face in part.faces)
            {
                bool outer = true;
                foreach (int i in face.indexes)
                {
                    var point = inv.MultiplyPoint3x4(vertices[i]);
                    if (Mathf.Abs((alongZ ? point.x : point.z)-axis)>.004f) { outer = false; break; }
                }
                if (outer) faces.Add(face);
            }
            if (faces.Count == 0) return;
            var uv = new List<Vector2>(part.textures).ToArray();
            foreach (var face in faces)
            foreach (int i in face.indexes)
            {
                var point = inv.MultiplyPoint3x4(vertices[i]);
                uv[i] = new Vector2(.5f+(alongZ ? point.z : point.x)*direction/extent,point.y/height);
            }
            part.SetMaterial(faces,paint);
            part.ToMesh();
            part.Refresh();
            part.textures = uv;
            part.GetComponent<MeshFilter>().sharedMesh.uv = uv;
        }

        const string LadderPrefabPath = DoorDirectory + "/FrankWindowLadder.prefab";
        const string LadderInstanceName = "Vertical ladder into office";
        const float LadderOffset = .35f;

        static Transform PlaceOfficeLadder(Transform outside)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LadderPrefabPath);
            if (!prefab)
            {
                var origin = new GameObject("FrankWindowLadder").transform;
                try
                {
                    const float top = Upper+WindowSill+.08f, handhold = .68f;
                    const float railHeight = top+handhold;
                    var oak = ExteriorMaterial("HouseOak64","Old_oak",Color.white,mipmaps:false);
                    var darkWood = ExteriorMaterial("HouseShutter64","Old_oak",Color.white,mipmaps:false);
                    foreach (float z in new[] { -.38f,.38f })
                    {
                        Detail(origin,"Ladder rail",new Vector3(0,railHeight*.5f,z),
                            new Vector3(.12f,railHeight,.10f),oak);
                        foreach(float y in new[] { .58f,top-.32f })
                            Detail(origin,"Wall standoff",new Vector3(-.133f,y,z),
                                new Vector3(.27f,.10f,.10f),darkWood);
                    }
                    for (float y=.24f; y<top; y+=.29f)
                        Detail(origin,"Ladder rung",new Vector3(0,y,0),new Vector3(.10f,.07f,.76f),darkWood);
                    var touch = origin.gameObject.AddComponent<BoxCollider>();
                    touch.center = Vector3.up*.9f;
                    touch.size = new Vector3(.13f,1.8f,.85f);
                    var mount = Group(origin,"Upper interaction | side rail");
                    mount.localPosition = new Vector3(0,top+handhold*.5f,.38f);
                    var grip = mount.gameObject.AddComponent<BoxCollider>();
                    grip.size = new Vector3(.12f,handhold,.10f);
                    grip.isTrigger = true;
                    const float delta = LadderOffset-.17f;
                    origin.gameObject.AddComponent<DarkFantasy.FranksConveyor.HouseWindowLadder>().Configure(
                        new Vector3(.52f,.02f,0),new Vector3(.52f,top,0),
                        new Vector3(-.77f-delta,Upper+.02f,0),grip);
                    origin.gameObject.AddComponent<DarkFantasy.FranksConveyor.ConveyorInteraction>().Configure(
                        DarkFantasy.FranksConveyor.FarmAction.WindowLadder,"взяться за лестницу",null);
                    prefab = PrefabUtility.SaveAsPrefabAsset(origin.gameObject,LadderPrefabPath);
                    if (!prefab) throw new InvalidOperationException("Could not save the reusable office ladder.");
                }
                finally { Object.DestroyImmediate(origin.gameObject); }
            }
            var ladder = ((GameObject)PrefabUtility.InstantiatePrefab(prefab,outside)).transform;
            ladder.name = LadderInstanceName;
            ladder.localPosition = new Vector3(Right+LadderOffset,0,WindowZ);
            return ladder;
        }

        static Vector3 At(bool alongZ,float axis,float a,float y)
            => alongZ ? new Vector3(axis,y,a) : new Vector3(a,y,axis);

        static Vector3 Size(bool alongZ,float span,float height,float depth)
            => alongZ ? new Vector3(depth,height,span) : new Vector3(span,height,depth);

        static Transform Detail(Transform parent,string label,Vector3 point,Vector3 size,Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = label;
            cube.transform.SetParent(parent,false);
            cube.transform.localPosition = point;
            cube.transform.localScale = size;
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(cube.GetComponent<BoxCollider>());
            return cube.transform;
        }
    }
}
