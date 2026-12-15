using System;
using System.Collections.Generic;
using System.IO;
using AdventureRogueLikeForm.Logic;
using Godot;

namespace AdventureRogueLikeGodot.Platform;

/// <summary>
/// Plays the game's music and sounds in Godot (the WinForms game uses NAudio for the same job).
/// Which file plays for which moment comes from Data/audio_config.json; volumes come from the
/// shared audio settings (master × music / combat / UI). A missing file is skipped quietly.
/// </summary>
public partial class GameAudio : Node
{
    public static GameAudio? Instance { get; private set; }

    private Dictionary<SoundRole, string> _files = new();
    private readonly Dictionary<string, AudioStream?> _cache = new();
    private readonly List<AudioStreamPlayer> _sfx = new();
    private AudioStreamPlayer _music = null!;
    private SoundRole? _musicRole;
    private AudioSettingsDto _settings = new();

    public override void _Ready()
    {
        Instance = this;
        _files = AudioConfigLoader.Load(GamePaths.DataFile("audio_config.json"));
        _settings = AudioSettingsStore.Load();
        _music = new AudioStreamPlayer();
        AddChild(_music);
        for (int i = 0; i < 8; i++)
        {
            var p = new AudioStreamPlayer();
            AddChild(p);
            _sfx.Add(p);
        }
    }

    public bool HasSound(SoundRole role) => _files.TryGetValue(role, out var path) && File.Exists(path);

    /// <summary>Plays a sound effect on a free player (up to 8 at once).</summary>
    public void Play(SoundRole role)
    {
        var stream = Load(role);
        if (stream == null) return;
        var player = _sfx.Find(p => !p.Playing) ?? _sfx[0];
        player.Stream = stream;
        player.VolumeDb = Db(role.GetChannel());
        player.Play();
    }

    /// <summary>Starts a music track (keeps playing if it is already the current one).</summary>
    public void PlayMusic(SoundRole role, bool loop = true)
    {
        if (_musicRole == role && _music.Playing) return;
        var stream = Load(role);
        _musicRole = role;
        if (stream == null) { _music.Stop(); return; }
        switch (stream)
        {
            case AudioStreamMP3 mp3: mp3.Loop = loop; break;
            case AudioStreamOggVorbis ogg: ogg.Loop = loop; break;
            case AudioStreamWav wav: wav.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled; break;
        }
        _music.Stream = stream;
        _music.VolumeDb = Db(AudioChannel.Music);
        _music.Play();
    }

    public void StopMusic()
    {
        _music.Stop();
        _musicRole = null;
    }

    /// <summary>Re-reads the volume settings (after the Settings screen changes them).</summary>
    public void ReloadSettings()
    {
        _settings = AudioSettingsStore.Load();
        _music.VolumeDb = Db(AudioChannel.Music);
    }

    private float Db(AudioChannel channel)
    {
        float v = Math.Clamp(_settings.EffectiveVolume(channel), 0f, 1f);
        return v <= 0.001f ? -80f : Mathf.LinearToDb(v);
    }

    private AudioStream? Load(SoundRole role)
    {
        if (!_files.TryGetValue(role, out var path)) return null;
        if (_cache.TryGetValue(path, out var cached)) return cached;
        AudioStream? stream = null;
        try
        {
            if (File.Exists(path))
            {
                stream = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".mp3" => AudioStreamMP3.LoadFromFile(path),
                    ".wav" => AudioStreamWav.LoadFromFile(path),
                    ".ogg" => AudioStreamOggVorbis.LoadFromFile(path),
                    _ => null,
                };
            }
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[GameAudio] Could not load {path}: {ex.Message}");
        }
        _cache[path] = stream;
        return stream;
    }
}
