// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Assets.Editor.Tests.Helpers;
using Stride.Core.Presentation.Quantum.ViewModels;

namespace Stride.Core.Assets.Editor.Tests;

/// <summary>
/// The property grid waits for the undo service before it shows a selection.
/// </summary>
public sealed class TestUndoRedoCompletion
{
    [Fact]
    public async Task APropertyGridRequestMadeInANestedTransactionCompletesWhenTheOuterTransactionEnds()
    {
        await using var fixture = await EditorSessionFixture.OpenAsync(("Textures/Wood", "wood"));
        var wood = fixture.Session.AllAssets.Single();
        var undoRedo = fixture.Session.UndoRedoService!;

        var request = fixture.OnUiThread(() =>
        {
            var outer = undoRedo.CreateTransaction();
            Task<GraphViewModel?> pending;
            using (undoRedo.CreateTransaction())
            {
                wood.PropertyGraph.RootNode[nameof(TestEditorAsset.Value)].Update("oak");
                pending = fixture.Session.AssetViewProperties.GenerateSelectionPropertiesAsync([wood]);
            }
            using (undoRedo.CreateTransaction())
            {
                wood.PropertyGraph.RootNode[nameof(TestEditorAsset.Value)].Update("pine");
            }
            Assert.False(pending.IsCompleted);
            undoRedo.SetName(outer, "Rename");
            outer.Dispose();
            return pending;
        });

        var graph = await request.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.NotNull(graph);
        Assert.Equal("pine", graph.RootNode.GetChild(nameof(TestEditorAsset.Value))!.NodeValue);
    }
}
