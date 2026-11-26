using System;
using System.Collections.Generic;
using DarkFantasy.Hints;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>Uses the farm's existing progression to address world hints to nearby players.</summary>
    [DisallowMultipleComponent]
    public sealed class ConveyorWorldHints : MonoBehaviour
    {
        [Serializable]
        private struct Station
        {
            public ConveyorInteraction interaction;
            public HintWorldText text;
            [Min(.25f)] public float radius;
        }

        [SerializeField] private ConveyorLevel level;
        [SerializeField] private HintDirector director;
        [SerializeField] private Station[] stations = Array.Empty<Station>();

        private readonly List<ulong> players = new List<ulong>();
        private double nextUpdate;

        private void Update()
        {
            if (!level || !director || !director.IsServerActive || Time.unscaledTimeAsDouble < nextUpdate) return;
            nextUpdate = Time.unscaledTimeAsDouble + .1;
            director.GetServerPlayers(players);
            foreach (var station in stations)
            {
                if (!station.text || !station.interaction) continue;
                bool eligible = station.interaction.isActiveAndEnabled && level.AllowsStationHint(station.interaction.Action);
                Vector3 centre = station.text.transform.position;
                var recipients = director.Model.Text(station.text.Id);
                foreach (ulong player in players)
                {
                    bool show = eligible && director.TryGetPlayerPosition(player, out var position)
                        && (position - centre).sqrMagnitude <= station.radius * station.radius;
                    if (show == recipients.Has(player)) continue;
                    if (show) director.ServerShowText(station.text.Id, player);
                    else director.ServerHideText(station.text.Id, player);
                }
            }
        }

        private void OnDisable()
        {
            if (!director || !director.IsServerActive) return;
            foreach (var station in stations)
                if (station.text) director.ServerHideTextAll(station.text.Id);
        }
    }
}
