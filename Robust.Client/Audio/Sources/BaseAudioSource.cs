using System;
using System.Numerics;
using OpenTK.Audio.OpenAL;
using Robust.Client.Audio.Effects;
using Robust.Shared.Audio.Effects;
using Robust.Shared.Audio.Sources;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Maths;

namespace Robust.Client.Audio.Sources;

public abstract class BaseAudioSource : IAudioSource
{
    /*
     * This may look weird having all these methods here however
     * we need to handle disposing plus checking for errors hence we get this.
     */

    /// <summary>
    /// Handle to the AL source.
    /// </summary>
    protected int SourceHandle;

    /// <summary>
    /// Source to the EFX filter if applicable.
    /// </summary>
    protected int FilterHandle;

    internal readonly AudioManager Master;

    /// <summary>
    /// Logical gain of the source. Occlusion and master filter attenuation are applied on
    /// top of this when pushing the effective gain to OpenAL, so this excludes them.
    /// </summary>
    private float _gain;

    private float _occlusion;

    private bool _ignoreMasterLowpass;

    private bool IsEfxSupported => Master.IsEfxSupported;

    internal BaseAudioSource(AudioManager master, int sourceHandle)
    {
        Master = master;
        SourceHandle = sourceHandle;
        AL.GetSource(SourceHandle, ALSourcef.Gain, out _gain);

        // If a global master filter is active, apply it right away so sources spawned while
        // filtered start out filtered. This matters especially for global sounds, whose occlusion
        // is never touched by the audio system's per-frame processing.
        if (master.MasterFilter != MasterFilterType.None)
            UpdateFilter();
    }

    /// <inheritdoc />
    public void Pause()
    {
        AL.SourcePause(SourceHandle);
    }

    /// <inheritdoc />
    public void StartPlaying()
    {
        if (Playing)
            return;

        Playing = true;
    }

    /// <inheritdoc />
    public void StopPlaying()
    {
        if (!Playing)
            return;

        Playing = false;
    }

    /// <inheritdoc />
    public void Restart()
    {
        AL.SourceRewind(SourceHandle);
        StartPlaying();
    }

    /// <inheritdoc />
    public virtual bool Playing
    {
        get
        {
            _checkDisposed();
            var state = AL.GetSource(SourceHandle, ALGetSourcei.SourceState);
            Master._checkAlError();
            return state == (int)ALSourceState.Playing;
        }
        set
        {
            _checkDisposed();

            if (value)
            {
                AL.SourcePlay(SourceHandle);
            }
            else
            {
                AL.SourceStop(SourceHandle);
            }


            Master._checkAlError();
        }
    }

    /// <inheritdoc />
    public bool Looping
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourceb.Looping, out var ret);
            Master._checkAlError();
            return ret;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourceb.Looping, value);
            Master._checkAlError();
        }
    }

    /// <inheritdoc />
    public bool Global
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourceb.SourceRelative, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourceb.SourceRelative, value);
            Master._checkAlError();
        }
    }

    /// <inheritdoc />
    public virtual Vector2 Position
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSource3f.Position, out var x, out var y, out _);
            Master._checkAlError();
            return new Vector2(x, y);
        }
        set
        {
            _checkDisposed();

            var (x, y) = value;

            if (!AreFinite(x, y))
            {
                return;
            }

            AL.Source(SourceHandle, ALSource3f.Position, x, y, 0);
            Master._checkAlError();
        }
    }

    /// <inheritdoc />
    public float Pitch
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourcef.Pitch, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourcef.Pitch, value);
            Master._checkAlError();
        }
    }

    /// <inheritdoc />
    public float Volume
    {
        get
        {
            var gain = Gain;
            var volume = SharedAudioSystem.GainToVolume(gain);
            return volume;
        }
        set => Gain = SharedAudioSystem.VolumeToGain(value);
    }

    /// <inheritdoc />
    public float Gain
    {
        get
        {
            _checkDisposed();
            return _gain;
        }
        set
        {
            if (float.IsNaN(value))
            {
                Master.LogError($"Tried to set NaN gain, setting audio source to 0f: {Environment.StackTrace}");
                value = 0f;
            }

            _checkDisposed();
            _gain = value;
            UpdateFilter();
        }
    }

    /// <inheritdoc />
    public float MaxDistance
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourcef.MaxDistance, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourcef.MaxDistance, value);
            Master.LogALError($"MaxDistance is {value:0.00}");
        }
    }

    /// <inheritdoc />
    public float RolloffFactor
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourcef.RolloffFactor, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourcef.RolloffFactor, value);
            Master.LogALError($"RolloffFactor is {value:0.00}");
        }
    }

    /// <inheritdoc />
    public float ReferenceDistance
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourcef.ReferenceDistance, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();
            AL.Source(SourceHandle, ALSourcef.ReferenceDistance, value);
            Master.LogALError($"ReferenceDistance is {value:0.00}");
        }
    }

    /// <inheritdoc />
    public float Occlusion
    {
        get => _occlusion;
        set
        {
            _checkDisposed();
            _occlusion = value;
            UpdateFilter();
        }
    }

    /// <inheritdoc />
    public bool IgnoreMasterLowpass
    {
        get => _ignoreMasterLowpass;
        set
        {
            _checkDisposed();
            _ignoreMasterLowpass = value;
            UpdateFilter();
        }
    }

    /// <inheritdoc />
    public float PlaybackPosition
    {
        get
        {
            _checkDisposed();
            AL.GetSource(SourceHandle, ALSourcef.SecOffset, out var value);
            Master._checkAlError();
            return value;
        }
        set
        {
            _checkDisposed();

            value = MathF.Max(value, 0f);
            AL.Source(SourceHandle, ALSourcef.SecOffset, value);
            Master._checkAlError($"Tried to set invalid playback position of {value:0.00}");
        }
    }

    /// <inheritdoc />
    public Vector2 Velocity
    {
        get
        {
            _checkDisposed();

            AL.GetSource(SourceHandle, ALSource3f.Velocity, out var x, out var y, out _);
            Master._checkAlError();
            return new Vector2(x, y);
        }
        set
        {
            _checkDisposed();

            var (x, y) = value;

            if (!AreFinite(x, y))
            {
                return;
            }

            AL.Source(SourceHandle, ALSource3f.Velocity, x, y, 0);
            Master._checkAlError();
        }
    }

    void IAudioSource.SetAuxiliary(IAuxiliaryAudio? audio)
    {
        _checkDisposed();
        if (!IsEfxSupported)
            return;

        if (audio is AuxiliaryAudio impAudio)
        {
            ALC.EFX.Source(SourceHandle, EFXSourceInteger3.AuxiliarySendFilter, impAudio.Handle, 0, 0);
        }
        else
        {
            ALC.EFX.Source(SourceHandle, EFXSourceInteger3.AuxiliarySendFilter, 0, 0, 0);
        }

        Master._checkAlError();
    }

    /// <summary>
    /// (Re)applies the direct filter of this source by combining the per-source occlusion with
    /// the global master filter, and pushes the effective gain to OpenAL. OpenAL only allows
    /// a single direct filter per source and cannot chain filters, so both effects are merged
    /// into one filter instead: the frequency responses are multiplied, which closely
    /// approximates two filters in series.
    /// </summary>
    internal void UpdateFilter()
    {
        // Sources disposed on another thread stay in the tracking dictionaries until the
        // dispose queue is flushed, even though their handle is already invalid.
        if (_isDisposed())
            return;

        var cutoff = MathF.Exp(-_occlusion);
        var gain = MathF.Pow(cutoff, 0.1f);

        var effectiveGain = _gain;

        if (IsEfxSupported)
        {
            var filterType = FilterType.Lowpass;
            var gainLF = 1f;
            var gainHF = cutoff;

            if (!_ignoreMasterLowpass)
            {
                switch (Master.MasterFilter)
                {
                    case MasterFilterType.Lowpass:
                        gainHF *= Master.MasterFilterGainHF;
                        break;
                    case MasterFilterType.Highpass:
                        // Occlusion is a low-pass, so a band-pass is used to combine its
                        // high-frequency attenuation with the master high-pass's low-frequency attenuation.
                        filterType = FilterType.Bandpass;
                        gainLF = Master.MasterFilterGainLF;
                        break;
                    case MasterFilterType.Bandpass:
                        filterType = FilterType.Bandpass;
                        gainLF = Master.MasterFilterGainLF;
                        gainHF *= Master.MasterFilterGainHF;
                        break;
                }
            }

            SetDirectFilterEfx(filterType, gain, gainLF, gainHF);
        }
        else
        {
            var filterGain = gain * gain * gain;
            if (!_ignoreMasterLowpass)
                filterGain *= Master.MasterFilterFallbackGain;

            effectiveGain *= filterGain;
        }

        AL.Source(SourceHandle, ALSourcef.Gain, effectiveGain);

        Master._checkAlError();
    }

    private void SetDirectFilterEfx(FilterType type, float gain, float gainLF, float gainHF)
    {
        if (FilterHandle == 0)
            FilterHandle = ALC.EFX.GenFilter();

        ALC.EFX.Filter(FilterHandle, FilterInteger.FilterType, (int) type);

        switch (type)
        {
            case FilterType.Lowpass:
                ALC.EFX.Filter(FilterHandle, FilterFloat.LowpassGain, gain);
                ALC.EFX.Filter(FilterHandle, FilterFloat.LowpassGainHF, gainHF);
                break;
            case FilterType.Bandpass:
                ALC.EFX.Filter(FilterHandle, FilterFloat.BandpassGain, gain);
                ALC.EFX.Filter(FilterHandle, FilterFloat.BandpassGainLF, gainLF);
                ALC.EFX.Filter(FilterHandle, FilterFloat.BandpassGainHF, gainHF);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }

        AL.Source(SourceHandle, ALSourcei.EfxDirectFilter, FilterHandle);
    }

    protected static bool AreFinite(float x, float y)
    {
        if (float.IsFinite(x) && float.IsFinite(y))
        {
            return true;
        }

        return false;
    }

    ~BaseAudioSource()
    {
        Dispose(false);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected abstract void Dispose(bool disposing);

    protected bool _isDisposed()
    {
        return SourceHandle == -1;
    }

    protected void _checkDisposed()
    {
        if (SourceHandle == -1)
        {
            throw new ObjectDisposedException(nameof(BaseAudioSource));
        }
    }
}
