using UHPA.Baked;
using UnityEditor;

namespace UHPA.Editor.Baked
{
    /// <summary>Frees shared native profile data before scripts reload, so the editor reports no leaks.</summary>
    [InitializeOnLoad]
    internal static class RigDataReloadGuard
    {
        static RigDataReloadGuard()
        {
            AssemblyReloadEvents.beforeAssemblyReload += UHPARigDataRegistry.DisposeAll;
        }
    }
}
