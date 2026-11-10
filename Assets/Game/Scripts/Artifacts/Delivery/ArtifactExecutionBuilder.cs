using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy
{
    public static class ArtifactExecutionBuilder
    {
        public static IArtifactExecution Build(ArtifactDefinition definition,ArtifactUseMode mode,Transform actor,Ray aim,bool authority,ArtifactDeliverySettings settings=null)
            => new Execution(definition,mode,actor,aim,authority,settings);
        private sealed class Execution : IArtifactExecution
        {
            private readonly ArtifactDefinition definition;
            private readonly ArtifactUseMode mode;
            private readonly Transform actor;
            private readonly Ray aim;
            private readonly bool authority;
            private readonly ArtifactDeliverySettings settings;
            private ArtifactTargetSelection selection;
            private readonly Vector3 originOffset;
            private readonly List<ArtifactGameplayEffect> effects=new List<ArtifactGameplayEffect>();
            public Execution(ArtifactDefinition d,ArtifactUseMode m,Transform a,Ray r,bool auth,ArtifactDeliverySettings s)
            { definition=d;mode=m;actor=a;aim=r;authority=auth;settings=s;originOffset=a?r.origin-a.position:Vector3.zero; }
            public bool Validate(out string reason)
            {
                reason=null;effects.Clear();
                if (!authority || !definition || !actor || !ArtifactTargetResolver.Finite(aim.origin) || !ArtifactTargetResolver.Finite(aim.direction)) { reason="Invalid authority or actor";return false; }
                if (settings && !settings.Valid) { reason="Invalid delivery settings";return false; }
                var manager=actor.GetComponent<NetworkObject>()?.NetworkManager;
                if(manager && manager.IsListening && settings)
                {
                    if(!manager.IsServer || manager.ShutdownInProgress){reason="Server is unavailable";return false;}
                    if(mode!=ArtifactUseMode.Self && settings.Delivery==ArtifactDeliveryKind.Projectile && !manager.NetworkConfig.Prefabs.Contains(settings.Projectile.gameObject)){reason="Projectile prefab is not registered";return false;}
                    if((settings.DelaySeconds>0||settings.Repetitions>1) && (!settings.EffectJobPrefab || !manager.NetworkConfig.Prefabs.Contains(settings.EffectJobPrefab.gameObject))){reason="Effect job prefab is not registered";return false;}
                }
                var rules=settings ? settings.Targeting(mode) : new ArtifactTargeting();
                var self=actor.GetComponent<ArtifactTarget>();
                bool retain=definition.LockTargetAtStart && selection!=null;
                if(retain)
                {
                    Vector3 currentOrigin=actor.position+originOffset;
                    foreach(var target in selection.Targets)
                        if(!ArtifactTargetResolver.Allowed(self,target,rules)||(mode!=ArtifactUseMode.Self && ((target.Position-currentOrigin).sqrMagnitude>rules.Range*rules.Range
                            ||(rules.LineOfSight&&!ArtifactTargetResolver.ClearLine(currentOrigin,target.Position,actor,target.transform,rules.ObstacleMask)))))
                        {reason="Locked target is no longer valid";return false;}
                    if(selection.Targets.Count==0 && ((selection.Point-currentOrigin).sqrMagnitude>rules.Range*rules.Range
                        ||(rules.LineOfSight&&!ArtifactTargetResolver.ClearLine(currentOrigin,selection.Point,actor,null,rules.ObstacleMask))))
                    {reason="Locked point is no longer valid";return false;}
                    if(selection.Targets.Count==1)selection.Point=selection.Targets[0].Position;
                }
                else if (mode==ArtifactUseMode.Self)
                {
                    selection=new ArtifactTargetSelection{Point=self ? self.Position : actor.position};
                    if (!self || !ArtifactTargetResolver.Allowed(self,self,rules)) { reason="Self target not permitted";return false; }
                    selection.Targets.Add(self);
                }
                else selection=ArtifactTargetResolver.Resolve(self,aim.origin,aim.direction,aim.origin+aim.direction.normalized*rules.Range,rules);
                if (!selection.Accepted) { reason=selection.Rejection;return false; }
                var conflicts=new HashSet<string>();
                foreach (var asset in definition.Effects(mode))
                {
                    if (!(asset is ArtifactGameplayEffect effect)) { reason="Unsupported or missing effect";return false; }
                    if (!string.IsNullOrEmpty(effect.ConflictKey) && !conflicts.Add(effect.ConflictKey)) { reason="Conflicting effects";return false; }
                    effects.Add(effect);
                }
                if (effects.Count==0) { reason="No effects configured";return false; }
                if (mode!=ArtifactUseMode.Self && settings && settings.Delivery==ArtifactDeliveryKind.Projectile)
                {
                    // Launch eligibility is independent of a future impact; invalid impacts spend the launch cost.
                    return true;
                }
                return ValidateEffects(effects,actor,selection.Targets,selection.Point,out reason);
            }
            public void Commit(ulong activationId)
            {
                if (mode!=ArtifactUseMode.Self && settings && settings.Delivery==ArtifactDeliveryKind.Projectile)
                {
                    Vector3 launchOrigin = definition.LockTargetAtStart ? actor.position + originOffset : aim.origin;
                    Vector3 launchDirection = definition.LockTargetAtStart ? selection.Point - launchOrigin : aim.direction;
                    if (launchDirection.sqrMagnitude < .000001f) launchDirection = aim.direction;
                    launchDirection.Normalize();
                    ArtifactProjectile p;
                    var manager=actor.GetComponent<NetworkObject>()?.NetworkManager;
                    if (manager && manager.IsListening)
                    {
                        if (!manager.IsServer) throw new InvalidOperationException("Only server launches projectile");
                        var spawned=manager.SpawnManager.InstantiateAndSpawn(settings.Projectile.GetComponent<NetworkObject>(),destroyWithScene:true,position:launchOrigin,rotation:Quaternion.LookRotation(launchDirection));
                        if(!spawned)throw new InvalidOperationException("Projectile prefab is not registered");
                        p=spawned.GetComponent<ArtifactProjectile>();
                    }
                    else p=UnityEngine.Object.Instantiate(settings.Projectile,launchOrigin,Quaternion.LookRotation(launchDirection));
                    var capturedEffects=new List<ArtifactGameplayEffect>(effects);var capturedActor=actor;var rules=settings.Targeting(mode);var self=actor.GetComponent<ArtifactTarget>();
                    float delay=settings.DelaySeconds, interval=settings.RepeatInterval;int count=settings.Repetitions;var jobPrefab=settings.EffectJobPrefab;
                    if (!p.Launch(launchOrigin,launchDirection*settings.ProjectileSpeed,actor,(target,point)=>
                    {
                        if (target ? !ArtifactTargetResolver.Allowed(self,target,rules) : rules.RequiresTarget) return;
                        var targets=new List<ArtifactTarget>();
                        if(target) targets.Add(target);
                        if (ValidateEffects(capturedEffects,capturedActor,targets,point,out _)) ArtifactEffectJob.Dispatch(capturedEffects,capturedActor,targets,point,activationId,delay,count,interval,manager,jobPrefab);
                    })) { UnityEngine.Object.Destroy(p.gameObject);throw new InvalidOperationException("Projectile launch failed"); }
                }
                else ArtifactEffectJob.Dispatch(new List<ArtifactGameplayEffect>(effects),actor,new List<ArtifactTarget>(selection.Targets),selection.Point,activationId,
                    settings ? settings.DelaySeconds : 0,settings ? settings.Repetitions : 1,settings ? settings.RepeatInterval : 1,actor.GetComponent<NetworkObject>()?.NetworkManager,settings ? settings.EffectJobPrefab : null);
            }
        }
        internal static bool ValidateEffects(List<ArtifactGameplayEffect> effects,Transform actor,List<ArtifactTarget> targets,Vector3 point,out string reason)
        {
            reason=null;bool any=false;
            foreach(var effect in effects)
            {
                if(targets.Count==0)
                { bool valid=effect.CanApply(new ArtifactEffectContext(actor,null,point),out reason);if(!valid&&!effect.Optional)return false;any|=valid; }
                foreach(var target in targets)
                { bool valid=target && effect.CanApply(new ArtifactEffectContext(actor,target,point),out reason);if(!valid&&!effect.Optional){reason=reason??"Target unavailable";return false;}any|=valid; }
            }
            if(!any)reason="No applicable effects";else reason=null;
            return any;
        }
    }
}
