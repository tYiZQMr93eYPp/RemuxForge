using System.Text.Json;
using RemuxForge.Core.Configuration;
using RemuxForge.Core.Media.Mkv;
using RemuxForge.Core.Models;
using RemuxForge.Core.Pipeline;
using RemuxForge.Web.Services;

string fallbackTestDataDir = Path.Combine(Path.GetTempPath(), "remuxforge-fallback-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(fallbackTestDataDir);
Environment.SetEnvironmentVariable("REMUXFORGE_DATA_DIR", fallbackTestDataDir);
AppSettingsService.Instance.Initialize();

MkvToolsService service = new MkvToolsService("mkvmerge");
Options options = new Options { PreferEnglishSourceAudio = true };
FileProcessingRecord fileRecord = new FileProcessingRecord();
int passed = 0;

TrackInfo Audio(int id, string language, bool isDefault = false) =>
    new TrackInfo { Id = id, Type = "audio", Language = language, DefaultTrack = isDefault };

void Check(string name, bool condition)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
    passed++;
}

void CheckSelection(string name, List<TrackInfo> tracks, params int[] expected)
{
    ResolvedRemuxTracks resolved = PipelineTrackSelectionResolver.Resolve(fileRecord, options, tracks,
        new List<TrackInfo>(), service, null, null);
    Check(name, resolved.FilterSourceAudio && resolved.SourceAudioIds.SequenceEqual(expected));
}

bool ThrowsInvalidOperation(Func<object> action)
{
    try
    {
        action();
        return false;
    }
    catch (InvalidOperationException)
    {
        return true;
    }
}

CheckSelection("default English beats earlier English", new() { Audio(8, "eng"), Audio(3, "eng", true), Audio(4, "spa", true) }, 3);
CheckSelection("English beats non-English default", new() { Audio(1, "spa", true), Audio(2, "eng"), Audio(3, "eng") }, 2);
CheckSelection("first English follows container order, not ID", new() { Audio(9, "eng"), Audio(2, "eng") }, 9);
CheckSelection("default fallback without English", new() { Audio(1, "fra"), Audio(2, "spa", true) }, 2);
CheckSelection("first audio fallback without default or English", new() { Audio(9, "fra"), Audio(2, "spa") }, 9);
CheckSelection("first default wins when several defaults exist", new() { Audio(9, "spa", true), Audio(2, "fra", true) }, 9);
CheckSelection("IETF English is recognized", new() { Audio(1, "spa", true), new TrackInfo { Id = 2, Type = "audio", Language = "und", LanguageIetf = "en-US" } }, 2);
CheckSelection("non-audio tracks do not participate", new() { new TrackInfo { Id = 0, Type = "video", Language = "eng", DefaultTrack = true }, Audio(1, "spa") }, 1);
CheckSelection("no source audio stays empty", new() { new TrackInfo { Id = 0, Type = "video" } });
options.KeepSourceAudioLangs.Add("spa");
options.KeepSourceAudioCodec.Add("flac");
CheckSelection("preferred selection replaces language and codec filters", new() { Audio(1, "spa", true), Audio(2, "eng") }, 2);

options = new Options();
ResolvedRemuxTracks legacy = PipelineTrackSelectionResolver.Resolve(fileRecord, options,
    new() { Audio(1, "eng"), Audio(2, "eng"), Audio(3, "spa") }, new(), service, null, null);
Check("disabled rule preserves all source audio", !legacy.FilterSourceAudio && legacy.SourceAudioIds.SequenceEqual(new[] { 1, 2, 3 }));
options.KeepSourceAudioLangs.Add("eng");
CheckSelection("disabled rule preserves existing language filtering", new() { Audio(1, "eng"), Audio(2, "eng"), Audio(3, "spa") }, 1, 2);

options.PreferEnglishSourceAudio = true;
fileRecord.SourceFilePath = Path.GetFullPath("source.mkv");
fileRecord.LangFilePath = Path.GetFullPath("language.mkv");
fileRecord.ExplicitTrackSelection = new RemuxPairTrackSelection
{
    SourceFilePath = fileRecord.SourceFilePath,
    LangFilePath = fileRecord.LangFilePath,
    SourceAudioIds = new HashSet<int> { 1, 3 }
};
CheckSelection("manual selection takes precedence", new() { Audio(1, "spa"), Audio(2, "eng", true), Audio(3, "fra") }, 1, 3);
fileRecord.ExplicitTrackSelection.SourceAudioIds.Clear();
CheckSelection("empty manual selection is respected", new() { Audio(2, "eng", true) });

Options parsed = Options.Parse(new[] { "--mode", "remux", "--prefer-english-source-audio" });
Check("CLI accepts the flag", parsed.PreferEnglishSourceAudio && string.IsNullOrEmpty(parsed.ErrorMessage));
RemuxPreset preset = RemuxPresetUiHelper.Capture(options, RemuxMuxKind.DelayCorrection, "English preferred");
RemuxPreset restoredPreset = JsonSerializer.Deserialize<RemuxPreset>(JsonSerializer.Serialize(preset));
Check("preset JSON round-trip preserves rule", RemuxPresetUiHelper.Restore(restoredPreset).PreferEnglishSourceAudio);
Check("option clone preserves rule", RemuxPresetUiHelper.CloneOptions(options, RemuxMuxKind.DelayCorrection).PreferEnglishSourceAudio);
Check("old preset keeps rule disabled", !RemuxPresetUiHelper.Restore(JsonSerializer.Deserialize<RemuxPreset>("{} ")).PreferEnglishSourceAudio);
RemuxConfigurationDraft draft = new RemuxConfigurationDraft(new Options(), RemuxMuxKind.Simple, "");
draft.Options.PreferEnglishSourceAudio = true;
draft.SetAdvanced(true);
Check("switching to Advanced clears rule", !draft.Options.PreferEnglishSourceAudio);

Options fallbackPrimary = new Options
{
    FrameSync = true,
    FrameSyncFallbackPresetName = " Deep Fallback ",
    SourceFolder = "primary-source",
    LanguageFolder = "primary-lang",
    DestinationFolder = "primary-dest",
    Overwrite = true,
    Recursive = false,
    MatchPattern = @"Primary(\d+)",
    MkvMergePath = "primary-mkvmerge",
    DryRun = true,
    Language = "it",
    FrameSyncDiagnostics = true,
    DeepAnalysisDiagnostics = true,
    SkipPairsWithoutSelectedLangTracks = true,
    ExplicitTrackSelection = new RemuxTrackSelection
    {
        Pairs = new List<RemuxPairTrackSelection>
        {
            new RemuxPairTrackSelection
            {
                SourceFilePath = "selection-source.mkv",
                LangFilePath = "selection-lang.mkv",
                SourceAudioIds = new HashSet<int> { 1 }
            }
        }
    }
};
Options parsedFallback = Options.Parse(new[] { "--mode", "remux", "--framesync", "--framesync-fallback-preset", " Deep Fallback " });
Check("CLI accepts fallback preset", parsedFallback.FrameSync && parsedFallback.FrameSyncFallbackPresetName == "Deep Fallback" &&
    string.IsNullOrEmpty(parsedFallback.ErrorMessage));
RemuxPreset fallbackCarrier = RemuxPresetUiHelper.Capture(fallbackPrimary, RemuxMuxKind.DelayCorrection, "Fallback Carrier");
RemuxPreset fallbackCarrierRestored = JsonSerializer.Deserialize<RemuxPreset>(JsonSerializer.Serialize(fallbackCarrier));
Check("preset JSON round-trip preserves fallback preset",
    fallbackCarrierRestored.FrameSyncFallbackPresetName == " Deep Fallback " &&
    RemuxPresetUiHelper.Restore(fallbackCarrierRestored).FrameSyncFallbackPresetName == " Deep Fallback ");
Check("non-FrameSync preset drops fallback preset",
    RemuxPresetUiHelper.Capture(fallbackPrimary, RemuxMuxKind.Simple, "Simple").FrameSyncFallbackPresetName == "" &&
    RemuxPresetUiHelper.Capture(fallbackPrimary, RemuxMuxKind.DeepAnalysis, "Deep").FrameSyncFallbackPresetName == "" &&
    RemuxPresetUiHelper.Restore(RemuxPresetUiHelper.Capture(fallbackPrimary, RemuxMuxKind.DeepAnalysis, "Deep")).FrameSyncFallbackPresetName == "");
Check("old preset defaults fallback empty",
    RemuxPresetUiHelper.Restore(JsonSerializer.Deserialize<RemuxPreset>("{} ")).FrameSyncFallbackPresetName == "");
Check("option clone keeps fallback only for FrameSync",
    RemuxPresetUiHelper.CloneOptions(fallbackPrimary, RemuxMuxKind.DelayCorrection).FrameSyncFallbackPresetName == " Deep Fallback " &&
    RemuxPresetUiHelper.CloneOptions(fallbackPrimary, RemuxMuxKind.DeepAnalysis).FrameSyncFallbackPresetName == "");
RemuxConfigurationDraft fallbackDraft = new RemuxConfigurationDraft(fallbackPrimary, RemuxMuxKind.DelayCorrection, "");
Check("draft preserves FrameSync fallback", fallbackDraft.Options.FrameSyncFallbackPresetName == " Deep Fallback ");
fallbackDraft.SetMuxKind(RemuxMuxKind.DeepAnalysis);
Check("switching away from FrameSync clears fallback preset", fallbackDraft.Options.FrameSyncFallbackPresetName == "");

Options deepFallbackOptions = new Options
{
    TargetLanguage = new List<string> { "eng" },
    AudioFormat = "flac",
    AudioProcessingScope = "all",
    AudioPeakNormalize = true,
    AudioPeakTargetDb = -2.5,
    AudioDelay = 500,
    SubtitleDelay = 250,
    SpeedCorrectionMode = Options.SPEED_CORRECTION_MANUAL,
    ManualStretchFactor = "1.001"
};
RemuxPreset deepFallbackPreset = RemuxPresetUiHelper.Capture(deepFallbackOptions, RemuxMuxKind.DeepAnalysis, "Deep Fallback Preset");
deepFallbackPreset.FrameSyncFallbackPresetName = "Chained Preset";
RemuxPreset delayPreset = RemuxPresetUiHelper.Capture(new Options(), RemuxMuxKind.DelayCorrection, "Delay Preset");
Options resolverPrimary = new Options
{
    FrameSync = true,
    FrameSyncFallbackPresetName = " deep fallback preset ",
    SourceFolder = "primary-source",
    LanguageFolder = "primary-lang",
    DestinationFolder = "primary-dest",
    Overwrite = true,
    Recursive = false,
    MatchPattern = @"Primary(\d+)",
    MkvMergePath = "primary-mkvmerge",
    DryRun = true,
    Language = "it",
    FrameSyncDiagnostics = true,
    DeepAnalysisDiagnostics = true,
    SkipPairsWithoutSelectedLangTracks = true,
    ExplicitTrackSelection = fallbackPrimary.ExplicitTrackSelection
};
Options resolvedFallback = FrameSyncFallbackPresetResolver.Resolve(resolverPrimary, new[] { delayPreset, deepFallbackPreset });
Check("resolver applies fallback preset settings",
    resolvedFallback.DeepAnalysis && !resolvedFallback.FrameSync && resolvedFallback.AudioFormat == "flac" &&
    resolvedFallback.AudioProcessingScope == "all" && resolvedFallback.AudioPeakNormalize &&
    resolvedFallback.AudioPeakTargetDb == -2.5 && resolvedFallback.AudioDelay == 500 &&
    resolvedFallback.SubtitleDelay == 250 && resolvedFallback.ManualStretchFactor == "1.001");
Check("resolver preserves primary paths and output",
    resolvedFallback.SourceFolder == "primary-source" && resolvedFallback.LanguageFolder == "primary-lang" &&
    resolvedFallback.DestinationFolder == "primary-dest" && resolvedFallback.Overwrite && !resolvedFallback.Recursive &&
    resolvedFallback.MatchPattern == @"Primary(\d+)" && resolvedFallback.MkvMergePath == "primary-mkvmerge");
Check("resolver preserves dry-run, diagnostics and selection",
    resolvedFallback.DryRun && resolvedFallback.Language == "it" && resolvedFallback.FrameSyncDiagnostics &&
    resolvedFallback.DeepAnalysisDiagnostics && resolvedFallback.SkipPairsWithoutSelectedLangTracks &&
    resolvedFallback.ExplicitTrackSelection != null &&
    !ReferenceEquals(resolvedFallback.ExplicitTrackSelection, resolverPrimary.ExplicitTrackSelection) &&
    resolvedFallback.ExplicitTrackSelection.Pairs[0].SourceAudioIds.SetEquals(new[] { 1 }));
Check("resolver breaks fallback chain and leaves primary intact",
    resolvedFallback.FrameSyncFallbackPresetName == "" &&
    resolverPrimary.FrameSyncFallbackPresetName == " deep fallback preset ");
Check("resolver ignores empty fallback name",
    FrameSyncFallbackPresetResolver.Resolve(new Options(), Array.Empty<RemuxPreset>()) == null);
Check("resolver rejects missing fallback preset",
    ThrowsInvalidOperation(() => FrameSyncFallbackPresetResolver.Resolve(
        new Options { FrameSync = true, FrameSyncFallbackPresetName = "Missing" }, new[] { delayPreset, deepFallbackPreset })));
Check("resolver rejects non-DeepAnalysis fallback preset",
    ThrowsInvalidOperation(() => FrameSyncFallbackPresetResolver.Resolve(
        new Options { FrameSync = true, FrameSyncFallbackPresetName = "Delay Preset" }, new[] { delayPreset, deepFallbackPreset })));
Check("resolver rejects fallback outside FrameSync",
    ThrowsInvalidOperation(() => FrameSyncFallbackPresetResolver.Resolve(
        new Options { FrameSyncFallbackPresetName = "Deep Fallback Preset" }, new[] { deepFallbackPreset })) &&
    ThrowsInvalidOperation(() => FrameSyncFallbackPresetResolver.Resolve(
        new Options { DeepAnalysis = true, FrameSyncFallbackPresetName = "Deep Fallback Preset" }, new[] { deepFallbackPreset })));

RemuxPreset validDeepPreset = RemuxPresetUiHelper.Capture(new Options
{
    TargetLanguage = new List<string> { "eng" },
    AudioFormat = "flac",
    AudioProcessingScope = "all"
}, RemuxMuxKind.DeepAnalysis, "Validator Deep Valid");
RemuxPreset invalidDeepPreset = RemuxPresetUiHelper.Capture(new Options
{
    TargetLanguage = new List<string> { "eng" },
    AudioFormat = "",
    AudioProcessingScope = "disabled"
}, RemuxMuxKind.DeepAnalysis, "Validator Deep Invalid");
Check("saves validator test presets",
    AppSettingsService.Instance.SaveRemuxPreset(validDeepPreset, false, out _) &&
    AppSettingsService.Instance.SaveRemuxPreset(delayPreset, false, out _) &&
    AppSettingsService.Instance.SaveRemuxPreset(invalidDeepPreset, false, out _));
Options validatorPrimary = new Options { Mode = Options.MODE_REMUX, FrameSync = true, FrameSyncFallbackPresetName = "Validator Deep Valid" };
OptionsValidationResult validFallbackValidation = OptionsValidator.Validate(validatorPrimary, false, false);
Check("validator accepts saved Deep Analysis fallback", validFallbackValidation.IsValid);
validatorPrimary.FrameSyncFallbackPresetName = "Validator Missing";
OptionsValidationResult missingFallbackValidation = OptionsValidator.Validate(validatorPrimary, false, false);
Check("validator rejects missing fallback preset", !missingFallbackValidation.IsValid &&
    missingFallbackValidation.ErrorDetails.Any(issue => issue.Field == nameof(Options.FrameSyncFallbackPresetName)));
validatorPrimary.FrameSyncFallbackPresetName = "Delay Preset";
OptionsValidationResult incompatibleFallbackValidation = OptionsValidator.Validate(validatorPrimary, false, false);
Check("validator rejects incompatible fallback preset", !incompatibleFallbackValidation.IsValid &&
    incompatibleFallbackValidation.ErrorDetails.Any(issue => issue.Field == nameof(Options.FrameSyncFallbackPresetName)));
validatorPrimary.FrameSyncFallbackPresetName = "Validator Deep Invalid";
OptionsValidationResult invalidFallbackValidation = OptionsValidator.Validate(validatorPrimary, false, false);
Check("validator surfaces invalid fallback configuration", !invalidFallbackValidation.IsValid &&
    invalidFallbackValidation.ErrorDetails.Any(issue => issue.Field == nameof(Options.FrameSyncFallbackPresetName) &&
        issue.Message.Contains("Validator Deep Invalid", StringComparison.Ordinal)));

FileProcessingRecord fallbackRecord = new FileProcessingRecord
{
    AppliedFallbackOptions = new Options(),
    FallbackPresetName = "Validator Deep Valid"
};
fallbackRecord.ResetDerivedState();
Check("reset clears applied fallback state", fallbackRecord.AppliedFallbackOptions == null && fallbackRecord.FallbackPresetName == "");
Options primaryPreviewOptions = new Options { AudioFormat = "", AudioProcessingScope = "disabled" };
Options fallbackPreviewOptions = new Options
{
    AudioFormat = "opus",
    AudioProcessingScope = "lang",
    AudioPeakNormalize = true,
    AudioPeakTargetDb = -3.0
};
FileProcessingRecord fallbackPreviewRecord = new FileProcessingRecord
{
    AppliedFallbackOptions = fallbackPreviewOptions,
    FallbackPresetName = "Deep"
};
Check("EditMap preview signature uses applied fallback options",
    MergeOrchestrator.GetEditMapPreviewSignature(fallbackPreviewRecord, primaryPreviewOptions) ==
    MergeOrchestrator.GetEditMapPreviewSignature(new FileProcessingRecord(), fallbackPreviewOptions));
Check("FrameSync fallback eligibility defaults off", !new FrameSyncResult().CanFallback);
Check("combined action accepts pending, error and analyzed records",
    new[] { FileStatus.Pending, FileStatus.Error, FileStatus.Analyzed }
        .All(status => MergeOrchestrator.IsEligibleForAnalyzeAndProcess(new FileProcessingRecord { Status = status })));
Check("combined action ignores skipped, running, encoding and done records",
    new[] { FileStatus.Skipped, FileStatus.Analyzing, FileStatus.Processing, FileStatus.Encoding, FileStatus.Done }
        .All(status => !MergeOrchestrator.IsEligibleForAnalyzeAndProcess(new FileProcessingRecord { Status = status })) &&
    !MergeOrchestrator.IsEligibleForAnalyzeAndProcess(null));
try { Directory.Delete(fallbackTestDataDir, true); } catch { }
Console.WriteLine($"{passed} checks passed.");
