using System.Reflection;
using System.Reflection.Emit;
using Covenant.Core.World;

namespace Covenant.Core.Tests;

/// <summary>Keeps the rules engine-free and free of floating point, so every machine computes the same game.</summary>
public class ArchitectureTests
{
    private const BindingFlags Everything =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields()
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);

    private static readonly HashSet<OpCode> FloatingOpCodes =
    [
        OpCodes.Ldc_R4, OpCodes.Ldc_R8, OpCodes.Conv_R4, OpCodes.Conv_R8, OpCodes.Conv_R_Un, OpCodes.Ldelem_R4,
        OpCodes.Ldelem_R8, OpCodes.Ldind_R4, OpCodes.Ldind_R8, OpCodes.Stelem_R4, OpCodes.Stelem_R8, OpCodes.Stind_R4, OpCodes.Stind_R8,
    ];

    [Fact]
    public void Core_references_nothing_but_the_base_library() =>
        Assert.All(typeof(Torus).Assembly.GetReferencedAssemblies(), name => Assert.StartsWith("System.", name.Name, StringComparison.Ordinal));

    [Fact]
    public void Core_uses_no_floating_point() =>
        Assert.Empty(typeof(Torus).Assembly.GetTypes().SelectMany(FloatingPointIn));

    [Theory]
    [InlineData(typeof(PlantedField))]
    [InlineData(typeof(PlantedArithmetic))]
    public void The_floating_point_check_finds_planted_cases(Type planted) => Assert.NotEmpty(FloatingPointIn(planted));

    private static IEnumerable<string> FloatingPointIn(Type type)
    {
        foreach (FieldInfo field in type.GetFields(Everything).Where(field => IsFloating(field.FieldType)))
        {
            yield return $"{type}.{field.Name}";
        }

        foreach (MethodBase method in type.GetMethods(Everything).Concat<MethodBase>(type.GetConstructors(Everything)))
        {
            bool inSignature = method.GetParameters().Any(parameter => IsFloating(parameter.ParameterType))
                || (method is MethodInfo { ReturnType: var returned } && IsFloating(returned));
            MethodBody? body = method.GetMethodBody();
            bool inBody = body is not null
                && (body.LocalVariables.Any(local => IsFloating(local.LocalType)) || ReadOpCodes(body.GetILAsByteArray()!).Any(FloatingOpCodes.Contains));
            if (inSignature || inBody)
            {
                yield return $"{type}.{method.Name}";
            }
        }
    }

    private static bool IsFloating(Type type) =>
        type == typeof(float) || type == typeof(double) || type == typeof(Half) || type == typeof(decimal)
        || (type.HasElementType && IsFloating(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(IsFloating));

    private static IEnumerable<OpCode> ReadOpCodes(byte[] il)
    {
        int position = 0;
        while (position < il.Length)
        {
            short value = il[position++];
            if (value == 0xFE)
            {
                value = (short)(0xFE00 | il[position++]);
            }

            OpCode code = OpCodesByValue[value];
            yield return code;
            position += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
                _ => 4,
            };
        }
    }

#pragma warning disable CS0169, CA1823, IDE0044, IDE0051 // Planted on purpose.
    private sealed class PlantedField
    {
        private double _value;
    }

    private sealed class PlantedArithmetic
    {
        private static int Half(int value) => (int)(value * 0.5);
    }
#pragma warning restore CS0169, CA1823, IDE0044, IDE0051
}
