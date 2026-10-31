// Showcase entry point. Filled in from batch 3 on.
if (args.Length > 0 && args[0] is "--design" or "--design-preview")
    return Consolette.Showcase.DesignPreview.Run(args[1..]);
if (Environment.GetEnvironmentVariable("DESIGN_DIRECTION") is { } dd && !string.IsNullOrEmpty(dd))
    return Consolette.Showcase.DesignPreview.Run(new[] { dd });

Consolette.Showcase.Runner.Run(args);
return 0;