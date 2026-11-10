using UnityEngine;

namespace DarkFantasy.Rendering
{
    /// <summary>A presenter identifies the render target that actually reaches the player.</summary>
    public interface IGameplayWorldTarget
    {
        bool OwnsGameplayTarget(RenderTexture target);
    }

    public static class GameplayView
    {
        public static bool IsGameplayView(Camera camera)
        {
            if (!camera || !camera.isActiveAndEnabled || camera.cameraType != CameraType.Game) return false;
            var current = camera.targetTexture;
            return current == null || (camera.TryGetComponent<IGameplayWorldTarget>(out var presenter)
                && presenter.OwnsGameplayTarget(current));
        }
    }
}
