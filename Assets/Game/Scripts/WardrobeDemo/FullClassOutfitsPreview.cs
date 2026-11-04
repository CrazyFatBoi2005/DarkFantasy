using UnityEngine;
namespace DarkFantasy.WardrobeDemo
{
    public sealed class FullClassOutfitsPreview : MonoBehaviour
    {
        [SerializeField] private Transform[] actors;
        [SerializeField] private Camera reviewCamera;
        [Header("Preview proportions")]
        [SerializeField, Range(.8f, 1.3f), Tooltip("Visual comparison only; does not change gameplay stats or colliders.")] private float strongmanScale = 1.1f;
        [SerializeField, Range(.8f, 1.3f)] private float rogueScale = .92f;
        private int selected=-1;
        public void Configure(Transform[] models,Camera camera){actors=models;reviewCamera=camera;ApplyProportions();}
        private void OnValidate(){ApplyProportions();}
        private void ApplyProportions()
        {
            if(actors==null||actors.Length!=4)return;
            for(int i=0;i<actors.Length;i++)
                if(actors[i]!=null)actors[i].localScale=Vector3.one*(i==0?strongmanScale:i==2?rogueScale:1f);
        }
        public void Show(int index)
        {
            selected=index;
            for(int i=0;i<actors.Length;i++)actors[i].gameObject.SetActive(index<0||i==index);
            var target=new Vector3(0,1.15f,0);float size=2.4f;
            if(index>=0){var bounds=new Bounds(actors[index].position,Vector3.zero);foreach(var r in actors[index].GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);target=bounds.center;size=Mathf.Max(1.05f,bounds.size.y*.56f);}
            reviewCamera.orthographicSize=size;reviewCamera.transform.position=target+new Vector3(0,.15f,8);reviewCamera.transform.LookAt(target);
        }
        public void Turn(float degrees){if(selected>=0)actors[selected].Rotate(Vector3.up,degrees,Space.World);else foreach(var actor in actors)actor.Rotate(Vector3.up,degrees,Space.World);}
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,12,440,100),GUI.skin.box);GUILayout.Label("Четыре класса · по 7 предметов");GUILayout.BeginHorizontal();if(GUILayout.Button("Все"))Show(-1);for(int i=0;i<actors.Length;i++)if(GUILayout.Button(actors[i].name))Show(i);GUILayout.EndHorizontal();GUILayout.BeginHorizontal();if(GUILayout.Button("↶ 45°"))Turn(-45);if(GUILayout.Button("45° ↷"))Turn(45);GUILayout.EndHorizontal();GUILayout.EndArea();
        }
    }
}
