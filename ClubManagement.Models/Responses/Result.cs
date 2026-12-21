namespace ClubManagement.Models.Responses;

/// <summary>Common response wrapper, same shape as the TailoringApi Result.</summary>
public class Result
{
    public bool Succeeded { get; set; }
    public bool HasError { get; set; }
    public List<string> Messages { get; set; } = new();

    public static Result Success(string message = "")
    {
        var result = new Result { Succeeded = true };
        if (!string.IsNullOrWhiteSpace(message)) result.Messages.Add(message);
        return result;
    }

    public static Result Fail(string message)
    {
        var result = new Result { HasError = true };
        if (!string.IsNullOrWhiteSpace(message)) result.Messages.Add(message);
        return result;
    }
}

public class Result<T> : Result
{
    public T? Data { get; set; }

    public static Result<T> Success(T data) => new() { Succeeded = true, Data = data };

    public static new Result<T> Fail(string message)
    {
        var result = new Result<T> { HasError = true };
        if (!string.IsNullOrWhiteSpace(message)) result.Messages.Add(message);
        return result;
    }
}
