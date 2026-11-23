using System.Globalization;
using System.Text;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Retains the existing bounded diagnostic prefix and rolling suffix while readers continue draining.</summary>
internal sealed class ProcessDiagnosticBuffer
{
    private const int HalfCapacity = MediaProcessRunner.MaximumRetainedErrorCharacters / 2;
    private readonly Lock _gate = new();
    private readonly StringBuilder _head = new();
    private readonly string _streamLabel;
    private char[]? _tail;
    private int _tailLength;
    private int _tailPosition;
    private long _totalLength;

    /// <summary>Captures the diagnostic stream label without changing the existing prefix and suffix budgets.</summary>
    /// <param name="streamLabel">The stream named by any omission marker; omitted retains the original stderr label.</param>
    /// <exception cref="ArgumentException">The stream label is null, empty or whitespace.</exception>
    internal ProcessDiagnosticBuffer(string streamLabel = "stderr")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(streamLabel);
        _streamLabel = streamLabel;
    }

    /// <summary>Copies diagnostic text into the bounded prefix and circular suffix under one lock.</summary>
    /// <param name="text">The next decoded diagnostic characters; no reference to their storage is retained.</param>
    internal void Append(ReadOnlySpan<char> text)
    {
        lock (_gate)
        {
            _totalLength += text.Length;
            var prefix = Math.Min(text.Length, HalfCapacity - _head.Length);
            _head.Append(text[..prefix]);
            text = text[prefix..];
            if (text.IsEmpty)
            {
                return;
            }

            _tail ??= new char[HalfCapacity];
            while (!text.IsEmpty)
            {
                var count = Math.Min(text.Length, HalfCapacity - _tailPosition);
                text[..count].CopyTo(_tail.AsSpan(_tailPosition));
                _tailPosition = (_tailPosition + count) % HalfCapacity;
                _tailLength = Math.Min(HalfCapacity, _tailLength + count);
                text = text[count..];
            }
        }
    }

    /// <summary>Copies retained text into one snapshot, preserving the legacy omission marker and ordering.</summary>
    /// <returns>At most the diagnostic capacity plus a bounded numeric omission marker.</returns>
    internal string GetText()
    {
        lock (_gate)
        {
            var result = new StringBuilder(_head.ToString());
            var omitted = _totalLength - _head.Length - _tailLength;
            if (omitted > 0)
            {
                result.Append(CultureInfo.InvariantCulture,
                    $"\n[{_streamLabel} truncated; {omitted} characters omitted]\n");
            }

            if (_tail != null)
            {
                var start = _tailLength == HalfCapacity ? _tailPosition : 0;
                var first = Math.Min(_tailLength, HalfCapacity - start);
                result.Append(_tail.AsSpan(start, first));
                result.Append(_tail.AsSpan(0, _tailLength - first));
            }

            return result.ToString();
        }
    }
}
