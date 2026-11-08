using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class FranksFarmArchitecture
    {
        public static void DetailFurniture()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open saved farm outside Play.");
            EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksFarm_before_furniture.unity"),true);
            const string label="Detail | Furniture joinery and household wear";
            foreach(var r in scene.GetRootGameObjects().Where(r=>r.name==label))UnityEngine.Object.DestroyImmediate(r);
            Group(label);meshes.Clear();
            wood=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Old_oak.mat");
            iron=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Black_iron.mat");
            linen=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Linen.mat");
            var oak=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Floor_oak_B.mat");
            var redCloth=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Faded_red_cloth.mat");
            var objects=SceneObjects(scene).ToArray();int tables=0,chests=0;
            foreach(var table in objects.Where(g=>g.name=="Table_Large"))
            {
                var b=FurnitureBounds(table);
                // Preserve the tilted story table; its letter and broken silhouette are authored separately.
                if(b.center.z<6)continue;
                tables++;
                float top=b.max.y+.012f;
                for(int i=1;i<5;i++)Box("Recessed tabletop plank joint",new Vector3(b.min.x+b.size.x*i/5,top,b.center.z),new Vector3(.018f,.008f,b.size.z*.94f),iron,false);
                foreach(float x in new[]{b.min.x+.12f,b.max.x-.12f})
                {
                    Box("Forged table end strap",new Vector3(x,top+.012f,b.center.z),new Vector3(.085f,.02f,b.size.z*.96f),iron,false);
                    foreach(float z in new[]{b.min.z+.15f,b.max.z-.15f})Box("Square iron fastening",new Vector3(x,top+.03f,z),new Vector3(.065f,.035f,.065f),iron,false);
                }
                // Broad, uneven wear patches survive the 224-line presentation.
                for(int i=0;i<4;i++)
                {
                    var scar=Box("Worn table edge",new Vector3(b.center.x-b.size.x*.25f+i*b.size.x*.14f,top,b.min.z+.05f),new Vector3(.18f+i*.025f,.009f,.045f),oak,false);
                    scar.transform.rotation=Quaternion.Euler(0,i*7-10,0);
                }
                var patch=Box("Old apron repair",new Vector3(b.center.x+b.size.x*.23f,b.max.y-.24f,b.min.z-.018f),new Vector3(.46f,.14f,.045f),wood,false);
                patch.transform.rotation=Quaternion.Euler(0,0,-8);
                foreach(float dx in new[]{-.16f,.16f})Box("Repair peg",patch.transform.position+new Vector3(dx,0,-.03f),new Vector3(.055f,.055f,.025f),iron,false);
            }
            foreach(var chest in objects.Where(g=>g.name=="Chest_Wood"))
            {
                chests++;var b=FurnitureBounds(chest);
                foreach(float x in new[]{b.min.x+b.size.x*.2f,b.max.x-b.size.x*.2f})
                {
                    Box("Chest lid iron band",new Vector3(x,b.max.y+.012f,b.center.z),new Vector3(.07f,.025f,b.size.z*.94f),iron,false);
                    Box("Chest front iron band",new Vector3(x,b.center.y,b.min.z-.015f),new Vector3(.07f,b.size.y*.83f,.025f),iron,false);
                }
                Box("Chest latch plate",new Vector3(b.center.x,b.max.y-b.size.y*.28f,b.min.z-.035f),new Vector3(.14f,.2f,.045f),iron,false);
                Box("Chest latch catch",new Vector3(b.center.x,b.max.y-b.size.y*.35f,b.min.z-.065f),new Vector3(.06f,.045f,.045f),oak,false);
            }
            foreach(var cabinet in objects.Where(g=>g.name=="Cabinet"))
            {
                var b=FurnitureBounds(cabinet);float x=b.max.x+.02f;
                foreach(float z in new[]{b.center.z-.15f,b.center.z+.15f})
                {
                    Box("Cabinet handle backing",new Vector3(x,b.center.y,z),new Vector3(.035f,.24f,.085f),iron,false);
                    Box("Cabinet pull",new Vector3(x+.05f,b.center.y,z),new Vector3(.055f,.13f,.04f),iron,false);
                }
                foreach(float y in new[]{b.min.y+.22f,b.max.y-.22f})foreach(float z in new[]{b.min.z+.12f,b.max.z-.12f})
                    Box("Cabinet strap hinge",new Vector3(x,y,z),new Vector3(.035f,.08f,.23f),iron,false);
            }
            // Give the existing nursery dolls articulated cloth limbs and contrasting collars.
            foreach(var doll in objects.Where(g=>g.name=="Doll body"))
            {
                var b=FurnitureBounds(doll);var p=b.center;
                foreach(float side in new[]{-1f,1f})
                {
                    Beam("Stitched doll arm",p+new Vector3(side*.1f,.1f,0),p+new Vector3(side*.23f,-.07f,.015f),.07f,linen);
                    Beam("Cloth doll foot",new Vector3(p.x+side*.065f,b.min.y+.02f,p.z),new Vector3(p.x+side*.08f,b.min.y+.02f,p.z-.15f),.08f,linen);
                }
                Box("Doll cloth collar",new Vector3(p.x,b.max.y-.025f,p.z-.015f),new Vector3(.24f,.055f,.15f),redCloth,false);
            }
            PersistMeshes();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            ValidateFarmV3();
            File.WriteAllText("output/franks-farm-furniture/complete.txt",$"Detailed {tables} tables, {chests} chests, cabinet fittings and nursery dolls. {meshes.Count} decorative meshes. Existing collision and lighting preserved.");
            Debug.Log("[FarmFurniture] Saved details and passed route validation.");
        }
        static Bounds FurnitureBounds(GameObject go)
        {
            var renderers=go.GetComponentsInChildren<Renderer>();
            if(renderers.Length==0)throw new InvalidOperationException("Furniture has no renderer: "+go.name);
            var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;
        }
    }
}
