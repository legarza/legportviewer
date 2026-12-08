// SPDX-License-Identifier: Apache-2.0
using System.Buffers;

namespace LEGPortViewer.Core.Text;

/// <summary>
/// Reads lines from a <see cref="TextReader"/> into one reusable pooled char buffer and exposes each
/// line as a <see cref="ReadOnlySpan{T}"/>. No string is allocated per line.
/// </summary>
public sealed class ChunkedLineReader : IDisposable
{
    private char[] _buffer;
    private int _start;
    private int _end;
    private int _lineStart;
    private int _lineLength;
    private bool _eof;

    public ChunkedLineReader(int initialCapacity = 4096)
    {
        _buffer = ArrayPool<char>.Shared.Rent(initialCapacity);
    }

    /// <summary>The line produced by the last successful read (without line terminator).</summary>
    public ReadOnlySpan<char> Current => _buffer.AsSpan(_lineStart, _lineLength);

    /// <summary>Resets state so the reader can be reused for another stream.</summary>
    public void Reset()
    {
        _start = _end = _lineStart = _lineLength = 0;
        _eof = false;
    }

    public bool ReadLine(TextReader reader)
    {
        while (true)
        {
            if (TryExtract())
            {
                return true;
            }

            if (_eof)
            {
                return false;
            }

            PrepareSpace();
            int n = reader.Read(_buffer, _end, _buffer.Length - _end);
            if (n <= 0)
            {
                _eof = true;
            }
            else
            {
                _end += n;
            }
        }
    }

    public async ValueTask<bool> ReadLineAsync(TextReader reader, CancellationToken ct)
    {
        while (true)
        {
            if (TryExtract())
            {
                return true;
            }

            if (_eof)
            {
                return false;
            }

            PrepareSpace();
            int n = await reader.ReadAsync(_buffer.AsMemory(_end), ct).ConfigureAwait(false);
            if (n <= 0)
            {
                _eof = true;
            }
            else
            {
                _end += n;
            }
        }
    }

    private bool TryExtract()
    {
        ReadOnlySpan<char> pending = _buffer.AsSpan(_start, _end - _start);
        int nl = pending.IndexOf('\n');
        if (nl < 0)
        {
            if (!_eof || pending.Length == 0)
            {
                return false;
            }

            // Final line without terminator.
            SetLine(_start, pending.Length);
            _start = _end;
            return true;
        }

        SetLine(_start, nl);
        _start += nl + 1;
        return true;
    }

    private void SetLine(int start, int length)
    {
        if (length > 0 && _buffer[start + length - 1] == '\r')
        {
            length--;
        }

        _lineStart = start;
        _lineLength = length;
    }

    private void PrepareSpace()
    {
        if (_start > 0)
        {
            int len = _end - _start;
            Array.Copy(_buffer, _start, _buffer, 0, len);
            _start = 0;
            _end = len;
        }

        if (_end == _buffer.Length)
        {
            char[] bigger = ArrayPool<char>.Shared.Rent(_buffer.Length * 2);
            Array.Copy(_buffer, bigger, _end);
            ArrayPool<char>.Shared.Return(_buffer);
            _buffer = bigger;
        }
    }

    public void Dispose()
    {
        char[]? b = _buffer;
        _buffer = [];
        if (b is { Length: > 0 })
        {
            ArrayPool<char>.Shared.Return(b);
        }
    }
}
