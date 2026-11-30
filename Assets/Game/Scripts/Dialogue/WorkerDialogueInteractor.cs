using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Interaction;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.Dialogue
{
    [DefaultExecutionOrder(-200),RequireComponent(typeof(PlayerActionLocks))]
    public sealed class WorkerDialogueInteractor : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private ConveyorLevel level;
        [SerializeField,Min(.5f)] private float reach=3.5f;
        private readonly HashSet<string> flags=new HashSet<string>();
        private WorkerDialogueNpc npc;
        private DialogueSession session;
        private IDisposable lease,releaseGuard;
        private string openedPhase,focusId;
        private EventFocusPlayer focus;
        private int selection,releaseFrame;
        private bool ownsPresentation,inputDispatch;
        private CursorLockMode previousCursor;
        private bool previousCursorVisible;
        private float previousFieldOfView;
        private Vector2 lastPointer;
        private static WorkerDialogueInteractor localPresentationOwner;
        private static int escapeConsumedFrame=-1;
        public static bool ReservesEscape => (localPresentationOwner && (localPresentationOwner.IsTalking || localPresentationOwner.releaseGuard!=null)) || escapeConsumedFrame==Time.frameCount;
        public Camera ViewCamera=>view;
        public WorkerDialogueNpc AimedNpc { get; private set; }
        public bool IsTalking=>npc!=null&&session!=null&&session.Active;
        public void Configure(Camera camera,ConveyorLevel farm){view=camera;level=farm;}
        public static string MapPhase(ConveyorPhase phase)
        {switch(phase){case ConveyorPhase.Arrival:case ConveyorPhase.DayDelivery:return "first_shift";case ConveyorPhase.Rest:return "rest";case ConveyorPhase.NightDelivery:return "night";default:return null;}}
        public static int ResolveQuickChoice(int selection,int slot,int count)
        {int index=selection/4*4+slot;return slot>=0&&slot<4&&index>=0&&index<count?index:-1;}
        private string Phase=>level!=null?MapPhase(level.Phase):"first_shift";
        private bool LocalOwner
        {
            get {var net=GetComponent<Unity.Netcode.NetworkObject>();return !net||!net.IsSpawned||net.IsOwner;}
        }
        public static bool ClosingInputHeld()
        {
            var k=Keyboard.current;var m=Mouse.current;
            return (m!=null&&(m.leftButton.isPressed||m.rightButton.isPressed)) || (k!=null&&(k.fKey.isPressed||k.eKey.isPressed||k[Bindings.MenuConfirm].isPressed||k.spaceKey.isPressed||k[Bindings.Back].isPressed||k.digit1Key.isPressed||k.digit2Key.isPressed||k.digit3Key.isPressed||k.digit4Key.isPressed));
        }
        private void Update()
        {
            AimedNpc=null;
            if(releaseGuard!=null)
            {if(Time.frameCount>releaseFrame&&!ClosingInputHeld()){releaseGuard.Dispose();releaseGuard=null;if(localPresentationOwner==this&&!IsTalking)localPresentationOwner=null;}else return;}
            if(session!=null&&npc==null)Close();
            if(!view||!view.isActiveAndEnabled||!LocalOwner){Close();return;}
            var kb=Keyboard.current;var mouse=Mouse.current;
            if(IsTalking)
            {
                if(!npc.isActiveAndEnabled||Phase!=openedPhase||Vector3.Distance(view.transform.position,npc.transform.position)>reach+1||DarkFantasy.UI.AdaptiveMainMenu.IsOpen
                    || (focus&&focusId!=null&&focus.ActiveEventId!=focusId)){Close();return;}
                if(kb!=null&&kb[Bindings.Back].wasPressedThisFrame){UiAudio.Play(UiCue.Back, .2f);escapeConsumedFrame=Time.frameCount;ProtectClosingInput();Close();return;}
                int count=session.Current.Choices.Count;if(count==0){Close();return;}
                var display=npc.Display;
                bool confirm = kb != null && (Bindings.ConfirmPressed(kb) || kb.spaceKey.wasPressedThisFrame);
                bool number = kb != null && (kb.digit1Key.wasPressedThisFrame || kb.digit2Key.wasPressedThisFrame
                    || kb.digit3Key.wasPressedThisFrame || kb.digit4Key.wasPressedThisFrame);
                bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
                if ((confirm || number || click) && display.RevealText())
                {
                    UiAudio.Play(UiCue.Advance, .17f);
                    return;
                }
                if (display.HasMoreText)
                {
                    if (confirm || (click && display.CaptionAt(mouse.position.ReadValue(), view)))
                    {
                        display.ContinueText();
                        UiAudio.Play(UiCue.Advance, .17f);
                    }
                    return;
                }
                int previousSelection=selection;
                if(kb!=null&&kb[Bindings.MenuNext].wasPressedThisFrame)selection=(selection+1)%count;
                if(kb!=null&&kb[Bindings.MenuPrevious].wasPressedThisFrame)selection=(selection+count-1)%count;
                if(selection!=previousSelection)UiAudio.Play(UiCue.Select,.17f);
                int choice=-1;
                if(mouse!=null)
                {
                    var point=mouse.position.ReadValue();int hovered=display.ChoiceAt(point,view);
                    if((point-lastPointer).sqrMagnitude>1&&hovered>=0)selection=hovered;
                    lastPointer=point;if(mouse.leftButton.wasPressedThisFrame)choice=hovered;
                }
                if(kb!=null)
                {
                    int slot=kb.digit1Key.wasPressedThisFrame?0:kb.digit2Key.wasPressedThisFrame?1:kb.digit3Key.wasPressedThisFrame?2:kb.digit4Key.wasPressedThisFrame?3:-1;
                    if(slot>=0)choice=ResolveQuickChoice(selection,slot,count);
                    if(kb[Bindings.MenuConfirm].wasPressedThisFrame)choice=selection;
                }
                if(choice>=0){inputDispatch=true;try{ChooseIndex(choice);}finally{inputDispatch=false;}return;}
                if(!npc.Refresh(this,session,selection))Close();return;
            }
            if(PlayerActionLocks.Blocks(this)||Phase==null||!DarkFantasy.UI.GameplayCursor.Locked||Time.timeScale<=0||
                DarkFantasy.UI.AdaptiveMainMenu.IsOpen||!DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))return;
            var target = FindAimedNpc();
            if (target && target.CanPreview(Phase, flags))
            {
                AimedNpc = target;
                if (kb != null && kb.fKey.wasPressedThisFrame) Open(target);
            }
        }
        private WorkerDialogueNpc FindAimedNpc()
        {
            var aim = new Ray(view.transform.position, view.transform.forward);
            return InteractionAim.TryHit(aim, reach, transform,
                collider => !collider.isTrigger && collider.GetComponentInParent<WorkerDialogueNpc>(), out var hit)
                ? hit.collider.GetComponentInParent<WorkerDialogueNpc>() : null;
        }

        private void LateUpdate()
        {
            if(IsTalking&&ownsPresentation&&view)view.fieldOfView=Mathf.Lerp(view.fieldOfView,npc.PortraitFieldOfView,1-Mathf.Exp(-Time.unscaledDeltaTime*7));
        }
        public bool Open(WorkerDialogueNpc target)
        {
            if(!target||!target.isActiveAndEnabled||!isActiveAndEnabled||!LocalOwner||IsTalking||releaseGuard!=null||PlayerActionLocks.Blocks(this)||Phase==null||!view||!view.isActiveAndEnabled||!DarkFantasy.UI.GameplayCursor.Locked||Time.timeScale<=0||
                DarkFantasy.UI.AdaptiveMainMenu.IsOpen||!DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))return false;
            if (FindAimedNpc() != target) return false;
            if(!target.TryClaim(this,Phase,flags,out var opened))return false;
            npc=target;session=opened;openedPhase=Phase;selection=0;
            try
            {
                lease=GetComponent<PlayerActionLocks>().Acquire();
                focus=GetComponent<EventFocusPlayer>();
                if(focus)
                {
                    focus.SetView(view);focusId="worker-dialogue-"+Guid.NewGuid().ToString("N");
                    if(!focus.Begin(focusId,target.FaceTarget,target.FaceTarget.position,240,600)){Close();return false;}
                }
                previousFieldOfView=view.fieldOfView;previousCursor=Cursor.lockState;previousCursorVisible=Cursor.visible;ownsPresentation=true;
                localPresentationOwner=this;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                lastPointer=Mouse.current!=null?Mouse.current.position.ReadValue():Vector2.zero;
            }
            catch{Close();throw;}
            UiAudio.Play(UiCue.Open,.38f);
            return true;
        }
        public bool ChooseIndex(int index)
        {
            if(!IsTalking||index<0||index>=session.Current.Choices.Count)return false;
            bool chosen=session.Choose(session.Current.Choices[index].Id,session.Revision);selection=0;
            if(chosen)UiAudio.Play(UiCue.Confirm,.22f);
            if(!session.Active){if(inputDispatch)ProtectClosingInput();Close();}
            else if(!npc.Refresh(this,session,selection))Close();return chosen;
        }
        private void ProtectClosingInput()
        {if(releaseGuard==null)releaseGuard=GetComponent<PlayerActionLocks>().Acquire();releaseFrame=Time.frameCount+1;}
        public void Close()
        {
            AimedNpc=null;
            session?.Close();session=null;if(npc)npc.Release(this);npc=null;
            if(focus&&focusId!=null)focus.Complete(focusId);focusId=null;focus=null;
            if(ownsPresentation)
            {
                if(view)view.fieldOfView=previousFieldOfView;
                if(!DarkFantasy.UI.AdaptiveMainMenu.IsOpen){Cursor.lockState=previousCursor;Cursor.visible=previousCursorVisible;}
                ownsPresentation=false;
            }
            lease?.Dispose();lease=null;if(localPresentationOwner==this&&releaseGuard==null)localPresentationOwner=null;
        }
        private void ReleaseAll(){Close();releaseGuard?.Dispose();releaseGuard=null;if(localPresentationOwner==this)localPresentationOwner=null;}
        private void OnDisable(){ReleaseAll();}
        private void OnDestroy(){ReleaseAll();}
    }
}
