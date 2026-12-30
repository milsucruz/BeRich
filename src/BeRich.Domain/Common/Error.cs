namespace BeRich.Domain.Common;

/// <summary>An expected business failure. The code is stable and exposed by the API.</summary>
public sealed record Error(string Code, string Message);
