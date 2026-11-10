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
        private int index=-1, dock, end;
        private bool awaiting;
        private int manifestSpecies, manifestPen;
        public event Action Completed;
        public int Index => index;
        public int Count => animals==null?0:animals.Length;
        public bool Active => awaiting;
        public int Dock => dock;
        public bool Docked => platform!=null&&docks!=null&&dock<docks.Length&&Vector3.Distance(platform.position,docks[dock].position)<.05f;
        public string Features => awaiting?animals[index].features:"Нет груза";
        public string AnimalName => awaiting?animals[index].name:"Нет груза";
        public int ExpectedPen => awaiting?animals[index].pen:-1;
        public string Manifest => "Вид: "+animals[manifestSpecies].name+"\nЗагон: "+(manifestPen+1);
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
            if(!awaiting)return null;awaiting=false;
            var go=animals[index].visual;if(go!=null)go.transform.SetParent(null);return go;
        }
        void Update(){if(awaiting&&platform!=null)platform.position=Vector3.MoveTowards(platform.position,docks[dock].position,speed*Time.deltaTime);}
    }
}
