using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using CHDSharp;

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
    const int SaveIsoRequest = 1002;
    string? selectedChdName;
    string? selectedChdPath;
    TextView status = null!;
    Button convertButton = null!;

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
        status = new TextView(this) { Text = "Select a PlayStation CHD image to convert its first data track to ISO.", TextSize = 15 };
        status.SetPadding(0, 20, 0, 20);
        root.AddView(status);
        convertButton = new Button(this) { Text = "Convert CHD to ISO", Enabled = false };
        convertButton.Click += (_, _) => SaveIso();
        root.AddView(convertButton);
        root.AddView(new TextView(this) {
            Text = "CHD decoding uses the managed CHDSharp library. ISO output contains the first supported data track only; CD audio tracks are not included.",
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

    void SaveIso()
    {
        var name = (selectedChdName ?? "disc").Replace(".chd", "", StringComparison.OrdinalIgnoreCase) + ".iso";
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/octet-stream");
        intent.PutExtra(Intent.ExtraTitle, name);
        StartActivityForResult(intent, SaveIsoRequest);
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
            convertButton.Enabled = true;
        }
        else if (requestCode == SaveIsoRequest && selectedChdPath is not null)
        {
            convertButton.Enabled = false;
            status.Text = "Converting CHD data track to ISO…";
            try
            {
                await Task.Run(() =>
                {
                    using var output = ContentResolver!.OpenOutputStream(uri) ?? throw new IOException("Could not create the ISO file.");
                    ChdIsoConverter.Convert(selectedChdPath, output);
                });
                status.Text = "ISO conversion complete. Audio tracks are not included.";
            }
            catch (Exception ex) { status.Text = $"Conversion failed: {ex.Message}"; }
            finally { convertButton.Enabled = true; }
        }
    }
}
