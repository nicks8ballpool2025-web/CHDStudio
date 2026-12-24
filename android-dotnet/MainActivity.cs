using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;
using CHDSharp;
using System.IO.Compression;

namespace CHDStudioMobile;

[Activity(
    Label = "CHD Studio Mobile",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = Android.Content.PM.ConfigChanges.Orientation |
                           Android.Content.PM.ConfigChanges.ScreenSize)]
public sealed class MainActivity : Activity
{
    const int PickChdRequest = 1001;
    const int SaveArchiveRequest = 1003;
    string? selectedChdName;
    string? selectedChdPath;
    TextView status = null!;
    Button exportButton = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(32, 40, 32, 24);
        root.AddView(new TextView(this) {
            Text = "CHD Studio Mobile",
            TextSize = 26,
            Typeface = Android.Graphics.Typeface.Create("sans-serif-medium", Android.Graphics.TypefaceStyle.Normal)
        });
        root.AddView(new TextView(this) { Text = "PlayStation disc-image tools", TextSize = 16 });
        var pick = new Button(this) { Text = "Choose CHD file" };
        pick.Click += (_, _) => PickChd();
        root.AddView(pick);
        status = new TextView(this) { Text = "Select a PlayStation CHD image to extract its tracks.", TextSize = 15 };
        status.SetPadding(0, 20, 0, 20);
        root.AddView(status);
        exportButton = new Button(this) { Text = "Export CHD to BIN/CUE ZIP", Enabled = false };
        exportButton.Click += (_, _) => SaveArchive();
        root.AddView(exportButton);
        root.AddView(new TextView(this) {
            Text = "Exports disc tracks and their CUE sheet together in a ZIP archive. Supports data and audio tracks, including Mode 2 Form 2. Extract the ZIP to use the BIN/CUE files.",
            TextSize = 13
        });
        SetContentView(root);
    }

    void PickChd()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        StartActivityForResult(intent, PickChdRequest);
    }

    void SaveArchive()
    {
        var name = Path.GetFileNameWithoutExtension(selectedChdName ?? "disc");
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/zip");
        intent.PutExtra(Intent.ExtraTitle, name + "-bin-cue.zip");
        StartActivityForResult(intent, SaveArchiveRequest);
    }

    protected override async void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data?.Data is not Android.Net.Uri uri) return;
        if (requestCode == PickChdRequest)
        {
            try { ContentResolver!.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); } catch { }
            selectedChdName = uri.LastPathSegment?.Split('/').LastOrDefault() ?? "disc.chd";
            var local = Path.Combine(CacheDir!.AbsolutePath, "selected-input.chd");
            await using (var input = ContentResolver!.OpenInputStream(uri) ?? throw new IOException("Could not open the selected CHD."))
            await using (var output = File.Create(local))
                await input.CopyToAsync(output);
            selectedChdPath = local;
            status.Text = $"Selected: {selectedChdName}";
            exportButton.Enabled = true;
        }
        else if (requestCode == SaveArchiveRequest && selectedChdPath is not null)
        {
            exportButton.Enabled = false;
            status.Text = "Extracting disc tracks and creating BIN/CUE archive…";
            try
            {
                var outputUri = uri;
                var sourcePath = selectedChdPath;
                var baseName = Path.GetFileNameWithoutExtension(selectedChdName ?? "disc");
                var archivePath = Path.Combine(CacheDir!.AbsolutePath, baseName + "-bin-cue.zip");
                await Task.Run(() =>
                {
                    var extractDir = Path.Combine(CacheDir!.AbsolutePath, "chd-extract-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(extractDir);
                    try
                    {
                        var openError = ChdFile.Open(sourcePath, out var chd);
                        if (openError != CHDSharp.Models.ChdError.Chderrnone || chd is null)
                            throw new InvalidDataException($"CHD could not be opened ({openError}).");
                        using (chd)
                        {
                            var files = chd.ExtractToDirectory(extractDir, baseName);
                            if (files.Count == 0) throw new InvalidDataException("No track files were extracted.");
                            using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
                            foreach (var file in files)
                            {
                                var entryName = Path.GetFileName(file);
                                archive.CreateEntryFromFile(file, entryName, CompressionLevel.NoCompression);
                            }
                        }
                    }
                    finally
                    {
                        try { Directory.Delete(extractDir, true); } catch { }
                    }
                });
                await using var archiveInput = File.OpenRead(archivePath);
                await using var destination = ContentResolver!.OpenOutputStream(outputUri) ?? throw new IOException("Could not create the ZIP file.");
                await archiveInput.CopyToAsync(destination);
                status.Text = "BIN/CUE export complete. Extract the ZIP to access the disc files.";
            }
            catch (Exception ex) { status.Text = $"Export failed: {ex.Message}"; }
            finally { exportButton.Enabled = true; }
        }
    }
}
