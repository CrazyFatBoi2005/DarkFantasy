using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using UnityEngine;

namespace DarkFantasy.WardrobeDemo
{
    /// <summary>Isolated proof scene: one real skeleton drives body, garment and ragdoll.</summary>
    [DefaultExecutionOrder(300)]
    public sealed class SkinnedWardrobeDemoController : MonoBehaviour
    {
        public GameObject Player;
        public CharacterWardrobe Wardrobe;
        public WardrobeItem Shirt;
        private PlayerZombieMover mover;
        private ZombieRagdoll ragdoll;
        private Transform elbow;
        private Quaternion elbowRest;
        private bool walking;
        private bool bent;
        private string status="Рубашка использует кости тела. Отдельной физики ткани нет.";

        private void Start()
        {
            mover=Player.GetComponent<PlayerZombieMover>();ragdoll=Player.GetComponent<ZombieRagdoll>();
            var animator=Wardrobe.ModelRoot.GetComponent<Animator>();elbow=animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);elbowRest=elbow.localRotation;
            mover.Autopilot=true;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        private void Update()
        {
            if(mover==null)return;
            mover.AutoMove=walking && !ragdoll.Dead?Vector2.up:Vector2.zero;
            mover.AutoTurn=walking && !ragdoll.Dead?.25f:0f;
        }
        private void LateUpdate()
        {
            if(bent && elbow!=null && !ragdoll.Dead)elbow.localRotation=elbowRest*Quaternion.Euler(0,0,-70f);
        }
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12,12,370,270),GUI.skin.box);
            GUILayout.Label("Рубашка на общем скелете");
            if(GUILayout.Button(Wardrobe.GetEquippedInstance("torso")==null?"Надеть рубашку":"Снять рубашку"))ToggleShirt();
            if(GUILayout.Button(walking?"Остановить ходьбу":"Идти по кругу"))walking=!walking;
            if(GUILayout.Button(bent?"Вернуть локоть":"Согнуть левый локоть"))ToggleElbow();
            if(GUILayout.Button("Проверить падение и вставание"))Fall();
            GUILayout.Label(status);GUILayout.EndArea();
        }
        public void ToggleShirt()
        {
            if(Wardrobe.GetEquippedInstance("torso")!=null)Wardrobe.Unequip("torso");
            else if(!Wardrobe.Equip(Shirt))status=Wardrobe.LastError;
        }
        public void ToggleElbow()
        {
            bent=!bent;if(!bent && elbow!=null && !ragdoll.Dead)elbow.localRotation=elbowRest;
        }
        public void Fall()
        {
            walking=false;bent=false;
            status=ragdoll.KnockDown(Vector3.forward*1.5f,1.2f)?"Тело и рубашка падают на одном скелете.":"Сначала дождитесь завершения вставания.";
        }
    }
}
