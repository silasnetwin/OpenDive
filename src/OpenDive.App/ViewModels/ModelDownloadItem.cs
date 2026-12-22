using CommunityToolkit.Mvvm.ComponentModel;

namespace OpenDive.App.ViewModels;

/// <summary>One downloadable model with its live progress state.</summary>
public sealed partial class ModelDownloadItem : ObservableObject
{
    public ModelDownloadItem(OpenDive.App.Services.ModelCatalogEntry entry, bool isInstalled)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        _isInstalled = isInstalled;
        _status = isInstalled ? "Installiert" : "Nicht installiert";
        _fraction = isInstalled ? 1 : 0;
    }

    public OpenDive.App.Services.ModelCatalogEntry Entry { get; }

    public string Name => Entry.DisplayName;

    public string SizeText => Entry.SizeText;

    public string CategoryText => Entry.Category switch
    {
        OpenDive.App.Services.ModelCategory.Speech => "Sprache",
        OpenDive.App.Services.ModelCategory.Vad => "VAD",
        _ => "Vision",
    };

    public string HashText => $"SHA256 {Entry.Sha256[..12]}…";

    [ObservableProperty]
    private double _fraction;

    [ObservableProperty]
    private string _status;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isInstalled;

    public string ProgressText => $"{Fraction * 100:0} %";

    public void Apply(OpenDive.App.Services.ModelDownloadProgress progress)
    {
        Fraction = progress.Fraction;
        Status = progress.TotalBytes > 0 && progress.Phase == "Lädt"
            ? $"{progress.Message} {progress.Fraction * 100:0} % · {progress.BytesPerSecond / (1024 * 1024):0.0} MB/s"
            : progress.Message;
    }
}
