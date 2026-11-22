// Showcase entry point. Filled in from batch 3 on.
if (args.Length > 0 && args[0] is "--design" or "--design-preview")
    return Consolette.Showcase.DesignPreview.Run(args[1..]);

// generate the static website. --site <dir> (dir defaults to "site").
int siteIdx = Array.IndexOf(args, "--site");
if (siteIdx >= 0)
{
    string dir = siteIdx + 1 < args.Length && !args[siteIdx + 1].StartsWith('-') ? args[siteIdx + 1] : "site";
    Consolette.Showcase.Catalog.SiteGenerator.Generate(dir);
    Console.WriteLine($"Site written to {Path.GetFullPath(dir)}");
    return 0;
}
if (Environment.GetEnvironmentVariable("DESIGN_DIRECTION") is { } dd && !string.IsNullOrEmpty(dd))
    return Consolette.Showcase.DesignPreview.Run(new[] { dd });

Consolette.Showcase.Runner.Run(args);
return 0;