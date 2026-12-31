using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CoopTool
{
    // The records file: encrypted (AES-256-CBC) and signed (HMAC-SHA256), so that it cannot be read or
    // changed in a text or hex editor. The key is inside the DLL: this stops casual editing, not someone
    // who decompiles the mod.
    static class RecordVault
    {
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("CTR1");
        const int IvSize = 16, MacSize = 32;

        static byte[] Key(string purpose)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("CoopTool records 7f3a91c4-5d2e-4b08-9a6f-e1c07b35d842"));
            return hmac.ComputeHash(Encoding.UTF8.GetBytes(purpose));
        }

        internal static byte[] Seal(string text)
        {
            using var aes = Aes.Create();
            aes.Key = Key("encrypt");
            aes.GenerateIV();
            var file = new MemoryStream();
            file.Write(Magic);
            file.Write(aes.IV);
            file.Write(aes.EncryptCbc(Encoding.UTF8.GetBytes(text), aes.IV));
            using var hmac = new HMACSHA256(Key("sign"));
            file.Write(hmac.ComputeHash(file.ToArray()));
            return file.ToArray();
        }

        // Null if the file is not one of ours or has been changed.
        internal static string Open(byte[] file)
        {
            int signed = file.Length - MacSize, start = Magic.Length + IvSize;
            if (signed <= start || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic)) return null;
            using var hmac = new HMACSHA256(Key("sign"));
            if (!CryptographicOperations.FixedTimeEquals(hmac.ComputeHash(file, 0, signed), file.AsSpan(signed))) return null;
            using var aes = Aes.Create();
            aes.Key = Key("encrypt");
            return Encoding.UTF8.GetString(aes.DecryptCbc(file.AsSpan(start, signed - start),
                file.AsSpan(Magic.Length, IvSize)));
        }

        internal static bool Plausible(float seconds) => float.IsFinite(seconds) && seconds > 0 && seconds < 86400;

        // One line per boss and level: name, level and the three best times, separated by tabs.
        internal static IEnumerable<(string Boss, int Level, float[] Best)> Parse(string text)
        {
            foreach (var line in text.Split('\n'))
            {
                var f = line.TrimEnd('\r').Split('\t');
                if (f.Length != 5 || !int.TryParse(f[1], out var level)) continue;
                var best = new float[3];
                for (int i = 0; i < 3; i++)
                    if (float.TryParse(f[2 + i], NumberStyles.Float, CultureInfo.InvariantCulture, out var time) && Plausible(time))
                        best[i] = time;
                yield return (f[0], level, best);
            }
        }

        internal static string Line(string boss, int level, float[] best)
        {
            var line = new StringBuilder(boss).Append('\t').Append(level);
            foreach (var time in best) line.Append('\t').Append(time.ToString(CultureInfo.InvariantCulture));
            return line.ToString();
        }
    }

    // Best times as they are kept in memory. The numbers are masked with a random key, so a memory scanner
    // does not find them by value, and a change to any of the stored words is noticed.
    sealed class GuardedTimes
    {
        static readonly int secret = RandomNumberGenerator.GetInt32(int.MaxValue);
        readonly int[] masked = new int[3], check = new int[3];
        readonly int key = RandomNumberGenerator.GetInt32(int.MaxValue);

        internal GuardedTimes(float[] times)
        {
            for (int i = 0; i < 3; i++)
            {
                int bits = BitConverter.SingleToInt32Bits(times[i]);
                masked[i] = bits ^ key;
                check[i] = Check(bits, i);
            }
        }

        int Check(int bits, int at) => HashCode.Combine(bits, at, key, secret);

        internal bool TryRead(out float[] times)
        {
            times = new float[3];
            for (int i = 0; i < 3; i++)
            {
                int bits = masked[i] ^ key;
                if (check[i] != Check(bits, i)) return false;
                times[i] = BitConverter.Int32BitsToSingle(bits);
            }
            return true;
        }
    }
}
