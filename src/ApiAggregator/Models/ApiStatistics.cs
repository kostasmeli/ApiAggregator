namespace ApiAggregator.Models;

public record Bucket(int Count, long AverageMs);

public record Buckets(Bucket Fast, Bucket Average, Bucket Slow);

public record ApiStatistics(string Api, int TotalRequests, int FailedRequests, long AverageMs, Buckets Buckets);
