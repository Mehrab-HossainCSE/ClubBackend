using ClubManagement.Business.Services;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

/// <summary>Reports > Sales Report.</summary>
public interface ISalesReportService
{
    Task<SalesReportLookups> GetLookupsAsync();
    Task<SalesReportMemberLookups> GetMemberLookupsAsync();

    /// <summary>One page of a report (or all of it, for printing).</summary>
    Task<Result<SalesReportPage>> GetAsync(SalesReportKind kind, SalesReportRequest request, string generatedBy);
}

/// <summary>Keeps generated reports for a few minutes, so the next page doesn't run the report again.</summary>
public interface ISalesReportCache
{
    SalesReportTable? Get(string key);
    void Set(string key, SalesReportTable table);
}
