using System;

namespace Robust.Client.Audio;

/// <summary>
/// The type of global filter applied to all audio sources by <see cref="IAudioManager.SetMasterFilter"/>.
/// </summary>
public enum MasterFilterType
{
    /// <summary>
    /// No master filter is applied.
    /// </summary>
    None,

    /// <summary>
    /// Attenuates high frequencies, producing a muffled sound.
    /// </summary>
    Lowpass,

    /// <summary>
    /// Attenuates low frequencies, producing a thin sound.
    /// </summary>
    Highpass,

    /// <summary>
    /// Attenuates both low and high frequencies, producing a narrow "telephone" sound.
    /// </summary>
    Bandpass,
}

internal static class MasterFilterUtils
{
    public static bool TryNormalize(
        MasterFilterType type,
        float amount,
        out MasterFilterType normalizedType,
        out float normalizedAmount)
    {
        normalizedType = type;
        normalizedAmount = amount;

        if (float.IsNaN(amount))
            return false;

        if (type is not (MasterFilterType.None
            or MasterFilterType.Lowpass
            or MasterFilterType.Highpass
            or MasterFilterType.Bandpass))
        {
            return false;
        }

        normalizedAmount = Math.Clamp(amount, 0f, 1f);
        if (type == MasterFilterType.None || normalizedAmount <= 0f)
        {
            normalizedType = MasterFilterType.None;
            normalizedAmount = 0f;
        }

        return true;
    }
}
