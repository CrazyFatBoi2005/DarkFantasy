using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace DarkFantasy
{
    [ExecuteAlways]
    public sealed class ArtifactDisplayCard : MonoBehaviour
    {
        public GameObject testPrefab;
        public string title;
        [TextArea] public string application;
        public Text label;
        private float next;
        void OnEnable()=>Refresh();
        void Update(){if(Time.unscaledTime<next)return;next=Time.unscaledTime+1;Refresh();}
        public string Description()
        {
            var item=testPrefab?testPrefab.GetComponent<NetworkArtifact>():null;
            if(!item||!item.Definition)return title+"\nПрефаб не назначен";
            var d=item.Definition;var p=d.Resolve(ArtifactUseMode.Primary);var delivery=testPrefab.GetComponent<ArtifactDeliverySettings>();var r=delivery?delivery.Targeting(ArtifactUseMode.Primary):null;
            string cost=d.ChargeSettings(d.ChargePool(ArtifactUseMode.Primary)).Unlimited?"без расхода · ∞":d.Cost(ArtifactUseMode.Primary)+" заряд / запас "+d.ChargeSettings(d.ChargePool(ArtifactUseMode.Primary)).Capacity;
            string targets=r==null?"не настроены":r.Capability=="pig-form"?"другие целые скелеты":r.Capability=="disassemble"?"скелеты с отделяемыми частями":r.Relationships.ToString();
            string self=d.AllowSelfUse?"\nНа себя [F]: КД "+d.Resolve(ArtifactUseMode.Self).CooldownSeconds+" с · стоимость "+(d.ChargeSettings(d.ChargePool(ArtifactUseMode.Self)).Unlimited?"∞":d.Cost(ArtifactUseMode.Self).ToString()):"\nНа себя: нельзя";
            return title+"\n\nПРИМЕНЕНИЕ\n"+application+"\n\nКД: "+p.CooldownSeconds+" с\nСТОИМОСТЬ: "+cost+"\nЦЕЛИ: "+targets+(r!=null?"\nДальность: "+r.Range+" м":"")+self+"\n\nПРЕФАБ ДЛЯ ТЕСТА\n"+testPrefab.name+"\nE — взять с пьедестала";
        }
        public void Refresh(){if(label)label.text=Description();}
    }
}
