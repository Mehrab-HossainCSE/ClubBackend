using System.Globalization;
using System.Text.RegularExpressions;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Supplier Management: legacy FrmSupplierEntry (same required fields and messages). Saving also writes the
/// supplier's QuickBooks vendor name to QBVendors, as legacy, in the same transaction. Delete is open to every
/// user of the page, as legacy; a supplier that purchase, receiving or return records refer to is not deleted.
/// </summary>
public class SupplierService : ISupplierService
{
    private const int UserMax = 50;   // Supplier.CreateBy
    private static readonly DateTime DoeMin = new(1900, 1, 1);

    private readonly ISupplierRepository _suppliers;

    public SupplierService(ISupplierRepository suppliers)
    {
        _suppliers = suppliers;
    }

    public async Task<SuppliersResponse> GetAsync() => new()
    {
        Suppliers = await _suppliers.GetAllAsync(),
        SupplierTypes = await _suppliers.GetSupplierTypesAsync(),
        PaymentTypes = await _suppliers.GetPaymentTypesAsync(),
    };

    public async Task<Result<SupplierDto>> SaveAsync(SaveSupplierRequest request, string userId)
    {
        // Legacy order: supplier type, name, payment type, e-mail.
        if (request.SupplierTypeId is not > 0)
            return Result<SupplierDto>.Fail("Supplier Type is required");
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return Result<SupplierDto>.Fail("Supplier name is required");
        if (request.PaymentTypeId is not > 0)
            return Result<SupplierDto>.Fail("Supplier Payment Type is required");

        var problems = new[]
        {
            SetupRules.CheckLength(name, 80, "Supplier name", out name),
            SetupRules.CheckLength(request.AccountCode, 30, "Account code", out var accountCode),
            SetupRules.CheckLength(request.Address, 150, "Address", out var address),
            SetupRules.CheckLength(request.Phone, 33, "Phone", out var phone),
            SetupRules.CheckLength(request.Email, 50, "E-mail", out var email),
            SetupRules.CheckLength(request.ContactPerson, 50, "Contact person", out var contactPerson),
            SetupRules.CheckLength(request.QbAccountName, SupplierRules.QbAccountNameMax, "QB account name", out var qbAccountName),
        };
        var problem = problems.FirstOrDefault(p => p is not null);
        if (problem is not null)
            return Result<SupplierDto>.Fail(problem);

        if (!Regex.IsMatch(phone, SupplierRules.PhonePattern))
            return Result<SupplierDto>.Fail(SupplierRules.PhoneMessage);
        if (!Regex.IsMatch(email, SupplierRules.EmailPattern))
            return Result<SupplierDto>.Fail("Invalid Email Address...");
        if (!DateTime.TryParseExact(request.Doe?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var doe)
            || doe < DoeMin)
            return Result<SupplierDto>.Fail("DOE must be a date such as 2024-01-31.");

        var supplier = new SupplierDto
        {
            Id = request.Id is > 0 ? request.Id.Value : 0,
            SupplierTypeId = request.SupplierTypeId.Value,
            Name = name,
            AccountCode = accountCode,
            Address = address,
            Phone = phone,
            Email = email,
            ContactPerson = contactPerson,
            Doe = doe.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PaymentTypeId = request.PaymentTypeId.Value,
            QbAccountName = qbAccountName,
        };

        var (status, id) = await _suppliers.SaveAsync(supplier, doe, SetupRules.FitUser(userId, UserMax));
        supplier.Id = id;
        return status switch
        {
            SupplierSaveStatus.Saved => SetupRules.Saved(supplier, "Saved Successfully"),
            SupplierSaveStatus.NameExists => Result<SupplierDto>.Fail($"A supplier named \"{name}\" already exists."),
            SupplierSaveStatus.TypeNotFound => Result<SupplierDto>.Fail("The selected supplier type no longer exists. Reload the page and choose another."),
            SupplierSaveStatus.PaymentTypeNotFound => Result<SupplierDto>.Fail("The selected payment type no longer exists. Reload the page and choose another."),
            _ => Result<SupplierDto>.Fail("This supplier was not found. Reload the page and try again."),
        };
    }

    public async Task<Result> DeleteAsync(int id)
    {
        var name = await _suppliers.GetNameAsync(id);
        if (name is null)
            return Result.Fail("This supplier was not found. Reload the page and try again.");

        var usage = await _suppliers.GetUsageAsync(id);
        if (usage.Count > 0)
            return Result.Fail($"\"{name.Trim()}\" is in use and can't be deleted: {SetupRules.UsageText(usage)}.");

        return await _suppliers.DeleteAsync(id)
            ? Result.Success("Delete Successfully")
            : Result.Fail("This supplier was not found. Reload the page and try again.");
    }
}
