// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Presentation.Dirtiables;
using Stride.Core.Transactions;

namespace Stride.Core.Presentation.Tests.Dirtiables;

internal sealed class SimpleDirtyingOperation(params IDirtiable[] dirtiables) : Operation, IDirtyingOperation
{
    public bool IsDone { get; private set; } = true;

    public IReadOnlyList<IDirtiable> Dirtiables { get; } = dirtiables;

    protected override void Rollback() => IsDone = false;

    protected override void Rollforward() => IsDone = true;
}
