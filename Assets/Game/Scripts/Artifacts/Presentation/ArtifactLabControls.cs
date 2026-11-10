using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy
{
    public sealed class ArtifactLabControls : MonoBehaviour
    {
        [SerializeField] private Key eventKey=Key.T;
        [SerializeField] private Key rechargeKey=Key.Y;
        private ulong sequence;
        private void Update()
        {
            var keyboard=Keyboard.current;if(keyboard==null)return;
            bool fire=keyboard[eventKey].wasPressedThisFrame;bool recharge=keyboard[rechargeKey].wasPressedThisFrame;
            if(!fire&&!recharge)return;
            var manager=GetComponent<NetworkManager>()??Object.FindAnyObjectByType<NetworkManager>();
            if(manager&&manager.IsListening&&!manager.IsServer)return;
            foreach(var body in Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None))
            {
                if(!body.Local)continue;
                var hands=body.GetComponent<ItemHands>();if(!hands||!hands.Held)continue;
                var artifact=hands.Held.GetComponent<NetworkArtifact>();if(!artifact)continue;
                if(recharge){artifact.ServerRecharge(ArtifactUseMode.Primary,1);return;}
                var camera=hands.OwnerViewCamera;if(!camera)return;
                artifact.ServerEventUse(ArtifactUseMode.Primary,body.transform,camera.ViewportPointToRay(new Vector3(.5f,.5f)),++sequence);return;
            }
        }
        private void OnGUI()=>GUI.Label(new Rect(12,140,700,24),"Artifact lab: LMB use / F self / T trusted event (host) / Y recharge +1 (host). Test settings.");
    }
}
