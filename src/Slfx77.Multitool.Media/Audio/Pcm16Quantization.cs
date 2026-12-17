namespace Slfx77.Multitool.Media.Audio;

/// <summary>Selects the explicit floating-point conversion used when writing signed PCM16 samples.</summary>
public enum Pcm16Quantization
{
    /// <summary>Silences nonfinite values, clips to [-1, 1], and rounds using negative 32768 and positive 32767 scales.</summary>
    RoundedAsymmetric,

    /// <summary>Multiplies by 32767, clamps to the signed 16-bit range, and casts with truncation toward zero.</summary>
    /// <remarks>Retains the historical renderer expression, including its floating-point exceptional-value behavior.</remarks>
    Truncate32767
}
