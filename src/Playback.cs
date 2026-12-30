using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Ripple
{
    internal sealed partial class Widget : Window
    {
        private GlobalSystemMediaTransportControlsSessionManager manager;
        private GlobalSystemMediaTransportControlsSession session;
        private bool polling;
        private int generation;
        private string trackKey;
        private long startTicks;
        private long durationTicks;

        private enum Command { Previous, Toggle, Next, Seek }

        private void ResetTrack()
        {
            session = null;
            playing = false;
            title = "Waiting for Spotify";
            artist = "Play a song in the desktop app";
            cover = null;
            pendingCover = null;
            FinishTransition();
            trackKey = null;
            progress = 0;
            durationTicks = 0;
            target = Palette.Default();
        }

        private static bool IsPlaying(GlobalSystemMediaTransportControlsSession source)
        {
            return source.GetPlaybackInfo().PlaybackStatus ==
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }

        private void UpdatePosition(GlobalSystemMediaTransportControlsSessionTimelineProperties timeline)
        {
            startTicks = timeline.StartTime.Ticks;
            durationTicks = timeline.EndTime.Ticks - startTicks;
            double position = timeline.Position.Ticks - startTicks;

            // Windows reports the position at the last update, which can be several seconds old.
            if (playing)
                position += Math.Max(0, (DateTimeOffset.Now - timeline.LastUpdatedTime).Ticks);

            progress = durationTicks > 0 ? Math.Min(1, Math.Max(0, position / durationTicks)) : 0;
        }

        private static async Task<BitmapSource> ReadCoverAsync(IRandomAccessStreamReference thumbnail)
        {
            using (var stream = await thumbnail.OpenReadAsync())
            {
                if (stream.Size == 0 || stream.Size >= 15000000) return null;
                using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                {
                    uint size = await reader.LoadAsync((uint)stream.Size);
                    var data = new byte[size];
                    reader.ReadBytes(data);
                    using (var buffer = new MemoryStream(data))
                    {
                        var image = new BitmapImage();
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;
                        image.DecodePixelWidth = 360;
                        image.StreamSource = buffer;
                        image.EndInit();
                        return image;
                    }
                }
            }
        }

        private async void Poll()
        {
            if (polling || preview) return;
            polling = true;
            // Ignore stale results if the user switches modes during a Windows media request.
            int request = generation;
            try
            {
                if (manager == null)
                    manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (request != generation) return;

                session = manager.GetSessions()
                    .Where(s => s.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(IsPlaying)
                    .FirstOrDefault();

                if (session == null)
                {
                    ResetTrack();
                    return;
                }

                var media = await session.TryGetMediaPropertiesAsync();
                if (request != generation) return;
                playing = IsPlaying(session);
                UpdatePosition(session.GetTimelineProperties());
                title = String.IsNullOrEmpty(media.Title) ? "Spotify" : media.Title;
                artist = media.Artist;

                string key = title + "|" + artist + "|" + media.AlbumTitle;
                if (key != trackKey)
                {
                    trackKey = key;
                    pendingCover = studioSettings.Transition.Effects.Count == 0 ? null : cover;
                    FinishTransition();
                    cover = null;
                    if (studioSettings.Transition.Effects.Count == 0) target = Palette.Default();
                }

                if (cover == null && media.Thumbnail == null) { pendingCover = null; target = Palette.Default(); }
                if (cover == null && media.Thumbnail != null)
                {
                    var image = await ReadCoverAsync(media.Thumbnail);
                    if (request != generation || image == null) return;
                    SetArtwork(image, pendingCover);
                    pendingCover = null;
                }
            }
            catch (Exception error)
            {
                System.Diagnostics.Debug.WriteLine(error);
                manager = null;
                if (request == generation && session == null) Notify("Media unavailable - retrying");
            }
            finally
            {
                polling = false;
                InvalidateVisual();
            }
        }

        private async void Send(Command command, double fraction = 0)
        {
            if (preview)
            {
                if (command == Command.Toggle) playing = !playing;
                else if (command == Command.Seek) progress = fraction;
                else ShowPreview(!warm);
                InvalidateVisual();
                return;
            }

            var source = session;
            if (source == null)
            {
                Notify("Open Spotify and start playback");
                return;
            }

            try
            {
                bool accepted;
                switch (command)
                {
                    case Command.Seek:
                        long position = startTicks + (long)(durationTicks * fraction);
                        accepted = durationTicks > 0 && await source.TryChangePlaybackPositionAsync(position);
                        break;
                    case Command.Toggle:
                        accepted = await source.TryTogglePlayPauseAsync();
                        break;
                    case Command.Previous:
                        accepted = await source.TrySkipPreviousAsync();
                        break;
                    case Command.Next:
                        accepted = await source.TrySkipNextAsync();
                        break;
                    default:
                        return;
                }
                if (!accepted) Notify("Spotify declined this control");
                Poll();
            }
            catch (Exception error)
            {
                System.Diagnostics.Debug.WriteLine(error);
                Notify("Reconnecting to Spotify");
                manager = null;
            }
        }
    }
}
