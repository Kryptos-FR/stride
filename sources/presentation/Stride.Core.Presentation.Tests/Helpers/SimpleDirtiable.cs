using Stride.Core.Presentation.Dirtiables;

namespace Stride.Core.Presentation.Tests.Helpers;

internal sealed class SimpleDirtiable : IDirtiable
{
    public bool IsDirty { get; private set; }

    public void UpdateDirtiness(bool value) => IsDirty = value;
}
