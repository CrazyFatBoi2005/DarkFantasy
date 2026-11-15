using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class FarmHeadlandWagonPass
    {
        private const string Art = "Assets/Game/Art/FarmDraughtHorse";
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var path = UnityEngine.Object.FindObjectsByType<WaypointPath>().Single(p=>p.name=="Main approach");
            var wagon = UnityEngine.Object.FindAnyObjectByType<FarmRoadWagon>();
            var vehicle = (Transform)new SerializedObject(wagon).FindProperty("vehicle").objectReferenceValue;
            if (vehicle.Find("Draught horse") || path.Points[0].position.z < -160)
                throw new InvalidOperationException("The headland route has already been restored.");
            const string review = "output/coastal-review";
            Directory.CreateDirectory(review);
            File.Copy(scene.path, review + "/Before.unity", true);
            Physics.SyncTransforms();
            var ground = path.GroundColliders.Single();
            Vector3 Grounded(Vector3 p, float offset = 0)
            {
                if (!ground.Raycast(new Ray(new Vector3(p.x, 50, p.z), Vector3.down), out var hit, 120))
                    throw new InvalidOperationException("Missing ground on headland at " + p);
                return hit.point + Vector3.up * offset;
            }

            // Recover the previous headland alignment from the route correction, onto the current terrain mask.
            var extension = new[] { new Vector3(-16,0,-164), new Vector3(-12.4f,0,-151),
                new Vector3(-6.6f,0,-142), new Vector3(.4f,0,-131), new Vector3(3.8f,0,-121) };
            var pointsEditor = new SerializedObject(path);
            var points = pointsEditor.FindProperty("points");
            for (int i = extension.Length - 1; i >= 0; i--)
            {
                var waypoint = Group(path.transform, "Headland point " + (i+1), Vector3.zero);
                waypoint.position = Grounded(extension[i]);
                points.InsertArrayElementAtIndex(0);
                points.GetArrayElementAtIndex(0).objectReferenceValue = waypoint;
                waypoint.SetSiblingIndex(0);
            }
            pointsEditor.ApplyModifiedPropertiesWithoutUndo();
            if (!WaypointPathEditor.TrySampleCenterline(path.Points.Select(p=>p.position).ToArray(),
                float.MaxValue, .5f, out var curve, out string error, path.Smoothness))
                throw new InvalidOperationException(error);
            var route = curve.Where(p=>p.z < -33).Reverse().Select(p=>Grounded(p,.025f)).ToArray();
            if (route.Length < 200 || route[^1].z > -160 || route[0].z < -34)
                throw new InvalidOperationException("The cart must pass the portal and finish around the headland bend.");
            for (int i=1; i<route.Length; i++)
            {
                Vector3 travel = route[i]-route[i-1];
                if (travel.z >= 0 || Vector3.Angle(Vector3.ProjectOnPlane(travel,Vector3.up),travel)>28)
                    throw new InvalidOperationException("Headland road reverses or exceeds the cart slope at "+route[i]);
                var cross = Vector3.Cross(Vector3.up,travel).normalized;
                foreach (float side in new[]{-1.2f,1.2f})
                    if (Mathf.Abs(Grounded(route[i]+cross*side).y-route[i].y)>.48f)
                        throw new InvalidOperationException("Headland lacks stable wheel width at "+route[i]);
            }
            wagon.Configure(vehicle, route);
            BuildHorse(wagon, vehicle);
            if (!WaypointPathMaskBaker.Bake(scene,out string message)) throw new InvalidOperationException(message);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save headland and wagon.");
            File.WriteAllText(review + "/wagon.txt", $"{message}\nWagon {route.Length} ground-supported samples, {route[0]:F2} through {route[^1]:F2}.\n");
        }

        private static readonly Ring[] Body = {
            R(0,1.23f,-1.04f,.13f,.25f), R(0,1.29f,-.84f,.35f,.39f),
            R(0,1.27f,-.50f,.43f,.44f), R(0,1.26f,.07f,.39f,.43f),
            R(0,1.30f,.56f,.36f,.46f), R(0,1.28f,.82f,.25f,.35f), R(0,1.28f,.96f,.14f,.24f)
        };

        private static void BuildHorse(FarmRoadWagon wagon, Transform vehicle)
        {
            if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder("Assets/Game/Art", "FarmDraughtHorse");
            var horse=Group(vehicle,"Draught horse", new Vector3(0,.016f,2.71f));
            var coat=Material("Charcoal bay coat", new Color(.32f,.214f,.17f));
            var mane=Material("Mane, muzzle and hooves", new Color(.145f,.105f,.088f));
            var tack=Material("Creased harness leather",new Color(.27f,.195f,.137f));
            var nose=Material("Weathered muzzle",new Color(.23f,.194f,.165f));
            Skin(horse,"Barrel and shoulders", coat, false, Body);
            var head=Group(horse,"Poll and jaw",new Vector3(0,1.52f,.55f));
            Skin(head,"Neck and withers", coat,true,R(0,-.39f,.09f,.265f,.31f),R(0,-.13f,.03f,.252f,.40f),
                R(0,.13f,.20f,.208f,.31f), R(0,.40f,.39f,.165f,.22f), R(0,.58f,.49f,.117f,.145f));
            Skin(head,"Sloping forehead and muzzle",coat,false,R(0,.52f,.37f,.108f,.124f),R(0,.52f,.50f,.174f,.207f),
                R(0,.45f,.66f,.126f,.179f),R(0,.32f,.85f,.106f,.141f),R(0,.27f,1.01f,.12f,.113f),
                R(0,.27f,1.085f,.105f,.078f));
            Skin(head,"Muzzle",nose,false,R(0,.268f,.958f,.112f,.107f),R(0,.268f,1.02f,.125f,.111f),R(0,.268f,1.093f,.095f,.077f));
            Skin(head,"Low mane",mane,true,R(0,.0f,-.35f,.075f,.084f),R(0,.23f,-.13f,.075f,.12f),
                R(0,.45f,.15f,.067f,.143f),R(0,.66f,.37f,.058f,.112f),R(0,.705f,.51f,.04f,.046f));
            Skin(horse,"Ragged tail",mane,true,R(0,.42f,-1.34f,.035f,.031f),R(0,.67f,-1.37f,.088f,.081f),
                R(0,1.04f,-1.25f,.11f,.094f),R(0,1.35f,-1.05f,.09f,.09f),R(0,1.49f,-.91f,.06f,.039f));
            var legs=new Transform[4]; var shins=new Transform[4];
            for (int i=0;i<4;i++)
            {
                bool fore=i<2; float side=i%2==0 ? -1 : 1;
                string label=(fore?"Front":"Hind")+(side<0?" left":" right");
                if (fore) SkinSides(head,label+" ear",coat,true,5,R(.12f*side,.627f,.49f,.052f,.065f),
                    R(.148f*side,.742f,.487f,.041f,.049f), R(.157f*side,.855f,.51f,.009f,.012f));
                if (fore)
                    Skin(head,label+" eye",mane,false,R(.146f*side,.527f,.595f,.013f,.012f),
                        R(.143f*side,.527f,.622f,.020f,.021f),R(.135f*side,.527f,.651f,.012f,.012f));
                legs[i]=Group(horse,label+" thigh",new Vector3((fore?.255f:.285f)*side,fore?1.08f:1.15f,fore?.63f:-.71f));
                Vector3 knee = new Vector3(0,fore?-.52f:-.59f,fore?-.015f:-.09f);
                Skin(legs[i],label+" upper leg",coat,true,R(0,knee.y-.028f,knee.z,.077f,.091f),
                    R(.024f*side,knee.y+.18f,fore?.037f:.08f,.097f,.113f),
                    R(0,-.14f,fore?.005f:.018f,fore?.115f:.183f,fore?.146f:.206f),
                    R(-.046f*side,.21f,-.045f,fore?.165f:.214f,fore?.196f:.242f));
                shins[i]=Group(legs[i],label+" pastern",knee);
                Skin(shins[i],label+" cannon bone",coat,true,R(0,-.451f,.038f,.061f,.071f),
                    R(0,-.208f,.002f,.050f,.057f),R(0,.073f,0,.076f,.082f));
                SkinSides(shins[i],label+" hoof",mane,true,6,R(0,-.552f,.054f,.082f,.101f),
                    R(0,-.474f,.049f,.084f,.095f),R(0,-.412f,.036f,.061f,.065f));
                if (!fore) continue;
                SkinSides(horse,label+" trace",tack,false,4,R(side*.38f,.42f,-1.66f,.036f,.041f),
                    R(side*.425f,.69f,-.6f,.036f,.029f),R(side*.345f,.86f,.57f,.035f,.043f));
                SkinSides(horse,label+" collar",tack,true,6,R(side*.256f,.835f,.86f,.075f,.064f),
                    R(side*.33f,1.26f,.845f,.079f,.082f),R(side*.196f,1.58f,.84f,.071f,.083f),
                    R(side*.09f,1.779f,.803f,.062f,.062f));
            }
            Skin(horse,"Breast strap",tack,true,R(0,.835f,.917f,.285f,.031f),R(0,.924f,.917f,.28f,.048f));
            wagon.ConfigureHorse(horse,head,legs,shins);
        }

        private readonly struct Ring
        {
            public readonly Vector3 Center;
            public readonly float Side, Radius;
            public Ring(Vector3 center,float side,float radius) { Center=center; Side=side; Radius=radius; }
        }
        private static Ring R(float x,float y,float z,float side,float radius)=>new(new Vector3(x,y,z),side,radius);
        private static Transform Group(Transform parent,string name,Vector3 local)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=local;return t;
        }

        private static Material Material(string name,Color color)
        {
            string path=Art+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
                AssetDatabase.CreateAsset(material,path);
            }
            material.SetColor("_BaseColor",color);
            material.SetFloat("_Smoothness",.08f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Skin(Transform parent,string name,Material material,bool vertical,params Ring[] rings)
            => SkinSides(parent,name,material,vertical,8,rings);

        private static void SkinSides(Transform parent,string name,Material material,bool vertical,int sides,params Ring[] rings)
        {
            var positions=new Vector3[rings.Length*sides];
            for(int j=0;j<rings.Length;j++)
            for(int k=0;k<sides;k++)
            {
                float angle=(k+.5f)*2*Mathf.PI/sides;
                positions[j*sides+k]=rings[j].Center+Vector3.right*(rings[j].Side*Mathf.Cos(angle))
                    +(vertical?Vector3.back:Vector3.up)*(rings[j].Radius*Mathf.Sin(angle));
            }
            var vertices=new List<Vector3>();
            var indices=new List<int>();
            void Face(int p,int q,int r) {indices.Add(vertices.Count);indices.Add(vertices.Count+1);indices.Add(vertices.Count+2);
                vertices.Add(positions[p]);vertices.Add(positions[q]);vertices.Add(positions[r]);}
            for(int j=0;j<rings.Length-1;j++)
            for(int k=0;k<sides;k++)
            {
                int p=j*sides+k,q=j*sides+(k+1)%sides;
                Face(p,q,q+sides);Face(p,q+sides,p+sides);
            }
            for (int k=1;k<sides-1;k++) {int end=(rings.Length-1)*sides;Face(0,k+1,k);Face(end,end+k,end+k+1);}
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            string meshPath=Art+"/"+name+".asset";
            var previous=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(previous){EditorUtility.CopySerialized(mesh,previous);UnityEngine.Object.DestroyImmediate(mesh);mesh=previous;}
            else AssetDatabase.CreateAsset(mesh,meshPath);
            var piece=Group(parent,name,Vector3.zero);
            piece.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            piece.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
    }
}
