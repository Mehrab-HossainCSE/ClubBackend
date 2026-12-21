using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Interfaces;

public interface IRecipeReportService
{
    Task<Result<SalesReportPage>> GetAsync(RecipeReportRequest request, string generatedBy);
}
