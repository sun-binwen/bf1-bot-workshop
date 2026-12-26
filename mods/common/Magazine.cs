using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using FrostySdk;
using FrostySdk.IO;

// For the pinned Misaka_1530 input only. No sound data is shipped.
// Keep the five other resources byte-identical, including custom audio routing.
class Magazine
{
    static string Hash(byte[] data)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
    }

    static void Main(string[] args)
    {
        var input = File.ReadAllBytes(args[0]);
        if (Hash(input) != "38A223C377D800395C5E6B991427B874E25B34DE8931F165A8C5604B5AF7A9CA")
            throw new InvalidDataException("Wrong original MG1417 file");
        const int table = 897, index = 2, count = 6, row = table + 16 * index;
        int offset = table + 16 * count + checked((int)BitConverter.ToInt64(input, row));
        int length = checked((int)BitConverter.ToInt64(input, row + 8));
        byte[] raw;
        using (var cas = new CasReader(new MemoryStream(input, offset, length)))
            raw = cas.Read();
        // FiringFunctionData and WeaponMagazineModifier. Verify both fields in SentryAB.
        foreach (int field in new[]
        {
            26884,
            29316
        }

        )
        {
            if (BitConverter.ToInt32(raw, field) != 250)
                throw new InvalidDataException("Unexpected magazine");
            BitConverter.GetBytes(1000).CopyTo(raw, field);
        }

        byte[] packed = Utils.CompressFile(raw);
        using (var sha = SHA1.Create())
            sha.ComputeHash(packed).CopyTo(input, 516);
        BitConverter.GetBytes(packed.LongLength).CopyTo(input, row + 8);
        for (int i = index + 1; i < count; i++)
        {
            int p = table + i * 16;
            BitConverter.GetBytes(BitConverter.ToInt64(input, p) + packed.Length - length).CopyTo(input, p);
        }

        var result = input.Take(offset).Concat(packed).Concat(input.Skip(offset + length)).ToArray();
        if (Hash(result) != "439089E32BBB11899C8F83BDF2507765CB33A62907DCC2EAFB494E8B006391BE")
            throw new InvalidDataException("Unexpected MG1417 result");
        using (var output = File.Open(args[1], FileMode.CreateNew))
            output.Write(result, 0, result.Length);
    }
}
