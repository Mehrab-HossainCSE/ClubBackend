namespace ClubManagement.Api.Services;

/// <summary>
/// The company logo (Company Setup), kept on the API server under wwwroot/uploads/company/ and served at
/// /uploads/company/... CompanyInfo.ImageUrl holds that path; the HTML reports print it in their heading.
/// </summary>
public class CompanyLogoStorage
{
    public const long MaxBytes = 2 * 1024 * 1024;
    public const string RequestPath = "/uploads";
    private const string CompanyFolder = "company";
    private static readonly string UrlPrefix = $"{RequestPath}/{CompanyFolder}/";

    public CompanyLogoStorage(IWebHostEnvironment environment)
    {
        UploadsRoot = Path.Combine(environment.ContentRootPath, "wwwroot", "uploads");
        Directory.CreateDirectory(Path.Combine(UploadsRoot, CompanyFolder));
    }

    /// <summary>wwwroot/uploads on disk, served at /uploads.</summary>
    public string UploadsRoot { get; }

    /// <summary>Checks the file is a PNG, JPEG, GIF, WebP or BMP picture by its content and saves it with a new name.</summary>
    public async Task<(string? Url, string? Problem)> SaveAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return (null, "Choose the logo picture.");
        }
        if (file.Length > MaxBytes)
        {
            return (null, "The logo can be at most 2 MB.");
        }

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        var bytes = buffer.ToArray();
        var extension = DetectExtension(bytes);
        if (extension is null)
        {
            return (null, "Choose a PNG, JPEG, GIF, WebP or BMP picture.");
        }

        var name = $"logo-{DateTime.Now:yyyyMMddHHmmssfff}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(UploadsRoot, CompanyFolder, name), bytes);
        return (UrlPrefix + name, null);
    }

    /// <summary>Deletes a logo saved here earlier; any other path (or a missing file) is left alone.</summary>
    public void Delete(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(UrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        var name = url[UrlPrefix.Length..];
        if (name.Length == 0 || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return;
        }
        var path = Path.Combine(UploadsRoot, CompanyFolder, name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The file on disk of a logo saved here, or null.</summary>
    public string? Find(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(UrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var name = url[UrlPrefix.Length..];
        var path = Path.Combine(UploadsRoot, CompanyFolder, name);
        return name.Length > 0 && name == Path.GetFileName(name) && File.Exists(path) ? path : null;
    }

    private static string? DetectExtension(byte[] b)
    {
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A)
            return ".png";
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
            return ".jpg";
        if (b.Length >= 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8' && (b[4] == '7' || b[4] == '9') && b[5] == 'a')
            return ".gif";
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P')
            return ".webp";
        if (b.Length >= 2 && b[0] == 'B' && b[1] == 'M')
            return ".bmp";
        return null;
    }
}
