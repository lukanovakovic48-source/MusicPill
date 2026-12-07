using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace MusicPillWidget
{
    public class MediaSnapshot
    {
        public string AppId { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string AlbumTitle { get; set; }
        public string Subtitle { get; set; }
        public bool HasMedia { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsPaused { get; set; }
        public bool CanPlayPause { get; set; }
        public bool CanNext { get; set; }
        public bool CanPrevious { get; set; }
        public byte[] ArtworkData { get; set; }
        public bool HasTimeline { get; set; }
        public double DurationSeconds { get; set; }
        public double PositionSeconds { get; set; }
        public double TimelineRate { get; set; }
        public DateTime TimelineLastUpdatedUtc { get; set; }

        public string Key
        {
            get
            {
                return (AppId ?? "") + "|" + (Title ?? "") + "|" + (Artist ?? "") + "|" + (AlbumTitle ?? "");
            }
        }

        public bool SameAs(MediaSnapshot other)
        {
            if (other == null)
            {
                return false;
            }
            return AppId == other.AppId
                && Title == other.Title
                && Artist == other.Artist
                && AlbumTitle == other.AlbumTitle
                && HasMedia == other.HasMedia
                && IsPlaying == other.IsPlaying
                && IsPaused == other.IsPaused
                && CanPlayPause == other.CanPlayPause
                && CanNext == other.CanNext
                && CanPrevious == other.CanPrevious
                && HasTimeline == other.HasTimeline
                && Math.Abs(DurationSeconds - other.DurationSeconds) < 0.25
                && Math.Abs(PositionSeconds - other.PositionSeconds) < 0.25
                && Math.Abs(TimelineRate - other.TimelineRate) < 0.01
                && TimelineLastUpdatedUtc == other.TimelineLastUpdatedUtc
                && MediaService.BytesEqual(ArtworkData, other.ArtworkData);
        }
    }

    public class MediaService : IDisposable
    {
        private sealed class SessionHook
        {
            public GlobalSystemMediaTransportControlsSession Session;
            public TypedEventHandler<GlobalSystemMediaTransportControlsSession, MediaPropertiesChangedEventArgs> MediaPropsHandler;
            public TypedEventHandler<GlobalSystemMediaTransportControlsSession, PlaybackInfoChangedEventArgs> PlaybackInfoHandler;
            public TypedEventHandler<GlobalSystemMediaTransportControlsSession, TimelinePropertiesChangedEventArgs> TimelinePropsHandler;
            public string ArtworkKey;
            public byte[] ArtworkBytes;

            public void Detach()
            {
                if (Session == null)
                {
                    return;
                }
                try
                {
                    if (MediaPropsHandler != null)
                    {
                        Session.MediaPropertiesChanged -= MediaPropsHandler;
                    }
                    if (PlaybackInfoHandler != null)
                    {
                        Session.PlaybackInfoChanged -= PlaybackInfoHandler;
                    }
                    if (TimelinePropsHandler != null)
                    {
                        Session.TimelinePropertiesChanged -= TimelinePropsHandler;
                    }
                }
                catch
                {
                }
                MediaPropsHandler = null;
                PlaybackInfoHandler = null;
                TimelinePropsHandler = null;
            }
        }

        private sealed class Candidate
        {
            public SessionHook Hook;
            public GlobalSystemMediaTransportControlsSessionPlaybackInfo Info;
            public GlobalSystemMediaTransportControlsSessionMediaProperties Properties;
            public GlobalSystemMediaTransportControlsSessionTimelineProperties Timeline;
            public int Score;
        }

        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private TypedEventHandler<GlobalSystemMediaTransportControlsSessionManager, SessionsChangedEventArgs> _sessionsChangedHandler;
        private TypedEventHandler<GlobalSystemMediaTransportControlsSessionManager, CurrentSessionChangedEventArgs> _currentSessionChangedHandler;
        private readonly Dictionary<string, SessionHook> _sessions = new Dictionary<string, SessionHook>();
        private SessionHook _selectedHook;
        private MediaSnapshot _current = new MediaSnapshot();
        private MediaSnapshot _lastPublished;
        private bool _refreshing;
        private bool _refreshQueued;
        private bool _disposed;
        private SynchronizationContext _context;

        public event EventHandler<MediaSnapshot> SnapshotChanged;
        public event EventHandler<Exception> Error;

        public MediaSnapshot Current
        {
            get { return _current; }
        }

        public async void Start()
        {
            _context = SynchronizationContext.Current;
            try
            {
                _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask();
                if (_disposed)
                {
                    return;
                }
                _sessionsChangedHandler = (sender, args) => TriggerRefresh();
                _currentSessionChangedHandler = (sender, args) => TriggerRefresh();
                _manager.SessionsChanged += _sessionsChangedHandler;
                _manager.CurrentSessionChanged += _currentSessionChangedHandler;
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                ReportError(ex);
            }
        }

        public async void PlayPause()
        {
            var session = SelectedSession();
            if (session == null)
            {
                return;
            }

            try
            {
                if (_current.IsPlaying)
                {
                    await session.TryPauseAsync().AsTask();
                }
                else
                {
                    await session.TryPlayAsync().AsTask();
                }
            }
            catch (Exception ex)
            {
                ReportError(ex);
            }
        }

        public void Next()
        {
            InvokeSessionAction("next");
        }

        public void Previous()
        {
            InvokeSessionAction("previous");
        }

        public void Dispose()
        {
            _disposed = true;
            foreach (var hook in _sessions.Values)
            {
                hook.Detach();
            }
            _sessions.Clear();

            if (_manager != null)
            {
                try
                {
                    if (_sessionsChangedHandler != null)
                    {
                        _manager.SessionsChanged -= _sessionsChangedHandler;
                    }
                    if (_currentSessionChangedHandler != null)
                    {
                        _manager.CurrentSessionChanged -= _currentSessionChangedHandler;
                    }
                }
                catch
                {
                }
            }
            _sessionsChangedHandler = null;
            _currentSessionChangedHandler = null;
            _manager = null;
            _selectedHook = null;
        }

        private async void InvokeSessionAction(string action)
        {
            var session = SelectedSession();
            if (session == null)
            {
                return;
            }

            try
            {
                if (action == "next")
                {
                    await session.TrySkipNextAsync().AsTask();
                }
                else
                {
                    await session.TrySkipPreviousAsync().AsTask();
                }
            }
            catch (Exception ex)
            {
                ReportError(ex);
            }
        }

        private GlobalSystemMediaTransportControlsSession SelectedSession()
        {
            return _selectedHook == null ? null : _selectedHook.Session;
        }

        private void TriggerRefresh()
        {
            var context = _context;
            if (context != null)
            {
                context.Post(state => { _ = RefreshAsync(); }, null);
            }
            else
            {
                _ = RefreshAsync();
            }
        }

        private async Task RefreshAsync()
        {
            if (_disposed || _manager == null)
            {
                return;
            }

            if (_refreshing)
            {
                _refreshQueued = true;
                return;
            }

            _refreshing = true;
            try
            {
                do
                {
                    _refreshQueued = false;
                    await RefreshCoreAsync();
                }
                while (_refreshQueued && !_disposed);
            }
            catch (Exception ex)
            {
                ReportError(ex);
            }
            finally
            {
                _refreshing = false;
            }
        }

        private async Task RefreshCoreAsync()
        {
            if (_manager == null || _disposed)
            {
                return;
            }

            var sessions = _manager.GetSessions();
            var currentKeys = new HashSet<string>();
            foreach (var session in sessions)
            {
                if (session == null)
                {
                    continue;
                }

                string key = SessionKey(session);
                currentKeys.Add(key);
                SessionHook hook;
                if (!_sessions.TryGetValue(key, out hook))
                {
                    hook = new SessionHook
                    {
                        Session = session,
                        MediaPropsHandler = (sender, args) => TriggerRefresh(),
                        PlaybackInfoHandler = (sender, args) => TriggerRefresh(),
                        TimelinePropsHandler = (sender, args) => TriggerRefresh()
                    };
                    _sessions[key] = hook;
                    session.MediaPropertiesChanged += hook.MediaPropsHandler;
                    session.PlaybackInfoChanged += hook.PlaybackInfoHandler;
                    session.TimelinePropertiesChanged += hook.TimelinePropsHandler;
                }
                else
                {
                    hook.Session = session;
                }
            }

            var staleKeys = new List<string>();
            foreach (var pair in _sessions)
            {
                if (!currentKeys.Contains(pair.Key))
                {
                    staleKeys.Add(pair.Key);
                }
            }
            foreach (var key in staleKeys)
            {
                SessionHook staleHook;
                if (_sessions.TryGetValue(key, out staleHook))
                {
                    staleHook.Detach();
                }
                _sessions.Remove(key);
            }

            var currentSession = _manager.GetCurrentSession();
            var candidates = new List<Candidate>();
            foreach (var hook in _sessions.Values)
            {
                var candidate = await TryCreateCandidate(hook, currentSession);
                if (candidate != null)
                {
                    candidates.Add(candidate);
                }
            }

            Candidate best = null;
            foreach (var candidate in candidates)
            {
                if (best == null || candidate.Score > best.Score)
                {
                    best = candidate;
                }
            }

            MediaSnapshot snapshot;
            if (best == null || best.Properties == null || string.IsNullOrWhiteSpace(best.Properties.Title))
            {
                snapshot = new MediaSnapshot();
                _selectedHook = null;
            }
            else
            {
                snapshot = BuildSnapshot(best);
                _selectedHook = best.Hook;
                await EnsureArtworkAsync(best.Hook, best.Properties);
                snapshot.ArtworkData = best.Hook.ArtworkBytes;
            }

            _current = snapshot;
            PublishIfChanged(snapshot);
        }

        private async Task<Candidate> TryCreateCandidate(SessionHook hook, GlobalSystemMediaTransportControlsSession currentSession)
        {
            try
            {
                var info = hook.Session.GetPlaybackInfo();
                if (info == null || info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed)
                {
                    return null;
                }

                var properties = await hook.Session.TryGetMediaPropertiesAsync().AsTask();
                var timeline = hook.Session.GetTimelineProperties();
                bool hasTitle = properties != null && !string.IsNullOrWhiteSpace(properties.Title);
                bool active = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                    || info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused
                    || info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing;
                if (!hasTitle || !active)
                {
                    return null;
                }

                int score = 0;
                if (currentSession != null && string.Equals(SessionKey(hook.Session), SessionKey(currentSession), StringComparison.Ordinal))
                {
                    score += 100;
                }
                if (info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    score += 50;
                }
                else if (info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)
                {
                    score += 30;
                }
                else
                {
                    score += 10;
                }
                if (!string.IsNullOrWhiteSpace(properties.Artist))
                {
                    score += 5;
                }

                return new Candidate
                {
                    Hook = hook,
                    Info = info,
                    Properties = properties,
                    Timeline = timeline,
                    Score = score
                };
            }
            catch
            {
                return null;
            }
        }

        private MediaSnapshot BuildSnapshot(Candidate candidate)
        {
            var info = candidate.Info;
            var props = candidate.Properties;
            var controls = info.Controls;
            var snapshot = new MediaSnapshot
            {
                AppId = candidate.Hook.Session.SourceAppUserModelId,
                Title = props.Title,
                Artist = props.Artist,
                AlbumTitle = props.AlbumTitle,
                Subtitle = props.Subtitle,
                HasMedia = true,
                IsPlaying = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                IsPaused = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused,
                CanPlayPause = controls != null && (controls.IsPlayEnabled || controls.IsPauseEnabled || controls.IsPlayPauseToggleEnabled),
                CanNext = controls != null && controls.IsNextEnabled,
                CanPrevious = controls != null && controls.IsPreviousEnabled
            };

            var timeline = candidate.Timeline;
            if (timeline != null)
            {
                double start = timeline.StartTime.TotalSeconds;
                double end = timeline.EndTime.TotalSeconds;
                double duration = Math.Max(0, end - start);
                if (duration > 0)
                {
                    snapshot.HasTimeline = true;
                    snapshot.DurationSeconds = duration;
                    snapshot.PositionSeconds = Math.Min(duration, Math.Max(0, timeline.Position.TotalSeconds - start));
                    double rate = info.PlaybackRate.HasValue && info.PlaybackRate.Value > 0 ? info.PlaybackRate.Value : 1.0;
                    snapshot.TimelineRate = rate;
                    snapshot.TimelineLastUpdatedUtc = timeline.LastUpdatedTime.UtcDateTime;
                }
            }
            return snapshot;
        }

        private async Task EnsureArtworkAsync(SessionHook hook, GlobalSystemMediaTransportControlsSessionMediaProperties properties)
        {
            string key = (properties.Title ?? "") + "|" + (properties.Artist ?? "") + "|" + (properties.AlbumTitle ?? "");
            if (properties.Thumbnail == null)
            {
                if (hook.ArtworkKey != key)
                {
                    hook.ArtworkBytes = null;
                }
                hook.ArtworkKey = key;
                return;
            }
            try
            {
                using (var stream = await properties.Thumbnail.OpenReadAsync().AsTask())
                {
                    var bytes = await stream.ReadAllBytesAsync();
                    if (IsBrowserAppId(hook.Session.SourceAppUserModelId)
                        && hook.ArtworkBytes != null
                        && hook.ArtworkKey != key
                        && BytesEqual(hook.ArtworkBytes, bytes))
                    {
                        hook.ArtworkKey = key;
                        hook.ArtworkBytes = null;
                        return;
                    }
                    hook.ArtworkBytes = bytes;
                    hook.ArtworkKey = key;
                }
            }
            catch (Exception ex)
            {
                hook.ArtworkKey = key;
                hook.ArtworkBytes = null;
                ReportError(ex);
            }
        }

        private static bool IsBrowserAppId(string appId)
        {
            if (string.IsNullOrEmpty(appId))
            {
                return false;
            }
            string id = appId.ToLowerInvariant();
            return id.Contains("chrome") || id.Contains("msedge") || id.Contains("edge")
                || id.Contains("firefox") || id.Contains("brave") || id.Contains("opera")
                || id.Contains("vivaldi") || id.Contains("browser");
        }

        public static bool BytesEqual(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        private void PublishIfChanged(MediaSnapshot snapshot)
        {
            if (_lastPublished != null && _lastPublished.SameAs(snapshot))
            {
                return;
            }

            _lastPublished = snapshot;
            EventHandler<MediaSnapshot> handler = SnapshotChanged;
            if (handler != null)
            {
                handler(this, snapshot);
            }
        }

        private static string SessionKey(GlobalSystemMediaTransportControlsSession session)
        {
            string appId = session.SourceAppUserModelId ?? "unknown";
            return appId + "#" + session.GetHashCode().ToString(CultureInfo.InvariantCulture);
        }

        private void ReportError(Exception ex)
        {
            EventHandler<Exception> handler = Error;
            if (handler != null)
            {
                handler(this, ex);
            }
        }
    }
}
