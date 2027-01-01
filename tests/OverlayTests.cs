using System;
using System.Drawing;
using System.IO;

static class OverlayTests
{
    static void Assert(bool ok, string label)
    {
        if (!ok)
            throw new Exception("Overlay: " + label);
    }

    public static void Run()
    {
        Hover();
        Simulation();
        Playback();
        string file = Path.GetFullPath("qa/overlay.json");
        var config = new OverlaySettings(file);
        Assert(config.Current.enabled && config.Current.corner == 1 && config.Current.size == 1, "default placement");
        for (int i = 0; i < 4; i++)
        {
            config.Apply("move");
            Assert(config.Current.corner == (i + 2) % 4, "clockwise");
        }
        config.Apply("corner3");
        config.Apply("size2");
        config.Apply("off");
        config.Apply("size9");
        config.Apply("corner10");
        var copy = new OverlaySettings(file);
        Assert(!copy.Current.enabled && copy.Current.size == 2 && copy.Current.corner == 3, "restart and invalid commands");
        copy.Apply("on");
        Assert(copy.Current.enabled, "reactivate");
        var view = new VideoArea { x = .1, y = .2, w = .8, h = .6, aspect = 2 };
        view.For(new Entry(), Int32.MaxValue - 90);
        Assert(view.Fresh(Int32.MinValue + 20) && !view.Fresh(Int32.MinValue + 3000), "expired frames and clock wrap");
        var window = new Rectangle(-40, 110, 1020, 540);
        var client = new Rectangle(-30, 140, 1000, 500);
        var crop = view.Crop(new Size(1530, 810), window, client);
        Assert(crop == new Rectangle(165, 195, 1200, 450), "video crop and DPI");
        Assert(view.Crop(new Size(1020, 540), window, new Rectangle(0, 0, 720, 480)).IsEmpty, "reject stale aspect");
        view.w = .995;
        Assert(view.For(new Entry(), 0) == null, "reject video extending beyond client");
        view.w = Double.NaN;
        Assert(view.For(new Entry(), 0) == null, "reject invalid data");
        foreach (var area in new[] { new Rectangle(0, 0, 1280, 672), new Rectangle(24, 37, 1366, 720),
            new Rectangle(-1920, 0, 1920, 1040), new Rectangle(0, 0, 3840, 2100), new Rectangle(345, 55, 740, 500) })
        {
            foreach (var movie in new[] { new Size(1920, 1080), new Size(1080, 1920), new Size(2560, 1080) })
            for (int i = 0; i < 4; i++)
            {
                int previous = 0;
                for (int k = 0; k < 3; k++)
                {
                    var options = new OverlayOptions { size = k, corner = i };
                    var r = GuideOverlay.Place(area, movie, options, 30);
                    Assert(r.Width >= previous && area.Contains(r) && r.Height > 30, "fully visible and ordered sizes");
                    Assert(Math.Abs(r.Width - (r.Height - 30) * (double)movie.Width / movie.Height) < 2, "preserve aspect");
                    Assert((r.Left + r.Right > area.Left + area.Right) == (i == 1 || i == 2), "horizontal anchor");
                    Assert((r.Top + r.Bottom > area.Top + area.Bottom) == (i >= 2), "vertical anchor");
                    var video = new Rectangle(r.X, r.Y, r.Width, r.Height - 30);
                    var button = OpenPlayerButton.Place(video, 30);
                    Assert(video.Contains(button) && button.Width > 0 && button.Height > 0, "open button stays inside video");
                    Assert(button.Right + button.Left >= video.Left + video.Right &&
                        button.Top + button.Bottom <= video.Top + video.Bottom, "top right even on negative coordinates");
                    previous = r.Width;
                }
            }
            foreach (float initial in new[] { 1f, 1.25f, 1.5f, 2f })
            {
                float scale = initial;
                int height = Remote.FitPanel(area.Size, 48, ref scale);
                Assert(scale <= initial && height >= 470 && height <= 612 &&
                    height * scale + 48 <= area.Height && 608 * scale <= area.Width, "panel fits work area");
            }
        }
        Console.WriteLine("PASS single display, 4 corners, 3 sizes, DPI and crop, small laptops, stale sources and persistent settings");
    }

    static void Hover()
    {
        // Inspect the actual form styles without showing any windows on the test desktop.
        var styles = typeof(System.Windows.Forms.Control).GetProperty("CreateParams",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        using (var view = new GuideOverlay())
        using (var button = new OpenPlayerButton())
        {
            var overlayStyle = ((System.Windows.Forms.CreateParams)styles.GetValue(view)).ExStyle;
            var buttonStyle = ((System.Windows.Forms.CreateParams)styles.GetValue(button)).ExStyle;
            const int noFocusTop = 0x08000008, transparent = 0x20;
            Assert((overlayStyle & (noFocusTop | transparent)) == (noFocusTop | transparent), "video passes pointer input");
            Assert((buttonStyle & (noFocusTop | transparent)) == noFocusTop, "only button takes clicks without activation");
            view.UpdateHover(view.Location);
            Assert(view.Opacity > .99 && view.OwnedForms.Length == 0, "hidden view ignores hover");
        }
        Console.WriteLine("PASS hover target, click-through video, non-activating player button");
    }

    static void Simulation()
    {
        var path = Path.GetFullPath("qa/simulation.json");
        var guide = new Guide(path);
        var config = guide.Overlay;
        Assert(!config.Simulating && config.UseSingleScreen(1) && !config.UseSingleScreen(2), "normal screen detection");
        config.Apply("corner3");
        config.Apply("off");
        var original = config.Current;
        config.Simulate(true);
        Assert(config.Simulating && config.UseSingleScreen(1) && config.UseSingleScreen(2) && config.UseSingleScreen(3),
            "debug mode supports all screen counts");
        Assert(config.Current.enabled && config.Current.corner == 3, "temporary preview starts enabled");
        guide.Request("overlay", "move");
        Assert(guide.commands.TryDequeue(out var move) && move.key == "simulation", "tray and keyboard tag preview commands");
        guide.ApplyOverlay(move);
        guide.ApplyOverlay(new GuideCommand { op = "overlay", key = "simulation", id = "size2" });
        guide.ApplyOverlay(new GuideCommand { op = "overlay", key = "simulation", id = "off" });
        config.Simulate(true);
        Assert(config.Current.corner == 0 && config.Current.size == 2 && !config.Current.enabled, "temporary changes and repeat on");
        Assert(guide.ApplyOverlay(new GuideCommand { op = "overlay", id = "on" }) == "" && !config.Current.enabled,
            "old normal command ignored during test");
        var fresh = new OverlaySettings(path + ".overlay.json");
        Assert(!fresh.Simulating && !fresh.Current.enabled && fresh.Current.size == 1 && fresh.Current.corner == 3,
            "simulation and temporary layout never persisted");
        config.Simulate(false);
        Assert(config.Current == original && !config.UseSingleScreen(2) && config.UseSingleScreen(1), "restore physical screens");
        Assert(config.Apply("move", true) == "" && config.Current == original, "ignore late test command");
        Console.WriteLine("PASS simulated single display, temporary layout, delayed commands and restart");
    }

    static void Playback()
    {
        var file = Path.GetFullPath("qa/single-watch.json");
        var guide = new Guide(file);
        guide.Overlay.Simulate(true);
        var entry = new Entry
        {
            owner = "431073645", bv = "BVDemo000372", cid = "8208", p = 2, len = 250,
            title = "原神测试攻略", part = "测试分 P", sec = 14, paused = true, visible = false
        };
        var state = new GuideState
        {
            now = entry,
            viewport = new VideoArea { w = .75, h = .75, aspect = 1.6 }
        };
        guide.ReadPlayback(state, 81);
        Assert(guide.Current == null && guide.Preview?.Guide == entry, "hidden player alone is not watched");
        guide.DisplayedGuide = entry.bv + "_8209";
        guide.ReadPlayback(state, 82);
        Assert(guide.Current == null, "wrong part is not watched");
        guide.DisplayedGuide = entry.Id;
        guide.ReadPlayback(state, 83);
        Assert(guide.Current != null && guide.Library.Sample(guide.Current), "shown paused part is watched");
        Assert(new Guide(file).Library.Find(entry.Id)?.sec == 14, "pause behind game persists");
        entry.visible = false;
        state.showing = true;
        guide.ReadPlayback(state, 84);
        Assert(guide.Preview == null && guide.Current == null, "do not show menu");
        state.showing = false;
        state.ended = true;
        guide.ReadPlayback(state, 85);
        Assert(guide.Preview == null, "do not show end card");
        state.ended = false;
        guide.Overlay.Apply("off", true);
        guide.ReadPlayback(state, 86);
        Assert(guide.Preview == null && guide.Current == null, "user opt-out");
        guide.Overlay.Apply("on", true);
        entry.owner = "1";
        entry.visible = true;
        state.blockedCreator = true;
        guide.ReadPlayback(state, 87);
        Assert(guide.BlockedCreator, "reason available without recording a blocked video");
        Assert(guide.Preview == null && guide.OpenGuide == null && guide.Current == null, "reject other authors");
        guide.ReadPlayback(new GuideState(), 88);
        Assert(!guide.BlockedCreator, "clear author hint on playback change");
        Console.WriteLine("PASS single-screen playback, paused progress behind game, exact part, author and visibility");
    }
}
