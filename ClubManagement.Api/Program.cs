using System.Text;
using ClubManagement.Api.BackgroundService;
using ClubManagement.Api.Middleware;
using ClubManagement.Api.Services;
using ClubManagement.Business.Interfaces;
using ClubManagement.Business.Services;
using ClubManagement.Data;
using ClubManagement.Data.Interfaces;
using ClubManagement.Data.Repositories;
using ClubManagement.Models.BackgroundService;
using ClubManagement.Models.Common;
using ClubManagement.Models.Responses;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------- Settings ----------
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
if (Encoding.UTF8.GetByteCount(jwtSettings.Key) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key must be at least 32 characters. Set it with user secrets or an environment variable (Jwt__Key).");
}
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

// Development-only super user (not in the database). Forced off in every other environment.
builder.Services.Configure<DevSuperUserSettings>(builder.Configuration.GetSection(DevSuperUserSettings.SectionName));
builder.Services.PostConfigure<DevSuperUserSettings>(options => options.Enabled &= builder.Environment.IsDevelopment());

// ---------- Data / Business ----------
builder.Services.AddSingleton<IDbConnectionFactory, DbConnectionFactory>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IFrontOfficeRepository, FrontOfficeRepository>();
builder.Services.AddScoped<IFrontOfficeTransactionFactory, FrontOfficeTransactionFactory>();
builder.Services.AddScoped<IFrontOfficeService, FrontOfficeService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IVoidService, VoidService>();
builder.Services.AddScoped<IUserMenuRepository, UserMenuRepository>();
builder.Services.AddScoped<ICompanyRepository, CompanyRepository>();
builder.Services.AddScoped<IUserMenuService, UserMenuService>();
builder.Services.AddScoped<ICompanySetupService, CompanySetupService>();
builder.Services.AddScoped<ISoftwareConfigurationRepository, SoftwareConfigurationRepository>();
builder.Services.AddScoped<ISoftwareConfigurationService, SoftwareConfigurationService>();
builder.Services.AddScoped<ICounterRepository, CounterRepository>();
builder.Services.AddScoped<ICounterService, CounterService>();
builder.Services.AddScoped<IUserPermissionRepository, UserPermissionRepository>();
builder.Services.AddScoped<IKitchenRepository, KitchenRepository>();
builder.Services.AddScoped<IKitchenService, KitchenService>();
builder.Services.AddScoped<IVatSetupRepository, VatSetupRepository>();
builder.Services.AddScoped<IVatSetupService, VatSetupService>();
builder.Services.AddScoped<IPrinterSetupRepository, PrinterSetupRepository>();
builder.Services.AddScoped<IPrinterSetupService, PrinterSetupService>();
builder.Services.AddScoped<IUnitTypeRepository, UnitTypeRepository>();
builder.Services.AddScoped<IUnitTypeService, UnitTypeService>();
builder.Services.AddScoped<ICreditCardRepository, CreditCardRepository>();
builder.Services.AddScoped<ICreditCardService, CreditCardService>();
builder.Services.AddScoped<IBankRepository, BankRepository>();
builder.Services.AddScoped<IBankService, BankService>();
builder.Services.AddScoped<IWaiterRepository, WaiterRepository>();
builder.Services.AddScoped<IWaiterService, WaiterService>();
builder.Services.AddScoped<ISupplierTypeRepository, SupplierTypeRepository>();
builder.Services.AddScoped<ISupplierTypeService, SupplierTypeService>();
builder.Services.AddScoped<ISupplierPaymentTypeRepository, SupplierPaymentTypeRepository>();
builder.Services.AddScoped<ISupplierPaymentTypeService, SupplierPaymentTypeService>();
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IMemberCategoryRepository, MemberCategoryRepository>();
builder.Services.AddScoped<IMemberCategoryService, MemberCategoryService>();
builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRawMaterialGroupRepository, RawMaterialGroupRepository>();
builder.Services.AddScoped<IRawMaterialGroupService, RawMaterialGroupService>();
builder.Services.AddScoped<IRawMaterialRepository, RawMaterialRepository>();
builder.Services.AddScoped<IRawMaterialService, RawMaterialService>();
builder.Services.AddScoped<IRawMaterialExcelRepository, RawMaterialExcelRepository>();
builder.Services.AddScoped<IRawMaterialExcelService, RawMaterialExcelService>();
builder.Services.AddScoped<IRawMaterialPurchaseOrderRepository, RawMaterialPurchaseOrderRepository>();
builder.Services.AddScoped<IRawMaterialPurchaseOrderService, RawMaterialPurchaseOrderService>();
builder.Services.AddScoped<IRawMaterialRequisitionRepository, RawMaterialRequisitionRepository>();
builder.Services.AddScoped<IRawMaterialRequisitionService, RawMaterialRequisitionService>();
builder.Services.AddScoped<IRawMaterialStockOperationRepository, RawMaterialStockOperationRepository>();
builder.Services.AddScoped<IRawMaterialStockOperationService, RawMaterialStockOperationService>();
builder.Services.AddScoped<IPreparationItemRepository, PreparationItemRepository>();
builder.Services.AddScoped<IPreparationItemService, PreparationItemService>();
builder.Services.AddScoped<IStockReconciliationRepository, StockReconciliationRepository>();
builder.Services.AddScoped<IStockReconciliationService, StockReconciliationService>();
builder.Services.AddScoped<INonSaleableInventoryOperationRepository, NonSaleableInventoryOperationRepository>();
builder.Services.AddScoped<INonSaleableInventoryOperationService, NonSaleableInventoryOperationService>();
builder.Services.AddScoped<IItemRepository, ItemRepository>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IRecipeRepository, RecipeRepository>();
builder.Services.AddScoped<IRecipeService, RecipeService>();
builder.Services.AddScoped<IOptionAddonRepository, OptionAddonRepository>();
builder.Services.AddScoped<IOptionAddonService, OptionAddonService>();
builder.Services.AddScoped<IItemsOptionsRepository, ItemsOptionsRepository>();
builder.Services.AddScoped<IItemsOptionsService, ItemsOptionsService>();
builder.Services.AddScoped<INonSalebleItemRepository, NonSalebleItemRepository>();
builder.Services.AddScoped<INonSalebleItemService, NonSalebleItemService>();
builder.Services.AddScoped<IItemExcelRepository, ItemExcelRepository>();
builder.Services.AddScoped<IItemExcelService, ItemExcelService>();
builder.Services.AddScoped<IAreaRepository, AreaRepository>();
builder.Services.AddScoped<IAreaService, AreaService>();
builder.Services.AddScoped<IDiningTableRepository, DiningTableRepository>();
builder.Services.AddScoped<IDiningTableService, DiningTableService>();
builder.Services.AddScoped<ICommentRepository, CommentRepository>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<IServiceChargeRepository, ServiceChargeRepository>();
builder.Services.AddScoped<IServiceChargeService, ServiceChargeService>();
builder.Services.AddScoped<IVoidReasonSetupRepository, VoidReasonSetupRepository>();
builder.Services.AddScoped<IVoidReasonSetupService, VoidReasonSetupService>();
builder.Services.AddScoped<IAccountsSetupRepository, AccountsSetupRepository>();
builder.Services.AddScoped<IAccountsSetupService, AccountsSetupService>();
builder.Services.AddScoped<IMainCategoryRepository, MainCategoryRepository>();
builder.Services.AddScoped<IMainCategoryService, MainCategoryService>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IBrandRepository, BrandRepository>();
builder.Services.AddScoped<IBrandService, BrandService>();
builder.Services.AddScoped<IUserSetupRepository, UserSetupRepository>();
builder.Services.AddScoped<IUserSetupService, UserSetupService>();
builder.Services.AddScoped<IChangePasswordRepository, ChangePasswordRepository>();
builder.Services.AddScoped<IChangePasswordService, ChangePasswordService>();
builder.Services.AddScoped<IConferenceLogRepository, ConferenceLogRepository>();
builder.Services.AddScoped<IConferenceLogService, ConferenceLogService>();
builder.Services.AddScoped<IKitchenDisplayRepository, KitchenDisplayRepository>();
builder.Services.AddScoped<IKitchenDisplayService, KitchenDisplayService>();
builder.Services.AddScoped<ICustomerDisplayRepository, CustomerDisplayRepository>();
builder.Services.AddScoped<ICustomerDisplayService, CustomerDisplayService>();
builder.Services.AddScoped<IItemOrderHoldRepository, ItemOrderHoldRepository>();
builder.Services.AddScoped<IItemOrderHoldService, ItemOrderHoldService>();
builder.Services.AddScoped<IReportHeaderService, ReportHeaderService>();
builder.Services.AddScoped<IStockReportRepository, StockReportRepository>();
builder.Services.AddScoped<IStockReportService, StockReportService>();
builder.Services.AddScoped<IKitchenIssueReportService, KitchenIssueReportService>();
builder.Services.AddScoped<ISalesReportRepository, SalesReportRepository>();
builder.Services.AddScoped<ISalesReportService, SalesReportService>();
builder.Services.AddSingleton<ISalesReportCache, SalesReportCache>();
builder.Services.AddScoped<IRecipeReportService, RecipeReportService>();
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
builder.Services.AddScoped<IMemberStatementRepository, MemberStatementRepository>();
builder.Services.AddScoped<IMemberStatementService, MemberStatementService>();
builder.Services.AddScoped<IOtherReportRepository, OtherReportRepository>();
builder.Services.AddScoped<IOtherReportService, OtherReportService>();
builder.Services.AddSingleton<IReportPdfWriter, ReportPdfWriter>();
builder.Services.AddSingleton<IMailSender, SmtpMailSender>();
builder.Services.AddScoped<ITopupReportRepository, TopupReportRepository>();
builder.Services.AddScoped<ITopupReportService, TopupReportService>();
builder.Services.AddSingleton<CompanyLogoStorage>();

// Member Topup and Day Close & Account Posting (the Back Office dashboard tiles).
builder.Services.Configure<MemberTopupSettings>(builder.Configuration.GetSection(MemberTopupSettings.SectionName));
builder.Services.Configure<SorolSettings>(builder.Configuration.GetSection(SorolSettings.SectionName));
builder.Services.Configure<StockReconciliationSettings>(builder.Configuration.GetSection(StockReconciliationSettings.SectionName));
builder.Services.AddHttpClient(SorolClient.HttpClientName);
builder.Services.AddHttpClient(TopupNotifier.HttpClientName);
builder.Services.AddScoped<IMemberTopupRepository, MemberTopupRepository>();
builder.Services.AddScoped<IMemberTopupService, MemberTopupService>();
builder.Services.AddSingleton<ITopupNotifier, TopupNotifier>();
builder.Services.AddScoped<IDayCloseRepository, DayCloseRepository>();
builder.Services.AddScoped<IDayCloseService, DayCloseService>();
builder.Services.AddScoped<IMemberConsumptionReportRepository, MemberConsumptionReportRepository>();
builder.Services.AddScoped<IMemberConsumptionReportService, MemberConsumptionReportService>();
builder.Services.AddSingleton<ISorolClient, SorolClient>();

// ---------- Background service: prints invoices and KOTs (Windows printing only) ----------
if (OperatingSystem.IsWindows())
{
    builder.Services.Configure<PrintServiceSettings>(builder.Configuration.GetSection(PrintServiceSettings.SectionName));
    builder.Services.AddSingleton<IPrintRepository, PrintRepository>();
    builder.Services.AddSingleton<HtmlPrinter>();
    builder.Services.AddSingleton<PrintMonitor>();
    builder.Services.AddHostedService<PrintWorker>();
}

// ---------- Controllers ----------
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = null); // PascalCase, like TailoringApi

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Validation errors use the same Result shape as every other error.
    options.InvalidModelStateResponseFactory = context =>
    {
        // A value of the wrong type (e.g. text for a number) fails JSON reading under a "$." key with .NET's own wording;
        // that is reported as one plain message. Otherwise the first annotation message is shown.
        var unreadable = context.ModelState.Any(e => e.Key.StartsWith("$", StringComparison.Ordinal) && e.Value is not null && e.Value.Errors.Count > 0);
        var message = unreadable
            ? "One or more values are not in the right format."
            : context.ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
              ?? "The request is not valid.";
        return new BadRequestObjectResult(Result.Fail(message));
    };
});

// ---------- Authentication / Authorization ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            NameClaimType = "name",
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    // One policy per module: the token must have been issued for that module.
    foreach (var module in AppModules.All)
    {
        options.AddPolicy(module, policy => policy.RequireAuthenticatedUser().RequireClaim(AppModules.ClaimType, module));
    }

    // Every endpoint needs a signed-in user unless it is marked [AllowAnonymous].
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

// ---------- CORS ----------
// Any site may call the API: sign-in uses a bearer token in the Authorization header, not cookies,
// so no list of allowed addresses has to be kept when the API is published.
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

// ---------- Swagger ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Club Management API", Version = "v1" });
    // Classes with the same name in different areas (BackOffice/FrontOffice MemberDto) need distinct schema names.
    options.CustomSchemaIds(ClubManagement.Api.Swagger.SwaggerSchemaIds.For);
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();

var superUser = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<DevSuperUserSettings>>().Value;
if (superUser.Enabled)
{
    app.Logger.LogWarning("Development super user '{UserName}' is enabled. It is never enabled outside Development.", superUser.UserName);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");

// Uploaded files (the company logo, wwwroot/uploads/company/): public, like the pictures of a web site,
// so report pages can show them in <img> tags. Served before authentication.
var logos = app.Services.GetRequiredService<CompanyLogoStorage>();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(logos.UploadsRoot),
    RequestPath = CompanyLogoStorage.RequestPath
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
