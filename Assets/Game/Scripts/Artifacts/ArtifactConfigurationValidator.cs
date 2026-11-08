using System.Collections.Generic;

namespace DarkFantasy
{
    public static class ArtifactConfigurationValidator
    {
        public static bool Validate(ArtifactDefinition definition, out string reason)
        {
            reason = null;
            if (!definition) { reason = "Definition: missing"; return false; }
            if (!definition.Validate(out reason)) return false;
            foreach (ArtifactUseMode mode in new[] { ArtifactUseMode.Primary, ArtifactUseMode.Self })
            {
                if (!definition.ModeEnabled(mode)) continue;
                var effects = definition.Effects(mode);
                if (effects == null || effects.Count == 0) { reason = mode + ".Effects: at least one effect is required"; return false; }
                var conflicts = new HashSet<string>();
                foreach (var asset in effects)
                {
                    if (!(asset is ArtifactGameplayEffect effect)) { reason = mode + ".Effects: unsupported or missing module"; return false; }
                    if (!string.IsNullOrEmpty(effect.ConflictKey) && !conflicts.Add(effect.ConflictKey))
                    { reason = mode + ".Effects: conflicting module " + effect.ConflictKey; return false; }
                }
            }
            return true;
        }
    }
}
