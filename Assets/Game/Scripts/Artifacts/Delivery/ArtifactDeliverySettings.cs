using UnityEngine;

namespace DarkFantasy
{
    public enum ArtifactDeliveryKind { Instant, Projectile }
    public sealed class ArtifactDeliverySettings : MonoBehaviour
    {
        [SerializeField] private ArtifactTargeting targeting = new ArtifactTargeting();
        [SerializeField] private bool overrideSelfTargeting;
        [SerializeField] private ArtifactTargeting selfTargeting = new ArtifactTargeting();
        [SerializeField] private ArtifactDeliveryKind delivery;
        [SerializeField] private ArtifactProjectile projectile;
        [SerializeField] private ArtifactEffectJob effectJobPrefab;
        [SerializeField, Min(.01f)] private float projectileSpeed = 15;
        [SerializeField, Min(0)] private float delaySeconds;
        [SerializeField, Min(1)] private int repetitions = 1;
        [SerializeField, Min(.01f)] private float repeatInterval = 1;
        public ArtifactTargeting Targeting(ArtifactUseMode mode) => mode == ArtifactUseMode.Self && overrideSelfTargeting ? selfTargeting : targeting;
        public ArtifactDeliveryKind Delivery => delivery;
        public ArtifactProjectile Projectile => projectile;
        public ArtifactEffectJob EffectJobPrefab => effectJobPrefab;
        public string FingerprintPayload => JsonUtility.ToJson(targeting)+"|"+overrideSelfTargeting+"|"+JsonUtility.ToJson(selfTargeting)+"|"+(int)delivery+"|"
            +projectileSpeed.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+delaySeconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+"|"+repetitions+"|"+repeatInterval.ToString("R",System.Globalization.CultureInfo.InvariantCulture)
            +"|"+(projectile?projectile.GetComponent<Unity.Netcode.NetworkObject>().PrefabIdHash:0)+"|"+(projectile?projectile.FingerprintPayload:"")+"|"+(effectJobPrefab?effectJobPrefab.GetComponent<Unity.Netcode.NetworkObject>().PrefabIdHash:0);
        public float ProjectileSpeed => projectileSpeed;
        public float DelaySeconds => delaySeconds;
        public int Repetitions => repetitions;
        public float RepeatInterval => repeatInterval;
        public bool Valid => targeting != null && targeting.Valid && selfTargeting != null && selfTargeting.Valid
            && float.IsFinite(projectileSpeed) && projectileSpeed > 0 && float.IsFinite(delaySeconds) && delaySeconds >= 0
            && repetitions > 0 && repetitions <= 1024 && float.IsFinite(repeatInterval) && repeatInterval > 0
            && (delivery != ArtifactDeliveryKind.Projectile || projectile);
    }
}
