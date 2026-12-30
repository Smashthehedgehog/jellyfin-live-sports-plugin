using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SportsCenter.Jellyfin;

/// <summary>
/// Registers the TV-friendly Sports Center page in Jellyfin's user navigation menu
/// when the optional Plugin Pages integration is installed.
///
/// Plugin Pages is loaded in a separate AssemblyLoadContext, so its API is invoked
/// through reflection rather than taking a binary dependency on another plugin.
/// </summary>
public sealed class PluginPageRegistrationService(ILogger<PluginPageRegistrationService> logger) : BackgroundService
{
    private const string PluginPagesAssemblyName = "Jellyfin.Plugin.PluginPages";
    private const string FileTransformationAssemblyName = "Jellyfin.Plugin.FileTransformation";
    private const string PluginPagesInterfaceName = "Jellyfin.Plugin.PluginPages.PluginInterface";
    private const string PageId = "sports-center";
    private const string PagePayload = """
        {
          "id": "sports-center",
          "url": "/SportsCenter/tab.html",
          "displayText": "Sports Center",
          "icon": "sports_soccer"
        }
        """;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Jellyfin may load third-party plugins after this plugin's hosted services start.
        // Retry briefly instead of making load order a hard dependency.
        for (var attempt = 0; attempt < 60 && !stoppingToken.IsCancellationRequested; attempt++)
        {
            var pagesAssembly = AssemblyLoadContext.All
                .SelectMany(context => context.Assemblies)
                .FirstOrDefault(assembly => assembly.GetName().Name == PluginPagesAssemblyName);

            if (pagesAssembly is not null)
            {
                var hasFileTransformation = AssemblyLoadContext.All
                    .SelectMany(context => context.Assemblies)
                    .Any(assembly => assembly.GetName().Name == FileTransformationAssemblyName);
                if (!hasFileTransformation)
                {
                    logger.LogWarning("Plugin Pages is loaded, but File Transformation was not detected. The Sports Center navigation entry may not be injected into Jellyfin Web until a compatible File Transformation plugin is installed.");
                }

                RegisterPage(pagesAssembly);
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ConfigureAwait(false);
        }

        if (!stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation(
                "The optional Plugin Pages plugin was not detected. To add Sports Center to Jellyfin's user navigation (including the LG webOS client), install compatible File Transformation and Plugin Pages 3.x releases, then restart Jellyfin.");
        }
    }

    private void RegisterPage(Assembly pagesAssembly)
    {
        try
        {
            var pluginInterface = pagesAssembly.GetType(PluginPagesInterfaceName, throwOnError: false);
            if (pluginInterface is null)
            {
                logger.LogWarning("Plugin Pages is loaded, but its public PluginInterface type was not found.");
                return;
            }

            var registerMethod = pluginInterface.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(method => method.Name == "RegisterPage"
                    && method.GetParameters().Length == 1
                    && method.GetParameters()[0].ParameterType.FullName == "Newtonsoft.Json.Linq.JObject");

            if (registerMethod is null)
            {
                logger.LogWarning("Plugin Pages is loaded, but RegisterPage(JObject) is unavailable. Install Plugin Pages 3.0.0.0 or newer.");
                return;
            }

            // Build the JObject using the exact Newtonsoft type expected by the plugin's
            // isolated load context. This avoids a direct reference to another plugin's DLL.
            var jsonObjectType = registerMethod.GetParameters()[0].ParameterType;
            var parseMethod = jsonObjectType.GetMethod(
                "Parse",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: [typeof(string)],
                modifiers: null);

            if (parseMethod?.Invoke(null, [PagePayload]) is not { } payload)
            {
                logger.LogWarning("Could not create the Plugin Pages registration payload.");
                return;
            }

            registerMethod.Invoke(null, [payload]);
            logger.LogInformation("Registered the {PageId} page in Jellyfin's user navigation menu.", PageId);
        }
        catch (TargetInvocationException exception)
        {
            logger.LogError(exception.InnerException ?? exception, "Plugin Pages rejected the Sports Center navigation registration.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not register Sports Center in Jellyfin's user navigation menu.");
        }
    }
}
