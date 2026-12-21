using System.Text.RegularExpressions;
using ClubManagement.Business.Interfaces;
using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using ClubManagement.Models.Responses;

namespace ClubManagement.Business.Services;

/// <summary>
/// Counter Management: legacy FrmCounterManagement. The desktop finds its counter by the PC's MAC address
/// (BackOfficeLogin / ChooseOfficeUI), which is why a MAC may belong to one counter only.
/// </summary>
public class CounterService : ICounterService
{
    private const int DefaultCopies = 1;     // legacy: an empty copy box saves 1
    private const int MaxCopies = 100;       // the largest value in use
    private const int UserNameMax = 30;      // CounterList.UserName

    private static readonly Regex MacPattern = new("^[0-9A-F]{12}$", RegexOptions.Compiled);
    private static readonly Regex MacSeparators = new(@"[\s:\-\.]", RegexOptions.Compiled);

    private readonly ICounterRepository _counters;

    public CounterService(ICounterRepository counters)
    {
        _counters = counters;
    }

    public async Task<CountersResponse> GetAsync() => new()
    {
        Counters = await _counters.GetAllAsync(),
        NextCounterId = await _counters.GetNextCounterIdAsync()
    };

    public async Task<Result<CounterDto>> SaveAsync(SaveCounterRequest request, string userId)
    {
        // Stored the way Windows reports it (GetPhysicalAddress): 12 upper-case hex digits, no separators.
        var mac = NormalizeMac(request.MacAddress);
        if (mac.Length == 0)
        {
            return Result<CounterDto>.Fail("Enter the MAC address.");
        }
        if (!MacPattern.IsMatch(mac))
        {
            return Result<CounterDto>.Fail("MAC Address Must be 12 Characters long (0-9, A-F).");
        }

        var copies = request.InvoicePrintCopy ?? DefaultCopies;
        if (copies is < 1 or > MaxCopies)
        {
            return Result<CounterDto>.Fail($"Invoice print copies must be a whole number from 1 to {MaxCopies}.");
        }

        var userName = userId.Length > UserNameMax ? userId[..UserNameMax] : userId;
        var counterId = request.CounterId?.Trim() ?? string.Empty;

        CounterSaveStatus status;
        if (counterId.Length == 0)
        {
            (status, counterId) = await _counters.InsertAsync(mac, copies, userName);
        }
        else
        {
            status = await _counters.UpdateAsync(counterId, mac, copies, userName);
        }

        return status switch
        {
            CounterSaveStatus.Saved => Saved(new CounterDto { CounterId = counterId, MacAddress = mac, InvoicePrintCopy = copies }),
            CounterSaveStatus.MacExists => Result<CounterDto>.Fail("MAC Address Already Exists"),
            CounterSaveStatus.CounterIdExists => Result<CounterDto>.Fail($"Counter ID {counterId} already exists. Reload the page and try again."),
            _ => Result<CounterDto>.Fail($"Counter {counterId} was not found. Reload the page and try again.")
        };
    }

    private static Result<CounterDto> Saved(CounterDto counter)
    {
        var result = Result<CounterDto>.Success(counter);
        result.Messages.Add($"Counter {counter.CounterId} saved.");
        return result;
    }

    private static string NormalizeMac(string? value) => MacSeparators.Replace(value ?? string.Empty, string.Empty).ToUpperInvariant();
}
