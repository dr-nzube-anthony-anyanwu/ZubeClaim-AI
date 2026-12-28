namespace ZubeClaim.Domain;

/// <summary>A business rule was broken. The message is written for the user and must hold no private data.</summary>
public sealed class DomainRuleException(string message) : Exception(message);
