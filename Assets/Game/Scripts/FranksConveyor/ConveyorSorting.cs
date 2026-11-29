using System;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [Serializable]
    public struct ConveyorAnimal
    {
        public string name;
        public string features;
        public int pen;
        public GameObject visual;
    }
    public sealed class ConveyorSorting : MonoBehaviour
    {
        [SerializeField] private ConveyorAnimal[] animals;
        [SerializeField] private Transform platform;
        [SerializeField] private Transform[] docks;
        [SerializeField] private Transform[] releasePoints;
        [SerializeField] private Transform[] gates;
        [SerializeField, Min(.1f)] private float speed=5f;
        [SerializeField] private bool splitStations = false;
        private int index=-1, dock, end;
        private bool awaiting;
        private int manifestSpecies, manifestPen;
        public event Action Completed;
        public int Index => index;
        public bool SplitStations => splitStations;
        public int Count => animals==null?0:animals.Length;
        public bool Active => awaiting;
        internal GameObject AnimalVisual(int slot) => slot >= 0 && slot < Count ? animals[slot].visual : null;
        public int Dock => dock;
        internal Vector3 IntakePosition => docks != null && docks.Length > 0 && docks[0] ? docks[0].position : transform.position;
        public bool Docked => platform!=null&&docks!=null&&dock<docks.Length&&Vector3.Distance(platform.position,docks[dock].position)<.05f;
        public string Features => awaiting?animals[index].features:"No cargo";
        public string AnimalName => awaiting?animals[index].name:"No cargo";
        public int ExpectedPen => awaiting?animals[index].pen:-1;
        public string Manifest => "Species: "+animals[manifestSpecies].name+"\nPen: "+(manifestPen+1);
        public void Configure(ConveyorAnimal[] entries,Transform carriage,Transform[] positions,Transform[] pens,Transform[] doors)
        {animals=entries;platform=carriage;docks=positions;releasePoints=pens;gates=doors;foreach(var a in animals)if(a.visual!=null)a.visual.SetActive(false);}
        public void StartBatch(int start=0,int exclusiveEnd=5){if(awaiting)return;index=start-1;end=Mathf.Min(exclusiveEnd,Count);Next();}
        public void Next()
        {
            index++;awaiting=index<end;dock=0;manifestSpecies=0;manifestPen=0;
            if(!awaiting){Completed?.Invoke();return;}
            platform.position=docks[0].position;
            var visual=animals[index].visual;
            if(visual!=null){visual.SetActive(true);visual.transform.SetParent(platform,false);visual.transform.localPosition=new Vector3(0,.3f,0);}
        }
        public void MoveDock(int direction){if(awaiting)dock=Mathf.Clamp(dock+direction,0,docks.Length-1);}
        public void Species(int delta){manifestSpecies=(manifestSpecies+delta+Count)%Count;}
        public void Pen(int delta){manifestPen=(manifestPen+delta+docks.Length)%docks.Length;}
        public static bool ValidManifest(int expectedSpecies,int expectedPen,int species,int pen,int actualDock,bool docked)
        {return docked&&expectedSpecies==species&&expectedPen==pen&&pen==actualDock;}
        public bool Submit()
        {
            if(!awaiting||!ValidManifest(Array.FindIndex(animals,a=>a.name==animals[index].name),animals[index].pen,Array.FindIndex(animals,a=>a.name==animals[manifestSpecies].name),manifestPen,dock,Docked))return false;
            var a=animals[index];if(a.visual!=null){a.visual.transform.SetParent(null);a.visual.transform.position=releasePoints[dock].position;}
            if(gates!=null&&dock<gates.Length&&gates[dock]!=null)gates[dock].localRotation=Quaternion.Euler(0,85,0);
            Next();return true;
        }
        public GameObject TakeCurrent()
        {
            if (!awaiting) return null;
            var visual = animals[index].visual;
            if (!visual) return null;
            awaiting = false;
            visual.transform.SetParent(null);
            return visual;
        }
        public sealed class Checkpoint
        {
            internal int Index, Dock, End, ManifestSpecies, ManifestPen;
            internal bool Awaiting;
            internal Pose Platform;
            internal CargoPose[] Cargo;
            internal Quaternion[] Gates;
        }

        internal struct CargoPose
        {
            public GameObject Visual;
            public Transform Parent;
            public Pose LocalPose;
            public Vector3 LocalScale;
            public bool Active;
        }

        public Checkpoint CaptureCheckpoint()
        {
            var state = new Checkpoint
            {
                Index=index, Dock=dock, End=end, ManifestSpecies=manifestSpecies, ManifestPen=manifestPen, Awaiting=awaiting,
                Platform=platform ? new Pose(platform.position, platform.rotation) : Pose.identity,
                Cargo=new CargoPose[Count], Gates=new Quaternion[gates?.Length ?? 0],
            };
            for (int i=0;i<state.Cargo.Length;i++)
            {
                var visual=animals[i].visual;
                if (!visual) continue;
                var t=visual.transform;
                state.Cargo[i]=new CargoPose
                {
                    Visual=visual, Parent=t.parent, LocalPose=new Pose(t.localPosition,t.localRotation),
                    LocalScale=t.localScale, Active=visual.activeSelf,
                };
            }
            for (int i=0;i<state.Gates.Length;i++)
                if (gates[i]) state.Gates[i]=gates[i].localRotation;
            return state;
        }

        public void RestoreCheckpoint(Checkpoint state)
        {
            if (state==null) throw new ArgumentNullException(nameof(state));
            index=state.Index; dock=state.Dock; end=state.End; awaiting=state.Awaiting;
            manifestSpecies=state.ManifestSpecies; manifestPen=state.ManifestPen;
            if (platform) platform.SetPositionAndRotation(state.Platform.position,state.Platform.rotation);
            for (int i=0;i<state.Gates.Length;i++)
                if (gates[i]) gates[i].localRotation=state.Gates[i];
            foreach (var cargo in state.Cargo)
            {
                if (!cargo.Visual) continue;
                var t=cargo.Visual.transform;
                t.SetParent(cargo.Parent,false);
                t.SetLocalPositionAndRotation(cargo.LocalPose.position,cargo.LocalPose.rotation);
                t.localScale=cargo.LocalScale;
                cargo.Visual.SetActive(cargo.Active);
            }
        }

        private void Update()
        {
            if (!awaiting || !platform) return;
            bool hadDocked = Docked;
            platform.position = Vector3.MoveTowards(platform.position, docks[dock].position, speed * Time.deltaTime);
            if (!hadDocked && Docked) FarmAudio.World("Dock", platform.position);
        }
    }
}
