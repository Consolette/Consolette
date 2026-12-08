// Writes the website into a folder: --site <dir>, "site" when no folder is given.
// --base-url <address> adds the site map and the addresses for search engines.
int siteIdx = Array.IndexOf(args, "--site");
if (siteIdx >= 0)
{
    string dir = siteIdx + 1 < args.Length && !args[siteIdx + 1].StartsWith('-') ? args[siteIdx + 1] : "site";
    Consolette.Showcase.Catalog.SiteGenerator.Generate(dir, args.SkipWhile(a => a != "--base-url").ElementAtOrDefault(1));
    Console.WriteLine($"Site written to {Path.GetFullPath(dir)}");
    return 0;
}

return Consolette.Showcase.Runner.Run(args);
