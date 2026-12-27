using Android.App;
using Android.Content;
using Android.OS;
using Android.Provider;
using Android.Widget;
using CHDSharp;
using CHDSharp.Models;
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
    const int PickCueRequest = 1004;
    const int PickBinsRequest = 1005;
    const int SaveIsoRequest = 1006;
    const int SaveCueArchiveRequest = 1007;
    const int PickZipRequest = 1008;
    const int PickPs2IsoRequest = 1009;
    const int SavePkgRequest = 1010;
    const int SaveOriginalChdRequest = 1011;
    string? selectedChdName;
    string? selectedChdPath;
    string? selectedCueName;
    string? selectedCuePath;
    string? lastCreatedIsoPath;
    string? selectedPs2IsoPath;
    EditText ps2Title = null!;
    Spinner ps2Core = null!;
    Button createPkgButton = null!;
    Button downloadAssetsButton = null!;
    readonly Dictionary<string, string> selectedBins = new(StringComparer.OrdinalIgnoreCase);
    TextView status = null!;
    Button exportButton = null!;
    Button pickBinsButton = null!;
    Button convertCueButton = null!;
    Button packageCueButton = null!;
    Button inspectChdButton = null!;
    Button exportOriginalChdButton = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(32, 40, 32, 24);
        var scroll = new ScrollView(this);
        scroll.AddView(root);
        root.AddView(new TextView(this) {
            Text = "CHD Studio Mobile",
            TextSize = 26,
            Typeface = Android.Graphics.Typeface.Create("sans-serif-medium", Android.Graphics.TypefaceStyle.Normal)
        });
        root.AddView(new TextView(this) { Text = "PlayStation disc-image tools", TextSize = 16 });

        var pickChd = new Button(this) { Text = "Choose CHD file" };
        pickChd.Click += (_, _) => PickSingle(PickChdRequest);
        root.AddView(pickChd);

        status = new TextView(this) { Text = "Choose a CHD to export, or a CUE sheet and its BIN file(s) to create an ISO.", TextSize = 15 };
        status.SetPadding(0, 16, 0, 16);
        root.AddView(status);

        exportButton = new Button(this) { Text = "Export CHD to BIN/CUE ZIP", Enabled = false };
        exportButton.Click += (_, _) => SaveArchive();
        root.AddView(exportButton);

        inspectChdButton = new Button(this) { Text = "Inspect CHD tracks and image info", Enabled = false };
        inspectChdButton.Click += (_, _) => InspectSelectedChd();
        root.AddView(inspectChdButton);

        root.AddView(new TextView(this) { Text = "PS1 games for SwanStationPS5", TextSize = 18 });
        root.AddView(new TextView(this) { Text = "SwanStationPS5 is a separate PS1 emulator for compatible jailbroken PS5 consoles. It supports CHD directly, so exporting the original CHD unchanged is the safest option. This does not create a PS2 fPKG.", TextSize = 13 });
        exportOriginalChdButton = new Button(this) { Text = "Export original PS1 CHD unchanged", Enabled = false };
        exportOriginalChdButton.Click += (_, _) => SaveOriginalChd();
        root.AddView(exportOriginalChdButton);
        var swanGuide = new Button(this) { Text = "SwanStationPS5 setup instructions" };
        swanGuide.Click += (_, _) => StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse("https://github.com/darkxex/SwanStationPS5")));
        root.AddView(swanGuide);

        root.AddView(new TextView(this) { Text = "CUE / BIN / ZIP to ISO", TextSize = 18 });
        var pickZip = new Button(this) { Text = "Choose ZIP archive (CUE + BIN) to ISO" };
        pickZip.Click += (_, _) => PickSingle(PickZipRequest);
        root.AddView(pickZip);
        var pickCue = new Button(this) { Text = "Choose CUE sheet" };
        pickCue.Click += (_, _) => PickSingle(PickCueRequest);
        root.AddView(pickCue);

        pickBinsButton = new Button(this) { Text = "Choose BIN file(s)", Enabled = false };
        pickBinsButton.Click += (_, _) => PickMultipleBins();
        root.AddView(pickBinsButton);

        convertCueButton = new Button(this) { Text = "Convert CUE/BIN to ISO", Enabled = false };
        convertCueButton.Click += (_, _) => SaveCueIso();
        root.AddView(convertCueButton);

        packageCueButton = new Button(this) { Text = "Package original CUE + BIN files into ZIP", Enabled = false };
        packageCueButton.Click += (_, _) => SaveCueArchive();
        root.AddView(packageCueButton);

        root.AddView(new TextView(this) { Text = "PS2 fPKG creation (optional second stage)", TextSize = 18 });
        root.AddView(new TextView(this) { Text = "Turn a PS2 ISO into a PS4/PS5 installable .pkg for a compatible jailbroken console. This does not install or run the package on Android. First use requires downloading about 109 MB of emulator assets.", TextSize = 13 });
        downloadAssetsButton = new Button(this) { Text = "Download PS2 assets (first use)" };
        downloadAssetsButton.Click += (_, _) => DownloadPs2Assets();
        root.AddView(downloadAssetsButton);
        var pickPs2Iso = new Button(this) { Text = "Choose an existing PS2 ISO" };
        pickPs2Iso.Click += (_, _) => PickSingle(PickPs2IsoRequest);
        root.AddView(pickPs2Iso);
        ps2Title = new EditText(this) { Hint = "Game title (optional; automatic if blank)" };
        root.AddView(ps2Title);
        ps2Core = new Spinner(this);
        ps2Core.Adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, new[] { "Jak v2 (recommended)", "Rogue v1" });
        ps2Core.SetSelection(0);
        root.AddView(ps2Core);
        createPkgButton = new Button(this) { Text = "Create PS2 fPKG from last ISO", Enabled = false };
        createPkgButton.Click += (_, _) => SavePkgDocument();
        root.AddView(createPkgButton);

        root.AddView(new TextView(this) {
            Text = "ISO conversion extracts the first data track. Mode 2 Form 2 sectors are converted lossily (only 2048 of 2324 user bytes are kept). Use the ZIP option to preserve the original CUE and all selected BIN files, including audio and every sector byte.",
            TextSize = 13
        });
        SetContentView(scroll);
    }

    async void InspectSelectedChd()
    {
        if (selectedChdPath is null) return;
        inspectChdButton.Enabled = false;
        status.Text = "Reading CHD header and track information…";
        try
        {
            var path = selectedChdPath;
            var report = await Task.Run(() =>
            {
                var error = ChdFile.Open(path, out var chd);
                if (error != ChdError.Chderrnone || chd is null)
                    throw new InvalidDataException($"CHD could not be opened ({error}).");
                using (chd)
                {
                    var tracks = chd.Tracks ?? throw new InvalidDataException("No CD track metadata is present.");
                    if (tracks.Count == 0) return "CHD opened successfully, but contains no CD tracks.";
                    var lines = new List<string> { $"Tracks: {tracks.Count}" };
                    long totalFrames = 0;
                    for (var i = 0; i < tracks.Count; i++)
                    {
                        var track = tracks[i];
                        totalFrames += track.Frames;
                        lines.Add($"Track {i + 1}: {track.GetTypeString()} — {track.Frames:N0} frames, {track.TrackType}");
                    }
                    lines.Add($"Total track frames: {totalFrames:N0}");
                    lines.Add("This is metadata inspection, not a full integrity verification.");
                    return string.Join("\n", lines);
                }
            });
            status.Text = report;
        }
        catch (Exception ex) { status.Text = $"CHD inspection failed: {ex.Message}"; }
        finally { inspectChdButton.Enabled = selectedChdPath is not null; }
    }

    void PickSingle(int request)
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        StartActivityForResult(intent, request);
    }

    void PickMultipleBins()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        intent.PutExtra(Intent.ExtraAllowMultiple, true);
        StartActivityForResult(intent, PickBinsRequest);
    }

    void SaveOriginalChd()
    {
        if (selectedChdPath is null || !File.Exists(selectedChdPath)) return;
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraTitle, Path.GetFileName(selectedChdName ?? "ps1-game.chd"));
        StartActivityForResult(intent, SaveOriginalChdRequest);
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

    async void SaveCueIso()
    {
        if (selectedCuePath is null || selectedBins.Count == 0) return;
        convertCueButton.Enabled = false;
        status.Text = "Checking the data track for Mode 2 Form 2 sectors…";
        try
        {
            var cuePath = selectedCuePath;
            var bins = new Dictionary<string, string>(selectedBins, StringComparer.OrdinalIgnoreCase);
            var form2Count = await Task.Run(() => CueBinIsoConverter.CountMode2Form2Sectors(cuePath, bins));
            if (form2Count > 0)
            {
                new AlertDialog.Builder(this)
                    .SetTitle("Potential data loss")
                    .SetMessage($"The selected data track contains {form2Count:N0} Mode 2 Form 2 sector(s). A standard ISO keeps only 2048 of each sector's 2324 user bytes. The resulting ISO may not work correctly or may be missing game data.\n\nKeep the original CUE/BIN ZIP for a complete copy. Do you want to continue anyway?")
                    .SetNegativeButton("Cancel", (_, _) => { status.Text = "ISO conversion cancelled. Your original CUE/BIN files are unchanged."; })
                    .SetPositiveButton("Continue to ISO", (_, _) => CreateIsoDocument())
                    .Show();
            }
            else
            {
                CreateIsoDocument();
            }
        }
        catch (Exception ex) { status.Text = $"CUE pre-conversion check failed: {ex.Message}"; }
        finally { convertCueButton.Enabled = selectedCuePath is not null && selectedBins.Count > 0; }
    }

    void CreateIsoDocument()
    {
        var name = Path.GetFileNameWithoutExtension(selectedCueName ?? "disc");
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraTitle, name + ".iso");
        StartActivityForResult(intent, SaveIsoRequest);
    }

    string Ps2AssetsDirectory => Path.Combine(FilesDir!.AbsolutePath, "ps2fpkg", "assets");

    async void DownloadPs2Assets()
    {
        downloadAssetsButton.Enabled = false;
        status.Text = "Downloading PS2 emulator assets (~109 MB). Keep CHD Studio open and use a stable Wi-Fi connection…";
        try
        {
            var assetsDir = Ps2AssetsDirectory;
            var resolved = await Task.Run(() => Ps2Fpkg.Converter.ResolveAssets(
                new Ps2Fpkg.ConvertOptions { AssetsDir = assetsDir },
                message => RunOnUiThread(() => status.Text = message)));
            var emulators = Ps2Fpkg.Converter.ListEmus(resolved);
            if (emulators.Length == 0) throw new InvalidDataException("The download completed, but no emulator folders were found.");
            status.Text = $"PS2 assets ready. Available emulator profiles: {string.Join(", ", emulators)}. You can now create an fPKG.";
        }
        catch (Exception ex)
        {
            status.Text = $"PS2 asset download failed: {ex.GetBaseException().Message}\nCheck your internet connection and available phone storage, then tap Download PS2 assets to retry.";
        }
        finally { downloadAssetsButton.Enabled = true; }
    }

    void SavePkgDocument()
    {
        var input = lastCreatedIsoPath is not null && File.Exists(lastCreatedIsoPath) ? lastCreatedIsoPath : selectedPs2IsoPath;
        if (input is null || !File.Exists(input)) return;
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraTitle, Path.GetFileNameWithoutExtension(input) + ".pkg");
        StartActivityForResult(intent, SavePkgRequest);
    }

    void SaveCueArchive()
    {
        var name = Path.GetFileNameWithoutExtension(selectedCueName ?? "disc");
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/zip");
        intent.PutExtra(Intent.ExtraTitle, name + "-original-bin-cue.zip");
        StartActivityForResult(intent, SaveCueArchiveRequest);
    }

    string DisplayName(Android.Net.Uri uri)
    {
        using var cursor = ContentResolver!.Query(uri, null, null, null, null);
        if (cursor is not null && cursor.MoveToFirst())
        {
            var index = cursor.GetColumnIndex(OpenableColumns.DisplayName);
            if (index >= 0) return cursor.GetString(index) ?? "input.bin";
        }
        return uri.LastPathSegment?.Split('/').LastOrDefault() ?? "input.bin";
    }

    async Task<string> CopyUriToCache(Android.Net.Uri uri, string name)
    {
        try { ContentResolver!.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission); } catch { }
        var safeName = Path.GetFileName(name);
        var path = Path.Combine(CacheDir!.AbsolutePath, Guid.NewGuid().ToString("N") + "-" + safeName);
        await using var input = ContentResolver!.OpenInputStream(uri) ?? throw new IOException($"Could not open {name}.");
        await using var output = File.Create(path);
        await input.CopyToAsync(output);
        return path;
    }

    protected override async void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data is null) return;

        if (requestCode == PickChdRequest && data.Data is Android.Net.Uri chdUri)
        {
            try
            {
                selectedChdName = DisplayName(chdUri);
                selectedChdPath = await CopyUriToCache(chdUri, selectedChdName);
                status.Text = $"Selected CHD: {selectedChdName}";
                exportButton.Enabled = true;
                inspectChdButton.Enabled = true;
                exportOriginalChdButton.Enabled = true;
            }
            catch (Exception ex) { status.Text = $"Could not open CHD: {ex.Message}"; }
        }
        else if (requestCode == PickCueRequest && data.Data is Android.Net.Uri cueUri)
        {
            try
            {
                selectedCueName = DisplayName(cueUri);
                selectedCuePath = await CopyUriToCache(cueUri, selectedCueName);
                selectedBins.Clear();
                pickBinsButton.Enabled = true;
                convertCueButton.Enabled = false;
                status.Text = $"CUE selected: {selectedCueName}. Now select every BIN file referenced by this CUE.";
            }
            catch (Exception ex) { status.Text = $"Could not open CUE: {ex.Message}"; }
        }
        else if (requestCode == PickPs2IsoRequest && data.Data is Android.Net.Uri ps2IsoUri)
        {
            try
            {
                selectedPs2IsoPath = await CopyUriToCache(ps2IsoUri, DisplayName(ps2IsoUri));
                lastCreatedIsoPath = null;
                createPkgButton.Text = "Create PS2 fPKG from selected ISO";
                createPkgButton.Enabled = true;
                status.Text = "PS2 ISO selected. Ready to create an installable fPKG.";
            }
            catch (Exception ex) { status.Text = $"Could not open PS2 ISO: {ex.Message}"; }
        }
        else if (requestCode == PickZipRequest && data.Data is Android.Net.Uri zipUri)
        {
            try
            {
                status.Text = "Opening ZIP and locating its CUE/BIN files…";
                var zipName = DisplayName(zipUri);
                var zipPath = await CopyUriToCache(zipUri, zipName);
                var extractDir = Path.Combine(CacheDir!.AbsolutePath, "zip-input-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(extractDir);
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        var safeName = Path.GetFileName(entry.FullName);
                        if (string.IsNullOrWhiteSpace(safeName)) continue;
                        var destination = Path.Combine(extractDir, safeName);
                        await using var source = entry.Open();
                        await using var target = File.Create(destination);
                        await source.CopyToAsync(target);
                    }
                }
                var cues = Directory.GetFiles(extractDir, "*.cue", SearchOption.TopDirectoryOnly);
                if (cues.Length != 1)
                    throw new InvalidDataException(cues.Length == 0
                        ? "The ZIP must contain a CUE sheet and its BIN file(s)."
                        : "The ZIP contains multiple CUE sheets. Select one CUE/BIN set at a time.");
                selectedCuePath = cues[0];
                selectedCueName = Path.GetFileName(cues[0]);
                selectedBins.Clear();
                foreach (var bin in Directory.GetFiles(extractDir).Where(p => p.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)))
                    selectedBins[Path.GetFileName(bin)] = bin;
                if (selectedBins.Count == 0)
                    throw new InvalidDataException("No BIN files were found in the ZIP.");
                pickBinsButton.Enabled = true;
                convertCueButton.Enabled = true;
                packageCueButton.Enabled = true;
                status.Text = $"ZIP loaded: {selectedCueName} and {selectedBins.Count} BIN file(s). Ready to convert to ISO.";
            }
            catch (Exception ex) { status.Text = $"ZIP import failed: {ex.Message}"; }
        }
        else if (requestCode == PickBinsRequest)
        {
            try
            {
                var uris = new List<Android.Net.Uri>();
                if (data.ClipData is not null)
                {
                    for (var i = 0; i < data.ClipData.ItemCount; i++)
                        if (data.ClipData.GetItemAt(i)?.Uri is Android.Net.Uri itemUri) uris.Add(itemUri);
                }
                else if (data.Data is Android.Net.Uri one) uris.Add(one);
                if (uris.Count == 0) throw new InvalidDataException("No BIN files were selected.");
                selectedBins.Clear();
                foreach (var binUri in uris)
                {
                    var name = DisplayName(binUri);
                    selectedBins[name] = await CopyUriToCache(binUri, name);
                }
                convertCueButton.Enabled = selectedCuePath is not null;
                packageCueButton.Enabled = selectedCuePath is not null;
                status.Text = $"Selected {selectedBins.Count} BIN file(s). Ready to convert or package the original disc files.";
            }
            catch (Exception ex) { status.Text = $"Could not load BIN files: {ex.Message}"; }
        }
        else if (requestCode == SaveCueArchiveRequest && selectedCuePath is not null && data.Data is Android.Net.Uri cueArchiveUri)
        {
            packageCueButton.Enabled = false;
            status.Text = "Packaging original CUE and BIN files without changing their contents…";
            var tempZip = Path.Combine(CacheDir!.AbsolutePath, Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                var cuePath = selectedCuePath;
                var cueName = Path.GetFileName(selectedCueName ?? "disc.cue");
                var bins = new Dictionary<string, string>(selectedBins, StringComparer.OrdinalIgnoreCase);
                await Task.Run(() =>
                {
                    using var archive = ZipFile.Open(tempZip, ZipArchiveMode.Create);
                    archive.CreateEntryFromFile(cuePath, cueName, CompressionLevel.NoCompression);
                    foreach (var pair in bins)
                        archive.CreateEntryFromFile(pair.Value, Path.GetFileName(pair.Key), CompressionLevel.NoCompression);
                });
                await using var source = File.OpenRead(tempZip);
                await using var destination = ContentResolver!.OpenOutputStream(cueArchiveUri) ?? throw new IOException("Could not create the ZIP file.");
                await source.CopyToAsync(destination);
                status.Text = "Original CUE/BIN ZIP created. All selected files were copied without conversion.";
            }
            catch (Exception ex) { status.Text = $"CUE/BIN ZIP failed: {ex.Message}"; }
            finally
            {
                try { File.Delete(tempZip); } catch { }
                packageCueButton.Enabled = selectedCuePath is not null && selectedBins.Count > 0;
            }
        }
        else if (requestCode == SaveIsoRequest && selectedCuePath is not null)
        {
            convertCueButton.Enabled = false;
            status.Text = "Converting CUE/BIN data track to ISO…";
            try
            {
                var outputUri = data.Data!;
                var cuePath = selectedCuePath;
                var bins = new Dictionary<string, string>(selectedBins, StringComparer.OrdinalIgnoreCase);
                var tempIso = Path.Combine(CacheDir!.AbsolutePath, Guid.NewGuid().ToString("N") + ".iso");
                var form2Sectors = await Task.Run(() =>
                {
                    using var output = File.Create(tempIso);
                    return CueBinIsoConverter.Convert(cuePath, bins, output);
                });
                await using var source = File.OpenRead(tempIso);
                await using var destination = ContentResolver!.OpenOutputStream(outputUri) ?? throw new IOException("Could not create the ISO file.");
                await source.CopyToAsync(destination);
                lastCreatedIsoPath = tempIso;
                createPkgButton.Text = "Create PS2 fPKG from last ISO";
                createPkgButton.Enabled = true;
                status.Text = form2Sectors > 0
                    ? $"ISO created with a warning: {form2Sectors:N0} Mode 2 Form 2 sector(s) were shortened from 2324 to 2048 bytes. Keep the original CUE/BIN ZIP for full preservation. The ISO is ready for the optional PS2 fPKG stage."
                    : "CUE/BIN to ISO conversion complete. The ISO is ready for the optional PS2 fPKG stage.";
                try { File.Delete(tempIso); } catch { }
            }
            catch (Exception ex) { status.Text = $"CUE conversion failed: {ex.Message}"; }
            finally { convertCueButton.Enabled = selectedCuePath is not null && selectedBins.Count > 0; }
        }
        else if (requestCode == SavePkgRequest && data.Data is Android.Net.Uri pkgUri)
        {
            var inputPath = lastCreatedIsoPath is not null && File.Exists(lastCreatedIsoPath) ? lastCreatedIsoPath : selectedPs2IsoPath;
            if (inputPath is null || !File.Exists(inputPath)) { status.Text = "The ISO is no longer available. Choose it again."; return; }
            createPkgButton.Enabled = false;
            status.Text = "Preparing PS2 fPKG. First run downloads about 109 MB of emulator assets. Packaging may take a while and use substantial CPU."; 
            var outputDir = Path.Combine(CacheDir!.AbsolutePath, "ps2fpkg-output-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(outputDir);
                var options = new Ps2Fpkg.ConvertOptions
                {
                    Input = inputPath, Out = outputDir, AssetsDir = Ps2AssetsDirectory,
                    Emu = ps2Core.SelectedItemPosition == 1 ? "Rogue v1" : "Jak v2",
                    Title = string.IsNullOrWhiteSpace(ps2Title.Text) ? null : ps2Title.Text.Trim(),
                    MaxThreads = Math.Max(1, System.Environment.ProcessorCount / 2)
                };
                var result = await Task.Run(() => Ps2Fpkg.Converter.Run(options, message => RunOnUiThread(() => status.Text = message)));
                await using var source = File.OpenRead(result.PkgPath);
                await using var destination = ContentResolver!.OpenOutputStream(pkgUri) ?? throw new IOException("Could not create the PKG file.");
                await source.CopyToAsync(destination);
                status.Text = $"PS2 fPKG saved. Title: {result.Title}; serial: {result.Serial}; size: {Ps2Fpkg.Converter.Hsize(result.Size)}; SHA-256: {result.Sha256}. Install only on a compatible jailbroken PS4/PS5.";
            }
            catch (Exception ex) { status.Text = $"PS2 fPKG creation failed: {ex.Message}"; }
            finally
            {
                try { Directory.Delete(outputDir, true); } catch { }
                createPkgButton.Enabled = (lastCreatedIsoPath is not null && File.Exists(lastCreatedIsoPath)) || (selectedPs2IsoPath is not null && File.Exists(selectedPs2IsoPath));
            }
        }
        else if (requestCode == SaveOriginalChdRequest && selectedChdPath is not null && data.Data is Android.Net.Uri originalChdUri)
        {
            exportOriginalChdButton.Enabled = false;
            status.Text = "Copying the original CHD unchanged for SwanStationPS5…";
            try
            {
                await using var source = File.OpenRead(selectedChdPath);
                await using var destination = ContentResolver!.OpenOutputStream(originalChdUri) ?? throw new IOException("Could not create the CHD file.");
                await source.CopyToAsync(destination);
                status.Text = "Original CHD exported unchanged. Copy it into /data/SwanStationPS5/games/<Game name>/ on your PS5. SwanStationPS5 supports CHD directly; no ISO conversion is needed.";
            }
            catch (Exception ex) { status.Text = $"PS1 CHD export failed: {ex.Message}"; }
            finally { exportOriginalChdButton.Enabled = selectedChdPath is not null && File.Exists(selectedChdPath); }
        }
        else if (requestCode == SaveArchiveRequest && selectedChdPath is not null && data.Data is Android.Net.Uri archiveUri)
        {
            exportButton.Enabled = false;
            status.Text = "Extracting disc tracks and creating BIN/CUE archive…";
            try
            {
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
                                archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.NoCompression);
                        }
                    }
                    finally { try { Directory.Delete(extractDir, true); } catch { } }
                });
                await using var archiveInput = File.OpenRead(archivePath);
                await using var destination = ContentResolver!.OpenOutputStream(archiveUri) ?? throw new IOException("Could not create the ZIP file.");
                await archiveInput.CopyToAsync(destination);
                status.Text = "BIN/CUE export complete. Extract the ZIP to access the disc files.";
            }
            catch (Exception ex) { status.Text = $"Export failed: {ex.Message}"; }
            finally { exportButton.Enabled = true; }
        }
    }
}
