using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using Frosty.Core.Mod;

// Resource order may differ after rebuilding bundle indexes. Normalize within a
// single package only. The profile's package order is checked separately.
class Inventory
{
    static string Hash(byte[] bytes)
    {
        using (var h = SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "");
    }

    static int Main(string[] args)
    {
        try
        {
            FrostySdk.ProfilesLibrary.Initialize(new FrostySdk.Profile[0]);
            if (!FrostySdk.ProfilesLibrary.Initialize("bf1"))
                throw new InvalidDataException("BF1 profile");
            foreach (var file in args)
            {
                var m = new FrostyMod(file);
                if (!m.NewFormat || m.GameVersion != 1386013)
                    throw new InvalidDataException(file);
                var keys = m.Resources.Where(r => r.Type != ModResourceType.Embedded).Select(r =>
                {
                    var bytes = m.GetResourceData(r);
                    return r.Type + "|" + r.Name + "|" + string.Join(",", r.AddedBundles.OrderBy(i => i)) + "|" + (bytes == null ? "-" : Hash(bytes));
                }).OrderBy(k => k, StringComparer.Ordinal).ToArray();
                if (keys.Length == 0)
                    throw new InvalidDataException("Empty mod");
                Console.WriteLine("{0} {1} {2}", Path.GetFileName(file), keys.Length, Hash(Encoding.UTF8.GetBytes(string.Join("\n", keys))));
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
