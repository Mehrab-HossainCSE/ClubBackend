using ClubManagement.Data.Interfaces;
using ClubManagement.Models.BackOffice;
using Dapper;

namespace ClubManagement.Data.Repositories;

/// <summary>Legacy FrmCompanyInformation: CompanyInfo holds one row, with no key.</summary>
public class CompanyRepository : ICompanyRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CompanyRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // FrmCompanyInformation.GetCompanyInfo: Select * from [CompanyInfo] (first row)
    public async Task<CompanyInfoDto?> GetAsync()
    {
        const string sql = @"
SELECT TOP 1 ISNULL(CompanyName, '')    AS CompanyName,
             ISNULL(CompanyAddress, '') AS CompanyAddress,
             ISNULL(VATRegNo, '')       AS VATRegNo,
             ISNULL(OwnerInfo, '')      AS OwnerInfo,
             ISNULL(ImageUrl, '')       AS ImageUrl
FROM   dbo.CompanyInfo";
        using var db = _connectionFactory.CreateConnection();
        return await db.QueryFirstOrDefaultAsync<CompanyInfoDto>(sql);
    }

    // FrmCompanyInformation.btnSave_Click: update every row when one exists (no WHERE, as legacy), else insert.
    // ImageUrl (the logo) is not written here: the logo is uploaded on its own (SetImageUrlAsync).
    public async Task SaveAsync(CompanyInfoDto company)
    {
        const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.CompanyInfo)
    UPDATE dbo.CompanyInfo
    SET    CompanyName = @CompanyName, CompanyAddress = @CompanyAddress, VATRegNo = @VATRegNo, OwnerInfo = @OwnerInfo;
ELSE
    INSERT INTO dbo.CompanyInfo (CompanyName, CompanyAddress, VATRegNo, OwnerInfo)
    VALUES (@CompanyName, @CompanyAddress, @VATRegNo, @OwnerInfo);";
        using var db = _connectionFactory.CreateConnection();
        await db.ExecuteAsync(sql, company);
    }

    // Logo path (e.g. /uploads/company/logo-....png) or NULL; false when there is no company row yet.
    public async Task<bool> SetImageUrlAsync(string? imageUrl)
    {
        const string sql = "UPDATE dbo.CompanyInfo SET ImageUrl = @ImageUrl;";
        using var db = _connectionFactory.CreateConnection();
        return await db.ExecuteAsync(sql, new { ImageUrl = imageUrl }) > 0;
    }
}
