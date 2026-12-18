using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Narzedzie Unity Editor przycinajace poczatkowa cisze z pliku impactGlass_light_004.ogg
/// i zapisujace czysty, natychmiastowy plik WAV: Assets/Audio/impactGlass_light_004_trimmed.wav.
/// </summary>
[InitializeOnLoad]
public static class AudioTrimmerEditor
{
    private const string SourcePath = "Assets/Audio/impactGlass_light_004.ogg";
    private const string TrimmedPath = "Assets/Audio/impactGlass_light_004_trimmed.wav";
    private static readonly string[] BookAudioSources =
    {
        "Assets/Audio/bookOpen.ogg",
        "Assets/Audio/bookClose.ogg",
        "Assets/Audio/bookFlip1.ogg",
        "Assets/Audio/bookFlip2.ogg",
        "Assets/Audio/bookFlip3.ogg",
        "Assets/Audio/bookPlace1.ogg"
    };
    private const string TensionChaseSourcePath = "Assets/Audio/421606__jesskawaiixxx__tension-and-chase-disturbed-horror-loop.mp3";
    private const string CatTensionPath = "Assets/Audio/cat_tension.wav";
    private const string CatChasePath = "Assets/Audio/cat_chase.wav";
    private const float TensionChaseSplitSeconds = 35.0f;

    static AudioTrimmerEditor()
    {
        EditorApplication.delayCall += EnsureTrimmedFilesExist;
    }

    private static void EnsureTrimmedFilesExist()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!File.Exists(TrimmedPath) && File.Exists(SourcePath))
        {
            TrimHoverClip();
        }
        foreach (string src in BookAudioSources)
        {
            string dst = GetTrimmedWavPath(src);
            if (!File.Exists(dst) && File.Exists(src))
            {
                TrimLeadingSilence(src, dst, 0.012f);
            }
        }
        if ((!File.Exists(CatTensionPath) || !File.Exists(CatChasePath)) && File.Exists(TensionChaseSourcePath))
        {
            SplitTensionAndChase();
        }
    }

    private static string GetTrimmedWavPath(string srcPath)
    {
        return Path.ChangeExtension(srcPath, null) + "_trimmed.wav";
    }

    [MenuItem("Tools/Audio/Split Tension and Chase (35s)")]
    public static void SplitTensionAndChase()
    {
        AudioClip src = AssetDatabase.LoadAssetAtPath<AudioClip>(TensionChaseSourcePath);
        if (src == null)
        {
            Debug.LogWarning($"[AudioTrimmerEditor] Nie znaleziono pliku: {TensionChaseSourcePath}");
            return;
        }

        if (src.loadState != AudioDataLoadState.Loaded)
        {
            src.LoadAudioData();
        }

        int totalFrames = src.samples;
        int channels = src.channels;
        int frequency = src.frequency;
        if (totalFrames <= 0 || channels <= 0) return;

        float[] samples = new float[totalFrames * channels];
        if (!src.GetData(samples, 0))
        {
            Debug.LogWarning("[AudioTrimmerEditor] Nie udalo sie odczytac probek MP3 tension-and-chase.");
            return;
        }

        int splitFrame = Mathf.Clamp(Mathf.RoundToInt(TensionChaseSplitSeconds * frequency), 1, totalFrames - 1);
        int chaseFrames = totalFrames - splitFrame;

        WriteWavFile(CatTensionPath, samples, 0, splitFrame, channels, frequency);
        WriteWavFile(CatChasePath, samples, splitFrame, chaseFrames, channels, frequency);

        AssetDatabase.ImportAsset(CatTensionPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(CatChasePath, ImportAssetOptions.ForceUpdate);

        ConfigureClipImport(CatTensionPath, AudioClipLoadType.CompressedInMemory);
        ConfigureClipImport(CatChasePath, AudioClipLoadType.CompressedInMemory);

        Debug.Log($"[AudioTrimmerEditor] Podzielono tension-and-chase w {TensionChaseSplitSeconds}s -> {CatTensionPath} oraz {CatChasePath}");
    }

    private static void ConfigureClipImport(string assetPath, AudioClipLoadType loadType)
    {
        AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null) return;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = loadType;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }

    [MenuItem("Tools/Audio/Trim Hover Sound Silence")]
    public static void TrimHoverClip()
    {
        TrimLeadingSilence(SourcePath, TrimmedPath, 0.015f);
    }

    [MenuItem("Tools/Audio/Trim Book Sounds Silence")]
    public static void TrimBookClips()
    {
        foreach (string src in BookAudioSources)
        {
            if (File.Exists(src))
                TrimLeadingSilence(src, GetTrimmedWavPath(src), 0.012f);
        }
    }

    private static void TrimLeadingSilence(string srcPath, string dstPath, float threshold)
    {
        AudioClip src = AssetDatabase.LoadAssetAtPath<AudioClip>(srcPath);
        if (src == null)
        {
            Debug.LogWarning($"[AudioTrimmerEditor] Nie znaleziono pliku: {srcPath}");
            return;
        }

        if (src.loadState != AudioDataLoadState.Loaded)
        {
            src.LoadAudioData();
        }

        int totalFrames = src.samples;
        int channels = src.channels;
        int frequency = src.frequency;
        if (totalFrames <= 0 || channels <= 0) return;

        float[] samples = new float[totalFrames * channels];
        if (!src.GetData(samples, 0))
        {
            Debug.LogWarning($"[AudioTrimmerEditor] Nie udalo sie odczytac probek audio: {srcPath}");
            return;
        }

        int startFrame = 0;
        for (int f = 0; f < totalFrames; f++)
        {
            bool loud = false;
            for (int c = 0; c < channels; c++)
            {
                if (Mathf.Abs(samples[f * channels + c]) >= threshold)
                {
                    loud = true;
                    break;
                }
            }
            if (loud)
            {
                // Minimalny 1ms margines, zeby zachowac atak dzwieku
                startFrame = Mathf.Max(0, f - Mathf.RoundToInt(frequency * 0.001f));
                break;
            }
        }

        int trimmedFrames = totalFrames - startFrame;
        if (trimmedFrames <= 0) return;

        WriteWavFile(dstPath, samples, startFrame, trimmedFrames, channels, frequency);
        AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceUpdate);

        // Ustawiamy DecompressOnLoad dla natychmiastowego odtwarzania
        ConfigureClipImport(dstPath, AudioClipLoadType.DecompressOnLoad);

        Debug.Log($"[AudioTrimmerEditor] Przycieto {startFrame / (float)frequency * 1000f:F1} ms ciszy -> zapisano {dstPath}");
    }

    private static void WriteWavFile(string path, float[] allSamples, int startFrame, int frameCount, int channels, int sampleRate)
    {
        int sampleCount = frameCount * channels;
        int byteRate = sampleRate * channels * 2;
        int dataSize = sampleCount * 2;

        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs))
        {
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataSize);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(byteRate);
            bw.Write((short)(channels * 2));
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataSize);

            int startIndex = startFrame * channels;
            for (int i = 0; i < sampleCount; i++)
            {
                float clamped = Mathf.Clamp(allSamples[startIndex + i], -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(clamped * short.MaxValue);
                bw.Write(pcm);
            }
        }
    }
}
