// Packs every sound under a folder into SoundPack/Licensed.borsnd. The pack is rebuilt whole, so keep all originals
// in that folder, outside the mod. Run from the mod root, then rebuild the mod if the key file was just created:
//   dotnet run Scripts/PackSounds.cs -- "D:/path/to/originals"
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

const string packFile = "SoundPack/Licensed.borsnd";

if (args.Length != 1 || !Directory.Exists(args[0]) || !Directory.Exists("Source/Core"))
{
    Console.Error.WriteLine("Run from the mod root with one argument: the folder holding the original sounds.");
    return 1;
}
var sources = Directory.GetFiles(args[0], "*", SearchOption.AllDirectories)
    .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ogg" or ".wav" or ".mp3")
    .ToList();
if (sources.Count == 0)
{
    Console.Error.WriteLine("No .ogg, .wav or .mp3 files found.");
    return 1;
}

// The key lies next to the originals: RimWorld uploads the whole mod folder to the Workshop, git-ignored files too.
// It is stored as two random halves, XORed when used, so that it cannot be read out of the assembly as text.
var keyFile = Path.Combine(args[0], "SoundPackKey.cs");
if (!File.Exists(keyFile))
{
    static string Bytes() => string.Join(", ", RandomNumberGenerator.GetBytes(32).Select(b => $"0x{b:x2}"));
    File.WriteAllText(keyFile, $$"""
        namespace BeyondOurReach;

        // Never publish this. Back it up: a new key needs a repack and a rebuild.
        static partial class SoundPack
        {
            private static readonly byte[] a = { {{Bytes()}} };
            private static readonly byte[] b = { {{Bytes()}} };

            static partial void GetKey(ref byte[]? key) => key = a.Zip(b, (x, y) => (byte)(x ^ y)).ToArray();
        }
        """);
    Console.WriteLine("Created " + keyFile + ". Rebuild the mod.");
}

var zipped = new MemoryStream();
var names = new HashSet<string>();
using (var zip = new ZipArchive(zipped, ZipArchiveMode.Create, leaveOpen: true))
{
    foreach (var source in sources)
    {
        var relative = Path.GetRelativePath(args[0], source).Replace('\\', '/');
        var name = relative[..^Path.GetExtension(relative).Length];
        if (!names.Add(name))
        {
            Console.Error.WriteLine("Two files share the name " + name);
            return 1;
        }
        using var entry = zip.CreateEntry(name).Open();
        entry.Write(File.ReadAllBytes(source));
        Console.WriteLine(name);
    }
}

using var aes = Aes.Create();
var halves = Regex.Matches(File.ReadAllText(keyFile), "0x([0-9a-f]{2})").Select(m => Convert.ToByte(m.Groups[1].Value, 16)).ToArray();
aes.Key = halves[..32].Zip(halves[32..], (x, y) => (byte)(x ^ y)).ToArray();
Directory.CreateDirectory("SoundPack");
File.WriteAllBytes(packFile, [.. aes.IV, .. aes.EncryptCbc(zipped.ToArray(), aes.IV)]);
Console.WriteLine($"{sources.Count} sounds -> {packFile}");
return 0;
