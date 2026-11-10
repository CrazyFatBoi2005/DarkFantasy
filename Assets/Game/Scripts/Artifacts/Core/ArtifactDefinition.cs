using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    public enum ArtifactUseMode { Primary, Self }
    public enum ArtifactActivationKind { Press, Preparation, Channel, Event }
    public enum ArtifactExhaustion { KeepEmpty, Remove, Replace }
    public enum ArtifactCooldownStart { Commit, ChannelEnd }

    [Serializable]
    public sealed class ArtifactUseProfile
    {
        [SerializeField] private bool enabled = true;
        [SerializeField] private bool unlimited = true;
        [SerializeField] private int capacity = 3;
        [SerializeField] private int cost = 1;
        [SerializeField] private float cooldownSeconds = 1;
        [SerializeField] private bool rechargeable;
        [SerializeField] private float rechargeSeconds;
        [SerializeField] private ArtifactActivationKind activation;
        [SerializeField] private float preparationSeconds;
        [SerializeField] private float channelInterval = 1;
        [SerializeField] private int channelTickCost = 1;
        [SerializeField] private float channelMaximumSeconds = 30;
        [SerializeField] private ArtifactCooldownStart cooldownStart;
        [SerializeField] private ScriptableObject[] effects = Array.Empty<ScriptableObject>();
        public bool Enabled => enabled;
        public bool Unlimited => unlimited;
        public int Capacity => capacity;
        public int Cost => cost;
        public double CooldownSeconds => cooldownSeconds;
        public bool Rechargeable => rechargeable;
        public double RechargeSeconds => rechargeSeconds;
        public ArtifactActivationKind Activation => activation;
        public double PreparationSeconds => preparationSeconds;
        public double ChannelInterval => channelInterval;
        public int ChannelTickCost => channelTickCost;
        public double ChannelMaximumSeconds => channelMaximumSeconds;
        public ArtifactCooldownStart CooldownStart => cooldownStart;
        public IReadOnlyList<ScriptableObject> Effects => effects;
        public ArtifactUseProfile() { }
        public ArtifactUseProfile(bool unlimited, int capacity, int cost, double cooldown, bool rechargeable = false)
        { this.unlimited = unlimited; this.capacity = capacity; this.cost = cost; cooldownSeconds = (float)cooldown; this.rechargeable = rechargeable; }
        public bool Validate(out string reason)
        {
            reason = null;
            if (capacity < 1 || cost < 0 || (!unlimited && cost < 1) || (!unlimited && cost > capacity)) reason = "Invalid capacity or cost";
            else if (!FiniteNonnegative(cooldownSeconds) || !FiniteNonnegative(preparationSeconds) || !FiniteNonnegative(rechargeSeconds)) reason = "Invalid duration";
            else if (!FiniteNonnegative(channelInterval) || channelInterval <= 0 || !FiniteNonnegative(channelMaximumSeconds) || channelMaximumSeconds <= 0 || channelTickCost < 0 || (activation == ArtifactActivationKind.Channel && !unlimited && channelTickCost == 0)) reason = "Invalid channel settings";
            return reason == null;
        }
        public static bool FiniteNonnegative(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0;
    }

    [CreateAssetMenu(menuName = "Dark Fantasy/Artifacts/Definition")]
    public sealed class ArtifactDefinition : ScriptableObject
    {
        [SerializeField] private string definitionId;
        [SerializeField] private ArtifactUseProfile primary = new ArtifactUseProfile();
        [SerializeField] private bool allowSelfUse;
        [SerializeField] private bool overrideSelfProfile;
        [SerializeField] private ArtifactUseProfile self = new ArtifactUseProfile();
        [SerializeField] private bool overrideSelfCost;
        [SerializeField] private bool overrideSelfEffects;
        [SerializeField] private bool separateCharges;
        [SerializeField] private bool separateCooldown;
        [SerializeField, Tooltip("Empty disables the shared user cooldown group.")] private string cooldownGroup;
        [SerializeField, Tooltip("Capture target at the start of preparation; revalidate it at commit.")] private bool lockTargetAtStart;
        [SerializeField] private ArtifactExhaustion exhaustion;
        [SerializeField] private GameObject replacement;
        public string DefinitionId => definitionId;
        public bool AllowSelfUse => allowSelfUse;
        public bool SeparateCharges => separateCharges;
        public bool SeparateCooldown => separateCooldown;
        public string CooldownGroup => cooldownGroup;
        public bool LockTargetAtStart => lockTargetAtStart;
        public ArtifactExhaustion Exhaustion => exhaustion;
        public GameObject Replacement => replacement;
        public ArtifactUseProfile Resolve(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && overrideSelfProfile ? self : primary;
        public int Cost(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && overrideSelfCost ? self.Cost : primary.Cost;
        public IReadOnlyList<ScriptableObject> Effects(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && overrideSelfEffects ? self.Effects : primary.Effects;
        public int ChargePool(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && separateCharges ? 1 : 0;
        public int CooldownPool(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && separateCooldown ? 1 : 0;
        public ArtifactUseProfile ChargeSettings(int pool) => pool == 1 ? Resolve(ArtifactUseMode.Self) : primary;
        public bool ModeEnabled(ArtifactUseMode mode) => (mode == ArtifactUseMode.Primary || allowSelfUse) && Resolve(mode).Enabled;
        public void Configure(string id, ArtifactUseProfile normal, ArtifactUseProfile selfProfile = null, bool splitCharges = false, bool splitCooldown = false)
        { definitionId = id; primary = normal; allowSelfUse = selfProfile != null; overrideSelfProfile = selfProfile != null; overrideSelfCost = selfProfile != null; overrideSelfEffects = selfProfile != null; self = selfProfile == null ? new ArtifactUseProfile() : ReferenceEquals(selfProfile, normal) ? JsonUtility.FromJson<ArtifactUseProfile>(JsonUtility.ToJson(selfProfile)) : selfProfile; separateCharges = splitCharges; separateCooldown = splitCooldown; }
        public bool Validate(out string reason)
        {
            reason = null;
            if (string.IsNullOrWhiteSpace(definitionId)) { reason = "Definition ID is required"; return false; }
            if (primary == null || self == null) { reason = "Profile is missing"; return false; }
            if (!primary.Validate(out reason) || (allowSelfUse && !Resolve(ArtifactUseMode.Self).Validate(out reason))) return false;
            foreach (ArtifactUseMode mode in new[] { ArtifactUseMode.Primary, ArtifactUseMode.Self })
            {
                if (!ModeEnabled(mode)) continue;
                var settings = ChargeSettings(ChargePool(mode));
                if (Cost(mode) < 0 || (!settings.Unlimited && (Cost(mode) < 1 || Cost(mode) > settings.Capacity))) { reason = "Effective cost exceeds its charge pool"; return false; }
                if (Resolve(mode).Activation == ArtifactActivationKind.Channel && !settings.Unlimited && Resolve(mode).ChannelTickCost < 1) { reason = "Limited channel needs a positive tick cost"; return false; }
            }
            if (exhaustion == ArtifactExhaustion.Replace && replacement == null) { reason = "Replacement is missing"; return false; }
            return true;
        }
    }
}
