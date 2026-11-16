using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;
using UHPA.Gait;
using Unity.Collections.LowLevel.Unsafe;

namespace UHPA.Tests
{
    /// <summary>
    /// Mono's JIT aborts the whole editor process (memory-access.c: size &lt; MAX_INLINE_COPY_SIZE) while compiling
    /// any method that passes a struct of about 10,000 bytes or more BY VALUE. UHPAGaitState used to be past that line
    /// (14,056 bytes: two UHPAMantlePlan copies of 2,280 bytes each, one in Mantle and one in PreviousInput.Mantle).
    /// The plan now lives with the host (UHPAGaitMotionSource.MantlePlan, GaitCycle.Step's mantle hold) and the previous
    /// input is stored as UHPAGaitPreviousInput without it, so the state is under the line with headroom; the call-site
    /// scans below still hold every other struct to it. This test fails a merge as an ordinary test failure instead of a
    /// process abort.
    /// </summary>
    public class GaitStateCopyBudgetTests
    {
        private const int ByValueBudgetBytes = 10000;
        private const int GaitStateCeilingBytes = 9472;

        [Test]
        public void GaitStateSizeDoesNotGrowSilently()
        {
            int size = UnsafeUtility.SizeOf<UHPAGaitState>();
            Assert.That(size, Is.LessThan(ByValueBudgetBytes),
                $"UHPAGaitState is {size} bytes: Mono aborts the editor when a struct of {ByValueBudgetBytes} bytes or more is copied by value.");
            Assert.That(size, Is.LessThanOrEqualTo(GaitStateCeilingBytes),
                $"UHPAGaitState grew to {size} bytes (ceiling {GaitStateCeilingBytes}); it is above the {ByValueBudgetBytes} " +
                "byte by-value budget, so every method must take it by in/ref. Shrink it or raise the ceiling on purpose.");
        }


        private static int SizeIfOversizedValue(Type parameterType)
        {
            if (parameterType.IsByRef || !parameterType.IsValueType || parameterType.IsPrimitive
                || parameterType.IsEnum || parameterType.ContainsGenericParameters) return 0;
            try
            {
                int size = (int)typeof(UnsafeUtility).GetMethod(nameof(UnsafeUtility.SizeOf), Type.EmptyTypes)
                    .MakeGenericMethod(parameterType).Invoke(null, null);
                return size >= ByValueBudgetBytes ? size : 0;
            }
            catch { return 0; }
        }

        private static readonly Dictionary<short, OpCode> OpCodeTable = BuildOpCodes();

        private static Dictionary<short, OpCode> BuildOpCodes()
        {
            var table = new Dictionary<short, OpCode>();
            foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (field.GetValue(null) is OpCode code) table[code.Value] = code;
            return table;
        }

        private static int OperandSize(OpCode code, byte[] il, int at)
        {
            switch (code.OperandType)
            {
                case OperandType.InlineNone: return 0;
                case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: return 1;
                case OperandType.InlineVar: return 2;
                case OperandType.InlineI8: case OperandType.InlineR: return 8;
                case OperandType.InlineSwitch: return 4 + 4 * BitConverter.ToInt32(il, at);
                default: return 4;
            }
        }

        /// <summary>The JIT crash happens at the CALL SITE (outgoing argument copy), so a call to a generic such as
        /// List&lt;UHPAGaitState&gt;.Add(item) counts even though no declared signature mentions the struct.</summary>
        [Test]
        public void NoMethodCallPassesAnOversizedStructByValue()
        {
            var offenders = new List<string>();
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var assembly in new[] { typeof(UHPAGaitState).Assembly, typeof(GaitStateCopyBudgetTests).Assembly })
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null); }
                foreach (var type in types)
                {
                    foreach (MethodBase caller in CallersOf(type, all))
                    {
                        byte[] il;
                        try { il = caller.GetMethodBody()?.GetILAsByteArray(); } catch { continue; }
                        if (il == null) continue;
                        Type[] typeArgs = caller.DeclaringType != null && caller.DeclaringType.IsGenericType
                            ? caller.DeclaringType.GetGenericArguments() : null;
                        Type[] methodArgs = caller.IsGenericMethod ? caller.GetGenericArguments() : null;
                        for (int i = 0; i < il.Length;)
                        {
                            short value = il[i++];
                            if (value == 0xFE) value = (short)(0xFE00 | il[i++]);
                            if (!OpCodeTable.TryGetValue(value, out var code)) break;
                            if (code == OpCodes.Call || code == OpCodes.Callvirt || code == OpCodes.Newobj)
                            {
                                try
                                {
                                    var callee = caller.Module.ResolveMethod(BitConverter.ToInt32(il, i), typeArgs, methodArgs);
                                    foreach (var parameter in callee.GetParameters())
                                    {
                                        int size = SizeIfOversizedValue(parameter.ParameterType);
                                        if (size > 0)
                                            offenders.Add($"{type.FullName}.{caller.Name} calls {callee.DeclaringType?.Name}.{callee.Name}" +
                                                $"({parameter.ParameterType.Name} {parameter.Name}, {size} bytes)");
                                    }
                                }
                                catch { /* unresolvable generic context: skip */ }
                            }
                            i += OperandSize(code, il, i);
                        }
                    }
                }
            }
            Assert.That(offenders, Is.Empty, "These call sites copy a struct of >= " + ByValueBudgetBytes
                + " bytes by value (Mono JIT abort); pass it by in/ref:\n" + string.Join("\n", offenders));
        }

        private static IEnumerable<MethodBase> CallersOf(Type type, BindingFlags all)
        {
            foreach (var m in type.GetMethods(all)) yield return m;
            foreach (var c in type.GetConstructors(all)) yield return c;
        }

        [Test]
        public void NoMethodTakesAnOversizedStructByValue()
        {
            var offenders = new List<string>();
            var assemblies = new[] { typeof(UHPAGaitState).Assembly, typeof(GaitStateCopyBudgetTests).Assembly };
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var assembly in assemblies)
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null); }
                foreach (var type in types)
                {
                    if (type.IsGenericTypeDefinition) continue;
                    foreach (var method in type.GetMethods(all))
                    {
                        if (method.IsGenericMethodDefinition) continue;
                        foreach (var parameter in method.GetParameters())
                        {
                            var parameterType = parameter.ParameterType;
                            if (parameterType.IsByRef || !parameterType.IsValueType || parameterType.IsPrimitive
                                || parameterType.IsEnum || parameterType.IsGenericType) continue;
                            int size;
                            try { size = (int)typeof(UnsafeUtility).GetMethod(nameof(UnsafeUtility.SizeOf), Type.EmptyTypes)
                                .MakeGenericMethod(parameterType).Invoke(null, null); }
                            catch { continue; }
                            if (size >= ByValueBudgetBytes)
                                offenders.Add($"{type.FullName}.{method.Name}({parameter.Name}: {parameterType.Name}, {size} bytes)");
                        }
                    }
                }
            }
            Assert.That(offenders, Is.Empty, "Pass these by in/ref (Mono JIT aborts at >= " + ByValueBudgetBytes + " bytes by value):\n"
                + string.Join("\n", offenders));
        }
    }
}
