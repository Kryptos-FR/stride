// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Core;

namespace Stride.Core.Presentation.Tests.Core;

public sealed class TestNaturalStringComparer
{
    [Theory]
    [InlineData("Sphere", "Sphere2")]
    [InlineData("Sphere2", "Sphere10")]
    [InlineData("Sphere2", "Sphere2b")]
    [InlineData("2", "Sphere")]
    [InlineData("Scan2", "Scan20261226120000")]
    [InlineData("Scan20261226120000", "Scan100000000000000")]
    [InlineData(null, "Sphere")]
    public void TheComparisonIsTheSameInBothDirections(string? lower, string higher)
    {
        var comparer = new NaturalStringComparer();

        Assert.Equal(-1, Math.Sign(comparer.Compare(lower, higher)));
        Assert.Equal(1, Math.Sign(comparer.Compare(higher, lower)));
    }

    [Theory]
    [InlineData("Sphere 2", "sphere02")]
    [InlineData(null, null)]
    public void SpacesCaseAndLeadingZerosDontCount(string? x, string? y)
    {
        Assert.Equal(0, new NaturalStringComparer().Compare(x, y));
    }

    [Fact]
    public void TheOrderDoesNotDependOnTheInitialOne()
    {
        var expected = new[] { "Sphere", "Sphere1", "Sphere2", "Sphere10" };

        Assert.Equal(expected, expected.OrderBy(x => x, new NaturalStringComparer()));
        Assert.Equal(expected, expected.Reverse().OrderBy(x => x, new NaturalStringComparer()));
    }
}
