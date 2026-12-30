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

    /// <summary>
    /// Shows a scene, with the overextended pipelines in it (docs/pipeline-extent.md) and the status bar's notice of them.
    /// <paramref name="blueprint"/>: the one it was laid out from, which on opening another isn't yet the one being edited.
    /// </summary>
    private void ShowScene(Scene? scene, Format.Blueprint? blueprint)
    {
        Canvas.Scene = scene;
        Canvas.OverextendedMark = _prototypes?.PipelineDisabled;
        Canvas.Overextended = scene is null || blueprint is null || _prototypes is null ? [] : OverextendedPipeline.In(scene, blueprint.Entities, _prototypes);
        var marks = Canvas.Overextended.SelectMany(p => p.Network.Marks).ToList();
        if (!marks.SequenceEqual(_overextendedMarks)) _nextMark = 0;
        _overextendedMarks = marks;
        OverextendedText.Text = PipeStatus.Notice(Canvas.Overextended.Count) ?? "";
        OverextendedItem.Visibility = OverextendedSeparator.Visibility = marks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The overextended pipelines' marks, one pipeline after another, and which the notice's next click goes to.</summary>
    private List<(double X, double Y)> _overextendedMarks = [];
    private int _nextMark;

    private void OverextendedItem_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_overextendedMarks.Count == 0) return;
        var (x, y) = _overextendedMarks[_nextMark % _overextendedMarks.Count];
        _nextMark = (_nextMark + 1) % _overextendedMarks.Count;
        Canvas.CenterOn(new Point(x, y), Canvas.Scale);
    }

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
