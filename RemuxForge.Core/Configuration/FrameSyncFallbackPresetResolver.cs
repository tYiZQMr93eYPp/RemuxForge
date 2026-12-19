using RemuxForge.Core.Localization;
using RemuxForge.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RemuxForge.Core.Configuration
{
    public static class FrameSyncFallbackPresetResolver
    {
        public static Options Resolve(Options primary, IEnumerable<RemuxPreset> presets)
        {
            string name = primary.FrameSyncFallbackPresetName?.Trim() ?? "";
            if (name.Length == 0)
                return null;
            RemuxPreset preset = presets.FirstOrDefault(item => string.Equals(item.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (!primary.FrameSync || primary.DeepAnalysis || preset == null || preset.MuxKind != RemuxMuxKind.DeepAnalysis)
                throw new InvalidOperationException(AppText.F("framesync.fallback.invalidPreset", name));
            Options fallback = preset.CreateOptions();
            fallback.FrameSyncFallbackPresetName = "";
            fallback.SourceFolder = primary.SourceFolder;
            fallback.LanguageFolder = primary.LanguageFolder;
            fallback.DestinationFolder = primary.DestinationFolder;
            fallback.Overwrite = primary.Overwrite;
            fallback.Recursive = primary.Recursive;
            fallback.MatchPattern = primary.MatchPattern;
            fallback.MkvMergePath = primary.MkvMergePath;
            fallback.DryRun = primary.DryRun;
            fallback.Language = primary.Language;
            fallback.FrameSyncDiagnostics = primary.FrameSyncDiagnostics;
            fallback.DeepAnalysisDiagnostics = primary.DeepAnalysisDiagnostics;
            fallback.ExplicitTrackSelection = primary.ExplicitTrackSelection?.Clone();
            fallback.SkipPairsWithoutSelectedLangTracks = primary.SkipPairsWithoutSelectedLangTracks;
            return fallback;
        }
    }
}