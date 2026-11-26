// ThemeManager.Current is one global value. Tests that switch it must not run at the same
// time as tests that read colors, or a correct build fails now and then.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
