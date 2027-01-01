using Robust.Shared.Audio.Sources;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Robust.Shared;

namespace Robust.Client.Audio;

/// <summary>
/// Public audio API for stuff that can't go through <see cref="AudioSystem"/>
/// </summary>
[NotContentImplementable]
public interface IAudioManager
{
    /// <summary>
    /// Provides list of audio devices available on the system. Those device names can be used to change device used by the game.
    /// </summary>
    /// <seealso cref="ConvertAudioDeviceNameForDisplay"/>
    /// <seealso cref="CVars.AudioDevice"/>
    IReadOnlyList<string> GetAudioDevices();

    string? GetDefaultAudioDevice();

    IAudioSource? CreateAudioSource(AudioStream stream);

    AudioStream LoadAudioOggVorbis(Stream stream, string? name = null);

    AudioStream LoadAudioWav(Stream stream, string? name = null);

    AudioStream LoadAudioRaw(ReadOnlySpan<short> samples, int channels, int sampleRate, string? name = null);

    float BaseGain { get; }

    float FadeGain { get; }

    void SetMasterGain(float gain);

    /// <summary>
    /// Sets a global master filter that is applied to every audio source, except sources
    /// that opted out through <see cref="Robust.Shared.Audio.Sources.IAudioSource.IgnoreMasterFilter"/>.
    /// Only one master filter can be active at a time. A value of 0 disables the filter,
    /// 1 means maximum attenuation.
    /// </summary>
    /// <remarks>
    /// This is implemented per-source with an OpenAL EFX direct filter. On devices without
    /// EFX support a plain gain reduction is used instead. A low-pass attenuates high
    /// frequencies, a high-pass attenuates low frequencies, and a band-pass attenuates both.
    /// The filter parameters can be updated at any time, including per-frame, to animate the
    /// effect.
    /// </remarks>
    void SetMasterFilter(MasterFilterType type, float amount);

    /// <summary>
    /// The active global master filter type, see <see cref="SetMasterFilter"/>.
    /// </summary>
    MasterFilterType MasterFilter { get; }

    /// <summary>
    /// The amount of the active global master filter, see <see cref="SetMasterFilter"/>.
    /// </summary>
    float MasterFilterAmount { get; }

    /// <summary>
    /// Convenience method for <see cref="SetMasterFilter"/> with <see cref="MasterFilterType.Lowpass"/>.
    /// Setting this to 0 disables the master filter.
    /// </summary>
    void SetMasterLowpass(float amount)
    {
        SetMasterFilter(amount > 0f ? MasterFilterType.Lowpass : MasterFilterType.None, amount);
    }

    /// <summary>
    /// The current global low-pass amount if the active master filter is a low-pass, otherwise 0.
    /// See <see cref="SetMasterLowpass"/>.
    /// </summary>
    float MasterLowpass
    {
        get => MasterFilter == MasterFilterType.Lowpass ? MasterFilterAmount : 0f;
    }

    /// <summary>
    /// Helper method for decoding device names into unicode, provided by OpenAL (by <see cref="GetAudioDevices"/> method) for display.
    /// <b>Make sure to use converted names only for display and not for setting device, as it will break audio.</b>
    /// </summary>
    /// <remarks>
    /// OpenAL provides device names in some system encoding, as it seems,
    /// but it does not provide info, which encoding it used to dotnet gets UTF-8 string.
    /// </remarks>
    static string ConvertAudioDeviceNameForDisplay(string deviceName)
    {
        if (CultureInfo.InstalledUICulture.TextInfo.ANSICodePage == 65001)
            return deviceName;

        var enc = Encoding.GetEncoding(CultureInfo.InstalledUICulture.TextInfo.ANSICodePage);
        var rawBytes = enc.GetBytes(deviceName);
        return Encoding.UTF8.GetString(rawBytes);
    }
}
