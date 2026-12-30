namespace TNTTBD.Services.Application.Dashboard.Queries;

/// <param name="Today">Caller's local date; defaults to the server's UTC date.</param>
public record GetDashboardSummaryQuery(DateOnly? Today = null);
