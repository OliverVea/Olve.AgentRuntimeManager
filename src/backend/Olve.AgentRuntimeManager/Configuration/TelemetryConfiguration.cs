using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Olve.AgentRuntimeManager.Configuration;

public static class TelemetryConfiguration
{
    public static void ConfigureTelemetry(this WebApplicationBuilder builder)
    {
        // Off unless an endpoint is set; an empty one (an env var cleared to "") is off too, not a crash
        // on a relative URI.
        var endpoint = builder.Configuration["OpenTelemetry:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint)) return;

        var serviceName = builder.Configuration["Telemetry:ServiceName"] ?? "olve-arm";
        var protocol = builder.Configuration["OpenTelemetry:Protocol"];

        var baseEndpoint = endpoint.TrimEnd('/');

        void ConfigureOtlp(OtlpExporterOptions options, string signalPath)
        {
            options.Endpoint = new Uri($"{baseEndpoint}{signalPath}");

            if (string.Equals(protocol, "http", StringComparison.OrdinalIgnoreCase))
            {
                options.Protocol = OtlpExportProtocol.HttpProtobuf;
            }
        }

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddOtlpExporter(o => ConfigureOtlp(o, "/v1/traces")))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddOtlpExporter(o => ConfigureOtlp(o, "/v1/metrics")));

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.AddOtlpExporter(o => ConfigureOtlp(o, "/v1/logs"));
            logging.IncludeFormattedMessage = true;
        });
    }
}
