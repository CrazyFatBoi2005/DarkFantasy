using UnityEngine;
namespace DarkFantasy
{
    public static class ArtifactPreviewRules
    {
        public static bool CanTarget(ArtifactDefinition definition,ArtifactTarget actor,ArtifactTarget target,ArtifactTargeting rules,Vector3 origin)
        {
            if(!definition||!actor||!target||rules==null||!ArtifactTargetResolver.Allowed(actor,target,rules))return false;
            if((target.Position-origin).sqrMagnitude>rules.Range*rules.Range)return false;
            if(rules.LineOfSight&&!ArtifactTargetResolver.ClearLine(origin,target.Position,actor.transform,target.transform,rules.ObstacleMask))return false;
            var context=new ArtifactEffectContext(actor.transform,target,target.Position);
            foreach(var entry in definition.Effects(ArtifactUseMode.Primary))
                if(entry is ArtifactGameplayEffect effect&&!effect.Optional&&!effect.CanPreview(context,out _))return false;
            return true;
        }
    }
}
