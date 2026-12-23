using System.IO;
using Blueprint.GameData;

namespace Blueprint.App;

/// <summary>
/// Plays a programmable speaker's note when one is picked, as the game's window does. The game's sounds are .ogg,
/// which WPF's own player cannot open; Windows' media player (Media Foundation) can. A note that will not play
/// stays silent: a sound is a nicety, never an error.
/// </summary>
internal sealed class NotePlayer
{
    private readonly FactorioInstall _install;
    private Windows.Media.Playback.MediaPlayer? _player;

    public NotePlayer(FactorioInstall install) => _install = install;

    /// <summary>Plays a sound named the game's way ("__base__/sound/..."), at a volume from 0 to 1.</summary>
    public void Play(string? gamePath, double volume)
    {
        if (gamePath is null) return;
        try
        {
            using Stream? file = _install.Open(gamePath);
            if (file is null) return;
            var memory = new MemoryStream();
            file.CopyTo(memory);
            memory.Position = 0;
            _player ??= new Windows.Media.Playback.MediaPlayer { AutoPlay = false };
            _player.Pause();
            _player.Volume = Math.Clamp(volume, 0, 1);
            _player.Source = Windows.Media.Core.MediaSource.CreateFromStream(memory.AsRandomAccessStream(), "audio/ogg");
            _player.Play();
        }
        catch (Exception)
        {
            // No codec, or a file that will not decode: stay silent.
        }
    }
}
