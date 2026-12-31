// Writes the website into a folder: --site <dir>, "site" when no folder is given.
// --base-url <address> adds the site map and the addresses for search engines.
// --program <folder> adds the program with which people try the components out. It comes from:
//   dotnet publish samples/Consolette.Web -c Release -o <folder>
// --released <file> marks every option that is not in the package on nuget.org yet. The file is the Consolette.xml in this package.
int siteIdx = Array.IndexOf(args, "--site");
if (siteIdx >= 0)
{
    string dir = siteIdx + 1 < args.Length && !args[siteIdx + 1].StartsWith('-') ? args[siteIdx + 1] : "site";
    Consolette.Showcase.Catalog.SiteGenerator.Generate(dir, After("--base-url"), program: After("--program"), released: After("--released"));
    Console.WriteLine($"Site written to {Path.GetFullPath(dir)}");
    return 0;

    string? After(string option) => args.SkipWhile(a => a != option).ElementAtOrDefault(1);
}

// Draws the pictures of README.md: --pictures docs/images.
if (args is ["--pictures", var folder])
{
    Consolette.Showcase.Catalog.ReadmePictures.Write(folder);
    return 0;
}

// Writes the code and the pictures of everything that can be tried out into a file, for tests/docs/check_play.py: --plays <file>.
if (args is ["--plays", var plays])
{
    Consolette.Showcase.PlayExport.Write(plays);
    return 0;
}

return Consolette.Showcase.Runner.Run(args);
