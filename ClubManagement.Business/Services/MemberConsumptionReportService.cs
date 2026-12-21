using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Member Wise Consumption Report (legacy FrmMemberWiseConsumptionController, R033): the RawMaterial Consumption
/// Report limited to one master member's sales (or all members). Details lists the raw materials by invoice;
/// Summary adds them up per sold item on the page and lists the non-inventory items the member bought.
/// </summary>
public class MemberConsumptionReportService : IMemberConsumptionReportService
{
    private readonly IMemberConsumptionReportRepository _reports;
    private readonly IReportHeaderService _header;

    public MemberConsumptionReportService(IMemberConsumptionReportRepository reports, IReportHeaderService header)
    {
        _reports = reports;
        _header = header;
    }

    public Task<List<MemberConsumptionReportMember>> GetMembersAsync() => _reports.GetMasterMembersAsync();

    public async Task<Result<MemberConsumptionReport>> GetReportAsync(MemberConsumptionReportRequest request, string generatedBy)
    {
        var error = CheckRequest(request);
        if (error is not null)
        {
            return Result<MemberConsumptionReport>.Fail(error);
        }

        var prvCusId = (request.PrvCusId ?? string.Empty).Trim();
        MemberConsumptionReportMember? member = null;
        if (!string.Equals(prvCusId, MemberConsumptionReportMember.All, StringComparison.OrdinalIgnoreCase))
        {
            member = await _reports.GetMasterMemberAsync(prvCusId);
            if (member is null)
            {
                return Result<MemberConsumptionReport>.Fail("Choose a member from the list.");
            }
            prvCusId = member.PrvCusId;
        }
        else
        {
            prvCusId = MemberConsumptionReportMember.All;
        }

        var from = request.FromDate!.Value.Date;
        var to = request.ToDate!.Value.Date;
        var report = new MemberConsumptionReport
        {
            Member = member,
            Rows = await _reports.GetConsumptionAsync(from, to, request.GroupId, request.RawMaterialId, request.KitchenId, prvCusId)
        };
        if (request.Summary)
        {
            report.NonInventory = (await _reports.GetNonInventorySalesAsync(from, to, request.KitchenId, prvCusId))
                .OrderBy(r => r.CategoryName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.ItemName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        return Result<MemberConsumptionReport>.Success(await _header.FillAsync(report, generatedBy));
    }

    private static string? CheckRequest(MemberConsumptionReportRequest request)
    {
        if (request.FromDate is null)
        {
            return "Choose the start date.";
        }
        if (request.ToDate is null)
        {
            return "Choose the end date.";
        }
        if (request.FromDate.Value.Date > request.ToDate.Value.Date)
        {
            return "Start date can't be later than end date.";
        }
        if (request.GroupId != -1 && request.GroupId <= 0)
        {
            return "Choose a raw material group.";
        }
        if (request.RawMaterialId != -1 && request.RawMaterialId <= 0)
        {
            return "Choose a raw material.";
        }
        if (request.KitchenId != -1 && request.KitchenId <= 0)
        {
            return "Choose a kitchen.";
        }
        if (string.IsNullOrWhiteSpace(request.PrvCusId) || request.PrvCusId.Trim().Length > 20)
        {
            return "Choose a member from the list.";
        }
        return null;
    }
}
