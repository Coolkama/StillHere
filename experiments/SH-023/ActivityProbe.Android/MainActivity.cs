using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;
using ClipboardManager = Android.Content.ClipboardManager;

namespace ActivityProbe.AndroidApp;

[Activity(Label = "In My Absence Test", MainLauncher = true, Exported = true)]
public sealed class MainActivity : Activity
{
    LinearLayout _root = null!;
    TextView _state = null!, _detail = null!, _contact = null!, _access = null!;
    Button _start = null!, _stop = null!, _scan = null!;
    const int PickEmail = 208;
    readonly Color Ink = Color.ParseColor("#193B31");
    readonly Color Muted = Color.ParseColor("#576B61");
    readonly Color Paper = Color.ParseColor("#F5F7F4");
    readonly Color Forest = Color.ParseColor("#315D4C");
    int Dp(float n) => (int)(n * Resources!.DisplayMetrics!.Density + 0.5f);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.SetBackgroundColor(Paper);
        scroll.SetFitsSystemWindows(true);
        _root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _root.SetPadding(Dp(22), Dp(44), Dp(22), Dp(40));
        scroll.AddView(_root);
        AddText("In My Absence", 28, Ink, true);
        AddText("SH-023 · Local Android test", 15, Muted, true);
        AddText("Your choices, your peace of mind.", 15, Muted);
        AddText("This probe sends nothing over the internet. No messages or release settings exist.", 14, Muted);
        _state = AddText("", 21, Ink, true);
        _detail = AddText("", 15, Ink);
        AddButton("I'm here", true, () => { ProbeEngine.Manual(this); Render(); });
        AddText("Automatic activity (experimental)", 21, Ink, true);
        _access = AddText("", 14, Muted);
        AddButton("Open Usage Access settings", false, () =>
        {
            if (ProbeEngine.HasAccess(this)) { Toast.MakeText(this,"Access already granted",ToastLength.Short)?.Show(); return; }
            StartActivity(new Intent(Settings.ActionUsageAccessSettings));
        });
        _start = AddButton("Start 15-minute background observation", true, () =>
        {
            ProbeEngine.Start(this); Render();
            Toast.MakeText(this, "Local observation scheduled; Android may delay it", ToastLength.Long)?.Show();
        });
        _scan = AddButton("Scan now (diagnostic)", false, async () =>
        {
            _scan.Enabled = false;
            try { await Task.Run(() => ProbeEngine.Scan(this, false)); Render(); }
            catch { ShowError(); }
            finally { Render(); }
        });
        AddButton("Refresh displayed status", false, Render);
        _stop = AddButton("Stop background observation", false, () => { ProbeEngine.Stop(this); Render(); });
        AddText("Contact picker · local only", 20, Ink, true);
        _contact = AddText("No contact selected", 14, Muted);
        AddButton("Choose an email address", false, () =>
        {
            var intent = new Intent(Intent.ActionPick);
            intent.SetType("vnd.android.cursor.dir/email_v2");
            StartActivityForResult(intent, PickEmail);
        });
        AddButton("Clear contact selection", false, () => { _contact.Text = "No contact selected"; });
        AddText("Diagnostics", 20, Ink, true);
        AddButton("Copy redacted diagnostics", false, () =>
        {
            var clipboard = (ClipboardManager?)GetSystemService(ClipboardService);
            if (clipboard is null) throw new InvalidOperationException("Clipboard unavailable");
            clipboard.PrimaryClip = ClipData.NewPlainText("SH-023 local test", ProbeEngine.Diagnostics(this));
            Toast.MakeText(this,"Diagnostic counts and times copied",ToastLength.Short)?.Show();
        });
        AddButton("Reset local test", false, () =>
        {
            new AlertDialog.Builder(this).SetTitle("Reset local test?")
                .SetMessage("Stops background work and clears all probe observations.")
                .SetNegativeButton("Cancel", (_, _) => {})
                .SetPositiveButton("Reset", (_, _) => { ProbeEngine.Reset(this); _contact.Text="No contact selected"; Render(); })
                .Show();
        });
        SetContentView(scroll);
        Render();
    }

    protected override void OnResume() { base.OnResume(); if (_state is not null) Render(); }

    TextView AddText(string value, int sp, Color color, bool bold = false)
    {
        var t = new TextView(this) { Text = value, TextSize = sp };
        t.SetTextColor(color);
        if (bold) t.SetTypeface(Typeface.Default, TypefaceStyle.Bold);
        var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        lp.TopMargin = Dp(8); lp.BottomMargin = Dp(5);
        _root.AddView(t, lp);
        return t;
    }

    Button AddButton(string text, bool primary, Action onClick)
    {
        var b = new Button(this) { Text = text, TextSize = 15 };
        b.SetAllCaps(false);
        b.SetTextColor(primary ? Color.White : Forest);
        var bg = new GradientDrawable();
        bg.SetColor(primary ? Forest : Color.White);
        bg.SetCornerRadius(Dp(12));
        if (!primary) bg.SetStroke(Dp(1), Color.ParseColor("#CDDCD2"));
        b.Background = bg;
        b.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));
        var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        lp.TopMargin = Dp(7); lp.BottomMargin = Dp(5);
        _root.AddView(b,lp);
        b.Click += (_,_) => { try { onClick(); } catch { ShowError(); } };
        return b;
    }

    void ShowError() => Toast.MakeText(this,"This step could not complete. Check access and try again.",ToastLength.Long)?.Show();
    void Render()
    {
        try
        {
            var s = ProbeEngine.Read(this); bool access = ProbeEngine.HasAccess(this);
            _state.Text = s.Running ? "Local observation on" : "Local observation off";
            _access.Text = access
                ? "Usage Access granted. Only lock-screen dismissal times are treated as automatic candidates; they don't identify the user."
                : "Optional: grant Usage Access to observe lock-screen events. Manual confirmation works without it.";
            _detail.Text = $"Manual confirmation: {ProbeEngine.Time(s.LastManual)} ({s.ManualCount})\n" +
                $"Unlock candidate: {ProbeEngine.Time(s.LastCandidate)} ({s.CandidateCount})\n" +
                $"Last background run: {ProbeEngine.Time(s.LastWorker)} ({s.BackgroundRuns})\n" +
                $"Last scan coverage: {(s.SuccessfulScans == 0 ? "Not observed" : ProbeEngine.Time(s.LastScanEnd))} ({s.SuccessfulScans} scans)\n" +
                $"Screen wakes ignored: {s.WakeCount} · Foreground transitions ignored: {s.ForegroundCount}\n" +
                $"Coverage gaps: {s.GapCount} · {s.Status}\nServer connection: disabled in this build";
            _start.Enabled = !s.Running && access; _stop.Enabled = s.Running; _scan.Enabled = s.Running;
        }
        catch { _state.Text = "Local state unavailable"; ShowError(); }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != PickEmail) return;
        if (resultCode != Result.Ok || data?.Data is null) { _contact.Text = "Selection cancelled"; return; }
        try
        {
            using var cursor = ContentResolver!.Query(data.Data, new[] { "data1", "display_name" }, null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                int emailIndex = cursor.GetColumnIndex("data1");
                int nameIndex = cursor.GetColumnIndex("display_name");
                string? email = emailIndex >= 0 ? cursor.GetString(emailIndex) : null;
                string? name = nameIndex >= 0 ? cursor.GetString(nameIndex) : null;
                _contact.Text = string.IsNullOrWhiteSpace(email) ? "No email available; manual entry needed." :
                    $"Selected locally: {name ?? "(name unavailable)"}\n{email}\nNot saved or included in diagnostics.";
            }
            else _contact.Text = "Selection unavailable; manual entry needed.";
        }
        catch { _contact.Text = "Contact provider refused selected data; manual entry needed."; }
    }
}
