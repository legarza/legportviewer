// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Tests;

public class ChunkedLineReaderTests
{
    private sealed class TinyReader(string s) : TextReader
    {
        private int _pos;
        public override int Read(char[] buffer, int index, int count)
        {
            if (_pos >= s.Length) return 0;
            buffer[index] = s[_pos++]; // one char at a time: worst case boundaries
            return 1;
        }
    }

    [Fact]
    public void HandlesCrLfFinalLineAndEmptyLines()
    {
        using var lr = new ChunkedLineReader(16);
        using var reader = new TinyReader("one\r\n\ntwo\nthree");
        var got = new List<string>();
        while (lr.ReadLine(reader)) got.Add(lr.Current.ToString());
        Assert.Equal(["one", "", "two", "three"], got);
    }

    [Fact]
    public void GrowsForLongLines()
    {
        string longLine = new('x', 10_000);
        using var lr = new ChunkedLineReader(16);
        using var reader = new StringReader(longLine + "\nend\n");
        Assert.True(lr.ReadLine(reader));
        Assert.Equal(10_000, lr.Current.Length);
        Assert.True(lr.ReadLine(reader));
        Assert.Equal("end", lr.Current.ToString());
        Assert.False(lr.ReadLine(reader));
    }

    [Fact]
    public async Task AsyncMatchesSync()
    {
        using var lr = new ChunkedLineReader(16);
        using var reader = new StringReader("a\nbb\nccc\n");
        var got = new List<string>();
        while (await lr.ReadLineAsync(reader, CancellationToken.None)) got.Add(lr.Current.ToString());
        Assert.Equal(["a", "bb", "ccc"], got);
    }
}
