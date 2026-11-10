using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy
{
    public struct ArtifactEffectJobSnapshot : INetworkSerializable,IEquatable<ArtifactEffectJobSnapshot>
    {
        public ulong Activation;
        public int Completed,Total;
        public double NextAt;
        public Vector3 Point;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T:IReaderWriter
        {s.SerializeValue(ref Activation);s.SerializeValue(ref Completed);s.SerializeValue(ref Total);s.SerializeValue(ref NextAt);s.SerializeValue(ref Point);}
        public bool Equals(ArtifactEffectJobSnapshot x)=>Activation==x.Activation&&Completed==x.Completed&&Total==x.Total&&NextAt==x.NextAt&&Point==x.Point;
    }
    [RequireComponent(typeof(NetworkObject))]
    public sealed class ArtifactEffectJob : NetworkBehaviour
    {
        private readonly NetworkVariable<ArtifactEffectJobSnapshot> snapshot=new NetworkVariable<ArtifactEffectJobSnapshot>();
        private List<ArtifactGameplayEffect> effects;
        private List<ArtifactTarget> targets;
        private Transform actor;
        private NetworkManager session;
        private ArtifactEffectJobSnapshot current;
        private float interval;
        private bool running,networked;
        public ArtifactEffectJobSnapshot Snapshot=>IsSpawned?snapshot.Value:current;
        public event Action<ArtifactEffectJobSnapshot> StateChanged;
        private double Now=>session&&session.IsListening?session.ServerTime.Time:Time.timeAsDouble;
        public override void OnNetworkSpawn(){snapshot.OnValueChanged+=Changed;StateChanged?.Invoke(snapshot.Value);}
        public override void OnNetworkDespawn(){snapshot.OnValueChanged-=Changed;running=false;effects=null;targets=null;}
        private void Changed(ArtifactEffectJobSnapshot oldValue,ArtifactEffectJobSnapshot newValue)=>StateChanged?.Invoke(newValue);
        public static void Dispatch(List<ArtifactGameplayEffect> effects,Transform actor,List<ArtifactTarget> targets,Vector3 point,ulong activation,float delay,int repetitions,float interval,NetworkManager manager=null,ArtifactEffectJob prefab=null)
        {
            if(delay<=0&&repetitions==1){Execute(effects,actor,targets,point,activation,0);return;}
            ArtifactEffectJob job;
            if(manager&&manager.IsListening)
            {
                if(!manager.IsServer||manager.ShutdownInProgress||!prefab||!manager.NetworkConfig.Prefabs.Contains(prefab.gameObject))throw new InvalidOperationException("No authoritative effect-job prefab");
                var obj=manager.SpawnManager.InstantiateAndSpawn(prefab.NetworkObject,destroyWithScene:true,position:point);
                if(!obj)throw new InvalidOperationException("Could not spawn effect job");
                job=obj.GetComponent<ArtifactEffectJob>();
            }
            else job=new GameObject("Artifact committed effects").AddComponent<ArtifactEffectJob>();
            job.effects=effects;job.actor=actor;job.targets=targets;job.interval=interval;job.session=manager;job.networked=manager&&manager.IsListening;
            job.current=new ArtifactEffectJobSnapshot{Activation=activation,Total=repetitions,NextAt=job.Now+delay,Point=point};job.running=true;
            if(job.IsSpawned)job.snapshot.Value=job.current;
        }
        private void Update()
        {
            if(!running||(IsSpawned&&!IsServer))return;
            if(networked&&(!session||!session.IsListening||session.ShutdownInProgress)){Finish();return;}
            if(Now<current.NextAt)return;
            if(!TryExecuteTick(effects,actor,targets,current.Point,current.Activation,current.Completed,out var error))
            {
                if(error!=null)Debug.LogException(error,this);
                Finish();return;
            }
            current.Completed++;current.NextAt+=interval;
            if(current.Completed>=current.Total){Finish();return;}
            if(IsSpawned)snapshot.Value=current;else StateChanged?.Invoke(current);
        }
        public static bool TryExecuteTick(List<ArtifactGameplayEffect> effects,Transform actor,List<ArtifactTarget> targets,Vector3 point,ulong activation,int tick,out Exception error)
        {
            error=null;
            try
            {
                if(!ArtifactExecutionBuilder.ValidateEffects(effects,actor,targets,point,out _))return false;
                Execute(effects,actor,targets,point,activation,tick);return true;
            }
            catch(Exception failure){error=failure;return false;}
        }
        private void Finish()
        {running=false;effects=null;targets=null;if(IsSpawned&&IsServer&&!NetworkManager.ShutdownInProgress)NetworkObject.Despawn();else Destroy(gameObject);}
        private static void Execute(List<ArtifactGameplayEffect> effects,Transform actor,List<ArtifactTarget> targets,Vector3 point,ulong activation,int tick)
        {
            foreach(var effect in effects)
            {
                if(targets.Count==0){var context=new ArtifactEffectContext(actor,null,point,activation,tick);if(!effect.Optional||effect.CanApply(context,out _))effect.Apply(context);}
                foreach(var target in targets){var context=new ArtifactEffectContext(actor,target,point,activation,tick);if(!effect.Optional||effect.CanApply(context,out _))effect.Apply(context);}
            }
        }
    }
}
