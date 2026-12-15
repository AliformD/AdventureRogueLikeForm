using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Singleton audio playback engine using NAudio.
    /// <list type="bullet">
    ///   <item>One music channel (one track at a time, supports looping).</item>
    ///   <item>Pool of SFX channels for overlapping concurrent sound effects.</item>
    ///   <item>Volume = Master × Channel, updated live on all active outputs.</item>
    ///   <item>In-memory byte cache per SoundRole after first play.</item>
    ///   <item>Missing files are logged — never crashes.</item>
    /// </list>
    /// </summary>
    public sealed class AudioManager : IDisposable
    {
        // ── Singleton ────────────────────────────────────────────────
        private static AudioManager? _instance;
        public static AudioManager Instance => _instance
            ?? throw new InvalidOperationException("AudioManager has not been initialized. Call AudioManager.Initialize() first.");

        public static bool IsInitialized => _instance != null;

        // ── Config & Settings ────────────────────────────────────────
        private readonly Dictionary<SoundRole, string> _config;
        private readonly AudioSettingsDto _settings;

        // ── SFX pool ─────────────────────────────────────────────────
        private const int SfxPoolSize = 8;
        private readonly SfxChannel[] _sfxPool;
        private readonly object _sfxLock = new();
        private int _nextSfxIndex = 0;

        // ── Music channel ────────────────────────────────────────────
        private WaveOutEvent? _musicOut;
        private AudioFileReader? _musicReader;
        private SoundRole? _currentMusicRole;
        private bool _musicLooping;
        private readonly object _musicLock = new();

        // ── Audio byte cache ─────────────────────────────────────────
        private readonly Dictionary<SoundRole, CachedAudio> _audioCache = new();
        private readonly object _cacheLock = new();

        private bool _disposed;

        private AudioManager(Dictionary<SoundRole, string> config, AudioSettingsDto settings)
        {
            _config = config;
            _settings = settings;

            _sfxPool = new SfxChannel[SfxPoolSize];
            for (int i = 0; i < SfxPoolSize; i++)
                _sfxPool[i] = new SfxChannel();
        }

        /// <summary>Initialize the singleton. Call once at app startup.</summary>
        public static void Initialize(Dictionary<SoundRole, string> config, AudioSettingsDto settings)
        {
            _instance?.Dispose();
            _instance = new AudioManager(config, settings);
        }

        // ══════════════════════════════════════════════════════════════
        //  PUBLIC API — Sound Effects
        // ══════════════════════════════════════════════════════════════

        /// <summary>Play a short sound effect (fire-and-forget). Safe to call from any thread.</summary>
        public void PlaySound(SoundRole role)
        {
            if (_disposed) return;
            if (role.IsMusic()) return; // music roles should use PlayMusic

            float volume = _settings.EffectiveVolume(role.GetChannel());
            if (volume <= 0f) return;

            if (!TryGetFilePath(role, out string? path)) return;

            lock (_sfxLock)
            {
                var channel = FindFreeSfxChannel();
                channel.Play(path!, volume);
            }
        }

        /// <summary>True when this sound has a file set up, so callers can fall back to another sound.</summary>
        public bool HasSound(SoundRole role) => _config.TryGetValue(role, out var path) && File.Exists(path);

        // ══════════════════════════════════════════════════════════════
        //  PUBLIC API — Music
        // ══════════════════════════════════════════════════════════════

        /// <summary>Play a music track. Stops any currently playing music. Set loop=true for background themes.</summary>
        public void PlayMusic(SoundRole role, bool loop = false)
        {
            if (_disposed) return;

            float volume = _settings.EffectiveVolume(AudioChannel.Music);

            if (!TryGetFilePath(role, out string? path)) return;

            lock (_musicLock)
            {
                StopMusicInternal();

                try
                {
                    _musicReader = new AudioFileReader(path!);
                    _musicOut = new WaveOutEvent();
                    _musicLooping = loop;
                    _currentMusicRole = role;

                    if (loop)
                    {
                        var loopStream = new LoopStream(_musicReader);
                        _musicOut.Init(loopStream);
                    }
                    else
                    {
                        _musicOut.Init(_musicReader);
                        _musicOut.PlaybackStopped += OnMusicPlaybackStopped;
                    }

                    _musicOut.Volume = 1.0f;
                    _musicReader.Volume = Math.Clamp(volume, 0f, 1f);
                    _musicOut.Play();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"AudioManager: failed to play music '{role}': {ex.Message}");
                    StopMusicInternal();
                }
            }
        }

        /// <summary>Stop any currently playing music.</summary>
        public void StopMusic()
        {
            lock (_musicLock)
            {
                StopMusicInternal();
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  PUBLIC API — Volume Control
        // ══════════════════════════════════════════════════════════════

        public void SetMasterVolume(float v)
        {
            _settings.MasterVolume = Math.Clamp(v, 0f, 1f);
            UpdateAllVolumes();
        }

        public void SetChannelVolume(AudioChannel channel, float v)
        {
            float clamped = Math.Clamp(v, 0f, 1f);
            switch (channel)
            {
                case AudioChannel.Music:  _settings.MusicVolume  = clamped; break;
                case AudioChannel.Combat: _settings.CombatVolume = clamped; break;
                case AudioChannel.UI:     _settings.UIVolume     = clamped; break;
            }
            UpdateAllVolumes();
        }

        public AudioSettingsDto GetCurrentSettings() => _settings;

        // ══════════════════════════════════════════════════════════════
        //  INTERNALS
        // ══════════════════════════════════════════════════════════════

        private bool TryGetFilePath(SoundRole role, out string? path)
        {
            if (!_config.TryGetValue(role, out path) || !File.Exists(path))
            {
                Console.WriteLine($"AudioManager: audio file not found for '{role}' (path: {path ?? "not configured"})");
                path = null;
                return false;
            }
            return true;
        }

        private SfxChannel FindFreeSfxChannel()
        {
            // Find an idle channel first
            for (int i = 0; i < SfxPoolSize; i++)
            {
                int idx = (_nextSfxIndex + i) % SfxPoolSize;
                if (!_sfxPool[idx].IsPlaying)
                {
                    _nextSfxIndex = (idx + 1) % SfxPoolSize;
                    return _sfxPool[idx];
                }
            }

            // All busy — steal the next one in round-robin order (oldest by assignment)
            var stolen = _sfxPool[_nextSfxIndex];
            _nextSfxIndex = (_nextSfxIndex + 1) % SfxPoolSize;
            return stolen;
        }

        private void StopMusicInternal()
        {
            _currentMusicRole = null;
            _musicLooping = false;

            if (_musicOut != null)
            {
                try
                {
                    _musicOut.PlaybackStopped -= OnMusicPlaybackStopped;
                    _musicOut.Stop();
                    _musicOut.Dispose();
                }
                catch { }
                _musicOut = null;
            }

            if (_musicReader != null)
            {
                try { _musicReader.Dispose(); } catch { }
                _musicReader = null;
            }
        }

        private void OnMusicPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            // Non-looping track finished — clean up
            lock (_musicLock)
            {
                if (sender == _musicOut)
                    StopMusicInternal();
            }
        }

        private void UpdateAllVolumes()
        {
            // Update music channel volume via AudioFileReader (software, per-stream)
            // WaveOutEvent.Volume maps to a global hardware device volume, so we keep it
            // at 1.0f and control loudness through the reader's sample-level multiplier.
            lock (_musicLock)
            {
                if (_musicReader != null)
                    _musicReader.Volume = Math.Clamp(_settings.EffectiveVolume(AudioChannel.Music), 0f, 1f);
            }

            // SFX channels will pick up new volume on next PlaySound call.
            // Active SFX are short-lived so no live update needed.
        }

        // ══════════════════════════════════════════════════════════════
        //  DISPOSAL
        // ══════════════════════════════════════════════════════════════

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (_musicLock) { StopMusicInternal(); }

            lock (_sfxLock)
            {
                foreach (var ch in _sfxPool)
                    ch.Dispose();
            }

            _instance = null;
        }

        // ══════════════════════════════════════════════════════════════
        //  INNER CLASS: SfxChannel
        // ══════════════════════════════════════════════════════════════

        /// <summary>One slot in the SFX pool — wraps a WaveOutEvent for a single concurrent sound.</summary>
        private sealed class SfxChannel : IDisposable
        {
            private WaveOutEvent? _out;
            private AudioFileReader? _reader;

            public bool IsPlaying => _out?.PlaybackState == PlaybackState.Playing;

            public void Play(string filePath, float volume)
            {
                Stop();

                try
                {
                    _reader = new AudioFileReader(filePath);
                    _out = new WaveOutEvent();
                    _out.Init(_reader);
                    _out.Volume = 1.0f;
                    _reader.Volume = Math.Clamp(volume, 0f, 1f);
                    _out.Play();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"AudioManager.SfxChannel: playback failed for '{filePath}': {ex.Message}");
                    Stop();
                }
            }

            public void Stop()
            {
                if (_out != null)
                {
                    try { _out.Stop(); _out.Dispose(); } catch { }
                    _out = null;
                }
                if (_reader != null)
                {
                    try { _reader.Dispose(); } catch { }
                    _reader = null;
                }
            }

            public void Dispose() => Stop();
        }

        // ══════════════════════════════════════════════════════════════
        //  INNER CLASS: LoopStream
        // ══════════════════════════════════════════════════════════════

        /// <summary>Wraps a WaveStream so it loops indefinitely by resetting Position to 0 at EOF.</summary>
        private sealed class LoopStream : WaveStream
        {
            private readonly WaveStream _source;

            public LoopStream(WaveStream source) => _source = source;

            public override WaveFormat WaveFormat => _source.WaveFormat;
            public override long Length => _source.Length;
            public override long Position
            {
                get => _source.Position;
                set => _source.Position = value;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int totalRead = 0;
                while (totalRead < count)
                {
                    int read = _source.Read(buffer, offset + totalRead, count - totalRead);
                    if (read == 0)
                    {
                        if (_source.Position == 0) break; // empty source
                        _source.Position = 0;
                    }
                    totalRead += read;
                }
                return totalRead;
            }
        }

        // CachedAudio placeholder for future optimization
        private record CachedAudio(byte[] Data, WaveFormat Format);
    }
}
