using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DesktopLayouts;

internal static class LayoutTests
{
    public static void Main(string[] args)
    {
        string archivePath = Path.Combine(args[0], "layouts.xml");
        var archive = new LayoutStore(archivePath);
        CheckOldArchive(archive, archivePath);
        CheckBackupMerge(archive);
        CheckTransitions();
        CheckLanguage();
        Console.WriteLine("Layout archive, backup merge, display transition and language checks passed.");
    }

    private static void CheckOldArchive(LayoutStore archive, string path)
    {
        File.WriteAllText(path, "<ArrayOfLayout><Layout><Name>旧布局</Name><DisplaySignature>legacy</DisplaySignature>"
            + "<DisplayCount>2</DisplayCount><SpacingX>80</SpacingX><SpacingY>80</SpacingY><Icons>"
            + "<IconPosition><Identity>name:icon</Identity><X>-120</X><Y>-90</Y></IconPosition>"
            + "</Icons></Layout></ArrayOfLayout>");
        Layout layout = archive.Read().Single();
        Require(layout.Name == "旧布局" && layout.Icons[0].X == -120 && layout.Icons[0].Y == -90,
            "Read an old XML archive with signed coordinates");
        Require(!layout.IsDefault && !archive.AutoRestoreEnabled, "Older archives start without auto-restore");
        archive.AutoRestoreEnabled = true;
        Require(new LayoutStore(path).AutoRestoreEnabled, "Persist auto-restore preference");
        archive.AutoRestoreEnabled = false;
        Require(!new LayoutStore(path).AutoRestoreEnabled, "Clear auto-restore preference");
    }

    private static void CheckBackupMerge(LayoutStore archive)
    {
        var active = new Layout
        {
            Name = "Office", DisplayCount = 2, DisplaySignature = "geometry",
            DisplayKey = "display A", IsDefault = true,
            Icons = new List<IconPosition> { new IconPosition { Identity = "name:item", X = -50, Y = 10 } }
        };
        Layout otherDisplay = active.WithDefault("display B", true);
        otherDisplay.Name = "Home";
        var merged = LayoutStore.Merge(new List<Layout> { active },
            new List<Layout> { active.WithName("office"), otherDisplay });
        Require(merged.Count == 3, "Add both layouts");
        Require(merged[0].IsDefault && merged[1].Name == "office (2)" && !merged[1].IsDefault,
            "Preserve local layout and default on merge conflicts");
        Require(merged[2].IsDefault, "Preserve default for another display");
        archive.Save(merged);
        Require(archive.Read().Count == 3, "Merged archive round trips");
        Require(active.IsDefault && active.Name == "Office", "Imported settings do not mutate the source");
    }

    private static void CheckTransitions()
    {
        var displays = new DisplayTransitions();
        displays.UseCurrent("single");
        Require(!displays.Observe("A") && !displays.Observe("A") && !displays.Observe("A"), "Wait for a stable setup");
        Require(displays.Observe("A") && !displays.Observe("A"), "Restore once per transition");
        Require(!displays.Observe("B"), "Wait for the next setup");
        displays.UseCurrent("B");
        Require(Enumerable.Range(0, 6).All(index => !displays.Observe("B")), "Keep a manual restore on the same display");
        Require(!displays.Observe("A") && !displays.Observe(null) && !displays.Observe("A"),
            "Start settling again when display information is interrupted");
    }

    private static void CheckLanguage()
    {
        Localization.Initialize(new[] { "--language=en" });
        Require(Localization.LayoutName("单屏") == "Single screen", "English preset");
        Require(Localization.LayoutName("工作桌") == "工作桌", "Custom names are preserved");
        Localization.Initialize(new[] { "--language=zh" });
        Require(Localization.LayoutName("单屏") == "单屏", "Chinese preset");
    }

    private static void Require(bool result, string check)
    {
        if (!result)
            throw new InvalidOperationException(check);
    }
}
