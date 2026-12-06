// Writes the website into a folder: --site <dir>, "site" when no folder is given.
int siteIdx = Array.IndexOf(args, "--site");
if (siteIdx >= 0)
{
    string dir = siteIdx + 1 < args.Length && !args[siteIdx + 1].StartsWith('-') ? args[siteIdx + 1] : "site";
    Consolette.Showcase.Catalog.SiteGenerator.Generate(dir);
    Console.WriteLine($"Site written to {Path.GetFullPath(dir)}");
    return 0;
}

return Consolette.Showcase.Runner.Run(args);
