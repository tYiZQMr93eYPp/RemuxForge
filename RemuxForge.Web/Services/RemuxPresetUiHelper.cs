using RemuxForge.Core.Models;
using System.Collections.Generic;

namespace RemuxForge.Web.Services
{
    /// <summary>Mapping esplicito della whitelist, mai serializzazione di Options nel preset.</summary>
    public static class RemuxPresetUiHelper
    {
        public static RemuxPreset Capture(Options o, RemuxMuxKind kind, string name = "")
        {
            return new RemuxPreset
            {
                Name = name, MuxKind = kind,
                FrameSyncFallbackPresetName = kind == RemuxMuxKind.DelayCorrection ? o.FrameSyncFallbackPresetName : "",
                Recursive = o.Recursive, MatchPattern = o.MatchPattern,
                PreferEnglishSourceAudio = o.PreferEnglishSourceAudio,
                TargetLanguage = new List<string>(o.TargetLanguage), AudioCodec = new List<string>(o.AudioCodec),
                KeepSourceAudioLangs = new List<string>(o.KeepSourceAudioLangs), KeepSourceAudioCodec = new List<string>(o.KeepSourceAudioCodec),
                KeepSourceSubtitleLangs = new List<string>(o.KeepSourceSubtitleLangs), SubOnly = o.SubOnly, AudioOnly = o.AudioOnly,
                SpeedCorrectionMode = o.SpeedCorrectionMode, ManualStretchFactor = o.ManualStretchFactor,
                AudioDelay = o.AudioDelay, SubtitleDelay = o.SubtitleDelay,
                AnalysisCropSourcePx = o.AnalysisCropSourcePx, AnalysisCropLanguagePx = o.AnalysisCropLanguagePx,
                SubtitleCanvasRewrite = o.SubtitleCanvasRewrite, CopyLangChapters = o.CopyLangChapters, AudioFormat = o.AudioFormat, AudioProcessingScope = o.AudioProcessingScope,
                AudioDownsample24To16 = o.AudioDownsample24To16, AudioPeakNormalize = o.AudioPeakNormalize, AudioPeakTargetDb = o.AudioPeakTargetDb,
                AudioFixedGain = o.AudioFixedGain, AudioFixedGainDb = o.AudioFixedGainDb,
                AudioSourceFillThresholdMs = o.AudioSourceFillThresholdMs, AudioSourceFillLanguage = o.AudioSourceFillLanguage,
                AudioSourceFillStart = o.AudioSourceFillStart, AudioSourceFillEnd = o.AudioSourceFillEnd,
                AudioSourceFillInsertSilence = o.AudioSourceFillInsertSilence, AudioSourceFillGainDb = o.AudioSourceFillGainDb,
                EncodingProfileName = o.EncodingProfileName
            };
        }

        public static Options Restore(RemuxPreset preset)
        {
            return preset.CreateOptions();
        }

        public static Options CloneOptions(Options options, RemuxMuxKind kind)
        {
            Options copy = Restore(Capture(options, kind));
            copy.SourceFolder = options.SourceFolder;
            copy.LanguageFolder = options.LanguageFolder;
            copy.DestinationFolder = options.DestinationFolder;
            copy.Overwrite = options.Overwrite;
            copy.MkvMergePath = options.MkvMergePath;
            copy.FrameSyncDiagnostics = options.FrameSyncDiagnostics;
            copy.DeepAnalysisDiagnostics = options.DeepAnalysisDiagnostics;
            copy.DryRun = options.DryRun;
            copy.ExplicitTrackSelection = options.ExplicitTrackSelection?.Clone();
            copy.SkipPairsWithoutSelectedLangTracks = options.SkipPairsWithoutSelectedLangTracks;
            return copy;
        }
    }
}
