using Microsoft.Xna.Framework.Audio;
using DuskOfEmpire.Sim;

namespace DuskOfEmpire.Client;

internal sealed class ClientAudio : IDisposable
{
    private readonly SoundEffect? _step;
    private readonly SoundEffect? _shot;
    private readonly SoundEffect? _hit;
    private readonly SoundEffect? _strike;
    private readonly SoundEffect? _capture;
    private float _volume = 1f;
    private float _stepWait;

    public ClientAudio(string root)
    {
        _step = Load(Path.Combine(root, "sfx", "step.wav"));
        _shot = Load(Path.Combine(root, "sfx", "shot.wav"));
        _hit = Load(Path.Combine(root, "sfx", "hit.wav"));
        _strike = Load(Path.Combine(root, "sfx", "strike.wav"));
        _capture = Load(Path.Combine(root, "sfx", "capture.wav"));
    }

    public void SetVolume(float volume)
    {
        if (volume < 0f)
            volume = 0f;
        if (volume > 1f)
            volume = 1f;
        _volume = volume;
        try
        {
            SoundEffect.MasterVolume = _volume;
        }
        catch (NoAudioHardwareException)
        {
        }
        catch (DllNotFoundException)
        {
        }
    }

    public void Play(IReadOnlyList<SimCue> cues, float dt)
    {
        if (_stepWait > 0f)
            _stepWait -= dt;
        for (var i = 0; i < cues.Count; i++)
        {
            switch (cues[i].Kind)
            {
                case CueKind.Step:
                    if (_stepWait <= 0f)
                    {
                        Play(_step, 0.45f);
                        _stepWait = 0.18f;
                    }

                    break;
                case CueKind.Shot:
                    Play(_shot, 0.9f);
                    break;
                case CueKind.Hit:
                    Play(_hit, 0.8f);
                    break;
                case CueKind.Strike:
                    Play(_strike, 0.85f);
                    break;
                case CueKind.Capture:
                    Play(_capture, 1f);
                    break;
            }
        }
    }

    public void Dispose()
    {
        _step?.Dispose();
        _shot?.Dispose();
        _hit?.Dispose();
        _strike?.Dispose();
        _capture?.Dispose();
    }

    private void Play(SoundEffect? clip, float gain)
    {
        if (clip is null || _volume <= 0.001f)
            return;
        clip.Play(gain, 0f, 0f);
    }

    private static SoundEffect? Load(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            using var stream = File.OpenRead(path);
            return SoundEffect.FromStream(stream);
        }
        catch (NoAudioHardwareException)
        {
            return null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }
}
