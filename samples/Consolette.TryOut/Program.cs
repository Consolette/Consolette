// Tests see numbers and letters, a person sees if a picture flickers. So this program lets a person try the library in a real window:
//   dotnet run --project samples/Consolette.TryOut -c Release
using Consolette.TryOut;

return new Tries(seconds => Thread.Sleep(TimeSpan.FromSeconds(seconds))).Run(args is [var file] ? file : "consolette-try.txt") ? 0 : 1;
