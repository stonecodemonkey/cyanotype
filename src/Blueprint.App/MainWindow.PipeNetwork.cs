using System.Windows;
using Blueprint.GameData;
using Blueprint.Render;

namespace Blueprint.App;

/// <summary>
/// The pipe network under the cursor (docs/pipe-network.md): over a pipe, pipe to ground or tank, the network it is in;
/// over anything else with fluid connections, each network joined to it. With nothing on the cursor, in alt mode or not.
/// </summary>
public partial class MainWindow
{
    /// <summary>What the network shown was worked out from: while it stays the same, so does the picture.</summary>
    private (Scene Scene, IReadOnlyList<PipeNetwork> Networks, int Boxed)? _networkShown;

    private void ShowNetwork(int? building)
    {
        // Nothing at all on the cursor: no wire, item or copied settings (as a beacon's area).
        if (building is not { } index || _tool != Tool.None || _cursorItem is not null || _copied is not null
            || _history is null || _prototypes is null || Canvas.Scene is not { } scene
            || scene.Networks.At(index) is not { Count: > 0 } networks)
        {
            _networkShown = null;
            Canvas.Network = null;
            PipelineItem.Visibility = PipelineSeparator.Visibility = Visibility.Collapsed;
            return;
        }
        // Along a pipe the picture stays; a building with a box of its own in it keeps the yellow one instead.
        int boxed = networks.Any(n => n.Through.Contains(index) || n.Odd.Any(c => c.Building == index)) ? index : -1;
        if (_networkShown is { } shown && ReferenceEquals(shown.Scene, scene) && shown.Boxed == boxed && shown.Networks.SequenceEqual(networks, ReferenceEqualityComparer.Instance)) return;
        _networkShown = (scene, networks, boxed);
        var entities = _history.Blueprint.Entities;
        Canvas.Network = NetworkPicture.Of(networks, boxed, scene, entities, _prototypes);
        PipelineText.Text = PipeStatus.Of(networks, b => _prototypes.Find(entities[b].Name)?.Type);
        PipelineItem.Visibility = PipelineSeparator.Visibility = Visibility.Visible;
    }
}
