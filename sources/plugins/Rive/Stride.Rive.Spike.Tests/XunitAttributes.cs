// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Xunit;

// One game at a time; some tests change how the next graphics device is created
[assembly: CollectionBehavior(DisableTestParallelization = true)]
