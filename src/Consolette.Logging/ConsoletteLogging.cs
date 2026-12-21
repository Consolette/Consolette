using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Consolette;

/// <summary>Shows what a program writes with <see cref="ILogger"/> as lines of <see cref="UI.Log"/>.</summary>
public static class ConsoletteLogging
{
    /// <summary>
    /// Writes the lines of every <see cref="ILogger"/> with <see cref="UI.Log"/>: <c>builder.Logging.AddConsolette()</c>. They take the
    /// place of the normal console lines of .NET and go above everything that moves. The look comes from <c>UI.Log.Style(…)</c>, the levels from
    /// the settings of the program, also from "Logging:Consolette" in appsettings.json.
    /// </summary>
    /// <param name="builder">The logging of the program.</param>
    /// <param name="log">Another log than <see cref="UI.Log"/>, for example one with a look of its own.</param>
    /// <param name="fullNames">Shows the whole name of a category, "Shop.Orders.OrderService" and not only "OrderService".</param>
    public static ILoggingBuilder AddConsolette(this ILoggingBuilder builder, UiLog? log = null, bool fullNames = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // Two writers for one terminal would show every line twice, and one of them would write into the moving pictures.
        for (int i = builder.Services.Count - 1; i >= 0; i--)
        {
            ServiceDescriptor service = builder.Services[i];
            if (service.ServiceType == typeof(ILoggerProvider) && !service.IsKeyedService && service.ImplementationType?.FullName == "Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider")
                builder.Services.RemoveAt(i);
        }

        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ILoggerProvider, LogBridge>(_ => new LogBridge(log ?? UI.Log, fullNames)));
        return builder;
    }
}
