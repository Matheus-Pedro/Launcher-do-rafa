using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace LauncherDoRafa;

/// <summary>
/// BLAKE3 (hash de 32 bytes, modo normal), em C# puro: o perfil do título do foxhound nomeia o executável do jogo pelo
/// BLAKE3 do arquivo, e não vale pôr uma DLL nativa no launcher só para isso. Uma linha por vez, sem paralelismo: os
/// 120 MB do game_scarlett_master.exe levam poucos segundos, uma vez (o resultado fica guardado, como na conferência do
/// jogo). Segue a implementação de referência (github.com/BLAKE3-team/BLAKE3, reference_impl).
/// </summary>
public static class Blake3
{
    private const int BlockLen = 64, ChunkLen = 1024;
    private const uint ChunkStart = 1, ChunkEnd = 2, Parent = 4, Root = 8;

    private static readonly uint[] Iv =
        [0x6A09E667, 0xBB67AE85, 0x3C6EF372, 0xA54FF53A, 0x510E527F, 0x9B05688C, 0x1F83D9AB, 0x5BE0CD19];

    private static readonly int[] Perm = [2, 6, 3, 10, 7, 0, 4, 13, 1, 11, 12, 5, 9, 14, 15, 8];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void G(Span<uint> s, int a, int b, int c, int d, uint x, uint y)
    {
        s[a] = s[a] + s[b] + x; s[d] = uint.RotateRight(s[d] ^ s[a], 16);
        s[c] = s[c] + s[d]; s[b] = uint.RotateRight(s[b] ^ s[c], 12);
        s[a] = s[a] + s[b] + y; s[d] = uint.RotateRight(s[d] ^ s[a], 8);
        s[c] = s[c] + s[d]; s[b] = uint.RotateRight(s[b] ^ s[c], 7);
    }

    /// <summary>A função de compressão: devolve os 16 words do estado (os 8 primeiros são o valor encadeado).</summary>
    private static void Compress(ReadOnlySpan<uint> cv, ReadOnlySpan<uint> block, ulong counter, uint len, uint flags, Span<uint> outState)
    {
        Span<uint> s = stackalloc uint[16];
        Span<uint> m = stackalloc uint[16];
        Span<uint> t = stackalloc uint[16];
        cv[..8].CopyTo(s);
        s[8] = Iv[0]; s[9] = Iv[1]; s[10] = Iv[2]; s[11] = Iv[3];
        s[12] = (uint)counter; s[13] = (uint)(counter >> 32); s[14] = len; s[15] = flags;
        block.CopyTo(m);
        for (var r = 0; r < 7; r++)
        {
            G(s, 0, 4, 8, 12, m[0], m[1]); G(s, 1, 5, 9, 13, m[2], m[3]);
            G(s, 2, 6, 10, 14, m[4], m[5]); G(s, 3, 7, 11, 15, m[6], m[7]);
            G(s, 0, 5, 10, 15, m[8], m[9]); G(s, 1, 6, 11, 12, m[10], m[11]);
            G(s, 2, 7, 8, 13, m[12], m[13]); G(s, 3, 4, 9, 14, m[14], m[15]);
            if (r == 6) break;
            for (var i = 0; i < 16; i++) t[i] = m[Perm[i]];
            t.CopyTo(m);
        }
        for (var i = 0; i < 8; i++) { s[i] ^= s[i + 8]; s[i + 8] ^= cv[i]; }
        s.CopyTo(outState);
    }

    private static void Words(ReadOnlySpan<byte> bytes, Span<uint> words)
    {
        Span<byte> b = stackalloc byte[BlockLen];
        b.Clear();
        bytes.CopyTo(b);
        for (var i = 0; i < 16; i++) words[i] = BinaryPrimitives.ReadUInt32LittleEndian(b[(i * 4)..]);
    }

    /// <summary>O que falta comprimir no fim: um bloco com tudo menos a marca ROOT (que só o último recebe).</summary>
    private struct Output
    {
        public uint[] Cv, Block;
        public ulong Counter;
        public uint Len, Flags;

        public readonly void ChainingValue(Span<uint> cv)
        {
            Span<uint> o = stackalloc uint[16];
            Compress(Cv, Block, Counter, Len, Flags, o);
            o[..8].CopyTo(cv);
        }
    }

    private sealed class Chunk(uint[] key, ulong counter)
    {
        private readonly uint[] _cv = (uint[])key.Clone();
        private readonly byte[] _buf = new byte[BlockLen];
        private int _bufLen, _blocks;
        public readonly ulong Counter = counter;
        public int Length => _blocks * BlockLen + _bufLen;

        private uint StartFlag => _blocks == 0 ? ChunkStart : 0;

        public void Update(ReadOnlySpan<byte> input)
        {
            Span<uint> w = stackalloc uint[16];
            Span<uint> o = stackalloc uint[16];
            while (input.Length > 0)
            {
                if (_bufLen == BlockLen) // bloco cheio e mais dados vindo: comprime (o último fica para o Output)
                {
                    Words(_buf, w);
                    Compress(_cv, w, Counter, BlockLen, StartFlag, o);
                    o[..8].CopyTo(_cv);
                    _blocks++;
                    _bufLen = 0;
                }
                var n = Math.Min(BlockLen - _bufLen, input.Length);
                input[..n].CopyTo(_buf.AsSpan(_bufLen));
                _bufLen += n;
                input = input[n..];
            }
        }

        public Output Output()
        {
            var w = new uint[16];
            Words(_buf.AsSpan(0, _bufLen), w);
            return new Output { Cv = (uint[])_cv.Clone(), Block = w, Counter = Counter, Len = (uint)_bufLen, Flags = StartFlag | ChunkEnd };
        }
    }

    private static Output ParentOutput(ReadOnlySpan<uint> left, ReadOnlySpan<uint> right)
    {
        var block = new uint[16];
        left[..8].CopyTo(block);
        right[..8].CopyTo(block.AsSpan(8));
        return new Output { Cv = (uint[])Iv.Clone(), Block = block, Counter = 0, Len = BlockLen, Flags = Parent };
    }

    /// <summary>O BLAKE3 de um stream inteiro, em hexadecimal minúsculo (64 dígitos).</summary>
    public static string HashHex(Stream stream)
    {
        var stack = new List<uint[]>();
        var chunk = new Chunk(Iv, 0);
        var buffer = new byte[1 << 20];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            ReadOnlySpan<byte> input = buffer.AsSpan(0, read);
            while (input.Length > 0)
            {
                if (chunk.Length == ChunkLen) // pedaço cheio e mais dados vindo: fecha e junta na árvore
                {
                    var cv = new uint[8];
                    chunk.Output().ChainingValue(cv);
                    var total = chunk.Counter + 1;
                    while ((total & 1) == 0)
                    {
                        var left = stack[^1];
                        stack.RemoveAt(stack.Count - 1);
                        ParentOutput(left, cv).ChainingValue(cv);
                        total >>= 1;
                    }
                    stack.Add(cv);
                    chunk = new Chunk(Iv, chunk.Counter + 1);
                }
                var n = Math.Min(ChunkLen - chunk.Length, input.Length);
                chunk.Update(input[..n]);
                input = input[n..];
            }
        }

        var output = chunk.Output();
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            var cv = new uint[8];
            output.ChainingValue(cv);
            output = ParentOutput(stack[i], cv);
        }
        Span<uint> root = stackalloc uint[16];
        Compress(output.Cv, output.Block, output.Counter, output.Len, output.Flags | Root, root);
        Span<byte> bytes = stackalloc byte[32];
        for (var i = 0; i < 8; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes[(i * 4)..], root[i]);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string HashHex(ReadOnlySpan<byte> data)
    {
        using var ms = new MemoryStream(data.ToArray(), writable: false);
        return HashHex(ms);
    }

    public static string HashFileHex(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        return HashHex(fs);
    }
}
