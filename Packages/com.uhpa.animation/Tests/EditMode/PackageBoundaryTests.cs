using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
namespace UHPA.Tests
{
    public sealed class PackageBoundaryTests
    {
        private static Assembly RuntimeAssembly()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "UHPA.Runtime");
            Assert.That(assembly, Is.Not.Null, "Portable runtime assembly must exist, independently of game assemblies.");
            return assembly;
        }
        [Test]
        public void RuntimeAssemblyHasNoGameReferences()
        {
            var names = RuntimeAssembly().GetReferencedAssemblies().Select(a => a.Name).ToArray();
            foreach (var forbidden in new[] { "Assembly-CSharp", "DarkFantasy", "Unity.Netcode", "Vivox", "ProBuilder", "MCPForUnity" })
                Assert.That(names.Any(n => n.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) >= 0), Is.False, forbidden);
        }
        [Test]
        public void RuntimeDoesNotReferenceEditorAssembly()
        {
            Assert.That(RuntimeAssembly().GetReferencedAssemblies().Any(a => a.Name.Contains("UnityEditor")), Is.False);
        }
    }
}
