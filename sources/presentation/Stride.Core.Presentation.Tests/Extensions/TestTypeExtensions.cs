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

    [Fact]
    [Trait("Defect", "ToSimpleCSharpName throws for a type nested in a generic type")]
    public void ToSimpleCSharpNameThrowsForATypeNestedInAGenericType()
    {
        // Expected: Enumerator, as for a type nested in a type that is not generic
        Assert.Throws<ArgumentOutOfRangeException>(() => typeof(List<int>.Enumerator).ToSimpleCSharpName());
    }

    [Fact]
    [Trait("Defect", "ToSimpleCSharpName gives the ranks of an array of arrays in the wrong order")]
    public void ToSimpleCSharpNameReversesTheRanksOfAnArrayOfArrays()
    {
        // Expected: int[][,]
        Assert.Equal("int[,][]", typeof(int[][,]).ToSimpleCSharpName());
    }
}
