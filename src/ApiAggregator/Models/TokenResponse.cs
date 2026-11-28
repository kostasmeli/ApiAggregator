namespace ApiAggregator.Models;

public sealed record TokenResponse(string AccessToken, DateTimeOffset ExpiresAt);
