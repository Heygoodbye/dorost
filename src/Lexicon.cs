using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace Dorost;

/// <summary>A read-only trie in flat arrays: about 13 bytes per node, no per-word objects.</summary>
public sealed class Lexicon
{
    private readonly ushort[] _ch;
    private readonly int[] _first, _word;
    private readonly byte[] _count, _score, _flags;
    private readonly Dictionary<int, string> _display = new();

    public Lexicon(BinaryReader r)
    {
        int words = r.ReadInt32(), nodes = r.ReadInt32();
        _ch = Read<ushort>(r, nodes); _first = Read<int>(r, nodes); _count = Read<byte>(r, nodes); _word = Read<int>(r, nodes);
        _score = Read<byte>(r, words); _flags = Read<byte>(r, words);
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            int id = r.ReadInt32();
            _display[id] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        }
    }

    public static T[] Read<T>(BinaryReader r, int n) where T : unmanaged
    {
        var a = new T[n];
        r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(a.AsSpan()));
        return a;
    }

    public int Child(int node, char c)
    {
        int lo = _first[node], hi = lo + _count[node] - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1, d = _ch[mid] - c;
            if (d == 0) return mid;
            if (d < 0) lo = mid + 1; else hi = mid - 1;
        }
        return -1;
    }

    public int WordAt(int node) => _word[node];

    public int Find(ReadOnlySpan<char> s)
    {
        int n = 0;
        foreach (char c in s) if ((n = Child(n, c)) < 0) return -1;
        return _word[n];
    }

    public bool Has(ReadOnlySpan<char> s) => Find(s) >= 0;
    /// <summary>log10 of the word's probability.</summary>
    public double Log(int id) => _score[id] / -20.0;
    public int Flags(int id) => _flags[id];
    public string? Display(int id) => _display.GetValueOrDefault(id);

    public readonly record struct Hit(string Word, int Id, int Distance);

    /// <summary>All words within the given optimal-string-alignment distance.</summary>
    public List<Hit> Near(string w, int max)
    {
        var hits = new List<Hit>();
        var rows = new int[w.Length + max + 2, w.Length + 1];
        for (int j = 0; j <= w.Length; j++) rows[0, j] = j;
        Walk(0, 0, new char[w.Length + max + 1], w, max, rows, hits);
        return hits;
    }

    private void Walk(int node, int depth, char[] path, string w, int max, int[,] rows, List<Hit> hits)
    {
        if (_word[node] >= 0 && depth > 0 && rows[depth, w.Length] <= max)
            hits.Add(new Hit(new string(path, 0, depth), _word[node], rows[depth, w.Length]));
        if (depth >= w.Length + max) return;
        int d = depth + 1;
        for (int k = _first[node], end = k + _count[node]; k < end; k++)
        {
            char c = (char)_ch[k];
            path[depth] = c;
            int best = rows[d, 0] = d;
            int from = Math.Max(1, d - max), to = Math.Min(w.Length, d + max);
            if (from > 1) { rows[d, from - 1] = 99; best = 99; }
            for (int j = from; j <= to; j++)
            {
                int v = rows[depth, j - 1] + (w[j - 1] == c ? 0 : 1);
                if (j < d + max) v = Math.Min(v, rows[depth, j] + 1);
                v = Math.Min(v, rows[d, j - 1] + 1);
                if (d > 1 && j > 1 && w[j - 1] == path[d - 2] && w[j - 2] == c) v = Math.Min(v, rows[d - 2, j - 2] + 1);
                rows[d, j] = v;
                if (v < best) best = v;
            }
            if (to < w.Length) rows[d, to + 1] = 99;
            // a transposition may still rescue a row that is one over the limit
            if (best <= max || (d > 1 && best == max + 1 && RowMin(rows, depth, w.Length, max) <= max - 1)) Walk(k, d, path, w, max, rows, hits);
        }
    }

    private static int RowMin(int[,] rows, int d, int n, int max)
    {
        int m = 99;
        for (int j = Math.Max(0, d - max); j <= Math.Min(n, d + max); j++) m = Math.Min(m, rows[d, j]);
        return m;
    }
}

/// <summary>Everything loaded from words.bin.</summary>
public sealed class Words
{
    public readonly Lexicon En, Fa;
    private readonly ulong[] _pairs;
    private readonly byte[] _pairScore;

    public Words(Stream packed)
    {
        using var gz = new GZipStream(packed, CompressionMode.Decompress);
        var raw = new MemoryStream(9_000_000);
        gz.CopyTo(raw); raw.Position = 0;
        using var r = new BinaryReader(raw);
        En = new Lexicon(r);
        int n = r.ReadInt32();
        _pairs = Lexicon.Read<ulong>(r, n);
        _pairScore = Lexicon.Read<byte>(r, n);
        Fa = new Lexicon(r);
    }

    /// <summary>log10 of the probability of the two words side by side, or null if the pair is not in the table.</summary>
    public double? Pair(int a, int b)
    {
        if (a < 0 || b < 0) return null;
        int i = Array.BinarySearch(_pairs, (ulong)a << 20 | (uint)b);
        return i < 0 ? null : _pairScore[i] / -20.0;
    }
}
