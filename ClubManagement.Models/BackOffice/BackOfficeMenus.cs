namespace ClubManagement.Models.BackOffice;

/// <summary>One Back Office page, as defined in code.</summary>
public class MenuDefinition
{
    public int MenuId { get; init; }
    public int? ParentId { get; init; }
    public string MenuName { get; init; } = string.Empty;
    public string MenuGroup { get; init; } = string.Empty;

    /// <summary>
    /// The Angular route of the page, e.g. /back-office/company-setup.
    /// Empty while the page is not built in the web app yet: the menu is synced and can be assigned,
    /// and the sidebar shows it greyed out as "coming soon".
    /// </summary>
    public string Route { get; init; } = string.Empty;

    /// <summary>Display order in the sidebar and in User Management.</summary>
    public int Serial { get; init; }

    /// <summary>
    /// The WinForms menu code (Menus.SelectAll / UsersSM.UsersMenuIds), for reference only; not synced.
    /// The legacy codes are not unique (S001-S004 and O010 are used twice), which is why the web uses MenuId.
    /// </summary>
    public string LegacyMenuId { get; init; } = string.Empty;
}

/// <summary>
/// The Back Office menu list in code. Company Setup > Menu Sync copies it into FB_UserMenu,
/// and User Management assigns the synced menus to users (UsersSM.WebMenuIds).
///
/// The list holds every legacy Back Office menu (WinForms Menus.SelectAll), numbered 1, 2, 3...
/// MenuId 1 and 2 are the first pages built (Company Setup = legacy Company Info, User Management =
/// legacy User Permission). A menu without a Route is not built in the web app yet.
///
/// ParentId builds the sidebar tree, following the legacy Back Office menu bar. The folders
/// (Setup, Global Setup, Reports...) are entries too, at the end of the list: a folder is any entry
/// that another entry names as its ParentId. Folders have no Route and are never assigned to users;
/// a user sees a folder when it holds a menu assigned to them. Serial is the order within the tree.
///
/// To build a page that is already listed: give its entry the Route, add a constant for its MenuId,
/// protect its endpoints with [MenuPermission(BackOfficeMenus.YourPage)], add the Angular route, run Menu Sync.
///
/// To add a page that is not listed:
///   1. Add an entry at the end with the next MenuId (never reuse a number, even after a page is removed),
///      with the ParentId of the folder it belongs in and a Serial that places it among its siblings.
///   2. Add the Angular route with the same Route.
///   3. Protect its endpoints with [MenuPermission(BackOfficeMenus.YourPage)].
///   4. Open Company Setup and run Menu Sync, then assign the menu in User Management.
///
/// Removing an entry does not delete the row: the next sync marks it inactive (IsActive = 0).
/// The Dashboard is not listed: every Back Office user may open it.
/// </summary>
public static class BackOfficeMenus
{
    public const int CompanySetup = 1;
    public const int UserManagement = 2;
    public const int SoftwareConfiguration = 3;
    public const int CounterManagement = 4;
    public const int KitchenManagement = 5;
    public const int VatSetup = 6;
    public const int PrinterSetup = 7;
    public const int CreditCardManagement = 8;
    public const int BankManagement = 9;
    public const int UnitType = 10;
    public const int WaiterSetup = 11;
    public const int SupplierType = 14;
    public const int SupplierPaymentType = 15;
    public const int SupplierManagement = 16;
    public const int TableSetup = 12;
    public const int CommentsSetup = 13;
    public const int AreaSetup = 30;
    public const int ServiceCharge = 32;
    public const int VoidReason = 34;
    public const int QbAccountsSetup = 36;
    public const int RawMaterialGroup = 17;
    public const int RawMaterial = 18;
    public const int UnitTypeManagement = 19;
    public const int RawMaterialExcelUpload = 35;
    public const int Item = 22;
    public const int ItemRecipe = 23;
    public const int OptionRecipe = 24;
    public const int AddonsRecipe = 25;
    public const int Option = 26;
    public const int Addons = 27;
    public const int ItemsOptions = 28;
    public const int ItemExcelUpload = 29;
    public const int NonSalebleItem = 33;
    public const int MainCategory = 20;
    public const int Category = 21;
    public const int BrandSetup = 31;
    public const int RawMaterialPurchaseOrder = 49;
    public const int RawMaterialRequisition = 54;
    public const int RequisitionApproval = 58;
    public const int RawMaterialReceiving = 50;
    public const int RawMaterialReturn = 51;
    public const int RawMaterialDamageLost = 52;
    public const int RawMaterialReturnChallanWise = 63;
    public const int PreparationItem = 59;
    public const int PreparationItemDonation = 60;
    public const int StockReconciliation = 53;
    public const int NonSaleableInventoryPurchase = 61;
    public const int NonSaleableInventoryDamage = 62;
    public const int IssueToKitchen = 55;
    public const int ReceiveInKitchen = 56;
    public const int KitchenReturn = 57;
    public const int MemberCategory = 37;
    public const int Member = 38;
    public const int MemberTopup = 39;
    public const int MemberTopupPayTypeChanged = 40;
    public const int MemberPinChanged = 41;
    public const int TopupRefundReprint = 42;
    public const int MemberContributionSetup = 43;
    public const int ApplyContribution = 44;
    public const int QuickBookPosting = 45;
    public const int UserSetup = 98;
    public const int ChangePassword = 99;
    public const int ConferenceLogClear = 100;
    public const int KitchenDisplay = 101;
    public const int ItemOrderHold = 102;
    public const int RawMaterialStockReport = 64;
    public const int RawMaterialConsumptionReport = 65;
    public const int RawMaterialReceiveReport = 66;
    public const int RawMaterialDamageLostReport = 67;
    public const int RawMaterialReturnReport = 68;
    public const int TopupReport = 69;
    public const int RefundReport = 70;
    public const int SalesSummaryReport = 71;
    public const int SalesDetailsReport = 72;
    public const int WaiterWiseSalesReport = 73;
    public const int ItemWiseSaleReport = 74;
    public const int CategoryWiseSaleReport = 75;
    public const int MonthWiseSaleReport = 76;
    public const int TopSellerReport = 77;
    public const int WorstSellerReport = 78;
    public const int TimeWiseSaleReport = 79;
    public const int MemberSalesReport = 80;
    public const int AreaWiseSalesReport = 81;
    public const int SalesVoidReport = 82;
    public const int RecipeReport = 92;
    public const int KitchenIssueReport = 93;
    public const int ProductionVsSaleReport = 90;
    public const int PaidUnpaidInvoiceReport = 94;
    public const int QbLogReport = 95;
    public const int PeriodicalStockReport = 89;
    public const int MemberWiseConsumptionReport = 96;
    public const int SmsLogReport = 97;
    public const int MemberReport = 83;
    public const int MemberLedgerReport = 84;
    public const int MemberContributionReport = 85;
    public const int EmailMemberLedger = 86;
    public const int MemberBalanceReport = 87;
    public const int MergedInvoicePrint = 88;
    public const int ReconciliationComparisonReport = 91;

    public static readonly IReadOnlyList<MenuDefinition> All = new List<MenuDefinition>
    {
        new() { MenuId = CompanySetup,            ParentId = 109,  MenuName = "Company Setup",                      MenuGroup = "Setup",     Serial =   3, LegacyMenuId = "S001", Route = "/back-office/company-setup" },
        new() { MenuId = UserManagement,          ParentId = 107,  MenuName = "User Management",                    MenuGroup = "Settings",  Serial = 115, LegacyMenuId = "S003", Route = "/back-office/user-management" },
        new() { MenuId = SoftwareConfiguration,   ParentId = 109,  MenuName = "Software Configuration",             MenuGroup = "Setup",     Serial =   4, LegacyMenuId = "S002", Route = "/back-office/software-configuration" },
        new() { MenuId = CounterManagement,       ParentId = 109,  MenuName = "Counter Management",                 MenuGroup = "Setup",     Serial =   5, LegacyMenuId = "S003", Route = "/back-office/counter-management" },
        new() { MenuId = KitchenManagement,       ParentId = 109,  MenuName = "Kitchen Management",                 MenuGroup = "Setup",     Serial =   6, LegacyMenuId = "S004", Route = "/back-office/kitchen-management" },
        new() { MenuId = VatSetup,                ParentId = 109,  MenuName = "VAT Setup",                          MenuGroup = "Setup",     Serial =   7, LegacyMenuId = "S005", Route = "/back-office/vat-setup" },
        new() { MenuId = PrinterSetup,            ParentId = 109,  MenuName = "Printer Setup",                      MenuGroup = "Setup",     Serial =   8, LegacyMenuId = "S006", Route = "/back-office/printer-setup" },
        new() { MenuId = CreditCardManagement,    ParentId = 109,  MenuName = "Credit Card Management",             MenuGroup = "Setup",     Serial =   9, LegacyMenuId = "S007", Route = "/back-office/credit-card-management" },
        new() { MenuId = BankManagement,          ParentId = 109,  MenuName = "Bank Management",                    MenuGroup = "Setup",     Serial =  10, LegacyMenuId = "S008", Route = "/back-office/bank-management" },
        new() { MenuId = UnitType,                ParentId = 109,  MenuName = "Unit Type",                          MenuGroup = "Setup",     Serial =  11, LegacyMenuId = "S009", Route = "/back-office/unit-type" },
        new() { MenuId = WaiterSetup,             ParentId = 109,  MenuName = "Waiter Setup",                       MenuGroup = "Setup",     Serial =  12, LegacyMenuId = "S010", Route = "/back-office/waiter-setup" },
        new() { MenuId = TableSetup,              ParentId = 109,  MenuName = "Table Setup",                        MenuGroup = "Setup",     Serial =  14, LegacyMenuId = "S011", Route = "/back-office/table-setup" },
        new() { MenuId = CommentsSetup,           ParentId = 109,  MenuName = "Comments Setup",                     MenuGroup = "Setup",     Serial =  15, LegacyMenuId = "S012", Route = "/back-office/comments-setup" },
        new() { MenuId = SupplierType,            ParentId = 110,  MenuName = "Supplier Type",                      MenuGroup = "Setup",     Serial =  20, LegacyMenuId = "S013", Route = "/back-office/supplier-type" },
        new() { MenuId = SupplierPaymentType,     ParentId = 110,  MenuName = "Supplier Payment Type",              MenuGroup = "Setup",     Serial =  21, LegacyMenuId = "S014", Route = "/back-office/supplier-payment-type" },
        new() { MenuId = SupplierManagement,      ParentId = 110,  MenuName = "Supplier Management",                MenuGroup = "Setup",     Serial =  22, LegacyMenuId = "S015", Route = "/back-office/supplier-management" },
        new() { MenuId = RawMaterialGroup,        ParentId = 111,  MenuName = "Raw Material Group",                 MenuGroup = "Setup",     Serial =  24, LegacyMenuId = "S016", Route = "/back-office/raw-material-group" },
        new() { MenuId = RawMaterial,             ParentId = 111,  MenuName = "Raw Material",                       MenuGroup = "Setup",     Serial =  25, LegacyMenuId = "S017", Route = "/back-office/raw-material" },
        new() { MenuId = UnitTypeManagement,      ParentId = 111,  MenuName = "Unit Type Management",               MenuGroup = "Setup",     Serial =  26, LegacyMenuId = "S018", Route = "/back-office/unit-type-management" },
        new() { MenuId = MainCategory,            ParentId = 112,  MenuName = "Main Category",                      MenuGroup = "Setup",     Serial =  29, LegacyMenuId = "S019", Route = "/back-office/main-category" },
        new() { MenuId = Category,                ParentId = 112,  MenuName = "Category",                           MenuGroup = "Setup",     Serial =  30, LegacyMenuId = "S020", Route = "/back-office/category" },
        new() { MenuId = Item,                    ParentId = 112,  MenuName = "Item",                               MenuGroup = "Setup",     Serial =  32, LegacyMenuId = "S021", Route = "/back-office/item" },
        new() { MenuId = ItemRecipe,              ParentId = 113,  MenuName = "Item Recipe Management",             MenuGroup = "Setup",     Serial =  34, LegacyMenuId = "S022", Route = "/back-office/item-recipe" },
        new() { MenuId = OptionRecipe,            ParentId = 113,  MenuName = "Option Recipe Management",           MenuGroup = "Setup",     Serial =  35, LegacyMenuId = "S023", Route = "/back-office/option-recipe" },
        new() { MenuId = AddonsRecipe,            ParentId = 113,  MenuName = "Addons Recipe Management",           MenuGroup = "Setup",     Serial =  36, LegacyMenuId = "S024", Route = "/back-office/addons-recipe" },
        new() { MenuId = Option,                  ParentId = 112,  MenuName = "Option",                             MenuGroup = "Setup",     Serial =  37, LegacyMenuId = "S025", Route = "/back-office/option" },
        new() { MenuId = Addons,                  ParentId = 112,  MenuName = "Addons",                             MenuGroup = "Setup",     Serial =  38, LegacyMenuId = "S026", Route = "/back-office/addons" },
        new() { MenuId = ItemsOptions,            ParentId = 112,  MenuName = "Items Options",                      MenuGroup = "Setup",     Serial =  39, LegacyMenuId = "S027", Route = "/back-office/items-options" },
        new() { MenuId = ItemExcelUpload,         ParentId = 112,  MenuName = "Excel upload",                       MenuGroup = "Setup",     Serial =  40, LegacyMenuId = "S029", Route = "/back-office/item-excel-upload" },
        new() { MenuId = AreaSetup,               ParentId = 109,  MenuName = "Area Setup",                         MenuGroup = "Setup",     Serial =  13, LegacyMenuId = "S031", Route = "/back-office/area-setup" },
        new() { MenuId = BrandSetup,              ParentId = 112,  MenuName = "Brand Setup",                        MenuGroup = "Setup",     Serial =  31, LegacyMenuId = "S032", Route = "/back-office/brand-setup" },
        new() { MenuId = ServiceCharge,           ParentId = 109,  MenuName = "Service Charge",                     MenuGroup = "Setup",     Serial =  16, LegacyMenuId = "S033", Route = "/back-office/service-charge" },
        new() { MenuId = NonSalebleItem,          ParentId = 112,  MenuName = "Non Saleble Item",                   MenuGroup = "Setup",     Serial =  41, LegacyMenuId = "S034", Route = "/back-office/non-saleble-item" },
        new() { MenuId = VoidReason,              ParentId = 109,  MenuName = "Void Reason",                        MenuGroup = "Setup",     Serial =  17, LegacyMenuId = "S035", Route = "/back-office/void-reason" },
        new() { MenuId = RawMaterialExcelUpload,  ParentId = 111,  MenuName = "Excel Upload",                       MenuGroup = "Setup",     Serial =  27, LegacyMenuId = "S036", Route = "/back-office/raw-material-excel-upload" },
        new() { MenuId = QbAccountsSetup,         ParentId = 109,  MenuName = "QB Accounts Setup",                  MenuGroup = "Setup",     Serial =  18, LegacyMenuId = "S037", Route = "/back-office/qb-accounts-setup" },
        new() { MenuId = MemberCategory,          ParentId = 104,  MenuName = "Member Category",                    MenuGroup = "Member",    Serial =  43, LegacyMenuId = "M001", Route = "/back-office/member-category" },
        new() { MenuId = Member,                  ParentId = 104,  MenuName = "Member",                             MenuGroup = "Member",    Serial =  44, LegacyMenuId = "M002", Route = "/back-office/member" },
        new() { MenuId = MemberTopup,             ParentId = 104,  MenuName = "Member Topup",                       MenuGroup = "Member",    Serial =  45, LegacyMenuId = "M003", Route = "/back-office/member-topup" },
        new() { MenuId = MemberTopupPayTypeChanged, ParentId = 104, MenuName = "Member Topup Paytype changed",      MenuGroup = "Member",    Serial =  46, LegacyMenuId = "M004", Route = "/back-office/member-topup-paytype" },
        new() { MenuId = MemberPinChanged,        ParentId = 104,  MenuName = "Member PIN Changed",                 MenuGroup = "Member",    Serial =  47, LegacyMenuId = "M005", Route = "/back-office/member-pin" },
        new() { MenuId = TopupRefundReprint,       ParentId = 104,  MenuName = "Topup/Refund Reprint",               MenuGroup = "Member",    Serial =  48, LegacyMenuId = "M006", Route = "/back-office/topup-refund-reprint" },
        new() { MenuId = MemberContributionSetup,  ParentId = 104,  MenuName = "Member Contribution Setup",          MenuGroup = "Member",    Serial =  49, LegacyMenuId = "M007", Route = "/back-office/member-contribution-setup" },
        new() { MenuId = ApplyContribution,        ParentId = 104,  MenuName = "Apply Contribution",                 MenuGroup = "Member",    Serial =  50, LegacyMenuId = "M008", Route = "/back-office/apply-contribution" },
        new() { MenuId = QuickBookPosting,         ParentId = 104,  MenuName = "Quick Book Posting & Day Closing",   MenuGroup = "Member",    Serial =  51, LegacyMenuId = "M009", Route = "/back-office/quick-book-posting" },
        new() { MenuId = 46,                      ParentId = 104,  MenuName = "Member Refund",                      MenuGroup = "Member",    Serial =  52, LegacyMenuId = "M010", Route = "/back-office/member-refund" },
        new() { MenuId = 47,                      ParentId = 104,  MenuName = "Day Closing",                        MenuGroup = "Member",    Serial =  53, LegacyMenuId = "M011", Route = "/back-office/day-closing" },
        new() { MenuId = 48,                      ParentId = 104,  MenuName = "Invoice Markup",                     MenuGroup = "Member",    Serial =  54, LegacyMenuId = "M013", Route = "/back-office/invoice-markup" },
        new() { MenuId = RawMaterialPurchaseOrder, ParentId = 114, MenuName = "Raw Material Purchase Order",        MenuGroup = "Operation", Serial =  59, LegacyMenuId = "O001", Route = "/back-office/raw-material-purchase-order" },
        new() { MenuId = 50,                      ParentId = 114,  MenuName = "Raw Material Receiving",             MenuGroup = "Operation", Serial =  60, LegacyMenuId = "O002", Route = "/back-office/raw-material-receiving" },
        new() { MenuId = 51,                      ParentId = 114,  MenuName = "Raw Material Return",                MenuGroup = "Operation", Serial =  61, LegacyMenuId = "O003", Route = "/back-office/raw-material-return" },
        new() { MenuId = 52,                      ParentId = 114,  MenuName = "Damage & Lost",                      MenuGroup = "Operation", Serial =  62, LegacyMenuId = "O004", Route = "/back-office/raw-material-damage-lost" },
        new() { MenuId = StockReconciliation,     ParentId = 105,  MenuName = "Stock Reconsilation",                MenuGroup = "Operation", Serial =  67, LegacyMenuId = "O005", Route = "/back-office/stock-reconciliation" },
        new() { MenuId = 54,                      ParentId = 114,  MenuName = "Raw Material Requisition",           MenuGroup = "Operation", Serial =  57, LegacyMenuId = "O006", Route = "/back-office/raw-material-requisition" },
        new() { MenuId = IssueToKitchen,          ParentId = 116,  MenuName = "Issue To Kitchen",                   MenuGroup = "Operation", Serial =  69, LegacyMenuId = "O007", Route = "/back-office/issue-to-kitchen" },
        new() { MenuId = ReceiveInKitchen,        ParentId = 116,  MenuName = "Receive in Kitchen",                 MenuGroup = "Operation", Serial =  70, LegacyMenuId = "O008", Route = "/back-office/receive-in-kitchen" },
        new() { MenuId = KitchenReturn,           ParentId = 116,  MenuName = "Return",                             MenuGroup = "Operation", Serial =  71, LegacyMenuId = "O009", Route = "/back-office/kitchen-return" },
        new() { MenuId = 58,                      ParentId = 114,  MenuName = "Requisition Approval",               MenuGroup = "Operation", Serial =  58, LegacyMenuId = "O010", Route = "/back-office/raw-material-requisition-approval" },
        new() { MenuId = PreparationItem,         ParentId = 115,  MenuName = "Preparation Item",                   MenuGroup = "Operation", Serial =  65, LegacyMenuId = "O010", Route = "/back-office/preparation-item" },
        new() { MenuId = PreparationItemDonation, ParentId = 115,  MenuName = "Preparation Item Donation",          MenuGroup = "Operation", Serial =  66, LegacyMenuId = "O014", Route = "/back-office/preparation-item-donation" },
        new() { MenuId = NonSaleableInventoryPurchase, ParentId = 117, MenuName = "Purchase", MenuGroup = "Operation", Serial = 73, LegacyMenuId = "O015", Route = "/back-office/non-saleable-inventory-purchase" },
        new() { MenuId = NonSaleableInventoryDamage, ParentId = 117, MenuName = "Damage", MenuGroup = "Operation", Serial = 74, LegacyMenuId = "O016", Route = "/back-office/non-saleable-inventory-damage" },
        new() { MenuId = 63,                      ParentId = 114,  MenuName = "Raw Material Return (Challan Wise)", MenuGroup = "Operation", Serial =  63, LegacyMenuId = "O017", Route = "/back-office/raw-material-return-challan-wise" },
        new() { MenuId = RawMaterialStockReport,  ParentId = 118,  MenuName = "Raw Material Stock Report",          MenuGroup = "Reports",   Serial =  77, LegacyMenuId = "R001", Route = "/back-office/raw-material-stock-report" },
        new() { MenuId = RawMaterialConsumptionReport, ParentId = 118, MenuName = "RawMaterial Consumption Report",  MenuGroup = "Reports",   Serial =  78, LegacyMenuId = "R002", Route = "/back-office/raw-material-consumption-report" },
        new() { MenuId = RawMaterialReceiveReport, ParentId = 118,  MenuName = "Raw Material Receive Report",        MenuGroup = "Reports",   Serial =  79, LegacyMenuId = "R003", Route = "/back-office/raw-material-receive-report" },
        new() { MenuId = RawMaterialDamageLostReport, ParentId = 118, MenuName = "Raw Material Damage & Lost Report", MenuGroup = "Reports",  Serial =  80, LegacyMenuId = "R004", Route = "/back-office/raw-material-damage-lost-report" },
        new() { MenuId = RawMaterialReturnReport, ParentId = 118,  MenuName = "Raw Material Return Report",         MenuGroup = "Reports",   Serial =  81, LegacyMenuId = "R005", Route = "/back-office/raw-material-return-report" },
        new() { MenuId = TopupReport,             ParentId = 106,  MenuName = "Toup Report",                        MenuGroup = "Reports",   Serial =  84, LegacyMenuId = "R006", Route = "/back-office/topup-report" },
        new() { MenuId = RefundReport,            ParentId = 106,  MenuName = "Refund Report",                      MenuGroup = "Reports",   Serial =  85, LegacyMenuId = "R007", Route = "/back-office/refund-report" },
        new() { MenuId = SalesSummaryReport,      ParentId = 119,  MenuName = "Sales Summary Report",               MenuGroup = "Reports",   Serial =  87, LegacyMenuId = "R008", Route = "/back-office/sales-summary-report" },
        new() { MenuId = SalesDetailsReport,      ParentId = 119,  MenuName = "Sales Details Report",               MenuGroup = "Reports",   Serial =  88, LegacyMenuId = "R009", Route = "/back-office/sales-details-report" },
        new() { MenuId = WaiterWiseSalesReport,   ParentId = 119,  MenuName = "Waiter Wise Sales Summary Report",   MenuGroup = "Reports",   Serial =  89, LegacyMenuId = "R010", Route = "/back-office/waiter-wise-sales-summary-report" },
        new() { MenuId = ItemWiseSaleReport,      ParentId = 119,  MenuName = "Item wise sale summay Report",       MenuGroup = "Reports",   Serial =  90, LegacyMenuId = "R011", Route = "/back-office/item-wise-sale-summary-report" },
        new() { MenuId = CategoryWiseSaleReport,  ParentId = 119,  MenuName = "Category Wise Item Sale Report",     MenuGroup = "Reports",   Serial =  91, LegacyMenuId = "R012", Route = "/back-office/category-wise-item-sale-report" },
        new() { MenuId = MonthWiseSaleReport,     ParentId = 119,  MenuName = "Month Wise Sale Report",             MenuGroup = "Reports",   Serial =  92, LegacyMenuId = "R013", Route = "/back-office/month-wise-sale-report" },
        new() { MenuId = TopSellerReport,         ParentId = 119,  MenuName = "Top Seller Report",                  MenuGroup = "Reports",   Serial =  93, LegacyMenuId = "R014", Route = "/back-office/top-seller-report" },
        new() { MenuId = WorstSellerReport,       ParentId = 119,  MenuName = "Worst Seller Report",                MenuGroup = "Reports",   Serial =  94, LegacyMenuId = "R015", Route = "/back-office/worst-seller-report" },
        new() { MenuId = TimeWiseSaleReport,      ParentId = 119,  MenuName = "Time Wise Sale Report",              MenuGroup = "Reports",   Serial =  95, LegacyMenuId = "R016", Route = "/back-office/time-wise-sale-report" },
        new() { MenuId = MemberSalesReport,       ParentId = 119,  MenuName = "Member Sales Report",                MenuGroup = "Reports",   Serial =  96, LegacyMenuId = "R017", Route = "/back-office/member-sales-report" },
        new() { MenuId = AreaWiseSalesReport,     ParentId = 119,  MenuName = "Area Wise Sales Report",             MenuGroup = "Reports",   Serial =  97, LegacyMenuId = "R018", Route = "/back-office/area-wise-sales-report" },
        new() { MenuId = SalesVoidReport,         ParentId = 119,  MenuName = "Sales Void Report",                  MenuGroup = "Reports",   Serial =  98, LegacyMenuId = "R019", Route = "/back-office/sales-void-report" },
        new() { MenuId = 83,                      ParentId = 106,  MenuName = "Member Report",                      MenuGroup = "Reports",   Serial = 101, LegacyMenuId = "R020", Route = "/back-office/member-report" },
        new() { MenuId = 84,                      ParentId = 106,  MenuName = "Member Ledger Report",               MenuGroup = "Reports",   Serial = 102, LegacyMenuId = "R021", Route = "/back-office/member-ledger-report" },
        new() { MenuId = MemberContributionReport, ParentId = 106,  MenuName = "Member Contribution Report",         MenuGroup = "Reports",   Serial = 103, LegacyMenuId = "R022", Route = "/back-office/member-contribution-report" },
        new() { MenuId = EmailMemberLedger,        ParentId = 106,  MenuName = "Email Member Ledger",                MenuGroup = "Reports",   Serial = 104, LegacyMenuId = "R023", Route = "/back-office/email-member-ledger" },
        new() { MenuId = MemberBalanceReport,     ParentId = 106,  MenuName = "Member Balance Report",              MenuGroup = "Reports",   Serial = 105, LegacyMenuId = "R024", Route = "/back-office/member-balance-report" },
        new() { MenuId = MergedInvoicePrint,      ParentId = 106,  MenuName = "Merged Invoice Print",               MenuGroup = "Reports",   Serial = 106, LegacyMenuId = "R025", Route = "/back-office/merged-invoice-print" },
        new() { MenuId = PeriodicalStockReport,   ParentId = 118,  MenuName = "Periodical Stock Report",            MenuGroup = "Reports",   Serial =  82, LegacyMenuId = "R026", Route = "/back-office/periodical-stock-report" },
        new() { MenuId = ProductionVsSaleReport,  ParentId = 119,  MenuName = "Production vs SaleReport",           MenuGroup = "Reports",   Serial =  99, LegacyMenuId = "R027", Route = "/back-office/production-vs-sale-report" },
        new() { MenuId = ReconciliationComparisonReport, ParentId = 106,  MenuName = "Reconciliation comparison Report",   MenuGroup = "Reports",   Serial = 107, LegacyMenuId = "R028", Route = "/back-office/reconciliation-comparison-report" },
        new() { MenuId = RecipeReport,            ParentId = 106,  MenuName = "Recipe Report",                     MenuGroup = "Reports",   Serial = 108, LegacyMenuId = "R029", Route = "/back-office/recipe-report" },
        new() { MenuId = KitchenIssueReport,      ParentId = 106,  MenuName = "Kitchen Issue Report",               MenuGroup = "Reports",   Serial = 109, LegacyMenuId = "R030", Route = "/back-office/kitchen-issue-report" },
        new() { MenuId = PaidUnpaidInvoiceReport, ParentId = 119,  MenuName = "Paid/Unpaid Invoice Report",         MenuGroup = "Reports",   Serial = 100, LegacyMenuId = "R031", Route = "/back-office/paid-unpaid-invoice-report" },
        new() { MenuId = QbLogReport,             ParentId = 106,  MenuName = "QB Log Report",                      MenuGroup = "Reports",   Serial = 110, LegacyMenuId = "R032", Route = "/back-office/qb-log-report" },
        new() { MenuId = 96,                      ParentId = 118,  MenuName = "Member Wise Consumption Report",     MenuGroup = "Reports",   Serial =  83, LegacyMenuId = "R033", Route = "/back-office/member-wise-consumption-report" },
        new() { MenuId = SmsLogReport,            ParentId = 106,  MenuName = "SMS Log Report",                     MenuGroup = "Reports",   Serial = 111, LegacyMenuId = "R034", Route = "/back-office/sms-log-report" },
        new() { MenuId = UserSetup,               ParentId = 107,  MenuName = "User Setup",                         MenuGroup = "Settings",  Serial = 113, LegacyMenuId = "S001", Route = "/back-office/user-setup" },
        new() { MenuId = ChangePassword,          ParentId = 107,  MenuName = "Change Password",                    MenuGroup = "Settings",  Serial = 114, LegacyMenuId = "S002", Route = "/back-office/change-password" },
        new() { MenuId = ConferenceLogClear,      ParentId = 107,  MenuName = "Conference Log Clear",               MenuGroup = "Settings",  Serial = 116, LegacyMenuId = "S004", Route = "/back-office/conference-log-clear" },
        new() { MenuId = KitchenDisplay,          ParentId = 108,  MenuName = "Kitchen Display",                    MenuGroup = "Kitchen",   Serial = 118, LegacyMenuId = "K001", Route = "/back-office/kitchen-display" },
        new() { MenuId = ItemOrderHold,           ParentId = 108,  MenuName = "Item Order Hold",                    MenuGroup = "Kitchen",   Serial = 119, LegacyMenuId = "K002", Route = "/back-office/item-order-hold" },

        // ---------- Folders: they hold the menus above (ParentId) and open no page; never assigned to users ----------
        new() { MenuId = 103,                     ParentId = null, MenuName = "Setup",                              MenuGroup = "Setup",     Serial =   1 },
        new() { MenuId = 104,                     ParentId = null, MenuName = "Member",                             MenuGroup = "Member",    Serial =  42 },
        new() { MenuId = 105,                     ParentId = null, MenuName = "Operation",                          MenuGroup = "Operation", Serial =  55 },
        new() { MenuId = 106,                     ParentId = null, MenuName = "Reports",                            MenuGroup = "Reports",   Serial =  75 },
        new() { MenuId = 107,                     ParentId = null, MenuName = "Settings",                           MenuGroup = "Settings",  Serial = 112 },
        new() { MenuId = 108,                     ParentId = null, MenuName = "Kitchen",                            MenuGroup = "Kitchen",   Serial = 117 },
        new() { MenuId = 109,                     ParentId = 103,  MenuName = "Global Setup",                       MenuGroup = "Setup",     Serial =   2 },
        new() { MenuId = 110,                     ParentId = 103,  MenuName = "Supplier Setup",                     MenuGroup = "Setup",     Serial =  19 },
        new() { MenuId = 111,                     ParentId = 103,  MenuName = "Raw Material Setup",                 MenuGroup = "Setup",     Serial =  23 },
        new() { MenuId = 112,                     ParentId = 103,  MenuName = "Item Setup",                         MenuGroup = "Setup",     Serial =  28 },
        new() { MenuId = 113,                     ParentId = 112,  MenuName = "Recipe Management",                  MenuGroup = "Setup",     Serial =  33 },
        new() { MenuId = 114,                     ParentId = 105,  MenuName = "Raw Material",                       MenuGroup = "Operation", Serial =  56 },
        new() { MenuId = 115,                     ParentId = 105,  MenuName = "Preparation Item",                   MenuGroup = "Operation", Serial =  64 },
        new() { MenuId = 116,                     ParentId = 105,  MenuName = "Kitchen",                            MenuGroup = "Operation", Serial =  68 },
        new() { MenuId = 117,                     ParentId = 105,  MenuName = "Non Saleble Inventory",              MenuGroup = "Operation", Serial =  72 },
        new() { MenuId = 118,                     ParentId = 106,  MenuName = "Stock Report",                       MenuGroup = "Reports",   Serial =  76 },
        new() { MenuId = 119,                     ParentId = 106,  MenuName = "Sales Report",                       MenuGroup = "Reports",   Serial =  86 },
    };

    /// <summary>
    /// Problems in the list that would make a sync unsafe; empty when it is fine.
    /// MenuIds must be positive, unique and in ascending order, a Route may be used once,
    /// a parent must be another menu in the list that opens no page, and parents may not loop.
    /// </summary>
    public static List<string> Validate(IReadOnlyList<MenuDefinition> menus)
    {
        var errors = new List<string>();
        var seen = new HashSet<int>();
        var routes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var previous = 0;

        foreach (var menu in menus)
        {
            if (menu.MenuId <= 0)
                errors.Add($"Menu '{menu.MenuName}' has MenuId {menu.MenuId}; MenuIds start at 1.");
            else if (!seen.Add(menu.MenuId))
                errors.Add($"MenuId {menu.MenuId} is used more than once.");
            else if (menu.MenuId < previous)
                errors.Add($"MenuId {menu.MenuId} ('{menu.MenuName}') is out of order; list menus in ascending MenuId.");

            if (string.IsNullOrWhiteSpace(menu.MenuName))
                errors.Add($"MenuId {menu.MenuId} has no name.");

            if (!string.IsNullOrWhiteSpace(menu.Route) && !routes.Add(menu.Route))
                errors.Add($"Route {menu.Route} is used by more than one menu.");

            previous = Math.Max(previous, menu.MenuId);
        }

        var byId = menus.GroupBy(m => m.MenuId).ToDictionary(g => g.Key, g => g.First());
        foreach (var menu in menus.Where(m => m.ParentId.HasValue))
        {
            if (menu.ParentId == menu.MenuId)
                errors.Add($"MenuId {menu.MenuId} is its own parent.");
            else if (!byId.TryGetValue(menu.ParentId!.Value, out var parent))
                errors.Add($"MenuId {menu.MenuId} has ParentId {menu.ParentId}, which is not in the list.");
            else if (!string.IsNullOrWhiteSpace(parent.Route))
                errors.Add($"MenuId {menu.MenuId} has ParentId {menu.ParentId}, which opens a page; a parent must be a folder without a Route.");
        }

        foreach (var menu in menus)
        {
            var visited = new HashSet<int> { menu.MenuId };
            var parentId = menu.ParentId;
            while (parentId.HasValue && byId.TryGetValue(parentId.Value, out var parent) && parentId != menu.MenuId)
            {
                if (!visited.Add(parentId.Value))
                {
                    errors.Add($"MenuId {menu.MenuId} is inside a loop of parents.");
                    break;
                }
                parentId = parent.ParentId;
            }
        }

        return errors.Distinct().ToList();
    }

    /// <summary>The MenuIds that hold other menus (some menu names them as ParentId). Folders open no page and are never assigned.</summary>
    public static HashSet<int> FolderIds<T>(IEnumerable<T> menus, Func<T, int?> parentId) =>
        menus.Select(parentId).Where(id => id.HasValue).Select(id => id!.Value).ToHashSet();
}
