using Stride.Core.Presentation.Extensions;

namespace Stride.Core.Presentation.Tests.Extensions;

public sealed class TestTypeExtensions
{
    private struct GenericStruct<T>;

    [Theory]
    [InlineData(typeof(int), "int")]
    [InlineData(typeof(int?), "int?")]
    [InlineData(typeof(TimeSpan), "TimeSpan")]
    [InlineData(typeof(TimeSpan?), "TimeSpan?")]
    [InlineData(typeof(int[]), "int[]")]
    [InlineData(typeof(int?[]), "int?[]")]
    [InlineData(typeof(TimeSpan[]), "TimeSpan[]")]
    [InlineData(typeof(TimeSpan?[]), "TimeSpan?[]")]
    [InlineData(typeof(TimeSpan[,,]), "TimeSpan[,,]")]
    [InlineData(typeof(Dictionary<string, FactAttribute>), "Dictionary<string, FactAttribute>")]
    [InlineData(typeof((string, FactAttribute)), "(string, FactAttribute)")]
    [InlineData(typeof((string, FactAttribute)?), "(string, FactAttribute)?")]
    [InlineData(typeof(Dictionary<string, GenericStruct<int?>>), "Dictionary<string, GenericStruct<int?>>")]
    [InlineData(typeof((GenericStruct<int?>?, double)), "(GenericStruct<int?>?, double)")]
    public void ToSimpleCSharpNameIsTheNameInCSharp(Type type, string expected)
    {
        Assert.Equal(expected, type.ToSimpleCSharpName());
    }
}
