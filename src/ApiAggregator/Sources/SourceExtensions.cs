using ApiAggregator.Statistics;

namespace ApiAggregator.Sources;

public static class SourceExtensions
{
    // The explicit name matters: without it all typed clients would share the name "IExternalSource".
    public static IServiceCollection AddExternalSource<TSource>(
        this IServiceCollection services, string name, IConfigurationSection resilience)
        where TSource : class, IExternalSource
    {
        var client = services.AddHttpClient<IExternalSource, TSource>(name);
        client.AddStandardResilienceHandler(resilience);
        // Added after the resilience handler, so it sits inside it and every retry is timed.
        client.AddHttpMessageHandler(sp => new TimingHandler(sp.GetRequiredService<StatisticsStore>(), name));
        return services;
    }
}
