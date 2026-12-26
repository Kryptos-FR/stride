using Stride.Core.Presentation.Core;

namespace Stride.Core.Presentation.Tests.Core;

public sealed class TestUtils
{
    [Theory]
    [InlineData("CastShadows", "Cast Shadows")]
    [InlineData("UVScale", "UV Scale")]
    [InlineData("EnableHDR", "Enable HDR")]
    [InlineData("Size", "Size")]
    public void APropertyNameIsShownAsWords(string name, string expected)
    {
        Assert.Equal(expected, Utils.SplitCamelCase(name));
    }
}
