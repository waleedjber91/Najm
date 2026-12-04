namespace Najm.BuildingBlocks.Infrastructure.Web;

/// <summary>Leaves an admin write out of the audit log (for calls that change nothing, like price quotes).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class NoAuditAttribute : Attribute;
