namespace Lightkeeper.Functions.Triggers;

/// <summary>The JSON body of every answer that is not report data: what happened, why, and the correlation ID that finds its log lines.</summary>
public sealed record FunctionResponse(string Outcome, string Detail, string CorrelationId);
