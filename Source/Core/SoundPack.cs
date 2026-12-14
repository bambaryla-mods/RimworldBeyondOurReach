using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace BeyondOurReach;

// Audio whose license forbids shipping playable files: an AES-encrypted zip, made by Scripts/PackSounds.cs,
// decrypted in memory only. This stops casual copying, not someone who decompiles this assembly.
static partial class SoundPack
{
    // Implemented in SoundPackKey.cs, which lives outside the mod folder (see the csproj). Without it the mod still builds.
    static partial void GetKey(ref byte[]? key);

    private static Dictionary<string, byte[]>? files;
    private static readonly Dictionary<string, AudioClip> clips = new();

    public static AudioClip? Clip(string name)
    {
        if (clips.TryGetValue(name, out var cached))
            return cached;
        var watch = Stopwatch.StartNew();
        files ??= Read();
        if (!files.TryGetValue(name, out var data))
            return null;
        var clip = AudioClip.LoadFromMemory(data, name);
        clips[name] = clip;
        Log.Message($"[BOR] Packed sound '{name}': {data.Length / 1024} KB, {clip.length:0.00} s, {clip.channels} ch, " +
                    $"{clip.frequency} Hz, loaded in {watch.Elapsed.TotalMilliseconds:0.0} ms.");
        return clip;
    }

    // Pack layout: 16 bytes of IV, then the encrypted zip.
    private static Dictionary<string, byte[]> Read()
    {
        var result = new Dictionary<string, byte[]>();
        try
        {
            byte[]? key = null;
            GetKey(ref key);
            if (key == null)
                throw new InvalidOperationException("This build has no sound pack key.");
            var raw = File.ReadAllBytes(Path.Combine(LoadedModManager.GetMod<BorMod>().Content.RootDir, "SoundPack", "Licensed.borsnd"));
            using var aes = Aes.Create();
            aes.Key = key;
            using var zip = new ZipArchive(new MemoryStream(aes.DecryptCbc(raw.AsSpan(16), raw.AsSpan(0, 16))));
            foreach (var entry in zip.Entries)
            {
                using var stream = entry.Open();
                var bytes = new MemoryStream();
                stream.CopyTo(bytes);
                result[entry.FullName] = bytes.ToArray();
            }
        }
        catch (Exception e)
        {
            Log.Error("[BOR] Could not read the sound pack. " + e);
        }
        return result;
    }
}

// <li Class="BeyondOurReach.AudioGrain_Packed"><clipPath>Folder/Name</clipPath></li>, path as in the pack, no extension.
public class AudioGrain_Packed : AudioGrain
{
    [NoTranslate]
    public string clipPath = "";

    public override IEnumerable<ResolvedGrain> GetResolvedGrains()
    {
        var clip = SoundPack.Clip(clipPath);
        if (clip != null)
            yield return new ResolvedGrain_Clip(clip);
        else
            Log.Error("[BOR] No packed sound at " + clipPath);
    }
}
